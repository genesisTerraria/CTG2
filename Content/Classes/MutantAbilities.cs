using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using ReLogic.Utilities;
using CTG2.Content.Buffs;
using CTG2.Content.ClientSide;

namespace CTG2.Content.Classes
{
    /// <summary>
    /// Mutant's form swap and Chrysalis. Only one of the two can be active at a time.
    /// The timers are owner-only; other clients just see the synced buffs.
    /// </summary>
    public class MutantAbilityPlayer : ModPlayer
    {
        // Swapping again this soon after the last swap costs time: MaxTransformTicks right away, falling linearly to nothing.
        public const int SwapWindowTicks = 10 * 60;
        public const int MaxTransformTicks = 150;

        public const int ChrysalisTicks = 2 * 60;
        private const int ChrysalisDefense = 20;
        private const int ChrysalisLifeRegen = 10; // in half-HP per second, so +5 HP/s

        // The transform buff lasts at least this long so that an instant swap is still visible. It doesn't lock the player.
        private const int MinAnimationTicks = 18;

        private int swapWindow;
        private int transformTicks;
        private Action finishTransform;
        private int chrysalisTicks;

        private int animationAge;

        // Sounds are worked out from the synced buffs, so every client hears them.
        private static readonly SoundStyle TransformCry = new SoundStyle("Terraria/Sounds/Custom/abigail_cry_0") { Volume = 0.4f };
        private const int CryFadeTicks = 10;
        private SlotId crySlot = SlotId.Invalid;
        private float cryVolume;
        private int shellAge;

        public bool Transforming => transformTicks > 0;
        public bool InChrysalis => chrysalisTicks > 0;

        /// <summary>How long a swap started now would take.</summary>
        public int NextSwapTicks => (int)Math.Round(MaxTransformTicks * (swapWindow / (float)SwapWindowTicks));

        /// <summary>Starts a form swap; applyForm runs when the transformation finishes. False if Mutant is busy.</summary>
        public bool TryStartSwap(Action applyForm)
        {
            if (Transforming || InChrysalis)
                return false;

            int lockTicks = NextSwapTicks;
            swapWindow = SwapWindowTicks;
            Player.AddBuff(ModContent.BuffType<Transmutating>(), Math.Max(lockTicks, MinAnimationTicks));

            if (lockTicks <= 0)
            {
                applyForm();
            }
            else
            {
                transformTicks = lockTicks;
                finishTransform = applyForm;
            }

            return true;
        }

        public bool TryStartChrysalis()
        {
            if (Transforming || InChrysalis)
                return false;

            chrysalisTicks = ChrysalisTicks;
            Player.AddBuff(ModContent.BuffType<WovenChrysalis>(), ChrysalisTicks);
            return true;
        }

        public void EndChrysalis()
        {
            if (!InChrysalis)
                return;

            chrysalisTicks = 0;
            Player.ClearBuff(ModContent.BuffType<WovenChrysalis>());
        }

        /// <summary>Drops any swap or Chrysalis in progress without changing form.</summary>
        public void ResetState()
        {
            EndChrysalis();
            if (Transforming)
                Player.ClearBuff(ModContent.BuffType<Transmutating>());

            transformTicks = 0;
            finishTransform = null;
            swapWindow = 0;
        }

        // PostUpdate does not run while dead: without this, a swap cut short by death would finish after respawning.
        public override void UpdateDead()
        {
            if (Player.whoAmI == Main.myPlayer)
                ResetState();
        }

        public override void PostUpdate()
        {
            Animate();
            PlayShellSounds();

            if (Player.whoAmI != Main.myPlayer)
                return;

            var playerManager = Player.GetModPlayer<PlayerManager>();
            if (Player.ghost || playerManager.currentClass?.AbilityID != 16 || playerManager.playerState != PlayerManager.PlayerState.Active)
            {
                ResetState();
                return;
            }

            if (GameInfo.paused)
                return;

            if (swapWindow > 0)
                swapWindow--;

            if (chrysalisTicks > 0 && --chrysalisTicks == 0)
                Player.ClearBuff(ModContent.BuffType<WovenChrysalis>());

            if (transformTicks > 0 && --transformTicks == 0)
            {
                Action apply = finishTransform;
                finishTransform = null;
                apply?.Invoke();
            }
        }

