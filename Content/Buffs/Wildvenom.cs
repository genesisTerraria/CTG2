using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>
    /// The Tiki Priest blowgun's poison. Vanilla Poisoned is stripped from players every tick in this mod, so the dart carries its own debuff:
    /// 4 health per second (2 to 5 seconds, set by how much breath went into the dart).
    /// The class name is deliberate: mod buff IDs are assigned alphabetically by full class name, so new buffs must sort after "Wellspring"
    /// to leave every existing ID (and the raw numbers in clientconfig.json) where they are.
    /// </summary>
    public class Wildvenom : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.Poisoned;

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            if (player.lifeRegen > 0) player.lifeRegen = 0;
            player.lifeRegenTime = 0;
            player.lifeRegen -= 8;   // lifeRegen is in half-health per second

            if (Main.rand.NextBool(8))
            {
                Dust dust = Dust.NewDustDirect(player.position, player.width, player.height, DustID.GemEmerald, 0f, -0.8f, 120, new Color(120, 200, 60), 1f);
                dust.noGravity = true;
            }
        }
    }
}
