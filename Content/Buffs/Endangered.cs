using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace CTG2.Content.Buffs
{
    public class Endangered : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;

            // Reuse the Webbed buff texture
            BuffID.Sets.IsATagBuff[Type] = false;
        }
        
        public override void Update(Player player, ref int buffIndex)
        {
            if (!player.HasBuff(BuffID.Invisibility))
            {
                int dust = Dust.NewDust(
                    player.position,
                    player.width,
                    player.height,
                    DustID.Blood, // nice green dust
                    0f,
                    0f
                );

                Main.dust[dust].noGravity = true;
                Main.dust[dust].velocity *= 0.5f;
            }
        }
    }

    /// <summary>
    /// A marked mob takes 4 extra damage from hits of 8 or more, the same as a marked player: a separate red "4" and straight off its health
    /// (pickaxe, axe and hammer hits excluded). Dealt by the attacker's own client, so the kill still goes to whoever landed the hit.
    /// </summary>
    public class EndangeredNpc : GlobalNPC
    {
        public const int ExtraDamage = 4;
        public const int MinHitDamage = 8;

        public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            if (item.pick > 0 || item.axe > 0 || item.hammer > 0) return;
            if (player.whoAmI == Main.myPlayer) Extra(npc, hit);
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (projectile.owner == Main.myPlayer) Extra(npc, hit);
        }

        static void Extra(NPC npc, NPC.HitInfo hit)
        {
            if (npc.friendly || npc.townNPC || !npc.active || npc.life <= 0) return;
            if (hit.SourceDamage < MinHitDamage || !npc.HasBuff(ModContent.BuffType<Endangered>())) return;

            NPC.HitInfo extra = new NPC.HitInfo
            {
                Damage = ExtraDamage,
                SourceDamage = ExtraDamage,
                DamageType = DamageClass.Default,
                HitDirection = hit.HitDirection,
                Knockback = 0f,
                HideCombatText = true
            };

            npc.StrikeNPC(extra);
            if (Main.netMode != NetmodeID.SinglePlayer) NetMessage.SendStrikeNPC(npc, in extra);
            CombatText.NewText(npc.getRect(), Color.Red, ExtraDamage);
        }
    }
}
