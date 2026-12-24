using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.Buffs;
using CTG2.Content.Classes;
using CTG2.Content.ClientSide;

namespace CTG2.Content.Items
{
    /// <summary>
    /// Regeneration Mutant's weapon. Left click thrusts it like a spear; each thrust that hits a player or mob grows it a stage.
    /// Right click spends every stage on an overhead swing that flings the wielder forward and heals on a hit.
    /// </summary>
    // These are added by hand in CTG2.Load, so they take the last IDs and shift no other item or projectile.
    [Autoload(false)]
    public class RottedSpine : ModItem
    {
        public const int ThrustDamage = 28;
        public const int ThrustCooldownTicks = 37; // the Rotted Fork's rate
        public const int UseTicks = 4;             // the projectiles hold the arm themselves

        public override void SetDefaults()
        {
            Item.damage = ThrustDamage;
            Item.DamageType = DamageClass.Melee;
            Item.knockBack = 5f;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = UseTicks;
            Item.useAnimation = UseTicks;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.shoot = ModContent.ProjectileType<RottedSpineThrust>();
            Item.shootSpeed = 1f;
            Item.rare = ItemRarityID.Red;
            Item.width = 40;
            Item.height = 40;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            var spine = player.GetModPlayer<RottedSpinePlayer>();
            if (player.ownedProjectileCounts[ModContent.ProjectileType<RottedSpineSwing>()] > 0)
                return false;

            // The swing needs at least one stage.
            if (player.altFunctionUse == 2)
                return spine.Stages > 0;

            return spine.ThrustReady;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            var spine = player.GetModPlayer<RottedSpinePlayer>();
            int thrust = ModContent.ProjectileType<RottedSpineThrust>();

            // Either click replaces whatever is left of the last thrust.
            foreach (Projectile other in Main.ActiveProjectiles)
            {
                if (other.owner == player.whoAmI && other.type == thrust)
                    other.Kill();
            }

            if (player.altFunctionUse == 2)
            {
                int stages = spine.SpendStages();
                int facing = Main.MouseWorld.X >= player.MountedCenter.X ? 1 : -1;
                int swingDamage = (int)Math.Round(damage * RottedSpinePlayer.SwingDamage[stages - 1] / (float)ThrustDamage);
                Projectile.NewProjectile(source, player.MountedCenter, new Vector2(facing, 0f), ModContent.ProjectileType<RottedSpineSwing>(),
                    swingDamage, knockback, player.whoAmI, stages);
            }
            else
            {
                spine.StartThrustCooldown();
                Projectile.NewProjectile(source, player.MountedCenter, velocity.SafeNormalize(Vector2.UnitX * player.direction), thrust,
                    damage, knockback, player.whoAmI, spine.Stages);
            }

            return false;
        }
    }

    public class RottedSpinePlayer : ModPlayer
    {
        public const int MaxStages = 3;
        private const int TestRegenTicks = 5 * 60; // test mode: a free stage this often
        private const int FlingTicks = 10;

        public static readonly int[] SwingDamage = { 12, 18, 24 };
        private static readonly int[] SwingHeal = { 4, 9, 16 };
        private static readonly float[] FlingSpeed = { 8f, 12f, 16f };

        // All owner-only; other clients see the stage count carried by the projectiles.
        public int Stages { get; private set; }
        private int testRegenTimer;
        private ulong nextThrust;
        private int flingTimer;
        private float flingVelocity;
        private int remoteFlingTicks;   // someone else's fling, as their packets describe it
        private Vector2 remoteVelocity;

        public bool ThrustReady => Main.GameUpdateCount >= nextThrust;

        public void StartThrustCooldown() => nextThrust = Main.GameUpdateCount + RottedSpine.ThrustCooldownTicks;

        public int SpendStages()
        {
            int spent = Stages;
            Stages = 0;
            return spent;
        }

        public void ThrustLanded()
        {
            Stages = Math.Min(Stages + 1, MaxStages);
            Player.AddBuff(ModContent.BuffType<RottedRegen>(), RottedRegen.Ticks);
        }

