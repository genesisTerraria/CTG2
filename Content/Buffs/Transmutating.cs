using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.Classes;

namespace CTG2.Content.Buffs
{
    /// <summary>Mutant's form change: locks the player exactly like Frozen, without the ice (see MutantAbilityPlayer).</summary>
    // Buff IDs follow class names: this one has to stay after "Transmutated" or the numbers in clientconfig.json shift.
    public class Transmutating : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.ChaosState;

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            // An instant swap keeps the buff briefly for the animation only, so just a real transformation freezes.
            if (player.GetModPlayer<MutantAbilityPlayer>().Transforming)
                player.frozen = true;
        }
    }
}
