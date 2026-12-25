using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using CTG2.Content.Classes;
using CTG2.Content.Items;
using CTG2.Content.Items.ModifiedWeps;

namespace CTG2.Content.ClientSide;

// Client-only charge indicator for the Rancor charge bow.
// Draws a PlayerBars-styled bar under the local player while they are charging.
// Purely visual: it reads the existing ChargedBowProjectile charge state and
// never touches charge logic, damage, shooting, or networking.
[Autoload(Side = ModSide.Client)]
public class ChargeBowBarSystem : ModSystem
{
    // Max charge value the bow caps at (see ChargedBowProjectile, charge is clamped to 40f everywhere).
    private const float MaxCharge = 40f;

    // PlayerBars-like defaults used when PlayerBars is not loaded / reflection fails.
    private const float DefaultScale = 1.2f;
    private const int DefaultOffset = 28;

    // Cached reflection handles into PlayerBars.UI.BarsContainer (resolved lazily, once).
    private static bool _reflectionInitialized;
    private static bool _playerBarsAvailable;
    private static PropertyInfo _scaleProp;
    private static PropertyInfo _offsetProp;
    private static PropertyInfo _showHealthProp;
    private static PropertyInfo _showManaProp;
    private static PropertyInfo _autoHideProp;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        // Prefer to sit right after the PlayerBars container so we stack beneath its bars.
        int index = layers.FindIndex(layer => layer.Name == "Player Bars: Bars Container");

        // Otherwise fall back to where PlayerBars itself inserts.
        if (index == -1)
            index = layers.FindIndex(layer => layer.Name == "Vanilla: Interface Logic 2");

        if (index == -1)
            return;

