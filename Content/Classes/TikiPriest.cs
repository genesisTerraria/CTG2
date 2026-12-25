using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.Buffs;
using CTG2.Content.ClientSide;

namespace CTG2.Content.Classes
{
    /// <summary>
    /// Everything that belongs to the Tiki Priest and lives on the owner's own client: nature energy (filled by Staff of Earth hits, spent to
    /// raise the totem), the blowgun's breath, the totem's remote controls and the little mana economy the staff runs on.
    /// </summary>
    public class TikiPlayer : ModPlayer
    {
        // ---- Nature energy ----
        public const float NaturePerOrbHit = 0.15f;
        public const float NaturePerSecond = 0.01f;
        public const float TotemMinNature = 0.2f;        // 20% of the bar: a totem that holds exactly one full bolt
        public const float ResummonNature = 0.05f;       // what throwing the live totem again costs
        public const int ResummonCooldownSeconds = 5;

        // ---- Blowgun ----
        public const float VenomSeconds = 3.5f;       // how long the jungle venom lasts
        public const int VenomTicks = (int)(VenomSeconds * 60f);

        // ---- Mana: the Staff of Earth costs 3 and the pool is 3, so this is its real cooldown ----
        private const int TicksPerMana = 40;

        // ---- Totem bolts ----
        public const float BoltCost = 0.20f;           // of the totem's maximum health, per bolt or spore cloud
        private const int HealBoltCooldown = 30;
        private const int SporeCooldown = 60;
        private const int SporeDamage = 31;
        private const float SporeKnockback = 2.5f;
        // The cloud slows by 4% a tick, so from this speed it has covered the totem's aura radius (14 blocks) by the end of its second.
        public const float ReachBlocks = 20f;   // how far from the totem a heal bolt may pick a target
        public const float SporeReachBlocks = 30f;   // the spore cloud's own range (the heal bolt keeps ReachBlocks)
        private static readonly float SporeSpeed = SporeReachBlocks * 16f * 0.04f / (1f - MathF.Pow(0.96f, 60f));

        // ---- Jungle drums: a passive, earned by kills and assists ----
        public const int DrumsTicks = 4 * 60;   // the same for a kill and an assist
        public const float DrumsMoveSpeed = 0.25f;
        public const float DrumsUseTimeFactor = 0.85f;
        public const float DrumsManaRegen = 1.15f;

        public float Nature;
        private int m_ManaCount;
        private bool m_WasTiki;
        private int m_HealCooldown;
        private int m_SporeCooldown;
        private int m_Totem = -1;

        private struct PendingHeal
        {
            public int Target;
            public int Remaining;
            public int Delay;
        }

        private readonly List<PendingHeal> m_Heals = new();

        public bool IsTiki => Player.GetModPlayer<PlayerManager>().currentClass?.Name == "Tiki Priest";

        private bool Local => Player.whoAmI == Main.myPlayer;

        /// <summary>This Tiki's live totem, or null.</summary>
        public NPC Totem
        {
            get
            {
                int type = ModContent.NPCType<TikiTotem>();
                if (m_Totem >= 0 && m_Totem < Main.maxNPCs)
                {
                    NPC cached = Main.npc[m_Totem];
                    if (cached.active && cached.type == type && cached.life > 0 && TikiTotem.OwnerOf(cached) == Player.whoAmI) return cached;
                }

                m_Totem = -1;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (npc.active && npc.type == type && npc.life > 0 && TikiTotem.OwnerOf(npc) == Player.whoAmI)
                    {
                        m_Totem = i;
                        return npc;
                    }
                }

                return null;
            }
        }

        /// <summary>True while the camera is toggled onto the totem (the toggle key); it resets when the totem or the Tiki is gone.</summary>
        public bool TotemView;

        private bool CanControl => Local && IsTiki && !Player.dead && !Player.ghost && Totem != null;

        /// <summary>True while the screen is centred on the totem.</summary>
        public bool Viewing => CanControl && TotemView;

        /// <summary>
        /// True while clicks fire the totem's bolts and item use is off: the ability 1 key is held while a totem is up (in either view), or
        /// the totem view is on (then the key is not needed). With a totem up, ability 1 has nothing else to do.
        /// </summary>
        public bool Controlling => CanControl && (CTG2.Ability1Keybind.Current || TotemView);

