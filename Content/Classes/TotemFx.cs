using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace CTG2.Content.Classes
{
    /// <summary>
    /// The Tiki totem's light: a soft glow (used behind the totem and for the flash when it fires) and its aura, drawn as a faint disc with a
    /// bright rim, a turning dashed ring and a ring of small turning marks. The two gradients are built in code the first time they are drawn.
    /// All colours are given with alpha 0, which makes the sprite batch add them to the scene as light.
    /// </summary>
    public class TotemFx : ModSystem
    {
        private static Texture2D s_Glow;
        private static Texture2D s_Disc;

        private const int RingSegments = 120;
        private const int Marks = 12;

        private static Texture2D Gradient(ref Texture2D cache, int size, Func<float, float> brightness)
        {
            if (cache != null && !cache.IsDisposed) return cache;

            var texture = new Texture2D(Main.instance.GraphicsDevice, size, size);
            var data = new Color[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = MathF.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                    byte v = (byte)(MathHelper.Clamp(brightness(r), 0f, 1f) * 255f);
                    data[y * size + x] = new Color(v, v, v, (byte)0);
                }
            }

            texture.SetData(data);
            cache = texture;
            return texture;
        }

        private static Texture2D Glow => Gradient(ref s_Glow, 128, r => r >= 1f ? 0f : (1f - r) * (1f - r));

        private static Texture2D Disc => Gradient(ref s_Disc, 256, r =>
        {
            if (r >= 1f) return 0f;
            float body = 0.10f + 0.10f * r * r * r;                           // a faint floor of light, a little stronger toward the edge
            float rim = MathF.Max(0f, 1f - MathF.Abs(r - 0.94f) / 0.06f) * 0.7f; // and a bright feathered rim
            return MathF.Max(body, rim);
        });

        public override void Unload()
        {
            Texture2D glow = s_Glow, disc = s_Disc;
            s_Glow = null;
            s_Disc = null;
            Main.QueueMainThreadAction(() =>
            {
                glow?.Dispose();
                disc?.Dispose();
            });
        }

        /// <summary>A round soft glow with the given radius (pixels) centred at <paramref name="center"/> (screen position).</summary>
        public static void DrawGlow(SpriteBatch spriteBatch, Vector2 center, float radius, Color color)
        {
            Texture2D texture = Glow;
            spriteBatch.Draw(texture, center, null, color, 0f, texture.Size() / 2f, radius * 2f / texture.Width, SpriteEffects.None, 0f);
        }

        /// <summary>The totem's range marker.</summary>
        public static void DrawAura(SpriteBatch spriteBatch, Vector2 center, float radius, float frame)
        {
            Color tint = new Color(70, 240, 130, 0);
            float pulse = 0.85f + 0.15f * MathF.Sin(frame * 0.05f);

            Texture2D disc = Disc;
            spriteBatch.Draw(disc, center, null, tint * (0.55f * pulse), 0f, disc.Size() / 2f, radius * 2f / disc.Width, SpriteEffects.None, 0f);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle source = new Rectangle(0, 0, 1, 1);

            // A dashed ring turning one way...
            float turn = frame * 0.006f;
            for (int i = 0; i < RingSegments; i++)
            {
                if (i % 10 >= 6) continue;

                float a0 = turn + MathHelper.TwoPi * i / RingSegments;
                float a1 = turn + MathHelper.TwoPi * (i + 1) / RingSegments;
                DrawSegment(spriteBatch, pixel, source, center + a0.ToRotationVector2() * (radius - 5f), center + a1.ToRotationVector2() * (radius - 5f), tint * (0.75f * pulse), 2.5f);
            }

            // ...a thin unbroken one at the edge...
            for (int i = 0; i < RingSegments; i++)
            {
                float a0 = MathHelper.TwoPi * i / RingSegments;
                float a1 = MathHelper.TwoPi * (i + 1) / RingSegments;
                DrawSegment(spriteBatch, pixel, source, center + a0.ToRotationVector2() * radius, center + a1.ToRotationVector2() * radius, tint * 0.5f, 1.5f);
            }

            // ...and a ring of small diamonds turning the other way.
            for (int i = 0; i < Marks; i++)
            {
                float angle = -turn * 1.5f + MathHelper.TwoPi * i / Marks;
                Vector2 position = center + angle.ToRotationVector2() * (radius - 14f);
                spriteBatch.Draw(pixel, position, source, tint * (0.9f * pulse), angle + MathHelper.PiOver4, new Vector2(0.5f, 0.5f), new Vector2(5f, 5f), SpriteEffects.None, 0f);
            }
        }

        private static void DrawSegment(SpriteBatch spriteBatch, Texture2D pixel, Rectangle source, Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 edge = end - start;
            float length = edge.Length();
            if (length <= 0f) return;

            spriteBatch.Draw(pixel, start, source, color, edge.ToRotation(), new Vector2(0f, 0.5f), new Vector2(length + 0.5f, thickness), SpriteEffects.None, 0f);
        }
    }
}
