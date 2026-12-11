using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using CTG2.Content.ServerSide;
using CTG2.Content.ClientSide;

namespace CTG2.Content.Leveling;

/// <summary>
/// Cashing in offerings. A carrier stands still within reach of an altar for 1.75 seconds to cash in one offering (then it starts on the
/// next). A team's base altar is its gem's home, usable by that team only and still usable while the gem is away; the mid altar is usable by
/// anyone and pays more. The server decides everything; the channeling player is sent the progress for the bar.
/// </summary>
public class AltarSystem : ModSystem
{
    const float BaseReachHalfWidth = 48f;
    const float BaseReachHeight = 80f;

    /// <summary>Client: cash-in progress 0..1 of the local player, or -1 when not channeling.</summary>
    public static float LocalProgress = -1f;

    /// <summary>Client: the server's progress packet. The bar then fills smoothly on its own between packets.</summary>
    public static void ReceiveProgress(int percent)
    {
        if (percent == 255) LocalProgress = -1f;
        else LocalProgress = LocalProgress < 0f ? percent / 100f : Math.Max(LocalProgress, percent / 100f);
    }

    readonly Dictionary<int, int> m_Channel = new(); // server: player index -> ticks stood

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        var manager = ModContent.GetInstance<GameManager>();
        bool active = LevelingRules.Enabled && manager.MatchStage == 2 && !manager.pause;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (!active || !player.active) { Stop(i); continue; }

            var offerings = player.GetModPlayer<PlayerOfferings>();
            int xp = XpAt(player, manager);
            if (offerings.Count <= 0 || player.dead || player.ghost || xp == 0) { Stop(i); continue; }

            m_Channel.TryGetValue(i, out int ticks);
            ticks++;
            if (ticks < LevelingRules.CashInTicks)
            {
                m_Channel[i] = ticks;
                if (ticks % 5 == 0) SendProgress(i, ticks * 100 / LevelingRules.CashInTicks);
                continue;
            }

