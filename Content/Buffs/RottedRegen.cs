using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>(Shown in game as "Rotted Vigor".) Rotted Spine's left click reward: 6 HP over 4 seconds, its own buff so it stacks with other regen.</summary>
    // Added by hand in CTG2.Load, so it takes the last ID and shifts no other buff.
    [Autoload(false)]
    public class RottedRegen : ModBuff
    {
        public const int Ticks = 4 * 60;

        public override void SetStaticDefaults() => Main.buffNoSave[Type] = true;

        public override void Update(Player player, ref int buffIndex) => player.GetModPlayer<RottedRegenPlayer>().Active = true;
    }

    public class RottedRegenPlayer : ModPlayer
    {
        public bool Active;

        public override void ResetEffects() => Active = false;

        public override void UpdateLifeRegen()
        {
            if (Active)
                Player.lifeRegen += 3; // half-HP per second: 1.5 HP/s
        }

        public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
        {
            if (!Active || drawInfo.shadow != 0f)
                return;

            g *= 0.72f;
            b *= 0.72f;
            Lighting.AddLight(Player.Center, 0.55f, 0.04f, 0.07f);

            if (Main.rand.NextBool(6) && !Main.gamePaused)
            {
                Dust dust = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.LifeDrain, 0f, -1.2f, 120, default(Color), 0.9f);
                dust.noGravity = true;
                drawInfo.DustCache.Add(dust.dustIndex);
            }
        }
    }
}
