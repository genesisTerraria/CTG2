using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ReLogic.Content;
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

        AdvanceCore();
        // The altar lights up its surroundings, blue on its left half and red on its right to match its colours.
        Vector2 lightCentre = zones.MidAltar.Pixels.Center.ToVector2();
        Lighting.AddLight(lightCentre + new Vector2(-14f, 0f), 0.25f, 0.4f, 0.85f);
        Lighting.AddLight(lightCentre + new Vector2(14f, 0f), 0.85f, 0.3f, 0.25f);

        // Purple dust rises from both sides of the altar's centre line in mirrored pairs, so the marker is symmetrical.
        Rectangle area = zones.MidAltar.Pixels;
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

    // The cash-in bar sits above the player in the world, so it is drawn in the game-scale layer (which applies the camera zoom).
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index < 0) return;

        layers.Insert(index, new LegacyGameInterfaceLayer("CTG2: Cash-in Bar", () =>
        {
            if (!Main.gameMenu && LevelingRules.Enabled) DrawCashInBar(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.UI));
    }

    /// <summary>The altar's picture is drawn right after the tiles, so it sits behind the players, NPCs and projectiles.</summary>
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu || !LevelingRules.Enabled) return;

        SpriteBatch spriteBatch = Main.spriteBatch;
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);
        DrawFloatingMarker(spriteBatch);
        spriteBatch.End();
    }

    // The altar's picture: 96 frames (64x64) stacked in a strip, two columns wide. The left column pulses; the right is the held-bright
    // version shown while the local player is cashing in. One loop is about 16 seconds (one frame every 10 ticks): the swirl laps every 32 frames and the light bars every 96.
    const int CoreFrames = 96;
    const int CoreSize = 64;
    const float CoreTicksPerFrame = 10f;      // about 6 frames a second: a chunky furniture-style animation, not a smooth one
    const int ArtTop = 2;                     // the rows of the 64x64 frame that actually hold the picture (the rest is empty margin)
    const int ArtBottom = 61;
    static float s_CorePhase;
    static Asset<Texture2D> s_CoreTexture;

    /// <summary>The local player's cash-in progress speeds the swirl up (and holds the bright version) while they are cashing in.</summary>
    static void AdvanceCore()
    {
        float speed = LocalProgress >= 0f ? 1f + 2f * Math.Clamp(LocalProgress, 0f, 1f) : 1f;
        s_CorePhase = (s_CorePhase + speed / CoreTicksPerFrame) % CoreFrames;
    }

    /// <summary>
    /// The mid altar's sprite: a crystal in a dark spiral with four light bars. It sits in the middle of the altar zone; when the zone says the altar is grounded it stands on the zone's bottom edge instead. It does not move.
    /// </summary>
    static void DrawFloatingMarker(SpriteBatch spriteBatch)
    {
        MapZones zones = BetaZones.For(GameInfo.mapName);
        if (zones?.MidAltar == null || !zones.MidAltar.IsValid) return;

        s_CoreTexture ??= ModContent.Request<Texture2D>("CTG2/Content/Leveling/AltarCore");
        if (!s_CoreTexture.IsLoaded) return;

        // The sprite stays where the zone is drawn on the map, with no search for open air: centred in the zone, or standing on its bottom edge
        // when the zone says the altar is grounded.
        Rectangle area = zones.MidAltar.Pixels;
        float frameTop = zones.AltarGrounded
            ? area.Bottom - ArtBottom
            : area.Center.Y - (ArtTop + ArtBottom) / 2f;

        Vector2 centre = new Vector2(area.Center.X, frameTop + CoreSize / 2f);
        var source = new Rectangle(LocalProgress >= 0f ? CoreSize : 0, (int)s_CorePhase % CoreFrames * CoreSize, CoreSize, CoreSize);
        // Not full brightness: mostly lit (so it still stands out as the objective) but very slightly dimmed and following the world's light.
        Color light = Color.Lerp(Lighting.GetColor((int)(centre.X / 16f), (int)(centre.Y / 16f)), Color.White, 0.75f);
        var tint = new Color((int)(light.R * 0.95f), (int)(light.G * 0.95f), (int)(light.B * 0.95f), 255);

        // Behind the blocks: the sprite is drawn after the tiles, so it is cut into tile-sized pieces and the pieces that lie over a solid
        // block are left out. Walls, platforms and open air are drawn over as usual.
        Vector2 world = centre - new Vector2(CoreSize / 2f);
        world = new Vector2((float)Math.Floor(world.X), (float)Math.Floor(world.Y));
        int firstX = (int)Math.Floor(world.X / 16f), lastX = (int)Math.Floor((world.X + CoreSize - 1) / 16f);
        int firstY = (int)Math.Floor(world.Y / 16f), lastY = (int)Math.Floor((world.Y + CoreSize - 1) / 16f);
        for (int ty = firstY; ty <= lastY; ty++)
        {
            for (int tx = firstX; tx <= lastX; tx++)
            {
                if (WorldGen.InWorld(tx, ty, 2) && IsSolidBlock(Main.tile[tx, ty])) continue;

                int left = (int)Math.Max(world.X, tx * 16), right = (int)Math.Min(world.X + CoreSize, tx * 16 + 16);
                int top = (int)Math.Max(world.Y, ty * 16), bottom = (int)Math.Min(world.Y + CoreSize, ty * 16 + 16);
                if (right <= left || bottom <= top) continue;

                var piece = new Rectangle(source.X + left - (int)world.X, source.Y + top - (int)world.Y, right - left, bottom - top);
                spriteBatch.Draw(s_CoreTexture.Value, new Vector2(left, top) - Main.screenPosition, piece, tint);
            }
        }
    }

    static bool IsSolidBlock(Tile tile) => tile.HasTile && !tile.IsActuated && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];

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
