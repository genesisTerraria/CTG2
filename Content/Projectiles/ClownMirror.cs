using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace CTG2.Content.Projectiles
{
    /// <summary>
    /// The Clown's mirror. It hangs where it was placed, facing back toward where the Clown stood. The Clown's own chakram
    /// or Glitter Bomb, meeting it, sets off again toward wherever the Clown is pointing at that moment. It hurts nothing.
    /// </summary>
    // Added by hand in CTG2.Load.
    [Autoload(false)]
    public class ClownMirror : ModProjectile
    {
        public const int LifeTicks = 180;
        public const float PlaceRadius = 20 * 16f;
        public const float HalfLength = 32f;

        // The sprite sheet: a still glass, then the frames of a shine crossing it.
        private const int Frames = 10;
        private const int FrameTicks = 3;
        private const int ShineEvery = 60;
        private const int UnfoldTicks = 8;

        public override void SetStaticDefaults() => Main.projFrames[Type] = Frames;

        // ai[0] is the direction the glass faces, in radians.
        public Vector2 Normal => Projectile.ai[0].ToRotationVector2();

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = LifeTicks;
            Projectile.netImportant = true;
        }

        public override bool? CanDamage() => false;
        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.6f, Pitch = 0.4f }, Projectile.Center);
                Sparkle(14, 1.2f);
            }
            else if (Main.rand.NextBool(12))
            {
                Sparkle(1, 0.2f);
            }

            // The shine runs once across the glass, then the mirror rests until the next.
            int step = (LifeTicks - Projectile.timeLeft) % ShineEvery / FrameTicks + 1;
            Projectile.frame = step < Frames ? step : 0;

            Lighting.AddLight(Projectile.Center, 0.3f, 0.6f, 0.8f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // The picture lies flat, so it is turned to run along the glass. It unfolds from the middle as it appears.
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Rectangle frame = texture.Frame(1, Frames, 0, Projectile.frame);
            float angle = Normal.RotatedBy(MathHelper.PiOver2).ToRotation();
            float unfold = MathHelper.Clamp((LifeTicks - Projectile.timeLeft) / (float)UnfoldTicks, 0.2f, 1f);
            float fade = MathHelper.Clamp(Projectile.timeLeft / 30f, 0f, 1f);

            Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, frame, Color.White * fade, angle, frame.Size() / 2f,
                new Vector2(unfold, 1f), SpriteEffects.None);
            return false;
        }

        // Gone before its time means a shot broke it. Every game runs this when it hears the mirror has gone.
        public override void OnKill(int timeLeft)
        {
            if (timeLeft <= 5 || Main.dedServ)
                return;

            // An Ice Sickle's breaking: its crack and its blue shards.
            SoundEngine.PlaySound(SoundID.Item27, Projectile.Center);
            Vector2 along = Normal.RotatedBy(MathHelper.PiOver2);
            for (int i = 0; i < 30; i++)
            {
                Vector2 at = Projectile.Center + along * Main.rand.NextFloat(-HalfLength, HalfLength);
                Dust shard = Dust.NewDustPerfect(at, DustID.IceRod, Main.rand.NextVector2Circular(4f, 4f), Main.rand.Next(101), default,
                    1f + Main.rand.NextFloat(0.4f));
                shard.noGravity = true;
            }
        }

        // Little magic mirror sparkles along its length.
        private void Sparkle(int count, float speed)
        {
            if (Main.dedServ)
                return;

            Vector2 along = Normal.RotatedBy(MathHelper.PiOver2);
            for (int i = 0; i < count; i++)
            {
                Vector2 at = Projectile.Center + along * Main.rand.NextFloat(-HalfLength, HalfLength) + Main.rand.NextVector2Circular(4f, 4f);
                Dust dust = Dust.NewDustPerfect(at, DustID.MagicMirror, Main.rand.NextVector2Circular(speed, speed), 150, default, 1f);
                dust.noGravity = true;
            }
        }
    }

    /// <summary>
    /// The Clown's chakram and Glitter Bomb meeting their own mirror. The Clown's game decides: the shot turns toward the
    /// cursor at the same speed, gains damage and sheds sparkles, and the mirror breaks. Each shot can be turned once.
    /// </summary>
    public class MirrorDeflection : GlobalProjectile
    {
        private const int BonusDamage = 5;

        // The chakram flies out for 30 ticks before turning home. The mirror does not start that over: the disc has what
        // was left of it, but at least this much, so one caught late or on its way back still goes where it is sent.
        private const int FlightTicks = 30;
        private const int LeastTicksAfter = 10;

        private bool empowered;

        public override bool InstancePerEntity => true;

        public override bool AppliesToEntity(Projectile projectile, bool lateInstantiation) =>
            projectile.type == ProjectileID.ThornChakram || projectile.type == ModContent.ProjectileType<Items.GlitterBomb>();

        public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter) => bitWriter.WriteBit(empowered);

        public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader) => empowered = bitReader.ReadBit();

        public override void PostAI(Projectile projectile)
        {
            if (empowered && !Main.dedServ && Main.rand.NextBool(2))
            {
                // The sparkles of a Jester's Arrow.
                int type = Main.rand.Next(3) switch { 0 => DustID.MagicMirror, 1 => DustID.Enchanted_Gold, _ => DustID.Enchanted_Pink };
                Dust dust = Dust.NewDustDirect(projectile.position, projectile.width, projectile.height, type,
                    projectile.velocity.X * 0.25f, projectile.velocity.Y * 0.25f, 150, default, 0.9f);
                dust.noGravity = true;
            }

            // Once only, so a shot aimed back through the glass is not caught in it. A resting bomb is not moving at all.
            if (!empowered && projectile.owner == Main.myPlayer && projectile.velocity != Vector2.Zero)
                Deflect(projectile);
        }

        private void Deflect(Projectile projectile)
        {
            int mirrorType = ModContent.ProjectileType<ClownMirror>();

            foreach (Projectile mirror in Main.ActiveProjectiles)
            {
                if (mirror.type != mirrorType || mirror.owner != projectile.owner)
                    continue;

                Vector2 normal = ((ClownMirror)mirror.ModProjectile).Normal;
                Vector2 offset = projectile.Center - mirror.Center;
                float distance = Vector2.Dot(offset, normal);
                float approach = Vector2.Dot(projectile.velocity, normal);
                float radius = Math.Min(projectile.width, projectile.height) / 2f;

                // Heading for the glass, close enough to reach it this move, and within its length.
                if (distance * approach >= 0f || Math.Abs(distance) > Math.Abs(approach) + radius + 4f)
                    continue;

                float time = Math.Min(1f, Math.Abs(distance / approach));
                Vector2 along = normal.RotatedBy(MathHelper.PiOver2);
                if (Math.Abs(Vector2.Dot(offset + projectile.velocity * time, along)) > ClownMirror.HalfLength + radius)
                    continue;

                float speed = projectile.velocity.Length();
                Vector2 aim = (Main.MouseWorld - projectile.Center).SafeNormalize(-projectile.velocity / speed);
                projectile.velocity = aim * speed;
                projectile.damage += BonusDamage;
                empowered = true;

                if (projectile.type == ProjectileID.ThornChakram)
                {
                    bool returning = projectile.ai[0] != 0f;
                    float latest = FlightTicks - LeastTicksAfter;
                    projectile.ai[1] = returning ? latest : Math.Min(projectile.ai[1], latest);
                    projectile.ai[0] = 0f;
                    projectile.tileCollide = true;
                }
                else
                {
                    ((Items.GlitterBomb)projectile.ModProjectile).SendFlying();
                }

                projectile.netUpdate = true;
                mirror.Kill();     // it breaks on the one shot it turns
                return;
            }
        }
    }
}