        layers.Insert(index + 1, new LegacyGameInterfaceLayer(
            "CTG2: Charge Bow Bar",
            DrawChargeBar,
            InterfaceScaleType.UI
        ));
    }

    private bool DrawChargeBar()
    {
        if (Main.dedServ || Main.gameMenu)
            return true;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
            return true;

        int row = 0;

        if (TryGetChargeBowProgress(player, out float progress) && progress > 0f)
        {
            // Subtle pulse on full charge, kept readable.
            DrawProgressBar(player, progress, row++, new Color(60, 40, 90, 160), new Color(170, 80, 230, 200), new Color(255, 220, 80, 220), 0f);
        }

        // Tiki Priest: the nature energy that powers the totem.
        TikiPlayer tiki = player.GetModPlayer<TikiPlayer>();
        if (tiki.IsTiki)
        {
            DrawProgressBar(player, tiki.Nature, row++, new Color(20, 60, 25, 160), new Color(70, 190, 80, 210), new Color(170, 255, 120, 230), TikiPlayer.TotemMinNature);
        }

        // Alchemist: the Space Splitter's cooldown fills up and the bar goes away once the splitter is ready again.
        if (player.HasItem(ModContent.ItemType<SpaceSplitter>()))
        {
            long since = (long)Main.GameUpdateCount - player.GetModPlayer<CooldownPlayer>().splitterLastUsedCounter;
            float ready = since / (float)CooldownPlayer.SplitterDelayTicks;
            if (ready < 1f)
                DrawProgressBar(player, Math.Max(0f, ready), row++, new Color(20, 45, 70, 160), new Color(90, 200, 255, 210), new Color(170, 235, 255, 230), 0f);
        }

        // Clown: how much float is left in the balloons
        var balloons = player.GetModPlayer<CarnivalBalloonPlayer>();
        if (balloons.Equipped && balloons.Charge < 1f)
            DrawProgressBar(player, balloons.Charge, row++, new Color(55, 20, 45, 160), new Color(235, 80, 150, 215), new Color(255, 180, 215, 235), 0f);

        // Clown: the next Glitter Bomb on its way
        var trinkets = player.GetModPlayer<CarnivalTrinketsPlayer>();
        if (trinkets.BombTicksLeft > 0)
            DrawProgressBar(player, trinkets.BombCharge, row++, new Color(55, 30, 10, 160), new Color(245, 140, 40, 215), new Color(255, 215, 130, 235), 0f);

        // Regeneration Mutant: stages stored in the Rotted Spine
        if (player.HasItem(ModContent.ItemType<RottedSpine>()))
        {
            int stages = player.GetModPlayer<RottedSpinePlayer>().Stages;
            if (stages > 0)
                DrawProgressBar(player, stages / (float)RottedSpinePlayer.MaxStages, row++, new Color(45, 10, 15, 170), new Color(215, 35, 45, 220), new Color(255, 160, 150, 235), 0f);
        }

        // Mutant: bar represents the proportion of damage that the flail will currently do
        if (player.HasItem(ModContent.ItemType<AmalgamatedHand>()))
        {
            var handPlayer = player.GetModPlayer<AmalgamatedHandPlayer>();
            float ready = (20f - handPlayer.DamagePenalty) / 20f;
            if (ready < 1f)
                DrawProgressBar(player, Math.Max(0f, ready), row++, new Color(20, 45, 70, 160), new Color(90, 200, 255, 210), new Color(170, 235, 255, 230), 0f);
        }

        return true;
    }

    // Draws one bar under the player, 'row' bars down, filled to 'progress' (0 to 1); a marker line shows at 'marker' when it is above 0.
    private static void DrawProgressBar(Player player, float progress, int row, Color backgroundColor, Color fillColor, Color fullColor, float marker)
    {
        Texture2D front = TextureAssets.Hb1.Value;
        Texture2D back = TextureAssets.Hb2.Value;

        var settings = GetBarsSettings();
        float scale = settings.scale;
        int offset = settings.offset;

        Vector2 screenPos = player.Center.ToScreenPosition();
        float x = screenPos.X - front.Width / 2f * scale;
        float y = screenPos.Y + offset * Main.GameZoomTarget;

        // Stack beneath whatever PlayerBars is actually drawing.
        if (settings.playerBars)
        {
            float healthPercent = player.statLifeMax2 > 0 ? player.statLife / (float)player.statLifeMax2 : 0f;
            float manaPercent = player.statManaMax2 > 0 ? player.statMana / (float)player.statManaMax2 : 0f;

            bool healthDraws = settings.showHealth
                && player.statLife > 0
                && (!settings.autoHide || healthPercent < 1f);

            bool manaDraws = settings.showMana
                && player.statLife > 0
                && (!settings.autoHide || manaPercent < 1f);

            // PlayerBars always reserves slot 1 for mana, even when health is hidden.
            int slotIndex = 0;
            if (healthDraws)
                slotIndex = 1;
            if (manaDraws)
                slotIndex = 2;

            y += slotIndex * (front.Height * scale + 1f);
        }

        y += row * (front.Height * scale + 1f);

        progress = Utils.Clamp(progress, 0f, 1f);
        Color color = fillColor;
        if (progress >= 1f)
        {
            float pulse = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 6f);
            color = fullColor * pulse;
        }

        Main.spriteBatch.Draw(
            back,
            new Vector2(x, y),
            new Rectangle(0, 0, back.Width, back.Height),
            backgroundColor,
            0f,
            Vector2.Zero,
            scale,
            SpriteEffects.None,
            0f
        );

        Main.spriteBatch.Draw(
            front,
            new Vector2(x, y),
            new Rectangle(0, 0, (int)(front.Width * progress), front.Height),
            color,
            0f,
            Vector2.Zero,
            scale,
            SpriteEffects.None,
            0f
        );

        if (marker > 0f && marker < 1f)
        {
            Main.spriteBatch.Draw(
                TextureAssets.MagicPixel.Value,
                new Vector2(x + front.Width * scale * marker, y),
                new Rectangle(0, 0, 1, 1),
                Color.White * 0.9f,
                0f,
                Vector2.Zero,
                new Vector2(2f, front.Height * scale),
                SpriteEffects.None,
                0f
            );
        }
    }

    // Reads the active ChargedBowProjectile owned by the player. Returns false when the
    // bow isn't being charged (no projectile, or already released/fired).
    private static bool TryGetChargeBowProgress(Player player, out float progress)
    {
        progress = 0f;

        int type = ModContent.ProjectileType<ChargedBowProjectile>();
        if (player.ownedProjectileCounts[type] <= 0)
            return false;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == player.whoAmI && p.ModProjectile is ChargedBowProjectile bow)
            {
                if (bow.GetReleased())
                    return false;

                progress = Utils.Clamp(bow.GetCharge() / MaxCharge, 0f, 1f);
                return true;
            }
        }

        return false;
    }

    private struct BarsSettings
    {
        public float scale;
        public int offset;
        public bool playerBars;
        public bool showHealth;
        public bool showMana;
        public bool autoHide;
    }

    private static BarsSettings GetBarsSettings()
    {
        BarsSettings result = new BarsSettings
        {
            scale = DefaultScale,
            offset = DefaultOffset,
            playerBars = false,
            showHealth = false,
            showMana = false,
            autoHide = false
        };

        if (!_reflectionInitialized)
            InitReflection();

        if (!_playerBarsAvailable)
            return result;

        try
        {
            result.scale = Convert.ToSingle(_scaleProp.GetValue(null));
            result.offset = Convert.ToInt32(_offsetProp.GetValue(null));
            result.showHealth = _showHealthProp != null && (bool)_showHealthProp.GetValue(null);
            result.showMana = _showManaProp != null && (bool)_showManaProp.GetValue(null);
            result.autoHide = _autoHideProp != null && (bool)_autoHideProp.GetValue(null);
            result.playerBars = true;
        }
        catch
        {
            // PlayerBars changed shape or threw; fall back to defaults and behave as if absent.
            result.scale = DefaultScale;
            result.offset = DefaultOffset;
            result.playerBars = false;
        }

        return result;
    }

    private static void InitReflection()
    {
        _reflectionInitialized = true;

        try
        {
            if (!ModLoader.TryGetMod("PlayerBars", out Mod playerBarsMod))
                return;

            Type type = playerBarsMod.GetType().Assembly.GetType("PlayerBars.UI.BarsContainer");
            if (type == null)
                return;

            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            _scaleProp = type.GetProperty("Scale", flags);
            _offsetProp = type.GetProperty("Offset", flags);
            _showHealthProp = type.GetProperty("ShowHealthBar", flags);
            _showManaProp = type.GetProperty("ShowManaBar", flags);
            _autoHideProp = type.GetProperty("AutoHideOnFull", flags);

            // Scale + Offset are the minimum needed to position correctly.
            if (_scaleProp != null && _offsetProp != null)
                _playerBarsAvailable = true;
        }
        catch
        {
            _playerBarsAvailable = false;
        }
    }
}
