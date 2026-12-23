using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>
    /// (Shown in game as "Chrysalis".) Mutant's shell: the Frozen lock and ice with its own icon. The effects are in MutantAbilityPlayer.
    /// </summary>
    // Buff IDs follow class names: this one has to stay after "Transmutated" or the numbers in clientconfig.json shift.
    public class WovenChrysalis : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }

        // Runs on every client, so others see the ice too.
        public override void Update(Player player, ref int buffIndex) => player.frozen = true;
    }
}
