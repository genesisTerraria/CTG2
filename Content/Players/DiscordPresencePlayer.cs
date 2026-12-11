using CTG2.Content.ServerSide;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Players;

public class DiscordPresencePlayer : ModPlayer
{
    // This file simply removes the player identity if they disconnect and are in a queue
    public override void PlayerDisconnect()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            // Before the identity is removed: the beta gamemode keeps their level for a rejoin.
            Player.GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().StashForRejoin();

            ModContent.GetInstance<NeatQueueTeamAssignmentSystem>()
                .UnregisterWhoAmI(Player.whoAmI);
        }
    }
}
