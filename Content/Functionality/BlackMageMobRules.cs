using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.ClientSide;

namespace CTG2.Content.Functionality;

/// <summary>
/// Black Mage and Mutant rules for mobs: the Shield of Cthulhu dash passes through them without hitting (or bouncing off) them, and the shadowflame
/// from the Doll of the Dark Arts doesn't stick to them.
/// </summary>
public class BlackMageMobRules : ModSystem
{
    public override void Load() => On_Player.DashMovement += DashDetour;

    public override void Unload() => On_Player.DashMovement -= DashDetour;

    static void DashDetour(On_Player.orig_DashMovement orig, Player self)
    {
        string className = self.GetModPlayer<PlayerManager>().currentClass?.Name;
        if (className != "Black Mage" && className != "Mutant")
        {
            orig(self);
            return;
        }

        // The dash only hits NPCs that can take damage, so for the length of the call none of them can.
        bool[] before = new bool[Main.maxNPCs];
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            before[i] = Main.npc[i].dontTakeDamage;
            Main.npc[i].dontTakeDamage = true;
        }

        try
        {
            orig(self);
        }
        finally
        {
            for (int i = 0; i < Main.maxNPCs; i++) Main.npc[i].dontTakeDamage = before[i];
        }
    }
}

/// <summary>Hostile NPCs can't be set on shadowflame (only the Black Mage's doll does that) and can't be poisoned.</summary>
public class NoShadowflameNpc : GlobalNPC
{
    public override void SetDefaults(NPC npc)
    {
        if (npc.friendly || npc.townNPC) return;

        npc.buffImmune[BuffID.ShadowFlame] = true;
        npc.buffImmune[BuffID.Poisoned] = true;
    }
}
