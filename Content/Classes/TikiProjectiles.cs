using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.Buffs;

namespace CTG2.Content.Classes
{
    /// <summary>
    /// The leaf that a Staff of Earth orb sends off when it hits a player: it picks the nearest teammate who is missing health (or the nearest
    /// teammate at all) within 20 blocks of the hit, flies to them through anything in the way and heals them 7.
    /// </summary>
    public class TikiLeaf : ModProjectile
    {
        private const float Speed = 15f;
        public const float SeekRange = 30f * 16f;
        public const int HealAmount = 7;

        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.CrystalLeafShot;

        // ai[0] = the chosen player's index + 1
        private int TargetIndex => (int)Projectile.ai[0] - 1;

        public override void SetStaticDefaults()
        {
            Main.projFrames[Type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 2;
            Projectile.netImportant = true;
            Projectile.light = 0.35f;
        }

        /// <summary>
        /// The teammate a leaf spawned at <paramref name="from"/> should chase, or -1 if nobody is in range. With <paramref name="selfIfAlone"/>
        /// (test mode) a Tiki Priest with no teammate near is chased by their own leaf, so it can be seen working.
        /// </summary>
        public static int FindTarget(Player owner, Vector2 from, bool selfIfAlone = false)
        {
            int best = -1;
            int bestHurt = -1;
            float bestDistance = SeekRange;
            float bestHurtDistance = SeekRange;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player ally = Main.player[i];
                if (i == owner.whoAmI || !ally.active || ally.dead || ally.ghost) continue;
                if (owner.team == 0 || ally.team != owner.team) continue;

                float distance = Vector2.Distance(from, ally.Center);
                if (distance > SeekRange) continue;

                if (distance < bestDistance) { bestDistance = distance; best = i; }
                if (ally.statLife < ally.statLifeMax2 && distance < bestHurtDistance) { bestHurtDistance = distance; bestHurt = i; }
            }

            if (bestHurt < 0 && best < 0 && selfIfAlone && owner.active && !owner.dead) return owner.whoAmI;
            return bestHurt >= 0 ? bestHurt : best;
        }

        /// <summary>
        /// Sends a leaf from <paramref name="from"/> for the orb hit that just happened. In test mode it goes for the nearest member of the Tiki's
        /// own team, the Tiki Priest included, so it can be tried out without a teammate nearby.
        /// </summary>
        public static void Spawn(Player owner, Vector2 from)
        {
            int target;
            if (global::CTG2.Content.Commands.TestMode.Enabled)
            {
                target = -1;
                float best = SeekRange;
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    Player other = Main.player[i];
                    if (!other.active || other.dead || other.ghost) continue;
                    // Only the Tiki Priest and their team: the nearest player to the hit is usually the enemy that was just hit.
                    if (owner.team != 0 && other.team != owner.team) continue;

                    float distance = Vector2.Distance(from, other.Center);
                    if (distance < best) { best = distance; target = i; }
                }
            }
            else
            {
                target = FindTarget(owner, from);
            }

            if (target >= 0)
                Projectile.NewProjectile(owner.GetSource_Misc("TikiLeaf"), from, Vector2.Zero, ModContent.ProjectileType<TikiLeaf>(), 0, 0f, owner.whoAmI, target + 1);
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            int index = TargetIndex;
            if (!owner.active || index < 0 || index >= Main.maxPlayers)
            {
                Projectile.Kill();
                return;
            }

            Player target = Main.player[index];
            if (!target.active || target.dead || target.ghost)
            {
                Projectile.Kill();
                return;
            }

