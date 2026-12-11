using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling;

/// <summary>
/// The offerings a player is carrying (taken from a mob's last hit, cashed in at an altar). Soulbound: lost on death. The server is the
/// only place the count changes; clients get it with <see cref="MessageType.SyncOfferings"/>.
/// </summary>
public class PlayerOfferings : ModPlayer
{
    public int Count { get; private set; }

    public void ServerAdd(int amount = 1)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || amount <= 0) return;

        Count += amount;
        Broadcast();
    }

    /// <summary>Takes one offering for cashing in; false if there is none.</summary>
    public bool ServerTake()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Count <= 0) return false;

        Count--;
        Broadcast();
        return true;
    }

    public void ServerClear()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Count == 0) return;

        Count = 0;
        Broadcast();
    }

    public void Broadcast(int toClient = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;

        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)MessageType.SyncOfferings);
        packet.Write((byte)Player.whoAmI);
        packet.Write((byte)System.Math.Min(Count, 255));
        packet.Send(toClient);
    }

    public void Receive(int count) => Count = count;

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource) => ServerClear();
}

/// <summary>A glowing orb above the head of every player carrying an offering (one per offering, up to five), so carriers can be hunted.</summary>
public class OfferingOrbLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        return LevelingRules.Enabled && !player.dead && !player.ghost && player.GetModPlayer<PlayerOfferings>().Count > 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        int count = System.Math.Min(5, player.GetModPlayer<PlayerOfferings>().Count);
        var pixel = TextureAssets.MagicPixel.Value;
        float pulse = 0.75f + 0.25f * (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 6f);
        var color = new Color(190, 110, 255) * pulse;

        float startX = -(count - 1) * 7f;
        for (int i = 0; i < count; i++)
        {
            Vector2 center = drawInfo.Position + new Vector2(player.width / 2f + startX + i * 14f, -20f) - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(pixel, center.Floor(), null, color, 0f, new Vector2(0.5f, 0.5f), new Vector2(8f, 8f), Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0));
        }
    }
}
