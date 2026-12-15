using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>
    /// The Tiki Priest's jungle drums, 4 seconds, restarted by every kill or assist. The effects themselves (+25% move speed, 15% faster use and mana regeneration) live in
    /// TikiPlayer and TikiWeapons; this buff marks them on and beats out a ring of green sparks three times a second.
    /// Named to sort after "Wellspring" (see Wildvenom).
    /// </summary>
    public class WildDrums : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.Swiftness;

        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            if (player.buffTime[buffIndex] % 20 == 0 && !player.HasBuff(BuffID.Invisibility))
            {
                for (int i = 0; i < 14; i++)
                {
                    Vector2 direction = (MathHelper.TwoPi * i / 14f).ToRotationVector2();
                    Dust dust = Dust.NewDustPerfect(player.Center + direction * 14f, DustID.GemEmerald, direction * 2.2f, 120, Color.LightGreen, 1.1f);
                    dust.noGravity = true;
                }
            }

            Lighting.AddLight(player.Center, 0.1f, 0.4f, 0.15f);
        }
    }
}
