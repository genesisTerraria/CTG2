using Microsoft.Xna.Framework;
using Terraria;
using System.Collections.Generic;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using CTG2.Content.ClientSide;
using Terraria.Audio;
using Terraria.GameContent;
using Microsoft.Xna.Framework.Audio;
using Terraria.ModLoader;

namespace CTG2.Content.ServerSide;

public class Gem
{
    public bool IsHeld { get; set;}
    public int HeldBy {get; set;}
    public bool IsPickupPending {get; set;}
    public bool IsCaptured {get; set;}
    
    
    // X, Y Coords for the Top-Left Corner of Gem
    public Vector2 Position {get; private set;}
    public int Width {get;set;}
    public int Height {get;set;}
    private int team;
    public Rectangle GemHitbox {get; private set;}

    public Gem(Vector2 position, int team)
    {
        IsHeld = false;
        HeldBy = -1;
        IsCaptured = false;
        Position = position;
        Width = 6 * 16;
        Height = 9 * 16;
        GemHitbox = new Rectangle((int)Position.X, (int)Position.Y, Width, Height);
        this.team = team;

    }

    public void Reset()
    {
        IsHeld = false;
        IsCaptured = false;
        HeldBy = -1;
        IsPickupPending = false;
    }
    // Runs all Gem Logic - Check if Gem can be picked up/captured by any players
    public void Update(Gem otherGem, List<Player> otherTeam)
    {
        if (IsHeld)
        {
            //TryCapture(otherGem, Main.player[HeldBy]);
            //TryDrop(Main.player[HeldBy]);
        }
        else
        {
            //TryGetGem(otherTeam);
        }
    }
    
    private void TryGetGem(List<Player> otherTeam)
    {
        foreach (var ply in otherTeam)
        {
            if (!ply.active || ply.dead)
                continue;

            if (ply.Hitbox.Intersects(GemHitbox) && !IsHeld && !ply.ghost)
            {
                // IsHeld = true;
                // HeldBy = ply.whoAmI;
                // NetworkText pickUpText = NetworkText.FromLiteral($"{ply.name} has picked up the gem!");
                // Broadcast to everyone
                var mod = ModContent.GetInstance<CTG2>();
                ModPacket packet = mod.GetPacket();
                packet.Write((byte)MessageType.RequestAudio);
                packet.Write("CTG2/Content/ServerSide/GemPickup");
                packet.Send();
                // ChatHelper.BroadcastChatMessage(pickUpText, Color.Aqua);
                break;
            }
        }
    }
    
    private void TryCapture(Gem otherGem, Player carrier)
    {
        PlayerManager playerManager = carrier.GetModPlayer<PlayerManager>();

        if (!carrier.active || carrier.dead) //|| (playerManager.playerState != PlayerManager.PlayerState.Active) || (carrier.team != this.team)
            return;

        if (carrier.Hitbox.Intersects(otherGem.GemHitbox))
        {
            IsCaptured = true;
            IsHeld     = false;
            // Optionally trigger capture event
            NetworkText captureText = NetworkText.FromLiteral($"{carrier.name} has captured the gem!");
            // Broadcast to everyone
            ChatHelper.BroadcastChatMessage(captureText, Color.Aqua);

            // Play capture sound
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestAudio);
            packet.Write("CTG2/Content/ServerSide/GemCapture");
            packet.Send();

            if (carrier.team == 1)
            {
                int projectileIndex = Projectile.NewProjectile(
                    Entity.GetSource_NaturalSpawn(),
                    carrier.Center,
                    new Vector2(0f, -8f),
                    ProjectileID.RocketFireworkBlue,
                    0,
                    0f,
                    carrier.whoAmI
                );

                if (projectileIndex >= 0 && projectileIndex < Main.maxProjectiles)
                {
                    NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projectileIndex);
                }
            }
            else if (carrier.team == 3)
            {
                int projectileIndex = Projectile.NewProjectile(
                    Entity.GetSource_NaturalSpawn(),
                    carrier.Center,
                    new Vector2(0f, -8f),
                    ProjectileID.RocketFireworkRed,
                    0,
                    0f,
                    carrier.whoAmI
                );

                if (projectileIndex >= 0 && projectileIndex < Main.maxProjectiles)
                {
                    NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projectileIndex);
                }
            }
        }
    }

    private void TryDrop(Player gemHolder)
    {
         PlayerManager playerManager = gemHolder.GetModPlayer<PlayerManager>();
        if (gemHolder.dead) // || (playerManager.playerState != PlayerManager.PlayerState.Active) || (gemHolder.team != this.team)
        {
            // IsHeld = false;
            // NetworkText dropText = NetworkText.FromLiteral($"{gemHolder.name} has dropped the gem!");
            // Broadcast to everyone
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestAudio);
            packet.Write("CTG2/Content/ServerSide/GemDrop");
            packet.Send();
            // ChatHelper.BroadcastChatMessage(dropText, Color.Aqua);
        }
        // if (gemHolder.ghost == true)
        // {
        //     IsHeld = false;
        //     NetworkText dropText = NetworkText.FromLiteral($"{gemHolder.name} has dropped the gem!");
        //     // Broadcast to everyone
        //     ChatHelper.BroadcastChatMessage(dropText, Color.Aqua);
        // }
    }
}


