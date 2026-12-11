using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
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
            if (offerings.Count <= 0 || player.dead || player.ghost || xp == 0 || !Stationary(player)) { Stop(i); continue; }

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

    static bool Stationary(Player player) =>
        player.velocity.LengthSquared() < 0.01f && !player.controlLeft && !player.controlRight && !player.controlJump;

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

        MapZones zones = LevelingRules.Enabled ? BetaZones.For(GameInfo.mapName) : null;
        if (zones?.MidAltar == null || !zones.MidAltar.IsValid) return;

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

    /// <summary>A floating, bobbing diamond over the middle of the mid altar, flanked by two smaller ones; mirror-symmetrical.</summary>
    static void DrawFloatingMarker(SpriteBatch spriteBatch)
    {
        MapZones zones = LevelingRules.Enabled ? BetaZones.For(GameInfo.mapName) : null;
        if (zones?.MidAltar == null || !zones.MidAltar.IsValid) return;

        Rectangle area = zones.MidAltar.Pixels;
        float time = Main.GlobalTimeWrappedHourly;
        float bob = (float)Math.Sin(time * 2f) * 5f;
        Vector2 center = new Vector2(area.Center.X, area.Y - 28f + bob) - Main.screenPosition;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        var origin = new Vector2(0.5f, 0.5f);
        float pulse = 0.8f + 0.2f * (float)Math.Sin(time * 4f);

        void Diamond(Vector2 at, float size, Color color) =>
            spriteBatch.Draw(pixel, at.Floor(), null, color, MathHelper.PiOver4, origin, new Vector2(size, size), SpriteEffects.None, 0f);

        Diamond(center, 26f, new Color(190, 110, 255) * 0.35f * pulse);   // glow
        Diamond(center, 16f, new Color(190, 110, 255) * pulse);
        Diamond(center, 8f, new Color(235, 210, 255));
        foreach (float side in new[] { -1f, 1f })
        {
            Vector2 satellite = center + new Vector2(side * 30f, 4f - bob * 0.5f);
            Diamond(satellite, 8f, new Color(190, 110, 255) * pulse);
            Diamond(satellite, 4f, new Color(235, 210, 255));
        }
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (Main.gameMenu) return;

        DrawFloatingMarker(spriteBatch);
        if (!LevelingRules.Enabled || LocalProgress < 0f) return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 center = Main.LocalPlayer.Top - Main.screenPosition + new Vector2(0f, -36f);
        var bar = new Rectangle((int)center.X - 30, (int)center.Y, 60, 6);
        spriteBatch.Draw(pixel, new Rectangle(bar.X - 2, bar.Y - 2, bar.Width + 4, bar.Height + 4), new Color(0, 0, 0, 180));
        spriteBatch.Draw(pixel, new Rectangle(bar.X, bar.Y, (int)(bar.Width * LocalProgress), bar.Height), new Color(190, 110, 255));
    }
}