        public override void PostUpdateEquips()
        {
            if (!InChrysalis)
                return;

            Player.statDefense += ChrysalisDefense;
            Player.noKnockback = true;
        }

        public override void UpdateLifeRegen()
        {
            if (InChrysalis)
                Player.lifeRegen += ChrysalisLifeRegen;
        }

        // Any hit breaks the shell. The defense and knockback immunity were set earlier this tick, so they still cover this hit.
        public override void OnHurt(Player.HurtInfo info) => EndChrysalis();

        public override void HideDrawLayers(PlayerDrawSet drawInfo)
        {
            // The transformation uses the frozen state for its lock, but not the ice.
            if (drawInfo.drawPlayer.HasBuff<Transmutating>())
                PlayerDrawLayers.FrozenOrWebbedDebuff.Hide();
        }

        public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
        {
            if (!drawInfo.drawPlayer.HasBuff<Transmutating>())
                return;

            // Flesh-red flush that throbs faster as the change goes on.
            float ramp = MathHelper.Clamp(animationAge / 60f, 0f, 1f);
            float throb = 0.5f + 0.5f * (float)Math.Sin(animationAge * (0.2f + 0.3f * ramp));
            float strength = 0.35f + 0.45f * throb;

            g *= 1f - strength;
            b *= 1f - strength;
        }

        // The buff ending before its full length means the shell was broken.
        private void PlayShellSounds()
        {
            if (Main.dedServ)
                return;

            bool shelled = Player.HasBuff<WovenChrysalis>();

            if (Player.dead)
            {
                shellAge = 0;
            }
            else if (shelled)
            {
                if (shellAge++ == 0)
                    SoundEngine.PlaySound(SoundID.DD2_CrystalCartImpact, Player.Center);
            }
            else if (shellAge > 0)
            {
                if (shellAge < ChrysalisTicks - 5)
                    SoundEngine.PlaySound(SoundID.Item27, Player.Center);

                shellAge = 0;
            }
        }

        // The cry follows the transformation and fades out with it, so it never runs much past the longest swap.
        private void UpdateTransformCry(bool transforming)
        {
            if (!SoundEngine.TryGetActiveSound(crySlot, out ActiveSound cry))
                return;

            cry.Position = Player.Center;
            if (transforming)
                return;

            cryVolume -= 1f / CryFadeTicks;
            if (cryVolume <= 0f)
                cry.Stop();
            else
                cry.Volume = cryVolume;
        }

        // Blood drawn inward while transforming, then a burst when the new form comes out. Runs on every client.
        private void Animate()
        {
            if (Main.dedServ)
                return;

            bool transforming = !Player.dead && Player.HasBuff<Transmutating>();
            UpdateTransformCry(transforming);

            if (Player.dead)
            {
                animationAge = 0;
                return;
            }

            if (transforming)
            {
                if (animationAge++ == 0)
                {
                    if (SoundEngine.TryGetActiveSound(crySlot, out ActiveSound previous))
                        previous.Stop();

                    crySlot = SoundEngine.PlaySound(TransformCry, Player.Center);
                    cryVolume = 1f;
                }

                for (int i = 0; i < 3; i++)
                {
                    Vector2 offset = Main.rand.NextVector2CircularEdge(46f, 46f);
                    Vector2 inward = -offset / 14f + offset.RotatedBy(MathHelper.PiOver2) / 30f;
                    Dust dust = Dust.NewDustPerfect(Player.Center + offset, DustID.Blood, inward + Player.velocity, 0, default, 1.4f);
                    dust.noGravity = true;
                }

                if (Main.rand.NextBool(3))
                {
                    Dust spark = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.RedTorch, 0f, 0f, 0, default, 1.6f);
                    spark.noGravity = true;
                    spark.velocity = Player.velocity + new Vector2(0f, -1.5f);
                }

                Lighting.AddLight(Player.Center, 0.6f, 0.05f, 0.08f);
            }
            else if (animationAge > 0)
            {
                animationAge = 0;

                for (int i = 0; i < 36; i++)
                {
                    Vector2 velocity = (MathHelper.TwoPi * i / 36f).ToRotationVector2() * Main.rand.NextFloat(2.5f, 5.5f);
                    Dust dust = Dust.NewDustPerfect(Player.Center, i % 3 == 0 ? DustID.RedTorch : DustID.Blood, velocity, 0, default, 1.8f);
                    dust.noGravity = true;
                }
            }
        }
    }
}
