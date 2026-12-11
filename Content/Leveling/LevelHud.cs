using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace CTG2.Content.Leveling;

/// <summary>A thin XP bar with the level number, near the bottom of the screen. Shown only while leveling is enabled.</summary>
public class LevelHud : ModSystem
{
    const int BarWidth = 260;
    const int BarHeight = 8;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index < 0) return;

        layers.Insert(index, new LegacyGameInterfaceLayer("CTG2: Level HUD", () =>
        {
            Draw(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.UI));
    }

    static void Draw(SpriteBatch spriteBatch)
    {
        if (!LevelingRules.Enabled || Main.gameMenu || Main.LocalPlayer == null) return;

        PlayerLevel level = Main.LocalPlayer.GetModPlayer<PlayerLevel>();
        bool maxed = level.Level >= LevelingRules.MaxLevel;
        int intoLevel = maxed ? LevelingRules.XpPerLevel : level.Xp % LevelingRules.XpPerLevel;
        float fraction = intoLevel / (float)LevelingRules.XpPerLevel;

        // One strip with the ability icons: the icons sit centred about 32 px above the bottom edge (see UIManager), so the XP bar runs
        // along the very bottom directly beneath them, with the level on its left and the XP count on its right.
        int x = Main.screenWidth / 2 - BarWidth / 2;
        int y = Main.screenHeight - BarHeight - 6;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        spriteBatch.Draw(pixel, new Rectangle(x - 2, y - 2, BarWidth + 4, BarHeight + 4), new Color(0, 0, 0, 170));
        spriteBatch.Draw(pixel, new Rectangle(x, y, (int)(BarWidth * fraction), BarHeight), new Color(110, 190, 255));

        var font = FontAssets.MouseText.Value;
        const float scale = 0.75f;
        string levelText = maxed ? $"Lv {level.Level} MAX" : $"Lv {level.Level}";
        Vector2 levelSize = font.MeasureString(levelText) * scale;
        Utils.DrawBorderString(spriteBatch, levelText, new Vector2(x - 8f - levelSize.X, y + BarHeight / 2f - levelSize.Y / 2f), Color.White, scale);

        if (!maxed)
        {
            string xpText = $"{intoLevel}/{LevelingRules.XpPerLevel}";
            Vector2 xpSize = font.MeasureString(xpText) * scale;
            Utils.DrawBorderString(spriteBatch, xpText, new Vector2(x + BarWidth + 8f, y + BarHeight / 2f - xpSize.Y / 2f), Color.White, scale);
        }
    }
}
