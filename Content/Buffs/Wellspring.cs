using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Buffs
{
    /// <summary>
    /// (Shown in game as "Holy Mending".) Carried while a Paladin's ability health is being paid back: the Shield Bash returns damage
    /// taken mid-dash, and a broken Avalon returns half of the hit. The healing itself is done by PaladinAbilityPlayer; this buff only
    /// shows it (gold motes spiralling up around you) and lasts as long as the payout does.
    ///
    /// The class name is deliberate: mod buff IDs are assigned alphabetically by full class name, so new buffs must sort after "Transmutated"
    /// (see WardOfAvalon).
    /// </summary>
    public class Wellspring : ModBuff
    {
        public override string Texture => "Terraria/Images/Buff_" + BuffID.HeartLamp;

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = false;
            Main.buffNoSave[Type] = true;
        }

        // Runs for every player wearing the buff, so everyone sees it.
        public override void Update(Player player, ref int buffIndex)
        {
            if (Main.dedServ) return;

            // Two motes at a time orbit the body and drift upward, the opposite way round from each other (not the random cloud Transmutated makes).
            float turn = Main.GlobalTimeWrappedHourly * 5f + player.whoAmI;
            for (int i = 0; i < 2; i++)
            {
                if (!Main.rand.NextBool(2)) continue;

                float angle = turn + i * MathHelper.Pi;
                Vector2 offset = new Vector2((float)System.Math.Cos(angle) * 22f, (float)System.Math.Sin(angle) * 8f + Main.rand.NextFloat(-14f, 20f));
                Dust dust = Dust.NewDustPerfect(player.Center + offset, DustID.GoldFlame, new Vector2(0f, -Main.rand.NextFloat(0.6f, 1.6f)), 0, default, Main.rand.NextFloat(0.9f, 1.4f));
                dust.noGravity = true;
                dust.fadeIn = 0.8f;
            }

            if (Main.rand.NextBool(6))
            {
                Dust spark = Dust.NewDustDirect(player.position, player.width, player.height, DustID.WhiteTorch, 0f, -1.2f, 0, Color.White, 0.9f);
                spark.noGravity = true;
            }

            Lighting.AddLight(player.Center, 0.5f, 0.42f, 0.15f);
        }
    }
}
