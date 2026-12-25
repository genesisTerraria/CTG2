using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Projectiles
{
    /// <summary>
    /// The Clown's swap: a firework that turns slowly toward the cursor and passes through walls. The first player it touches
    /// ends it. An enemy trades places with the Clown (wherever the Clown is by then); a teammate has the Clown brought to them.
    /// </summary>
    // Added by hand in CTG2.Load.
    [Autoload(false)]
    public class ClownFireworkMissile : ModProjectile
    {
        // It flies for 0.85s, so it reaches about as far as the swap radius and no further.
        public const int FlightTicks = 51;     // 0.85s
        public const float Speed = 9.86f;    // pixels a tick
        private const float TurnPerTick = 0.055f;    // radians: how hard it can bend toward the cursor

        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.RocketFireworkRed;

        public override void SetDefaults()
        {
            Projectile.width = 32;
            Projectile.height = 32;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = FlightTicks;
            Projectile.netImportant = true;
        }

        public override bool? CanDamage() => false;

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Lighting.AddLight(Projectile.Center, 0.8f, 0.5f, 0.7f);

            // The launch is played by each game as soon as it has the missile, so the Clown hears it at once. Others hear it
            // if they are within its reach.
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                if (!Main.dedServ && (Projectile.owner == Main.myPlayer
                    || Vector2.Distance(Main.LocalPlayer.Center, Projectile.Center) <= Abilities.ClownSwapRadiusPixels))
                    SoundEngine.PlaySound(new SoundStyle("CTG2/Content/Classes/ClownSwap"));
            }

            for (int i = 0; i < 3; i++)
            {
                Vector2 back = Projectile.Center - Projectile.velocity * (i / 3f) - Projectile.velocity.SafeNormalize(Vector2.Zero) * 10f;
                Dust spark = Dust.NewDustPerfect(back + Main.rand.NextVector2Circular(3f, 3f), DustID.FireworkFountain_Red + Main.rand.Next(5),
                    -Projectile.velocity * 0.15f + Main.rand.NextVector2Circular(0.8f, 0.8f), 0, default, 1.1f);
                spark.noGravity = true;
            }

            // localAI[1] marks a missile that has already moved someone. It never does so twice: a second swap would undo the
            // first for one of the two.
            if (Projectile.owner != Main.myPlayer || Projectile.localAI[1] != 0f)
                return;

            Player owner = Main.player[Projectile.owner];
            if (owner.dead || owner.ghost)
            {
                Projectile.Kill();
                return;
            }

            float aim = (Main.MouseWorld - Projectile.Center).ToRotation();
            Projectile.velocity = Projectile.velocity.ToRotation().AngleTowards(aim, TurnPerTick).ToRotationVector2() * Speed;
            if (Projectile.timeLeft % 3 == 0)
                Projectile.netUpdate = true;

            foreach (Player other in Main.ActivePlayers)
            {
                if (other.whoAmI == owner.whoAmI || other.dead || other.ghost || other.team == 0 || owner.team == 0)
                    continue;
                if (!other.Hitbox.Intersects(Projectile.Hitbox))
                    continue;

                Projectile.localAI[1] = 1f;    // before anything is sent
                if (other.team == owner.team)
                    GoTo(owner, other.position);
                else
                    Swap(owner, other);

                ClearIndicator(owner);
                Projectile.Kill();
                return;
            }
        }

        private static void GoTo(Player mover, Vector2 destination)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.RequestTeleport);
            packet.Write(mover.whoAmI);
            packet.Write((int)destination.X);
            packet.Write((int)destination.Y);
            packet.Send();
            SoundEngine.PlaySound(SoundID.Item6, destination);
        }

        private static void Swap(Player owner, Player target)
        {
            Vector2 ownerPosition = owner.position;
            Vector2 targetPosition = target.position;
            GoTo(owner, targetPosition);
            GoTo(target, ownerPosition);

            // As before: the player who was moved is not dropped straight into lava or water.
            foreach (int buff in new[] { BuffID.WaterWalking, BuffID.ObsidianSkin })
            {
                ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
                packet.Write((byte)MessageType.RequestAddBuff);
                packet.Write(target.whoAmI);
                packet.Write(buff);
                packet.Write(180);
                packet.Send();
            }
        }

        // The Electrified that announced the swap ends once it has happened or been called off.
        internal static void ClearIndicator(Player owner)
        {
            owner.ClearBuff(BuffID.Electrified);
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.RequestClearBuff);
            packet.Write(owner.whoAmI);
            packet.Write(BuffID.Electrified);
            packet.Send();
        }

        public override void OnKill(int timeLeft)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.5f, Pitch = 0.4f }, Projectile.Center);
            for (int i = 0; i < 30; i++)
            {
                Dust spark = Dust.NewDustPerfect(Projectile.Center, DustID.FireworkFountain_Red + i % 5,
                    (MathHelper.TwoPi * i / 30f).ToRotationVector2() * Main.rand.NextFloat(2.5f, 4.5f), 0, default, 1.2f);
                spark.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Vector2 centre = Projectile.Center - Main.screenPosition;
            Main.instance.LoadProjectile(ProjectileID.MagicMissile);
            Texture2D glow = TextureAssets.Projectile[ProjectileID.MagicMissile].Value;

            // A Magic Missile's glow, shifting through party colours, around a firework rocket.
            Color tint = Main.hslToRgb((float)(Main.GlobalTimeWrappedHourly * 1.5 % 1.0), 1f, 0.65f) with { A = 0 };
            Main.EntitySpriteDraw(glow, centre, null, tint, Projectile.rotation, glow.Size() / 2f, 1.5f, SpriteEffects.None);
            Main.EntitySpriteDraw(texture, centre, null, Color.White, Projectile.rotation, texture.Size() / 2f, 1f, SpriteEffects.None);
            return false;
        }
    }
}