        public void SwingLanded(int stages)
        {
            // Like a potion, the number shows the swing's full heal even when some or all of it is over the maximum.
            int heal = SwingHeal[stages - 1];
            Player.statLife = Math.Min(Player.statLife + heal, Player.statLifeMax2); // the health itself syncs on its own
            ShowHeal(Player, heal);

            if (Main.netMode == NetmodeID.MultiplayerClient)
                SendHealText(-1, Player.whoAmI, heal);
        }

        /// <summary>The swing's heal, in bright red over the Mutant.</summary>
        public static void ShowHeal(Player player, int amount) => CombatText.NewText(player.Hitbox, new Color(255, 30, 40), amount, true);

        private void SendHealText(int toIgnore, int owner, int amount)
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.SpineHealText);
            packet.Write((byte)owner);
            packet.Write((short)amount);
            packet.Send(-1, toIgnore);
        }

        public void Fling(int stages, int facing)
        {
            flingTimer = FlingTicks;
            flingVelocity = facing * FlingSpeed[stages - 1];
            Player.velocity.Y = Math.Min(Player.velocity.Y, -3.5f);
            Player.fallStart = (int)(Player.position.Y / 16f);
        }

        public override void PreUpdateMovement()
        {
            if (Player.whoAmI != Main.myPlayer)
            {
                // Keep the last velocity they sent until the packets stop.
                if (remoteFlingTicks > 0)
                {
                    remoteFlingTicks--;
                    Player.velocity = remoteVelocity;
                    Player.fallStart = (int)(Player.position.Y / 16f);
                }
                return;
            }

            if (flingTimer <= 0)
                return;

            // Chrysalis (or any freeze) takes over the movement and keeps the momentum, as it does after a dash.
            if (Player.frozen || Player.dead)
            {
                flingTimer = 0;
                SendFling(false);
                return;
            }

            flingTimer--;
            Player.velocity.X = flingVelocity;
            flingVelocity *= 0.94f;

            if (flingTimer == 0)
                Player.velocity.X = Math.Sign(flingVelocity) * Math.Min(Math.Abs(flingVelocity), 4f);

            SendFling(flingTimer > 0);
        }

        // Movement is only sent when a control changes, so the fling sends its own.
        private void SendFling(bool active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.SpineFling);
            packet.Write((byte)Player.whoAmI);
            packet.Write(active);
            packet.WriteVector2(Player.velocity);
            packet.WriteVector2(Player.position);
            packet.Send();
        }

        public void ApplyRemoteFling(bool active, Vector2 velocity, Vector2 position)
        {
            if (Player.whoAmI == Main.myPlayer)
                return;

            Player.velocity = velocity;
            // Close enough to keep moving on its own; far off (a late packet) snaps to where the owner is.
            if (Vector2.DistanceSquared(Player.position, position) > 24f * 24f)
                Player.position = position;

            remoteVelocity = velocity;
            remoteFlingTicks = active ? 4 : 0;
        }

        // PostUpdate does not run while dead, so death is handled here.
        public override void UpdateDead()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            SpendStages();
            flingTimer = 0;
            testRegenTimer = 0;
        }

        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            // Stages are kept through form swaps: only dying, or a game ending or starting, clears them.
            var playerManager = Player.GetModPlayer<PlayerManager>();
            if (Player.ghost || playerManager.currentClass?.AbilityID != 16 || playerManager.playerState != PlayerManager.PlayerState.Active)
            {
                SpendStages();
                flingTimer = 0;
                return;
            }

            if (GameInfo.paused)
                return;

            if (global::CTG2.Content.Commands.TestMode.Enabled)
            {
                if (Stages >= MaxStages)
                {
                    testRegenTimer = 0;
                }
                else if (++testRegenTimer >= TestRegenTicks)
                {
                    testRegenTimer = 0;
                    Stages++;
                }
            }
        }

        // A player-versus-player projectile never calls its own OnHitPlayer, but the victim's Hurt runs on the attacker's client too.
        public override void OnHurt(Player.HurtInfo info)
        {
            if (Main.dedServ || Player.whoAmI == Main.myPlayer)
                return;

            PlayerDeathReason source = info.DamageSource;
            int index = source.SourceProjectileLocalIndex;
            if (source.SourcePlayerIndex != Main.myPlayer || index < 0 || index >= Main.maxProjectiles)
                return;

            Projectile projectile = Main.projectile[index];
            if (projectile.active && projectile.owner == Main.myPlayer && projectile.ModProjectile is RottedSpineProjectile spine)
                spine.Landed();
        }
    }

    /// <summary>What the thrust and the swing share: holding, drawing and rewarding a hit once.</summary>
    public abstract class RottedSpineProjectile : ModProjectile
    {
        protected const float Scale = 1.1f; // the Rotted Fork's

        private bool rewarded;

        protected int Stage => Math.Clamp((int)Projectile.ai[0], 0, RottedSpinePlayer.MaxStages);
        protected Player Owner => Main.player[Projectile.owner];
        protected ref float Timer => ref Projectile.localAI[0];

        public override string Texture => "CTG2/Content/Items/RottedSpineStage0";

        protected Texture2D StageTexture => ModContent.Request<Texture2D>("CTG2/Content/Items/RottedSpineStage" + Stage).Value;

        public override void SetDefaults()
        {
            Projectile.width = 20;
            Projectile.height = 20;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.netImportant = true;
            Projectile.timeLeft = 60;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool ShouldUpdatePosition() => false;

        /// <summary>Called on the owner when this hits a player or mob; only the first target counts.</summary>
        public void Landed()
        {
            if (rewarded)
                return;

            rewarded = true;
            Reward(Owner.GetModPlayer<RottedSpinePlayer>());
        }

        protected abstract void Reward(RottedSpinePlayer spine);

        // Mobs and target dummies only reward a hit in test mode (and leave a player hit by the same attack free to count).
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (global::CTG2.Content.Commands.TestMode.Enabled)
                Landed();
        }

        /// <summary>False (and the projectile gone) if the owner can no longer be holding the spine.</summary>
        protected bool StillHeld()
        {
            Player player = Owner;
            bool dropped = Projectile.owner == Main.myPlayer && (player.CCed || player.noItems || player.HeldItem.type != ModContent.ItemType<RottedSpine>());
            if (!player.active || player.dead || dropped)
            {
                Projectile.Kill();
                return false;
            }

            player.heldProj = Projectile.whoAmI;
            Projectile.timeLeft = 2;
            return true;
        }

        protected void PointArm(float angle)
        {
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);
        }

        // The art points up and to the left, with the grip in the bottom right corner.
        protected void DrawSpine(Vector2 anchor, float angle, bool anchorIsGrip, Color light)
        {
            Texture2D texture = StageTexture;
            Vector2 origin = anchorIsGrip ? texture.Size() - new Vector2(6f) : new Vector2(8f);
            Main.EntitySpriteDraw(texture, anchor - Main.screenPosition, null, light, angle + MathHelper.PiOver4 * 3f, origin, Scale, SpriteEffects.None);
        }

        // The stage sprites are square: 96px, plus 10 a stage. Not read from the texture, which the server does not load.
        protected float SpineLength => (96f + 10f * Stage - 14f) * MathF.Sqrt(2f) * Scale;

        protected void RedDust(Vector2 at, Vector2 velocity, float size)
        {
            Dust dust = Dust.NewDustPerfect(at, DustID.LifeDrain, velocity, 140, default, size);
            dust.noGravity = true;
        }
    }

    [Autoload(false)]
    public class RottedSpineThrust : RottedSpineProjectile
    {
        private const int OutTicks = 14;
        private const int HoldTicks = 3;
        private const int BackTicks = 6;
        private const int ArmLockTicks = 12;      // after this a right click can cut in
        private const float BaseReach = 146f;     // the Rotted Fork's
        private const float ReachPerStage = 15f; // about a tile; the sprites grow by the same
        private const float StartReach = 24f;
        private const float HeadLength = 40f;     // how much of it still cuts when a wall stops the point
        private const float EndReach = 0.65f;     // of full reach: it vanishes here rather than sliding back behind the player

        private static readonly SoundStyle ThrustSound = new SoundStyle("Terraria/Sounds/Custom/dd2_goblin_bomber_throw_0");

        protected override void Reward(RottedSpinePlayer spine) => spine.ThrustLanded();

        private float Reach
        {
            get
            {
                float full = BaseReach + ReachPerStage * Stage;
                if (Timer <= OutTicks)
                {
                    float t = 1f - Timer / OutTicks;
                    return MathHelper.Lerp(StartReach, full, 1f - t * t);
                }

                float back = MathHelper.Clamp((Timer - OutTicks - HoldTicks) / BackTicks, 0f, 1f);
                return MathHelper.Lerp(full, full * EndReach, back);
            }
        }

        public override void AI()
        {
            if (!StillHeld())
                return;

            if (++Timer > OutTicks + HoldTicks + BackTicks)
            {
                Projectile.Kill();
                return;
            }

            Player player = Owner;
            if (Timer == 1f)
                SoundEngine.PlaySound(ThrustSound, player.Center);

            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 shoulder = player.RotatedRelativePoint(player.MountedCenter);
            Projectile.Center = shoulder + aim * Reach;

            player.ChangeDir(aim.X >= 0f ? 1 : -1);
            PointArm(aim.ToRotation());
            if (Timer < ArmLockTicks)
                player.SetDummyItemTime(2);

            Effects(shoulder, aim);
        }

        // Only for looks: red energy off the head, and a pulse running up the shaft, stronger with each stage.
        private void Effects(Vector2 shoulder, Vector2 aim)
        {
            if (Main.dedServ)
                return;

            for (int i = 0; i <= Stage; i++)
                RedDust(Projectile.Center + Main.rand.NextVector2Circular(8f, 8f), -aim * Main.rand.NextFloat(0.3f, 1.6f), 0.9f + 0.12f * Stage);

            float pulse = MathHelper.Clamp(Timer / OutTicks, 0f, 1f);
            Vector2 along = shoulder + aim * (Reach * pulse);
            RedDust(along + Main.rand.NextVector2Circular(3f, 3f), Vector2.Zero, 0.7f + 0.15f * Stage);

            Lighting.AddLight(Projectile.Center, 0.35f + 0.12f * Stage, 0.02f, 0.04f);
        }

        // The head, and a little past the tip while still going out. It reaches as far as the first block in the way.
        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 shoulder = Owner.RotatedRelativePoint(Owner.MountedCenter);
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            float tip = Reach;
            float past = Timer <= OutTicks + HoldTicks ? 11f + 23f * MathHelper.Clamp(Timer / OutTicks, 0f, 1f) : 10f;

            float end = VerdictSwing.ClearDistance(shoulder, aim, tip + past);
            float start = Math.Max(0f, Math.Min(tip - 10f, end - HeadLength));
            float point = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), shoulder + aim * start, shoulder + aim * end, 20f, ref point);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float angle = Projectile.velocity.ToRotation();
            DrawSpine(Projectile.Center, angle, false, lightColor);
            return false;
        }
    }

    [Autoload(false)]
    public class RottedSpineSwing : RottedSpineProjectile
    {
        private const int WindupTicks = 10;
        private const int ArcTicks = 8;
        private const int FollowTicks = 7;
        private const float HitWidth = 26f;

        // Angles for a swing to the right: from a low ready pose, up behind the head, down to level.
        private const float ReadyAngle = -0.5f;
        private const float RaisedAngle = -2.25f;
        private const float EndAngle = 0.05f;

        // The Solar Eruption's lash, deeper and quieter, with a second sound under it.
        private static readonly SoundStyle SwingSound = SoundID.Item116 with { Pitch = -0.35f, Volume = 0.6f };
        private static readonly SoundStyle SwingUnderSound = new SoundStyle("Terraria/Sounds/Item_180") { Volume = 0.35f };

        private int Facing => Projectile.velocity.X >= 0f ? 1 : -1;
        private bool Arcing => Timer > WindupTicks && Timer <= WindupTicks + ArcTicks;

        protected override void Reward(RottedSpinePlayer spine) => spine.SwingLanded(Math.Max(1, Stage));

        private float AngleAt(float time)
        {
            float angle;
            if (time <= WindupTicks)
            {
                float t = 1f - MathHelper.Clamp(time / WindupTicks, 0f, 1f);
                angle = MathHelper.Lerp(ReadyAngle, RaisedAngle, 1f - t * t);
            }
            else
            {
                float t = MathHelper.Clamp((time - WindupTicks) / ArcTicks, 0f, 1f);
                angle = MathHelper.Lerp(RaisedAngle, EndAngle, t * t * (3f - 2f * t));
            }

            return Facing == 1 ? angle : MathHelper.Pi - angle;
        }

        private Vector2 Hand => Owner.RotatedRelativePoint(Owner.MountedCenter) + new Vector2(4f * Facing, -2f);

        public override void AI()
        {
            if (!StillHeld())
                return;

            if (++Timer > WindupTicks + ArcTicks + FollowTicks)
            {
                Projectile.Kill();
                return;
            }

            Player player = Owner;
            player.ChangeDir(Facing);
            player.SetDummyItemTime(2);

            float angle = AngleAt(Timer);
            PointArm(angle);
            Projectile.Center = Hand + angle.ToRotationVector2() * SpineLength * 0.85f;

            if (Timer == WindupTicks + 1)
            {
                SoundEngine.PlaySound(SwingSound, player.Center);
                SoundEngine.PlaySound(SwingUnderSound, player.Center);
                if (Projectile.owner == Main.myPlayer)
                    player.GetModPlayer<RottedSpinePlayer>().Fling(Math.Max(1, Stage), Facing);
            }

            if (!Main.dedServ && Arcing)
            {
                for (int i = 0; i < 3; i++)
                    RedDust(Hand + angle.ToRotationVector2() * SpineLength * Main.rand.NextFloat(0.7f, 1f), Vector2.Zero, 0.9f + 0.1f * Stage);
                Lighting.AddLight(Projectile.Center, 0.6f, 0.03f, 0.05f);
            }
        }

        public override bool? CanDamage() => Arcing ? null : false;

        // The whole length of the spine cuts, including what it swept past since the last tick.
        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float point = 0f;
            for (int step = 0; step <= 3; step++)
            {
                Vector2 direction = AngleAt(Timer - step / 4f).ToRotationVector2();
                Vector2 end = Hand + direction * VerdictSwing.ClearDistance(Hand, direction, SpineLength);
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Hand, end, HitWidth, ref point))
                    return true;
            }

            return false;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawTrail();
            DrawSpine(Hand, AngleAt(Timer), true, lightColor);
            return false;
        }

        // A light red streak behind the outer part of the spine that fades within a few ticks.
        private void DrawTrail()
        {
            if (Timer <= WindupTicks)
                return;

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float newest = Math.Min(Timer, WindupTicks + ArcTicks);
            float oldest = Math.Max(Timer - 5f, WindupTicks);
            float length = SpineLength;

            for (float time = oldest; time < newest; time += 0.2f)
            {
                float fade = MathHelper.Clamp(1f - (Timer - time) / 5f, 0f, 1f);
                float angle = AngleAt(time);
                Vector2 from = Hand + angle.ToRotationVector2() * length * MathHelper.Lerp(0.95f, 0.68f, fade);
                float span = length * MathHelper.Lerp(0.05f, 0.34f, fade);
                Color color = new Color(220, 30, 40, 0) * (0.3f * fade);
                Main.EntitySpriteDraw(pixel, from - Main.screenPosition, new Rectangle(0, 0, 1, 1), color, angle, new Vector2(0f, 0.5f),
                    new Vector2(span, 5f), SpriteEffects.None);
            }
        }
    }
}
