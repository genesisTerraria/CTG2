using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CTG2.Content.GameHooks;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.ServerSide;

public class NeatQueueTeamAssignmentSystem : ModSystem
{
    private const int TeamRed = 1;
    private const int TeamBlue = 3;

    private readonly Dictionary<int, DiscordIdentity> _discordIdentityByWhoAmI = new();
    private readonly Dictionary<string, int> _whoAmIByDiscordId = new();
    private readonly Dictionary<string, int> _teamIdByDiscordId = new();
    private readonly Dictionary<string, bool> _captainByDiscordId = new();
    private readonly Dictionary<string, QueueRosterEntry> _rosterByDiscordId = new();

    public bool PlayersReady { get; private set; }

    // NeatQueue identity of the current match, taken from the /neatqueue/teams payload
    // These fields are submitted in the payload (null when not sent)
    public string CurrentQueueName { get; private set; } = string.Empty;
    public int? CurrentMatchNumber { get; private set; }

    // Fingerprint of the current roster. Prevents a duplicate /neatqueue/teams call from
    // resetting PlayersReady or re-firing the arrival broadcast.
    private string _currentRosterFingerprint = string.Empty;

    public sealed class DiscordIdentity
    {
        public string DiscordId;
        public string Username;
        public int WhoAmI;
    }

    public sealed class NeatQueueAssignment
    {
        public string DiscordId;
        public string Name;
        public string Team;
        public int? TeamNum;
        public bool Captain;
    }

    public sealed class QueueRosterEntry
    {
        public string DiscordId;
        public string Username;
        public string Team;
        public int TeamId;
        public bool Captain;
    }

    public void RegisterDiscordIdentity(int whoAmI, string discordId, string username)
    {
        discordId = NormalizeDiscordId(discordId);

        if (string.IsNullOrEmpty(discordId))
        {
            Mod.Logger.Warn($"[NeatQueue] RegisterDiscordIdentity called with empty discordId for player {whoAmI}");
            return;
        }


        if (_discordIdentityByWhoAmI.TryGetValue(whoAmI, out DiscordIdentity previousIdentity)
            && previousIdentity.DiscordId != discordId
            && _whoAmIByDiscordId.TryGetValue(previousIdentity.DiscordId, out int mappedWhoAmI)
            && mappedWhoAmI == whoAmI)
        {
            _whoAmIByDiscordId.Remove(previousIdentity.DiscordId);
        }

        if (_whoAmIByDiscordId.TryGetValue(discordId, out int previousWhoAmI) && previousWhoAmI != whoAmI)
        {
            _discordIdentityByWhoAmI.Remove(previousWhoAmI);
        }

        var identity = new DiscordIdentity
        {
            DiscordId = discordId,
            Username = username ?? string.Empty,
            WhoAmI = whoAmI
        };

        _discordIdentityByWhoAmI[whoAmI] = identity;
        _whoAmIByDiscordId[discordId] = whoAmI;

        string terrariaName = whoAmI >= 0 && whoAmI < Main.player.Length
            ? Main.player[whoAmI].name
            : "(unknown)";
        Mod.Logger.Info($"[NeatQueue] Registered identity for player {whoAmI} ({terrariaName}) discord_id={discordId}");

        TryAssignByDiscordId(discordId);

        // Beta gamemode: a player coming back gets the level they had earlier in the match.
        if (whoAmI >= 0 && whoAmI < Main.maxPlayers)
            Main.player[whoAmI].GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().TryRestore();

        // The final queued player identifying may complete the roster here
        TryMarkPlayersReady();
    }