            m_Channel.Remove(i);
            if (offerings.ServerTake()) player.GetModPlayer<PlayerLevel>().ServerAddXp(xp);
            SendProgress(i, 255);
        }
    }

    void Stop(int index)
    {
        if (m_Channel.Remove(index)) SendProgress(index, 255);
    }

    static void SendProgress(int index, int percent)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.AltarProgress);
            packet.Write((byte)percent);
            packet.Send(toClient: index);
        }
        else if (index == Main.myPlayer)
        {
            LocalProgress = percent == 255 ? -1f : percent / 100f;
        }
    }

    /// <summary>The XP one offering is worth where this player stands, or 0 when not at an altar they can use.</summary>
    static int XpAt(Player player, GameManager manager)
    {
        // Base altar: the player's own gem home (team 3 = blue, team 1 = red).
        Gem home = player.team == 3 ? manager.BlueGem : player.team == 1 ? manager.RedGem : null;
        if (home != null)
        {
            Vector2 center = home.Position + new Vector2(home.Width, home.Height) / 2f;
            var reach = new Rectangle((int)(center.X - BaseReachHalfWidth), (int)(center.Y - BaseReachHeight / 2f), (int)(BaseReachHalfWidth * 2), (int)BaseReachHeight);
            if (reach.Intersects(player.Hitbox)) return LevelingRules.BaseOfferingXp;
        }

        MapZones zones = BetaZones.For(manager.MapName);
        if (zones?.MidAltar != null && zones.MidAltar.IsValid && zones.MidAltar.Pixels.Intersects(player.Hitbox)) return LevelingRules.MidOfferingXp;

        return 0;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server) return;

        // Packets arrive every few ticks; in between the bar advances at the real rate so it moves smoothly.
        if (Main.netMode == NetmodeID.MultiplayerClient && LocalProgress >= 0f)
            LocalProgress = Math.Min(1f, LocalProgress + 1f / LevelingRules.CashInTicks);

        MapZones zones = LevelingRules.Enabled ? BetaZones.For(GameInfo.mapName) : null;
        if (zones?.MidAltar == null || !zones.MidAltar.IsValid) return;

        // Purple dust rises from both sides of the altar's centre line in mirrored pairs, so the marker is symmetrical.
        Rectangle area = ExposedAir(zones.MidAltar);
        if (Main.GameUpdateCount % 8 == 0)
        {
            float centerX = area.Center.X;
            float offset = Main.rand.NextFloat(0f, area.Width / 2f);
            float y = area.Y + Main.rand.NextFloat(0f, area.Height);
            foreach (float side in new[] { -1f, 1f })
            {
                Dust dust = Dust.NewDustPerfect(new Vector2(centerX + side * offset, y), DustID.PurpleTorch, new Vector2(0f, -1.2f), 100, default, 1.2f);
                dust.noGravity = true;
            }
        }
    }

    // Both the altar marker and the cash-in bar sit in the world, so they are drawn in the game-scale layer (which applies the camera
    // zoom); the old interface-layer drawing ignored the zoom and landed in the wrong place.
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index < 0) return;

        layers.Insert(index, new LegacyGameInterfaceLayer("CTG2: Altar Marker", () =>
        {
            if (!Main.gameMenu && LevelingRules.Enabled) DrawFloatingMarker(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.Game));

        layers.Insert(index, new LegacyGameInterfaceLayer("CTG2: Cash-in Bar", () =>
        {
            if (!Main.gameMenu && LevelingRules.Enabled) DrawCashInBar(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.UI));
    }

    /// <summary>
    /// The part of the altar rectangle that is open air: the block of full-width rows with no tile in them, counted up from the lowest such
    /// row (what a player standing at the altar can see). Falls back to the whole rectangle if there is none.
    /// </summary>
    static Rectangle ExposedAir(ZoneRect zone)
    {
        Rectangle tiles = zone.Tiles;
        bool RowIsAir(int y)
        {
            for (int x = tiles.Left; x < tiles.Right; x++)
            {
                if (!WorldGen.InWorld(x, y, 2) || Main.tile[x, y].HasTile) return false;
            }

            return true;
        }

        int bottom = tiles.Bottom - 1;
        while (bottom >= tiles.Top && !RowIsAir(bottom)) bottom--;
        if (bottom < tiles.Top) return zone.Pixels;

        int top = bottom;
        while (top - 1 >= tiles.Top && RowIsAir(top - 1)) top--;

        return new Rectangle(tiles.X * 16, top * 16, tiles.Width * 16, (bottom - top + 1) * 16);
    }

    /// <summary>
    /// Three floating diamonds (a big one flanked by two small) over the mid altar, a pulsing glow strip on top of the altar, and a fading
    /// beam of light joining them. Mirror-symmetrical about the altar's centre line.
    /// </summary>
    static void DrawFloatingMarker(SpriteBatch spriteBatch)
    {
        MapZones zones = BetaZones.For(GameInfo.mapName);
        if (zones?.MidAltar == null || !zones.MidAltar.IsValid) return;

        Rectangle area = ExposedAir(zones.MidAltar);
        float time = Main.GlobalTimeWrappedHourly;
        float bob = (float)Math.Sin(time * 2f) * 5f;
        float pulse = 0.8f + 0.2f * (float)Math.Sin(time * 4f);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        var violet = new Color(190, 110, 255);
        var pale = new Color(235, 210, 255);

        // Sizes are screen-pixel sizes whatever the pixel texture's own size is.
        void Fill(Vector2 topLeft, float width, float height, Color color) =>
            spriteBatch.Draw(pixel, topLeft.Floor(), null, color, 0f, Vector2.Zero, new Vector2(width / pixel.Width, height / pixel.Height), SpriteEffects.None, 0f);

        void Diamond(Vector2 at, float size, Color color) =>
            spriteBatch.Draw(pixel, at.Floor(), null, color, MathHelper.PiOver4, pixel.Size() / 2f, new Vector2(size / pixel.Width, size / pixel.Height), SpriteEffects.None, 0f);

        // The crystals hang in the middle of the open air; the glow strip lies along the bottom of it and the beam joins them.
        Vector2 center = new Vector2(area.Center.X, area.Center.Y + bob) - Main.screenPosition;
        float altarTop = area.Bottom - Main.screenPosition.Y;
        float centerX = area.Center.X - Main.screenPosition.X;

        // Glow strip across the top of the altar.
        Fill(new Vector2(area.X - Main.screenPosition.X, altarTop - 2f), area.Width, 3f, violet * 0.6f * pulse);
        Fill(new Vector2(area.X - Main.screenPosition.X + area.Width * 0.25f, altarTop - 4f), area.Width * 0.5f, 2f, pale * 0.5f * pulse);

        // Beam of light from the crystals down to the altar, fading as it goes.
        float beamTop = center.Y + 8f;
        int steps = Math.Max(1, (int)((altarTop - beamTop) / 2f));
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)steps;
            float width = MathHelper.Lerp(2f, 10f, t);
            Fill(new Vector2(centerX - width / 2f, beamTop + i * 2f), width, 2f, violet * (0.35f * (1f - t * 0.5f)) * pulse);
        }

        // The crystals.
        Diamond(center, 20f, violet * 0.35f * pulse);
        Diamond(center, 12f, violet * pulse);
        Diamond(center, 6f, pale);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector2 satellite = center + new Vector2(side * 30f, 4f - bob * 0.5f);
            Diamond(satellite, 6f, violet * pulse);
            Diamond(satellite, 3f, pale);
        }
    }

    /// <summary>The cash-in bar, drawn like the jetpack fuel bar (the same health-bar textures) but above the player's head.</summary>
    static void DrawCashInBar(SpriteBatch spriteBatch)
    {
        Player player = Main.LocalPlayer;
        if (LocalProgress < 0f || player == null || !player.active || player.dead) return;

        Texture2D front = TextureAssets.Hb1.Value;
        Texture2D back = TextureAssets.Hb2.Value;
        float scale = ClientSide.JetpackFuelBarSystem.BarScale; // the same size as the other bars

        Vector2 screenPos = player.Top.ToScreenPosition();
        float x = screenPos.X - front.Width / 2f * scale;
        float y = screenPos.Y - (front.Height * scale + 14f) * Main.GameZoomTarget;
        float progress = Math.Clamp(LocalProgress, 0f, 1f);

        spriteBatch.Draw(back, new Vector2(x, y), new Rectangle(0, 0, back.Width, back.Height), new Color(50, 30, 80, 170), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.Draw(front, new Vector2(x, y), new Rectangle(0, 0, (int)(front.Width * progress), front.Height), new Color(190, 110, 255, 230), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }
}