        /// <summary>True while the binoculars must stay shut: the totem's controls are in use.</summary>
        public static bool BlockBinoculars
        {
            get
            {
                if (Main.gameMenu || Main.dedServ) return false;
                return Main.LocalPlayer.GetModPlayer<TikiPlayer>().Controlling;
            }
        }

        public bool CanSpawnTotem => Nature >= TotemMinNature && Totem == null && !Player.dead;

        /// <summary>The camera hook: where the screen should be centred while the totem view is on.</summary>
        public static bool TotemCamera(out Vector2 center)
        {
            center = Vector2.Zero;
            if (Main.gameMenu || Main.dedServ) return false;

            TikiPlayer tiki = Main.LocalPlayer.GetModPlayer<TikiPlayer>();
            if (!tiki.Viewing) return false;

            center = tiki.Totem.Center;
            return true;
        }

        public bool HasDrums => Player.HasBuff(ModContent.BuffType<WildDrums>());

        // ------------------------------------------------------------------ nature energy

        public void AddNature(float amount) => Nature = MathHelper.Clamp(Nature + amount, 0f, 1f);

        // ------------------------------------------------------------------ passive: jungle drums

        /// <summary>The jungle drums, for <paramref name="ticks"/> ticks: earned by a kill, or an assist (see <see cref="TikiAssistTracker"/>).</summary>
        public void GrantDrums(int ticks)
        {
            // Every kill or assist starts the full time again (it does not stack), with the sound and burst each time.
            int type = ModContent.BuffType<WildDrums>();
            int index = Player.FindBuffIndex(type);
            if (index >= 0) Player.buffTime[index] = ticks;
            else Player.AddBuff(type, ticks);

            SoundEngine.PlaySound(SoundID.Item167, Player.Center);

            // A ring of sparks thrown out from the player.
            for (int i = 0; i < 36; i++)
            {
                Vector2 direction = (MathHelper.TwoPi * i / 36f).ToRotationVector2();
                Dust dust = Dust.NewDustPerfect(Player.Center + direction * 12f, DustID.GemEmerald, direction * 4.5f, 120, Color.LightGreen, 1.5f);
                dust.noGravity = true;
            }
        }

        // ------------------------------------------------------------------ ability 1 / 2: throwing the totem

        /// <summary>Where a throw from the player toward the cursor ends: at the cursor if it is within 10 blocks, else 10 blocks out (the server also stops it at the first solid tile).</summary>
        private Vector2 ThrowTarget()
        {
            Vector2 toCursor = Main.MouseWorld - Player.Center;
            float distance = toCursor.Length();
            Vector2 direction = distance < 1f ? new Vector2(Player.direction, 0f) : toCursor / distance;
            return Player.Center + direction * Math.Min(distance, TikiTotem.MaxThrowPixels);
        }

        /// <summary>Ability 1: throws a new totem toward the cursor, spending all the nature energy. Returns whether one was thrown.</summary>
        public bool TrySpawnTotem()
        {
            if (!Local || !IsTiki || !CanSpawnTotem) return false;

            int percent = (int)Math.Round(Nature * 100f);
            Nature = 0f;
            Vector2 start = Player.Center;
            Vector2 target = ThrowTarget();

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                TikiTotem.Throw(Player.whoAmI, Player.team, percent, start, target);
            }
            else
            {
                ModPacket packet = Mod.GetPacket();
                packet.Write((byte)MessageType.TikiThrowTotem);
                packet.WriteVector2(start);
                packet.WriteVector2(target);
                packet.Write(Player.team);   // ai[0]: the totem's team
                packet.Write(percent);       // how much of the 30 seconds and of the health it gets, in percent
                packet.Send();
            }

            SoundEngine.PlaySound(SoundID.DD2_DefenseTowerSpawn.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
            return true;
        }

        public bool CanResummon => Local && IsTiki && !Player.dead && !Player.ghost && Totem != null && Nature >= ResummonNature;

