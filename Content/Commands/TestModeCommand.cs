using System.IO;
using CTG2.Content.Commands.Auth;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Commands
{
    /// <summary>
    /// Admin switch for things that only exist so abilities can be tried without a full match. While it is on:
    /// the Paladin's Avalon bolt homes on mobs instead of teammates, and Verdict builds its hammer from spear hits on mobs,
    /// and every ability cooldown is 1 second.
    /// More test behaviours can read <see cref="TestMode.Enabled"/> later.
    /// </summary>
    public class TestModeCommand : ModCommand
    {
        public override CommandType Type => CommandType.World;
        public override string Command => "testmode";
        public override string Usage => "/testmode";
        public override string Description => "Toggles test mode (Avalon homes on mobs, Verdict's hammer builds off mobs, Rotted Spine stages refill, 1s ability cooldowns). Admin only.";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (!caller.Player.GetModPlayer<AuthPlayer>().IsAdmin)
            {
                caller.Reply("You must be an admin to use this command.", Color.Red);
                return;
            }

            TestMode.Set(!TestMode.Enabled);
            caller.Reply(TestMode.Enabled ? "Test mode is ON." : "Test mode is OFF.", TestMode.Enabled ? Color.Green : Color.Orange);
        }
    }

    /// <summary>Whether test mode is on. The server decides; every client keeps a copy (sent when it changes and when someone joins).</summary>
    public class TestMode : ModSystem
    {
        public static bool Enabled { get; private set; }

        /// <summary>Turns test mode on or off. On the server (or in single player) this also tells every client.</summary>
        public static void Set(bool value)
        {
            Enabled = value;
            ModContent.GetInstance<global::CTG2.CTG2>().Logger.Info($"[TestMode] set to {value}");   // so the log shows when it flipped

            if (Main.netMode == NetmodeID.Server)
            {
                ModPacket packet = ModContent.GetInstance<global::CTG2.CTG2>().GetPacket();
                packet.Write((byte)MessageType.SyncTestMode);
                packet.Write(Enabled);
                packet.Send();
            }
        }

        /// <summary>Called when a client receives the server's setting.</summary>
        public static void Receive(BinaryReader reader) => Enabled = reader.ReadBoolean();

        public override void NetSend(BinaryWriter writer) => writer.Write(Enabled);

        public override void NetReceive(BinaryReader reader) => Enabled = reader.ReadBoolean();

        public override void OnWorldUnload() => Enabled = false;
    }
}
