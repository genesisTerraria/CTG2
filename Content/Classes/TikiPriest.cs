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
        public const float TotemMinNature = 0.5f;

        // ---- Breath (blowgun) ----
        public const int BreathMax = 90;               // 1.5 seconds of holding right click
        private const int BreathHoldTicks = 120;       // breath stays this long after you stop charging, then drains
        public const float MinDartSpeed = 0.7f;        // an empty-breath dart flies at this share of full speed
        public const float MinPoisonSeconds = 2f;
        public const float MaxPoisonSeconds = 5f;

        // ---- Mana: the Staff of Earth costs 4 and the pool is 4, so this is its real cooldown ----
        private const int TicksPerMana = 40;

        // ---- Totem bolts ----
        public const float BoltCost = 0.20f;           // of the totem's maximum health
        private const int HealBoltCooldown = 45;
        private const int SporeCooldown = 60;
        private const int SporeDamage = 31;
        // The cloud slows by 4% a tick, so from this speed it has covered the totem's aura radius (14 blocks) by the end of its second.
        private static readonly float SporeSpeed = TikiTotem.AuraRadiusPixels * 0.04f / (1f - MathF.Pow(0.96f, 60f));

        // ---- Jungle drums ----
        public const int DrumsTicks = 3 * 60;
        public const float DrumsMoveSpeed = 0.25f;
        public const float DrumsUseTimeFactor = 0.85f;
        public const float DrumsManaRegen = 1.15f;

        public float Nature;
        public int Breath;

        private int m_BreathIdle;
        private bool m_Charging;
        private int m_ManaCount;
        private bool m_WasTiki;
        private int m_BoltCooldown;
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

        /// <summary>True while the ability 2 key is held with a totem up: the camera sits on the totem and item use is off, so clicks fire bolts.</summary>
        public bool Controlling
            => Local && IsTiki && !Player.dead && !Player.ghost && CTG2.Ability2Keybind.Current && Totem != null;

        public bool CanSpawnTotem => Nature >= TotemMinNature && Totem == null && !Player.dead;

        /// <summary>The camera hook: where the screen should be centred while controlling the totem.</summary>
        public static bool TotemCamera(out Vector2 center)
        {
            center = Vector2.Zero;
            if (Main.gameMenu || Main.dedServ) return false;

            TikiPlayer tiki = Main.LocalPlayer.GetModPlayer<TikiPlayer>();
            if (!tiki.Controlling) return false;

            center = tiki.Totem.Center;
            return true;
        }

        /// <summary>True while right click is charging the blowgun, so it should not also pull out the binocular view.</summary>
        public static bool ChargingBreath
        {
            get
            {
                if (Main.gameMenu || Main.dedServ) return false;
                TikiPlayer tiki = Main.LocalPlayer.GetModPlayer<TikiPlayer>();
                return tiki.IsTiki && Main.LocalPlayer.HeldItem.type == ItemID.Blowgun && Main.mouseRight;
            }
        }

        public bool HasDrums => Player.HasBuff(ModContent.BuffType<WildDrums>());

        // ------------------------------------------------------------------ nature energy

        /// <summary>A shot ends any charge in progress; holding right click on then waits for the use animation to finish.</summary>
        public void StopCharging() => m_Charging = false;

        public void AddNature(float amount) => Nature = MathHelper.Clamp(Nature + amount, 0f, 1f);

        // ------------------------------------------------------------------ ability 1: jungle drums

        public void CastDrums()
        {
            Player.AddBuff(ModContent.BuffType<WildDrums>(), DrumsTicks);
            SoundEngine.PlaySound(SoundID.DrumFloorTom.WithVolumeScale(1.4f), Player.Center);

            // A ring of green sparks thrown out from the player.
            for (int i = 0; i < 36; i++)
            {
                Vector2 direction = (MathHelper.TwoPi * i / 36f).ToRotationVector2();
                Dust dust = Dust.NewDustPerfect(Player.Center + direction * 12f, DustID.GemEmerald, direction * 4.5f, 120, Color.LightGreen, 1.5f);
                dust.noGravity = true;
            }
        }

        // ------------------------------------------------------------------ ability 2: the totem

        public void TrySpawnTotem()
        {
            if (!Local || !IsTiki || !CanSpawnTotem) return;

            int percent = (int)Math.Round(Nature * 100f);
            Nature = 0f;

            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.RequestSpawnNpc);
            packet.Write((int)Player.Center.X);
            packet.Write((int)Player.Center.Y);
            packet.Write(ModContent.NPCType<TikiTotem>());
            packet.Write(Player.team);   // ai[0]: the totem's team
            packet.Write(percent);       // the percent of full health it starts with
            packet.Write(Player.whoAmI); // its owner
            packet.Send();

            SoundEngine.PlaySound(SoundID.DD2_DefenseTowerSpawn.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }

        /// <summary>Fires a bolt from the totem toward the cursor: the heal bolt (left click) or the spore cloud (right click).</summary>
        private void FireBolt(bool heal)
        {
            NPC totem = Totem;
            if (totem == null || totem.lifeMax <= 0) return;

            float fraction = totem.life / (float)totem.lifeMax;
            if (fraction <= 0f) return;

            // A totem with less than a full bolt's worth left puts what is left into the shot and breaks.
            float scale = Math.Min(1f, fraction / BoltCost);
            Vector2 aim = (Main.MouseWorld - totem.Center).SafeNormalize(new Vector2(Player.direction, 0f));
            IEntitySource source = Player.GetSource_Misc("TikiTotemBolt");

            if (heal)
            {
                int index = Projectile.NewProjectile(source, totem.Center, aim * TikiBolt.Speed, ModContent.ProjectileType<TikiBolt>(), 0, 0f, Player.whoAmI, 0f, scale);
                if (index >= 0 && index < Main.maxProjectiles) Main.projectile[index].netUpdate = true;
                m_BoltCooldown = HealBoltCooldown;
                SoundEngine.PlaySound(SoundID.Item8.WithPitchOffset(0.3f), totem.Center);
            }
            else
            {
                int damage = Math.Max(1, (int)Math.Round(SporeDamage * scale));
                int index = Projectile.NewProjectile(source, totem.Center, aim * SporeSpeed, ProjectileID.SporeCloud, damage, 0f, Player.whoAmI);
                if (index >= 0 && index < Main.maxProjectiles)
                {
                    Projectile cloud = Main.projectile[index];
                    cloud.tileCollide = true;   // unlike the vanilla cloud, it does not pass through blocks
                    cloud.penetrate = 1;        // and it hits once
                    cloud.timeLeft = 60;        // and lingers for a second
                    cloud.netUpdate = true;
                }

                m_BoltCooldown = SporeCooldown;
                SoundEngine.PlaySound(SoundID.Item17, totem.Center);
            }

            // The server takes the cost off the totem (and breaks it when it could not pay in full).
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.TikiTotemSpend);
            packet.Write(totem.whoAmI);
            packet.Write((byte)Math.Round(BoltCost * 100f));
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

        // ------------------------------------------------------------------ the poison from the blowgun

        public static int PoisonTicks(float breath) => (int)Math.Round(MathHelper.Lerp(MinPoisonSeconds, MaxPoisonSeconds, breath) * 60f);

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
                // A fresh pick of the class starts empty-handed. (Dying does not reset anything but the breath.)
                Nature = 0f;
                Breath = 0;
                m_Heals.Clear();
            }

            m_WasTiki = tiki;
            if (!tiki || !Local) return;

            bool alive = !Player.dead && !Player.ghost;

            if (alive)
            {
                Nature = Math.Min(1f, Nature + NaturePerSecond / 60f);
                if (global::CTG2.Content.Commands.TestMode.Enabled) Nature = 1f;   // test mode: never runs out

                if (m_BoltCooldown > 0) m_BoltCooldown--;
                TickMana();
                TickBreath();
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
            }
        }

        private void TickBreath()
        {
            bool holding = Player.HeldItem.type == ItemID.Blowgun;
            bool wanting = holding && Main.mouseRight && Main.hasFocus && !Main.playerInventory && !Player.mouseInterface && !Controlling;

            // Charging cannot start while the blowgun is still in its use animation (a shot just fired); once going it carries on.
            bool charging = wanting && (m_Charging || (Player.itemAnimation <= 0 && Player.itemTime <= 0));
            m_Charging = charging;

            // Only charging (with the blowgun in hand) fills it. Anything else, the blowgun put away included, lets the breath wait
            // two seconds and then drain.
            if (charging)
            {
                m_BreathIdle = 0;
                if (Breath < BreathMax) Breath++;

                // A faint green puff gathers at the mouth as the breath builds, and a sharper one when it is full.
                if (Breath == BreathMax || Main.rand.NextBool(6))
                {
                    Vector2 mouth = Player.Center + new Vector2(Player.direction * 8f, -4f);
                    Dust dust = Dust.NewDustPerfect(mouth + Main.rand.NextVector2Circular(8f, 8f), DustID.GemEmerald, Vector2.Zero, 120, Color.LightGreen, Breath == BreathMax ? 1.3f : 0.9f);
                    dust.noGravity = true;
                }
            }
            else
            {
                if (++m_BreathIdle > BreathHoldTicks && Breath > 0) Breath--;
            }
        }

        private void TickControls()
        {
            if (!Controlling || m_BoltCooldown > 0) return;
            if (Main.playerInventory || Player.mouseInterface) return;

            if (Main.mouseLeft && Main.mouseLeftRelease) FireBolt(true);
            else if (Main.mouseRight && Main.mouseRightRelease) FireBolt(false);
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
            // Nature energy is kept through death; the breath is not.
            Breath = 0;
            m_BreathIdle = 0;
            m_Heals.Clear();
        }

        // The drums' speed. (The faster use is in TikiWeapons and the faster mana in TickMana.)
        public override void PostUpdateEquips()
        {
            if (HasDrums) Player.moveSpeed += DrumsMoveSpeed;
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

    /// <summary>Each blowgun dart remembers how much breath went into it, on the client that fired it.</summary>
    public class TikiDartData : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        public float Breath;

        // Every projectile gets one: filtering by type here left darts without an instance (the type is not known yet when the
        // instances are made), and the lookup then threw. It is a single float.
        public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => true;

        /// <summary>
        /// A Tiki Priest's dart is about to hit a player (this runs on the dart owner's client, once, right when it touches them): they get the
        /// jungle venom, for as long as the breath behind the dart allowed. Done here rather than from the victim's hurt hook, which does not
        /// have the dart's breath to hand.
        /// </summary>
        public override bool CanHitPvp(Projectile projectile, Player target)
        {
            if (projectile.type == ProjectileID.PoisonDart && projectile.owner == Main.myPlayer
                && Main.player[projectile.owner].GetModPlayer<TikiPlayer>().IsTiki)
            {
                TikiNet.AddBuff(target.whoAmI, ModContent.BuffType<Wildvenom>(), TikiPlayer.PoisonTicks(Breath));
            }

            return true;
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

    /// <summary>
    /// The vanilla dart poisons an NPC for 30 to 60 seconds, which would kill a beta mob outright now that mobs take debuffs. The server trims
    /// poison on any NPC to 4 seconds every tick, so a dart (and any other poison) reapplies a short dose. The hit lands on the owner's client,
    /// which asks the server to apply the buff, so the trim has to be done on the server.
    /// </summary>
    public class NpcPoisonCap : GlobalNPC
    {
        public const int MaxPoisonTicks = 4 * 60;

        public override void PostAI(NPC npc)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || npc.friendly) return;

            for (int i = 0; i < NPC.maxBuffs; i++)
            {
                if (npc.buffType[i] == BuffID.Poisoned && npc.buffTime[i] > MaxPoisonTicks)
                    npc.buffTime[i] = MaxPoisonTicks;
            }
        }
    }

    /// <summary>The blowgun and the staff, and the drums' faster use speed.</summary>
    public class TikiWeapons : GlobalItem
    {
        public override bool AppliesToEntity(Item entity, bool lateInstantiation) => true;

        public override float UseSpeedMultiplier(Item item, Player player)
        {
            if (player.GetModPlayer<TikiPlayer>().HasDrums) return 1f / TikiPlayer.DrumsUseTimeFactor;
            return 1f;
        }

        public override bool Shoot(Item item, Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (item.type != ItemID.Blowgun) return true;

            TikiPlayer tiki = player.GetModPlayer<TikiPlayer>();
            if (!tiki.IsTiki) return true;

            // Every bit of breath goes into the shot: faster, and it poisons for longer.
            float breath = tiki.Breath / (float)TikiPlayer.BreathMax;
            tiki.Breath = 0;
            tiki.StopCharging();

            float speed = velocity.Length() * MathHelper.Lerp(TikiPlayer.MinDartSpeed, 1f, breath);
            Vector2 fired = velocity.SafeNormalize(new Vector2(player.direction, 0f)) * speed;

            int index = Projectile.NewProjectile(source, position, fired, type, damage, knockback, player.whoAmI);
            if (index >= 0 && index < Main.maxProjectiles && Main.projectile[index].TryGetGlobalProjectile(out TikiDartData data))
                data.Breath = breath;

            return false;
        }
    }
}
