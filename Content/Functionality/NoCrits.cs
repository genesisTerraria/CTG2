using Terraria;
using Terraria.ModLoader;

namespace CTG2.Content.Functionality;

/// <summary>Critical hits do not exist: every weapon has 0% crit chance, and anything that would crit anyway is stopped.</summary>
public class NoCrits : ModPlayer
{
    public override void ModifyWeaponCrit(Item item, ref float crit) => crit = 0f;

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers) => modifiers.DisableCrit();

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers) => modifiers.DisableCrit();
}