    public (int storedCount, int skippedCount) ReplaceAssignments(
        IEnumerable<NeatQueueAssignment> assignments,
        string rosterIdentity = null,
        string queueName = null,
        int? matchNumber = null)
    {
        // Materialize once so we can both fingerprint and iterate without re-enumerating a lazy source.
        var assignmentList = assignments?.ToList() ?? new List<NeatQueueAssignment>();

        // A roster only counts as new when its match identity or Discord ID set changes.
        // A duplicate /neatqueue/teams call for the same match keeps PlayersReady latched.
        string newFingerprint = BuildRosterFingerprint(assignmentList, rosterIdentity);
        bool isNewRoster = newFingerprint != _currentRosterFingerprint;

        if (isNewRoster)
        {
            _currentRosterFingerprint = newFingerprint;
            PlayersReady = false;
            CurrentQueueName = queueName?.Trim() ?? string.Empty;
            CurrentMatchNumber = matchNumber;
            Mod.Logger.Info("[NeatQueue] New roster detected; PlayersReady reset to false");
        }
        else
        {
            // Duplicate post for the same match: only fill in identity fields it provides.
            if (!string.IsNullOrWhiteSpace(queueName))
                CurrentQueueName = queueName.Trim();
            if (matchNumber.HasValue)
                CurrentMatchNumber = matchNumber;
        }

        _teamIdByDiscordId.Clear();
        _captainByDiscordId.Clear();
        _rosterByDiscordId.Clear();

        int stored = 0;
        int skipped = 0;
        int captainCount = 0;

        foreach (var assignment in assignmentList)
        {
            string discordId = NormalizeDiscordId(assignment?.DiscordId);
            if (string.IsNullOrEmpty(discordId))
            {
                Mod.Logger.Warn("[NeatQueue] Skipping assignment with empty discord_id");
                skipped++;
                continue;
            }

            int? teamId = ResolveTeamId(assignment.Team, assignment.TeamNum);
            if (teamId == null)
            {
                Mod.Logger.Warn($"[NeatQueue] Skipping assignment for discord_id={discordId}: unknown team='{assignment.Team}' team_num={assignment.TeamNum}");
                skipped++;
                continue;
            }

            _teamIdByDiscordId[discordId] = teamId.Value;
            _captainByDiscordId[discordId] = assignment.Captain;

            _rosterByDiscordId[discordId] = new QueueRosterEntry
            {
                DiscordId = discordId,
                Username = assignment.Name ?? string.Empty,
                Team = string.IsNullOrWhiteSpace(assignment.Team)
                    ? TeamIdToTeamName(teamId.Value)
                    : assignment.Team.Trim().ToLowerInvariant(),
                TeamId = teamId.Value,
                Captain = assignment.Captain
            };

            if (assignment.Captain)
                captainCount++;

            stored++;
        }

        Mod.Logger.Info($"[NeatQueue] Stored {stored} assignments ({captainCount} captains, skipped {skipped} invalid)");

        return (stored, skipped);
    }

    public void EvaluateRosterReadiness()
    {
        TryMarkPlayersReady();
    }

