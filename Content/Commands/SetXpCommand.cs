using CTG2.Content.Commands.Auth;
using CTG2.Content.Leveling;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace CTG2.Content.Commands
{
    /// <summary>Admin test command: sets your own XP so the level bonuses can be tried without fighting. Only works in the beta gamemode.</summary>
    public class SetXpCommand : ModCommand
    {
        public override CommandType Type => CommandType.World;
        public override string Command => "setxp";
        public override string Usage => "/setxp <0-19000>";
        public override string Description => "Sets your XP (1000 per level, 19000 for level 20). Admin only, beta gamemode only.";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (!caller.Player.GetModPlayer<AuthPlayer>().IsAdmin)
            {
                caller.Reply("You must be an admin to use this command.", Color.Red);
                return;
            }

            if (!LevelingRules.Enabled)
            {
                caller.Reply("Levels only exist in the beta gamemode. Use /gamemode beta first.", Color.Orange);
                return;
            }

            if (args.Length != 1 || !int.TryParse(args[0], out int xp))
            {
                caller.Reply(Usage, Color.Orange);
                return;
            }

            PlayerLevel level = caller.Player.GetModPlayer<PlayerLevel>();
            level.ServerSetXp(xp);
            caller.Reply($"XP set to {level.Xp}, level {level.Level}.", Color.Green);
        }
    }
}
