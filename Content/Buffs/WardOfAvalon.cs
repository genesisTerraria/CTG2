using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>
    /// (Shown in game as "Avalon".) The class name is deliberate: mod buff IDs are assigned alphabetically by full class name, and
    /// Content/Classes/clientconfig.json refers to buffs by number (for example 357). A name that sorts before the existing buffs would
    /// shift every one of their IDs, so new buffs must sort after "Transmutated".
    ///
    /// Carried for 3 seconds after a Paladin's Avalon bolt reaches you; a scabbard floats over your head. Each hit while it lasts returns
    /// 3/4 (early) down to 1/4 (late) of that hit over 5 seconds, and does not end it (handled by PaladinAbilityPlayer).
    /// </summary>
    public class WardOfAvalon : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.Regeneration;

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = false;
            Main.buffNoSave[Type] = true;
        }
    }
}
