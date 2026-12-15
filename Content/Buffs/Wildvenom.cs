using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>
    /// The Tiki Priest blowgun's poison. Vanilla Poisoned is stripped from players every tick in this mod, so the dart carries its own debuff:
    /// 2 health per second for 3.5 seconds, on players and mobs alike.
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

        // Mobs: the same 2 health per second. (NPC lifeRegen is in half-health per second too; negative means damage.)
        public override void Update(NPC npc, ref int buffIndex)
        {
            if (npc.lifeRegen > 0) npc.lifeRegen = 0;
            npc.lifeRegen -= 4;

            if (Main.rand.NextBool(8))
            {
                Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.GemEmerald, 0f, -0.8f, 120, new Color(120, 200, 60), 1f);
                dust.noGravity = true;
            }
        }

        public override void Update(Player player, ref int buffIndex)
        {
            // The damage itself is applied in WildvenomPlayer, after the Honey buff has had its say.

            if (Main.rand.NextBool(8))
            {
                Dust dust = Dust.NewDustDirect(player.position, player.width, player.height, DustID.GemEmerald, 0f, -0.8f, 120, new Color(120, 200, 60), 1f);
                dust.noGravity = true;
            }
        }
    }

    /// <summary>
    /// The venom's damage on players. It is applied here, at the very end of vanilla's life regen update, because the Honey buff cancels up to
    /// 4 points of bad regen earlier in that update and would otherwise wipe the venom out completely (honey still softens other damage).
    /// </summary>
    public class WildvenomPlayer : ModPlayer
    {
        public override void UpdateLifeRegen()
        {
            if (!Player.HasBuff(ModContent.BuffType<Wildvenom>())) return;

            Player.lifeRegenTime = 0;
            Player.lifeRegen -= 4;   // lifeRegen is in half-health per second: 2 health per second
        }
    }
}
