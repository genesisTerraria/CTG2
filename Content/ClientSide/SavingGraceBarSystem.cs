using System.Collections.Generic;
using CTG2.Content.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace CTG2.Content.ClientSide;

/// <summary>
/// Bars under the local player for Saving Grace: the shield's health whenever the item is in the inventory, and below it
/// how much of the cooldown after lowering the shield has passed. Purely visual, reads <see cref="PaladinShieldPlayer"/>.
/// </summary>
[Autoload(Side = ModSide.Client)]
public class SavingGraceBarSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int index = layers.FindIndex(layer => layer.Name == "Player Bars: Bars Container");
        if (index == -1)
            index = layers.FindIndex(layer => layer.Name == "Vanilla: Interface Logic 2");
        if (index == -1)
            return;

        layers.Insert(index + 1, new LegacyGameInterfaceLayer("CTG2: Saving Grace Bars", DrawBars, InterfaceScaleType.UI));
    }

    private bool DrawBars()
    {
        if (Main.dedServ || Main.gameMenu)
            return true;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
            return true;

        var shield = player.GetModPlayer<PaladinShieldPlayer>();
        var verdict = player.GetModPlayer<VerdictPlayer>();
        int slot = 0;

        if (shield.HasItem())
        {
            float health = shield.HealthFraction;
            Color healthColor = shield.Up
                ? Color.Lerp(new Color(230, 80, 70, 220), new Color(255, 225, 120, 220), health)
                : Color.Lerp(new Color(200, 70, 60, 200), new Color(150, 200, 255, 200), health);
            DrawBar(player, slot++, health, new Color(40, 40, 60, 160), healthColor);

            if (shield.OnCooldown)
                DrawBar(player, slot++, shield.CooldownProgress, new Color(40, 40, 60, 160), new Color(255, 255, 255, 200));
        }

        // Spear hits stored toward the hammer: a third of the bar per hit, pulsing gold when the hammer is ready.
        if (verdict.HasItem())
        {
            Color fill = verdict.HammerReady
                ? new Color(255, 215, 90, 230) * (0.8f + 0.2f * (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 6f))
                : new Color(240, 190, 80, 200);
            DrawBar(player, slot++, verdict.HitProgress, new Color(60, 45, 20, 160), fill);
        }

        return true;
    }

    private static void DrawBar(Player player, int slot, float progress, Color background, Color fill)
    {
        Texture2D front = TextureAssets.Hb1.Value;
        Texture2D back = TextureAssets.Hb2.Value;

        Vector2 position = JetpackFuelBarSystem.BarTopLeft(player, slot, out float scale);

        Main.spriteBatch.Draw(back, position, new Rectangle(0, 0, back.Width, back.Height), background, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(front, position, new Rectangle(0, 0, (int)(front.Width * MathHelper.Clamp(progress, 0f, 1f)), front.Height), fill, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }
}