    public void RequestDiscordIdentityRefreshFromOnlinePlayers()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        foreach (Player player in Main.player)
        {
            if (player == null || !player.active)
                continue;

            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.RequestDiscordIdentityRefresh);
            packet.Send(toClient: player.whoAmI);
        }
    }

    public void ClearAssignments()
    {
        _teamIdByDiscordId.Clear();
        _captainByDiscordId.Clear();
        _rosterByDiscordId.Clear();
        PlayersReady = false;
        _currentRosterFingerprint = string.Empty;
        CurrentQueueName = string.Empty;
        CurrentMatchNumber = null;
        Mod.Logger.Info("[NeatQueue] Cleared assignment map");
    }

    // Full Discord identity (discord id + current username) for a player
    public bool TryGetDiscordIdentity(int whoAmI, out string discordId, out string username)
    {
        discordId = string.Empty;
        username = string.Empty;

        if (!IsPlayerCurrentlyOnline(whoAmI))
            return false;

        if (!_discordIdentityByWhoAmI.TryGetValue(whoAmI, out DiscordIdentity identity))
            return false;

        discordId = identity.DiscordId ?? string.Empty;
        username = identity.Username ?? string.Empty;
        return !string.IsNullOrWhiteSpace(discordId);
    }

    public bool TryGetDiscordUsername(int whoAmI, out string username)
    {
        username = string.Empty;

        if (!IsPlayerCurrentlyOnline(whoAmI))
            return false;

        if (!_discordIdentityByWhoAmI.TryGetValue(whoAmI, out DiscordIdentity identity))
            return false;

        username = identity.Username;
        return !string.IsNullOrWhiteSpace(username);
    }

    public bool TryGetCaptainStatus(int whoAmI, out bool isCaptain)
    {
        isCaptain = false;

        if (!IsPlayerCurrentlyOnline(whoAmI))
            return false;

        if (!_discordIdentityByWhoAmI.TryGetValue(whoAmI, out DiscordIdentity identity))
            return false;

        if (!_captainByDiscordId.TryGetValue(identity.DiscordId, out isCaptain))
            return false;

        return true;
    }

    public IReadOnlyList<int> GetOnlineCaptainWhoAmIs()
    {
        List<int> captains = new();

        foreach (var pair in _captainByDiscordId)
        {
            if (!pair.Value)
                continue;

            if (!_whoAmIByDiscordId.TryGetValue(pair.Key, out int whoAmI))
                continue;

            if (!IsPlayerCurrentlyOnline(whoAmI))
                continue;

            captains.Add(whoAmI);
        }

        return captains;
    }

    public bool TryAssignByDiscordId(string discordId)
    {
        discordId = NormalizeDiscordId(discordId);

        if (string.IsNullOrEmpty(discordId))
            return false;

        if (!_teamIdByDiscordId.TryGetValue(discordId, out int teamId))
            return false;

        if (!_whoAmIByDiscordId.TryGetValue(discordId, out int whoAmI))
        {
            Mod.Logger.Info($"[NeatQueue] Have assignment for discord_id={discordId} but no online player yet (will assign on connect)");
            return false;
        }

        if (!IsPlayerCurrentlyOnline(whoAmI))
        {
            Mod.Logger.Info($"[NeatQueue] Have assignment for discord_id={discordId} but no online player yet (will assign on connect)");
            return false;
        }

        ModContent.GetInstance<GameManager>().HandlePlayerTeamChange(whoAmI, teamId);

        string terrariaName = Main.player[whoAmI].name;
        string discordUsername = _discordIdentityByWhoAmI.TryGetValue(whoAmI, out var identity) ? identity.Username : "(unknown)";
        string teamName = teamId == TeamBlue ? "blue" : "red";
        Mod.Logger.Info($"[NeatQueue] Auto-assigned {terrariaName} / {discordUsername} / {discordId} to {teamName}");
        Console.WriteLine($"[NeatQueue] Player team changed by DISCORD IDENTITY: {terrariaName} / {discordUsername} / {discordId} to {teamName}");
        return true;
    }

    public int TryAssignAllOnline()
    {
        int assigned = 0;
        // Snapshot keys so the loop is safe if TryAssignByDiscordId mutates _whoAmIByDiscordId via stale-entry cleanup.
        var discordIds = new List<string>(_teamIdByDiscordId.Keys);
        foreach (var discordId in discordIds)
        {
            if (TryAssignByDiscordId(discordId))
                assigned++;
        }
        return assigned;
    }

    // Reassigns every online player to their roster team
    // Players not in the queue are set to white team
    public string SyncTeamsToRoster()
    {
        if (_teamIdByDiscordId.Count == 0)
            return "No active NeatQueue scrim roster is loaded.";

        var gameManager = ModContent.GetInstance<GameManager>();
        int onRoster = 0;
        int notOnRoster = 0;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.active)
                continue;

            int targetTeam = 0; // white unless the player maps to a roster entry
            if (_discordIdentityByWhoAmI.TryGetValue(i, out DiscordIdentity identity)
                && _teamIdByDiscordId.TryGetValue(identity.DiscordId, out int rosterTeam))
            {
                targetTeam = rosterTeam;
            }

            if (player.team != targetTeam)
            {
                gameManager.HandlePlayerTeamChange(i, targetTeam);
                Mod.Logger.Info($"[NeatQueue] /syncteams moved {player.name} to {TeamIdToTeamName(targetTeam)}");
            }

            if (targetTeam == 0)
                notOnRoster++;
            else
                onRoster++;
        }

        return $"Teams synced: {onRoster} player(s) on roster teams, {notOnRoster} not in roster (set to white).";
    }

    public int GetRosterCount()
    {
        return _rosterByDiscordId.Count;
    }

    public IReadOnlyList<QueueRosterEntry> GetMissingPlayers()
    {
        List<QueueRosterEntry> missing = new();

        foreach (var entry in _rosterByDiscordId.Values)
        {
            if (!IsDiscordIdOnline(entry.DiscordId))
                missing.Add(entry);
        }

        return missing;
    }

    // Builds report for the /missing command
    public string BuildMissingReport()
    {
        int rosterCount = GetRosterCount();
        if (rosterCount == 0)
            return "No active NeatQueue scrim roster is loaded.";

        IReadOnlyList<QueueRosterEntry> missing = GetMissingPlayers();
        if (missing.Count == 0)
            return $"All {rosterCount} queued players are in the world.";

        StringBuilder builder = new();
        builder.Append($"Missing {missing.Count}/{rosterCount} queued players:");

        foreach (QueueRosterEntry entry in missing)
        {
            string displayName = string.IsNullOrWhiteSpace(entry.Username) ? entry.DiscordId : entry.Username;
            builder.Append($"\n- {displayName} - {entry.Team}");
        }

        return builder.ToString();
    }

    private bool IsDiscordIdOnline(string discordId)
    {
        discordId = NormalizeDiscordId(discordId);

        if (string.IsNullOrEmpty(discordId))
            return false;

        if (!_whoAmIByDiscordId.TryGetValue(discordId, out int whoAmI))
            return false;

        return IsPlayerCurrentlyOnline(whoAmI);
    }

    public void UnregisterWhoAmI(int whoAmI)
    {
        if (_discordIdentityByWhoAmI.TryGetValue(whoAmI, out var identity))
        {
            _discordIdentityByWhoAmI.Remove(whoAmI);

            if (_whoAmIByDiscordId.TryGetValue(identity.DiscordId, out int mappedWhoAmI)
                && mappedWhoAmI == whoAmI)
            {
                _whoAmIByDiscordId.Remove(identity.DiscordId);
            }
        }
        // Intentionally does NOT touch PlayersReady: the readiness latch is sticky once set,
        // and before it fires a disconnect naturally drops this id from AreAllRosterPlayersCurrentlyOnline()
    }

    // true only when every Discord ID in the current roster is online at the same time
    private bool AreAllRosterPlayersCurrentlyOnline()
    {
        if (_rosterByDiscordId.Count == 0)
            return false;

        foreach (string discordId in _rosterByDiscordId.Keys)
        {
            if (!IsDiscordIdOnline(discordId))
                return false;
        }

        return true;
    }

    // once the whole roster is simultaneously present, PlayersReady stays true
    // (across later disconnects/rejoins) until the roster is cleared or genuinely replaced
    // This function is where the fullrosterjoined hook is called and matchstart commences
    private void TryMarkPlayersReady()
    {
        if (PlayersReady)
            return;

        if (!AreAllRosterPlayersCurrentlyOnline())
            return;

        PlayersReady = true;
        Hooks.OnFullRosterJoined();
    }

    private static bool IsPlayerCurrentlyOnline(int whoAmI)
    {
        return whoAmI >= 0
            && whoAmI < Main.player.Length
            && Main.player[whoAmI] != null
            && Main.player[whoAmI].active;
    }

    private static int? ResolveTeamId(string team, int? teamNum)
    {
        if (!string.IsNullOrWhiteSpace(team))
        {
            switch (team.Trim().ToLowerInvariant())
            {
                case "blue":
                    return TeamBlue;
                case "red":
                    return TeamRed;
            }
        }

        if (teamNum.HasValue)
        {
            switch (teamNum.Value)
            {
                case 0:
                    return TeamBlue;
                case 1:
                    return TeamRed;
            }
        }

        return null;
    }

    private static string TeamIdToTeamName(int teamId)
    {
        return teamId switch
        {
            TeamBlue => "blue",
            TeamRed => "red",
            0 => "white",
            _ => $"team {teamId}"
        };
    }

    // Stable fingerprint of the roster so duplicate API posts for the same match are ignored,
    // while a new match with the same players can still reset readiness.
    private static string BuildRosterFingerprint(
        IEnumerable<NeatQueueAssignment> assignments,
        string rosterIdentity)
    {
        string rosterPrefix = string.IsNullOrWhiteSpace(rosterIdentity)
            ? string.Empty
            : $"{rosterIdentity.Trim()}|";

        return rosterPrefix + string.Join("|",
            assignments
                .Where(a => a != null && !string.IsNullOrWhiteSpace(a.DiscordId))
                .Select(a => NormalizeDiscordId(a.DiscordId))
                .Where(id => !string.IsNullOrEmpty(id))
                .OrderBy(id => id, StringComparer.Ordinal));
    }

    private static string NormalizeDiscordId(string discordId)
    {
        return discordId?.Trim() ?? string.Empty;
    }
}