// client-sided gem code
public class GemFunctionality : ModPlayer
{
    public override void PreUpdate()
    {
        var mod = ModContent.GetInstance<CTG2>();

        var redGem = ModContent.GetInstance<GameManager>().RedGem;
        var blueGem = ModContent.GetInstance<GameManager>().BlueGem;

        Player player = Main.LocalPlayer;
        PlayerManager playerManager = player.GetModPlayer<PlayerManager>();

        // In GemFunctionality.PreUpdate() — replace the pickup block:

        if (player.team == 3 && player.Hitbox.Intersects(redGem.GemHitbox) 
            && !redGem.IsHeld && !redGem.IsPickupPending   // <-- new flag
            && !global::CTG2.Content.Leveling.GemBarrier.IsUp(1) // the gem's barrier (beta gamemode) must be down
            && !player.dead && !player.ghost)
        {
            redGem.IsPickupPending = true; // prevent spamming requests

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestPickup);
            packet.Write(1);                  // gem ID
            packet.Write(player.whoAmI);
            packet.Send();
        }
        // In GemFunctionality.PreUpdate() — replace the pickup block:

        else if (player.team == 1 && player.Hitbox.Intersects(blueGem.GemHitbox) 
            && !blueGem.IsHeld && !blueGem.IsPickupPending   // <-- new flag
            && !global::CTG2.Content.Leveling.GemBarrier.IsUp(3)
            && !player.dead && !player.ghost)
        {
            blueGem.IsPickupPending = true; // prevent spamming requests

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestPickup);
            packet.Write(2);                  // gem ID
            packet.Write(player.whoAmI);
            packet.Send();
        }

        if (redGem.IsHeld && redGem.HeldBy == player.whoAmI && ((player.dead && player.team == 3) || player.ghost))
        {
            redGem.IsHeld = false;
            redGem.HeldBy = -1;
            redGem.IsPickupPending = false;

            ModPacket packetIsHeld = mod.GetPacket();
            packetIsHeld.Write((byte)MessageType.UpdateIsHeld);
            packetIsHeld.Write(1);
            packetIsHeld.Write(false);
            packetIsHeld.Send();

            ModPacket packetHeldBy = mod.GetPacket();
            packetHeldBy.Write((byte)MessageType.UpdateHeldBy);
            packetHeldBy.Write(1);
            packetHeldBy.Write(-1);
            packetHeldBy.Send();

            ModPacket packetText = mod.GetPacket();
            packetText.Write((byte)MessageType.RequestChatColored);
            packetText.Write($"{player.name} has dropped the red team's gem!");
            packetText.Write(Color.Red.PackedValue);
            packetText.Send();

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestAudioClientSide);
            packet.Write("CTG2/Content/ServerSide/GemDrop");
            packet.Send();
        }
        else if (blueGem.IsHeld && blueGem.HeldBy == player.whoAmI && ((player.dead && player.team == 1) || player.ghost))
        {
            blueGem.IsHeld = false;
            blueGem.HeldBy = -1;
            blueGem.IsPickupPending = false;
            Color blueColor = new Color(0, 119, 182);

            ModPacket packetIsHeld = mod.GetPacket();
            packetIsHeld.Write((byte)MessageType.UpdateIsHeld);
            packetIsHeld.Write(2);
            packetIsHeld.Write(false);
            packetIsHeld.Send();

            ModPacket packetHeldBy = mod.GetPacket();
            packetHeldBy.Write((byte)MessageType.UpdateHeldBy);
            packetHeldBy.Write(2);
            packetHeldBy.Write(-1);
            packetHeldBy.Send();

            ModPacket packetText = mod.GetPacket();
            packetText.Write((byte)MessageType.RequestChatColored);
            packetText.Write($"{player.name} has dropped the blue team's gem!");
            packetText.Write(blueColor.PackedValue);
            packetText.Send();

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestAudioClientSide);
            packet.Write("CTG2/Content/ServerSide/GemDrop");
            packet.Send();
        }

        if (player.team == 3 && player.Hitbox.Intersects(blueGem.GemHitbox) && redGem.HeldBy == player.whoAmI && player.active && !player.dead && !player.ghost && redGem.IsHeld) //red gem capture code
        {
            redGem.IsCaptured = true;
            redGem.IsHeld = false;
            redGem.HeldBy = -1;
            redGem.IsPickupPending = false;

            //need packets to update gem state from client->server side here

            ModPacket packetIsCaptured = mod.GetPacket();
            packetIsCaptured.Write((byte)MessageType.UpdateIsCaptured);
            packetIsCaptured.Write(1);
            packetIsCaptured.Write(true);
            packetIsCaptured.Send();

            ModPacket packetIsHeld = mod.GetPacket();
            packetIsHeld.Write((byte)MessageType.UpdateIsHeld);
            packetIsHeld.Write(1);
            packetIsHeld.Write(false);
            packetIsHeld.Send();

            ModPacket packetHeldBy = mod.GetPacket();
            packetHeldBy.Write((byte)MessageType.UpdateHeldBy);
            packetHeldBy.Write(1);
            packetHeldBy.Write(-1);
            packetHeldBy.Send();

            ModPacket packetCapture = mod.GetPacket();
            packetCapture.Write((byte)MessageType.RequestChatColored);
            packetCapture.Write($"{player.name} has captured the red team's gem!");
            packetCapture.Write(Color.Red.PackedValue);
            packetCapture.Send(); //send chat capture text

            ModPacket packetSound = mod.GetPacket();
            packetSound.Write((byte)MessageType.RequestAudio);
            packetSound.Write("CTG2/Content/ServerSide/GemCapture");
            packetSound.Send();

            if (player.team == 3)
            {
                int projectileIndex = Projectile.NewProjectile(
                    player.GetSource_FromThis(),
                    player.Center,
                    new Vector2(0f, -8f),
                    ProjectileID.RocketFireworkRed,
                    0,
                    0f,
                    player.whoAmI
                );
            }
        }
        else if (player.team == 1 && player.Hitbox.Intersects(redGem.GemHitbox) && blueGem.HeldBy == player.whoAmI && player.active && !player.dead && !player.ghost && blueGem.IsHeld) //red gem capture code
        {
            blueGem.IsCaptured = true;
            blueGem.IsHeld = false;
            blueGem.HeldBy = -1;
            blueGem.IsPickupPending = false;
            Color blueColor = new Color(0, 119, 182);

            //need packets to update gem state from client->server side here

            ModPacket packetIsCaptured = mod.GetPacket();
            packetIsCaptured.Write((byte)MessageType.UpdateIsCaptured);
            packetIsCaptured.Write(2);
            packetIsCaptured.Write(true);
            packetIsCaptured.Send();

            ModPacket packetIsHeld = mod.GetPacket();
            packetIsHeld.Write((byte)MessageType.UpdateIsHeld);
            packetIsHeld.Write(2);
            packetIsHeld.Write(false);
            packetIsHeld.Send();

            ModPacket packetHeldBy = mod.GetPacket();
            packetHeldBy.Write((byte)MessageType.UpdateHeldBy);
            packetHeldBy.Write(2);
            packetHeldBy.Write(-1);
            packetHeldBy.Send();

            ModPacket packetCapture = mod.GetPacket();
            packetCapture.Write((byte)MessageType.RequestChatColored);
            packetCapture.Write($"{player.name} has captured the blue team's gem!");
            packetCapture.Write(blueColor.PackedValue);
            packetCapture.Send(); //send chat capture text

            ModPacket packetSound = mod.GetPacket();
            packetSound.Write((byte)MessageType.RequestAudio);
            packetSound.Write("CTG2/Content/ServerSide/GemCapture");
            packetSound.Send();

            if (player.team == 1)
            {
                int projectileIndex = Projectile.NewProjectile(
                    player.GetSource_FromThis(),
                    player.Center,
                    new Vector2(0f, -8f),
                    ProjectileID.RocketFireworkBlue,
                    0,
                    0f,
                    player.whoAmI
                );
            }
        }
    }
}