        /// <summary>Ability 2: throws the live totem again from the player toward the cursor. It keeps its health and time left. Returns whether it was thrown.</summary>
        public bool TryResummon()
        {
            if (!CanResummon) return false;

            Nature = Math.Max(0f, Nature - ResummonNature);
            Vector2 start = Player.Center;
            Vector2 target = ThrowTarget();

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                TikiTotem.Resummon(Player.whoAmI, start, target);
            }
            else
            {
                ModPacket packet = Mod.GetPacket();
                packet.Write((byte)MessageType.TikiResummonTotem);
                packet.WriteVector2(start);
                packet.WriteVector2(target);
                packet.Send();
            }

            SoundEngine.PlaySound(SoundID.Item8.WithPitchOffset(-0.2f).WithVolumeScale(Main.soundVolume * 1.5f), Player.Center);
            return true;
        }

        /// <summary>Fires a bolt from the totem toward the cursor: the spore cloud (left click) or the heal bolt (right click).</summary>
        private void FireBolt(bool heal)
        {
            NPC totem = Totem;
            if (totem == null || totem.lifeMax <= 0) return;

            float fraction = totem.life / (float)totem.lifeMax;
            if (fraction <= 0f) return;

            // A totem with less than a full shot's worth of health left puts what is left into the shot and breaks.
            float scale = Math.Min(1f, fraction / BoltCost);
            Vector2 aim = (Main.MouseWorld - totem.Center).SafeNormalize(new Vector2(Player.direction, 0f));
            IEntitySource source = Player.GetSource_Misc("TikiTotemBolt");

            if (heal)
            {
                // It flies straight to where the cursor was (or the edge of the totem's aura, if that is nearer), then homes.
                float travel = Math.Clamp(Vector2.Distance(Main.MouseWorld, totem.Center), 16f, TikiTotem.AuraRadiusPixels);
                int index = Projectile.NewProjectile(source, totem.Center, aim * TikiBolt.Speed, ModContent.ProjectileType<TikiBolt>(), 0, 0f, Player.whoAmI, travel, scale);
                if (index >= 0 && index < Main.maxProjectiles) Main.projectile[index].netUpdate = true;
                m_HealCooldown = HealBoltCooldown;
                SoundEngine.PlaySound(SoundID.Item8.WithPitchOffset(0.3f), totem.Center);
            }
            else
            {
                int damage = Math.Max(1, (int)Math.Round(SporeDamage * scale));
                int index = Projectile.NewProjectile(source, totem.Center, aim * SporeSpeed, ProjectileID.SporeCloud, damage, SporeKnockback, Player.whoAmI);
                if (index >= 0 && index < Main.maxProjectiles)
                {
                    Projectile cloud = Main.projectile[index];
                    cloud.tileCollide = true;   // unlike the vanilla cloud, it does not pass through blocks
                    cloud.penetrate = 1;        // and it hits once
                    cloud.timeLeft = 60;        // and lingers for a second
                    Vector2 centre = cloud.Center;
                    cloud.width = cloud.height = 28;    // a tighter box than the vanilla 33
                    cloud.Center = centre;
                    cloud.netUpdate = true;
                }

                m_SporeCooldown = SporeCooldown;
                SoundEngine.PlaySound(SoundID.Item17, totem.Center);
            }

            // The server takes the cost off the totem (and breaks it when it could not pay in full), and counts the shot so every client flashes it.
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.TikiTotemSpend);
            packet.Write(totem.whoAmI);
            packet.Write((ushort)Math.Round(BoltCost * 10000f));   // in hundredths of a percent, so 16.67% survives the trip
            packet.Write(!heal);
            packet.Send();

            // Predict the cost here so a second click inside the network delay cannot spend the same health twice.
            totem.life = Math.Max(1, totem.life - (int)Math.Round(totem.lifeMax * BoltCost));
        }

        /// <summary>A heal bolt reached this ally: a share of 4 seconds of the totem's blessing and war spirit, and 6 HP spread over the first second.</summary>
        public void ApplyBolt(int targetIndex, float scale)
        {
            if (targetIndex < 0 || targetIndex >= Main.maxPlayers) return;

            int ticks = Math.Max(1, (int)Math.Round(4 * 60 * scale));
            TikiNet.AddBuff(targetIndex, ModContent.BuffType<NaturesBlessing>(), ticks);
            TikiNet.AddBuff(targetIndex, BuffID.Wrath, ticks);

            int heal = Math.Max(1, (int)Math.Round(6 * scale));
            m_Heals.Add(new PendingHeal { Target = targetIndex, Remaining = heal, Delay = 0 });
        }

        // ------------------------------------------------------------------ hooks

        public override void SetControls()
        {
            // While the key is down for the totem, clicks are for its bolts and nothing else.
            if (Controlling)
            {
                Player.controlUseItem = false;
                Player.controlUseTile = false;
            }
        }

        public override void PostUpdateMiscEffects()
        {
            // Vanilla mana regeneration is switched off for the Tiki Priest: the staff runs on a fixed rate (see PostUpdate), which
            // would otherwise stall completely at 0 mana while moving.
            if (IsTiki)
            {
                Player.manaRegenDelay = 1000f;
                Player.manaRegenCount = 0;
            }
        }

        public override void PostUpdate()
        {
            bool tiki = IsTiki;
            if (tiki && !m_WasTiki)
            {
                // A fresh pick of the class starts empty-handed.
                Nature = 0f;
                TotemView = false;
                m_Heals.Clear();
            }

            m_WasTiki = tiki;
            if (!tiki || !Local) return;

            // The view toggle: only with a totem up; with none (or when dead) it falls back to the player's own view.
            if (Totem == null || Player.dead || Player.ghost) TotemView = false;
            else if (CTG2.TikiTotemViewKeybind.JustPressed && !Main.drawingPlayerChat) TotemView = !TotemView;

            bool alive = !Player.dead && !Player.ghost;

            if (alive)
            {
                Nature = Math.Min(1f, Nature + NaturePerSecond / 60f);
                if (global::CTG2.Content.Commands.TestMode.Enabled) Nature = 1f;   // test mode: never runs out

                if (m_HealCooldown > 0) m_HealCooldown--;
                if (m_SporeCooldown > 0) m_SporeCooldown--;
                TickMana();
                TickControls();
            }

            TickHeals();
        }

        private void TickMana()
        {
            if (Player.statMana >= Player.statManaMax2)
            {
                m_ManaCount = 0;
                return;
            }

            // Vanilla's own regen is off, so this is the staff's cooldown: one point per 40 ticks, 15% faster under the drums.
            m_ManaCount += HasDrums ? 115 : 100;
            if (m_ManaCount >= TicksPerMana * 100)
            {
                m_ManaCount -= TicksPerMana * 100;
                Player.statMana++;

                // Vanilla plays its "mana full" sound from its own regen, which is off here, so it is played by hand.
                if (Player.statMana >= Player.statManaMax2)
                    SoundEngine.PlaySound(SoundID.MaxMana.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
            }
        }

        private void TickControls()
        {
            if (!Controlling) return;
            if (Main.playerInventory || Player.mouseInterface) return;

            // Each button has its own wait, so firing one does not hold the other back.
            if (Main.mouseLeft && Main.mouseLeftRelease && m_SporeCooldown <= 0) FireBolt(false);
            if (Main.mouseRight && Main.mouseRightRelease && m_HealCooldown <= 0) FireBolt(true);
        }

        private void TickHeals()
        {
            for (int i = m_Heals.Count - 1; i >= 0; i--)
            {
                PendingHeal heal = m_Heals[i];
                Player target = Main.player[heal.Target];
                if (!target.active || target.dead)
                {
                    m_Heals.RemoveAt(i);
                    continue;
                }

                if (--heal.Delay > 0)
                {
                    m_Heals[i] = heal;
                    continue;
                }

                TikiNet.Heal(heal.Target, 1);
                heal.Remaining--;
                heal.Delay = 10;
                if (heal.Remaining <= 0) m_Heals.RemoveAt(i);
                else m_Heals[i] = heal;
            }
        }

        public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
        {
            // Nature energy is kept through death.
            m_Heals.Clear();
        }

        // The drums' speed. (The faster use is in TikiWeapons and the faster mana in TickMana.)
        public override void PostUpdateEquips()
        {
            if (HasDrums) Player.moveSpeed += DrumsMoveSpeed;
        }
    }

    /// <summary>
    /// The jungle drums' trigger. Lives on every player (a victim's copy on the Tiki Priest's own client): it notes when the local Tiki Priest
    /// last hurt this player, and when the player dies it gives the drums (4 seconds) for a kill or, if the Tiki Priest hit them in the last
    /// 5 seconds, an assist. The venom's ticks count because the dart that applied it was a hit.
    /// </summary>
    public class TikiAssistTracker : ModPlayer
    {
        public const int AssistWindowTicks = 5 * 60;

        private uint m_LastHit;
        private bool m_Hit;

        public override void OnHurt(Player.HurtInfo info)
        {
            if (Main.dedServ || Player.whoAmI == Main.myPlayer) return;
            if (info.DamageSource.SourcePlayerIndex != Main.myPlayer) return;

            m_LastHit = Main.GameUpdateCount;
            m_Hit = true;
        }

        public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
        {
            bool hit = m_Hit && Main.GameUpdateCount - m_LastHit <= AssistWindowTicks;
            m_Hit = false;

            if (Main.dedServ || Player.whoAmI == Main.myPlayer) return;

            Player local = Main.LocalPlayer;
            TikiPlayer tiki = local.GetModPlayer<TikiPlayer>();
            if (!tiki.IsTiki || local.dead || local.ghost) return;
            if (local.team != 0 && Player.team == local.team) return;   // only enemies

            if (damageSource.SourcePlayerIndex == local.whoAmI)
                tiki.GrantDrums(TikiPlayer.DrumsTicks);
            else if (hit)
                tiki.GrantDrums(TikiPlayer.DrumsTicks);
        }
    }

    /// <summary>Small helpers for the requests the Tiki Priest sends to the server.</summary>
    public static class TikiNet
    {
        public static void AddBuff(int player, int buff, int ticks)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.RequestAddBuff);
            packet.Write(player);
            packet.Write(buff);
            packet.Write(ticks);
            packet.Send();
        }

        public static void Heal(int player, int amount)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.RequestHeal);
            packet.Write(player);
            packet.Write(amount);
            packet.Send();
        }
    }

    /// <summary>
    /// The blowgun's jungle venom. Its dart is the vanilla blowgun dart (projectile 267, not the ammo dart, which is a different type).
    /// A Tiki Priest's dart venoms whatever it hits, on the dart owner's client: enemy players through the buff request (the server applies
    /// it and tells everyone), mobs directly (an NPC buff made on a client is sent to the server by the game).
    /// </summary>
    public class TikiDartVenom : GlobalProjectile
    {
        static bool IsTikiDart(Projectile projectile)
            => projectile.type == ProjectileID.PoisonDartBlowgun && projectile.owner == Main.myPlayer
               && Main.player[projectile.owner].GetModPlayer<TikiPlayer>().IsTiki;

        public override bool CanHitPvp(Projectile projectile, Player target)
        {
            if (IsTikiDart(projectile))
                TikiNet.AddBuff(target.whoAmI, ModContent.BuffType<Wildvenom>(), TikiPlayer.VenomTicks);

            return true;
        }

        public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (IsTikiDart(projectile) && !target.friendly && !target.townNPC)
                target.AddBuff(ModContent.BuffType<Wildvenom>(), TikiPlayer.VenomTicks);
        }
    }

    /// <summary>
    /// Test mode only: a Staff of Earth orb that hits a mob does what it does to an enemy player (fills nature energy and sends a leaf), so the
    /// totem and the leaf can be tried out against mobs and dummies. With nobody else around the leaf heals the Tiki Priest.
    /// </summary>
    public class TikiTestOrb : GlobalProjectile
    {
        public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.type == ProjectileID.ChlorophyteOrb;

        public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (projectile.owner != Main.myPlayer || !global::CTG2.Content.Commands.TestMode.Enabled) return;
            if (target.friendly || target.type == ModContent.NPCType<TikiTotem>()) return;

            Player owner = Main.player[projectile.owner];
            TikiPlayer tiki = owner.GetModPlayer<TikiPlayer>();
            if (!tiki.IsTiki) return;

            tiki.AddNature(TikiPlayer.NaturePerOrbHit);

            TikiLeaf.Spawn(owner, target.Center);
        }
    }

    /// <summary>The drums' faster use speed.</summary>
    public class TikiWeapons : GlobalItem
    {
        public override bool AppliesToEntity(Item entity, bool lateInstantiation) => true;

        public override float UseSpeedMultiplier(Item item, Player player)
        {
            if (player.GetModPlayer<TikiPlayer>().HasDrums) return 1f / TikiPlayer.DrumsUseTimeFactor;
            return 1f;
        }
    }
}