            // It never gives up: it keeps its life topped up and chases for as long as its target lives.
            Projectile.timeLeft = 2;

            Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * Speed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.2f);
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.GemEmerald, Vector2.Zero, 120, Color.LightGreen, 1.1f);
            dust.noGravity = true;

            if (Projectile.owner == Main.myPlayer && Projectile.Hitbox.Intersects(target.Hitbox))
            {
                TikiNet.Heal(index, HealAmount);
                Projectile.Kill();
            }
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 8; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.GemEmerald, Main.rand.NextVector2Circular(2.5f, 2.5f), 120, Color.LightGreen, 1.2f);
                dust.noGravity = true;
            }
        }
    }

    /// <summary>
    /// The totem's empowering bolt: flies straight through walls to where the cursor was when it was fired (or the edge of the totem's aura,
    /// if that is nearer), then homes on the nearest ally within the aura radius (the Tiki Priest counts), giving them a share of the totem's
    /// blessing and a burst of healing. With no ally in range at that point it fades. It is drawn as the same green sparks the blessing makes.
    /// </summary>
    public class TikiBolt : ModProjectile
    {
        public const float Speed = 10f;
        private const float HomingRange = TikiPlayer.ReachBlocks * 16f;   // a target must be this close to the totem (and to the bolt)

        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.CrystalLeafShot;

        // ai[0] = how far it flies straight (pixels), localAI[0] = how far it has flown, ai[1] = how much of a full bolt it is (1 unless the totem was nearly spent), ai[2] = its target's index + 1
        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 2;
            Projectile.netImportant = true;
        }

        public override bool PreDraw(ref Color lightColor) => false;

        private static bool IsAlly(Player owner, int index)
        {
            Player other = Main.player[index];
            if (!other.active || other.dead || other.ghost) return false;
            return index == owner.whoAmI || (owner.team != 0 && other.team == owner.team);
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active)
            {
                Projectile.Kill();
                return;
            }

            Projectile.timeLeft = 2;

            if (Projectile.ai[2] == 0f)
            {
                // Straight phase: no turning until it has flown the distance it was given.
                Projectile.localAI[0] += Speed;
                if (Projectile.localAI[0] < Projectile.ai[0]) goto Sparks;

                // Only allies within reach of the totem count (if the totem has gone since the shot, the bolt just uses its own reach).
                NPC totem = owner.GetModPlayer<TikiPlayer>().Totem;
                int best = -1;
                float bestDistance = HomingRange;
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    if (!IsAlly(owner, i)) continue;
                    if (totem != null && Vector2.Distance(totem.Center, Main.player[i].Center) > HomingRange) continue;
                    float distance = Vector2.Distance(Projectile.Center, Main.player[i].Center);
                    if (distance < bestDistance) { bestDistance = distance; best = i; }
                }

                if (best < 0)
                {
                    Projectile.Kill();
                    return;
                }

                Projectile.ai[2] = best + 1;
            }
            else
            {
                int index = (int)Projectile.ai[2] - 1;
                if (!IsAlly(owner, index))
                {
                    Projectile.Kill();
                    return;
                }

                Vector2 desired = (Main.player[index].Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * Speed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.25f);
            }

            Sparks:
            // The totem blessing's own sparks, thicker along the bolt.
            for (int i = 0; i < 2; i++)
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, TikiTotem.TeamDust(owner.team), 0f, 0f, 150, default, 1.6f);
                dust.noGravity = true;
                dust.velocity *= 0.4f;
            }

            Lighting.AddLight(Projectile.Center, TikiTotem.TeamTint(owner.team).ToVector3() * 0.7f);

            // It gives itself up to the first ally it touches, on the owner's client.
            if (Projectile.owner == Main.myPlayer)
            {
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    if (!IsAlly(owner, i) || !Projectile.Hitbox.Intersects(Main.player[i].Hitbox)) continue;

                    owner.GetModPlayer<TikiPlayer>().ApplyBolt(i, Projectile.ai[1] <= 0f ? 1f : Projectile.ai[1]);
                    Projectile.Kill();
                    return;
                }
            }
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 10; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, TikiTotem.TeamDust(Main.player[Projectile.owner].team), Main.rand.NextVector2Circular(3f, 3f), 120, default, 1.3f);
                dust.noGravity = true;
            }
        }
    }
}
