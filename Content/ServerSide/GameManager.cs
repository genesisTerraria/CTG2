using System;
using Terraria;
using Terraria.ModLoader;
using CTG2.Content;
using Microsoft.Xna.Framework;
using Terraria.WorldBuilding;
using System.Collections;
using System.Collections.Generic;
using Terraria.ID;
using Terraria.Chat;
using Terraria.Localization;
using CTG2.Content.ClientSide;
using CTG2.Content.Buffs;
using CTG2.Content.GameHooks;
using Terraria.Enums;
using ClassesNamespace;
using PvPHubIntegration;
using CTG2.ScrimsData;

namespace CTG2.Content.ServerSide;

public class GameManager : ModSystem
{
    // True when 
    public bool IsGameActive { get; private set; }
    public bool HasRoundStarted { get; private set; }

    public int MatchTime { get; private set; }

    /// <summary>0 = inactive, 1 = class selection, 2 = game active.</summary>
    public int MatchStage => matchStage;
    public string MapName => mapName;

    public GameTeam BlueTeam { get; private set; }
    public GameTeam RedTeam { get; private set; }

    public int blueTeamSize = 0;
    public int redTeamSize = 0;

    private string blueGemCarrier = "At Base";
    private string redGemCarrier = "At Base";
    private string blueCarrierName = "";
    private string redCarrierName = "";

    bool hasStartedEarly = false;

    public Dictionary<int, GameTeam> intToTeam;

    public Gem BlueGem { get; set; }
    public Gem RedGem { get; set; }

    private bool blueWasHeld = false;
    private bool redWasHeld = false;

    int intPercentageBlue = 0;
    int intPercentageRed = 0;

    public Queue<MapTypes> mapQueue = new();

    public bool pause = false;
    public bool killonce = true;

    public int matchStartTime = 1800;

    public bool pubsConfig = false; // this is used at the start of every game
    public bool scrimsConfig = false; // same as pubs, but no auto-team assignment, late joining, or auto-game starting
    public bool rngConfig = false; // same as pubs, but different classes
    public bool betaConfig = false; // same as scrims (scrimsConfig is also true), plus levels and XP (see Content/Leveling)

    public bool isOvertime = false;

    public bool RealMatch { get; private set; }

    // AbilityID of the class each team is CANT pick (0 = no ban)
    // redTeamBannedClassID is set by the BLUE captain and applies to red players, and vice versa.
    public int redTeamBannedClassID = 0;
    public int blueTeamBannedClassID = 0;

    public GameMap Map { get; private set; }

    private string mapName = "";

    private int pauseTimer = 0;

    public int blueCaptures = 0;
    public int redCaptures = 0;
    public float blueFurthest = 0;
    public float redFurthest = 0;
    private int matchStage = 0;
    private int winner = 0;

    private bool endGameCalled = false;
    private bool resetEndGame = false;

    // Spectator tracking
    private Dictionary<int, bool> playerSpectatorStatus = new Dictionary<int, bool>();
    private Dictionary<int, int> spectatorOriginalTeams = new Dictionary<int, int>();
    private Vector2 spectatorSpawnPoint = new Vector2(1917 * 16, 411 * 16); // Center area for spectators

    // New game delay tracking
    public bool isWaitingForNewGame = false;
    private int newGameTimer = 0;
    private int blueGemFireworkTimer = 0;
    private int redGemFireworkTimer = 0;
    private const int FIREWORK_INTERVAL = 120;
    private int _currentMusicChoice = 0;


    public static void PreloadLava()
    {
        //hard coded coords for the right.wld if you are on the wrong wld it will spawn lava in wrong spot!!!
        int xMin = 13702 / 16;
        int yMin = 11719 / 16;
        int xMax = 19030 / 16;
        int yMax = 11814 / 16;

        for (int x = xMin; x <= xMax; x++)
        {
            for (int y = yMin; y <= yMax; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);

                if (!tile.HasTile)
                {
                    tile.LiquidAmount = 255;
                    tile.LiquidType = LiquidID.Lava;
                }
            }
        }

        const int chunk = 50;

        for (int x = xMin; x < xMax + chunk / 2; x += chunk)
        {
            for (int y = yMin; y < yMax + chunk / 2; y += chunk)
            {
                NetMessage.SendTileSquare(-1, x, y, chunk);
            }
        }
    }


    public override void OnWorldLoad()
    {
        Main.spawnTileX = 11152 / 16; // spawn coords for the world
        Main.spawnTileY = 4128 / 16;

        BlueGem = new Gem(new Vector2(CTG2.config.BlueGem[0], CTG2.config.BlueGem[1]), 3);
        RedGem = new Gem(new Vector2(CTG2.config.RedGem[0], CTG2.config.RedGem[1]), 1);

        BlueTeam = new GameTeam(new Vector2(CTG2.config.BlueSelect[0], CTG2.config.BlueSelect[1]), new Vector2(CTG2.config.BlueBase[0], CTG2.config.BlueBase[1]), 3);
        RedTeam = new GameTeam(new Vector2(CTG2.config.RedSelect[0], CTG2.config.RedSelect[1]), new Vector2(CTG2.config.RedBase[0], CTG2.config.RedBase[1]), 1);

        intToTeam = new Dictionary<int, GameTeam>
        {
            { 3, BlueTeam },
            { 1, RedTeam }
        };

        // map paste takes Tile coords. spawn point takes pixel coords.
        Map = new GameMap(CTG2.config.MapPaste[0], CTG2.config.MapPaste[1]);
        GameMap.PreloadAllMaps();
        IsGameActive = false;
        RealMatch = false;
        MatchTime = 0;
    }

    public void BroadcastClassBans()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
        packet.Write((byte)MessageType.SyncClassBans);
        packet.Write(redTeamBannedClassID);
        packet.Write(blueTeamBannedClassID);
        packet.Send();
    }

    public void ResetClassBans()
    {
        redTeamBannedClassID = 0;
        blueTeamBannedClassID = 0;
        BroadcastClassBans();
    }

    public void ResetGemStateForReplay()
    {
        BlueGem?.Reset();
        RedGem?.Reset();

        blueWasHeld = false;
        redWasHeld = false;

        intPercentageBlue = 0;
        intPercentageRed = 0;

        blueGemCarrier = "At Base";
        redGemCarrier = "At Base";
        blueCarrierName = "";
        redCarrierName = "";
    }

    public void RecordGemCapture(int playerIndex)
    {
        if (Main.netMode != NetmodeID.Server || !IsGameActive)
            return;

        if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
            return;

        Player player = Main.player[playerIndex];
        if (player == null || !player.active)
            return;

        player.GetModPlayer<PlayerManager>().gemCaptures++;
        StatsTracking.RecordGemCapture(player);
        player.GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().ServerAddGemHoldXp(global::CTG2.Content.Leveling.LevelingRules.GemCaptureXp);
    }

    public void RecordGemPickup(int playerIndex)
    {
        if (Main.netMode != NetmodeID.Server || !IsGameActive)
            return;

        if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
            return;

        Player player = Main.player[playerIndex];
        if (player == null || !player.active)
            return;

        player.GetModPlayer<PlayerManager>().gemPickups++;
        StatsTracking.RecordGemPickup(player);
    }

    public void StartGame(bool realMatch = true)
    {
        var mod = ModContent.GetInstance<CTG2>();

        isWaitingForNewGame = false;
        IsGameActive = true;
        RealMatch = realMatch;
        HasRoundStarted = false; // becomes true when class selection ends and gameplay begins
        hasStartedEarly = false;
        endGameCalled = false;
        MatchTime = 0;

        // A new match: everyone starts again at level 1 with no damage credit.
        global::CTG2.Content.Leveling.DamageCredit.Clear();
        global::CTG2.Content.Leveling.PlayerLevel.ClearSaved();
        for (int p = 0; p < Main.maxPlayers; p++)
        {
            if (Main.player[p] != null && Main.player[p].active)
                Main.player[p].GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().ServerReset();
        }

        if (scrimsConfig)
        {
            string matchTypeMessage = RealMatch
                ? "This match has been marked as real. Accumulative stats will be tracked."
                : "This game has been marked as practice. Accumulative stats won't be tracked.";
            ChatHelper.BroadcastChatMessage(
                NetworkText.FromLiteral(matchTypeMessage),
                RealMatch ? Color.LightGreen : Color.Orange);
        }
        
        ModPacket packetMatchTime = mod.GetPacket();
        packetMatchTime.Write((byte)MessageType.ServerGameUpdate);
        packetMatchTime.Write(MatchTime);
        packetMatchTime.Send();

        // Scrims get a 2 minute class selection grace period (instead of 30s) since the
        // bans may have affected the comps teams were planning to pick
        matchStartTime = scrimsConfig ? 7200 : 1800;

        ModPacket packetMatchStartTime = mod.GetPacket();
        packetMatchStartTime.Write((byte)MessageType.UpdateMatchStartTime);
        packetMatchStartTime.Write(matchStartTime);
        packetMatchStartTime.Send();

        if (pubsConfig)
        { 
            PubsConfig();
        }

        if (scrimsConfig)
        {
            ScrimsConfig();
        }

        if (rngConfig)
        {
            PubsConfig();
            RngConfig();
        }

        BlueGem.Reset();
        RedGem.Reset();
        bool isMapPicked = mapQueue.TryDequeue(out MapTypes result);

        blueGemCarrier = "At Base";
        ModPacket packetBlueGemCarrier = mod.GetPacket();
        packetBlueGemCarrier.Write((byte)MessageType.UpdateBlueGemCarrier);
        packetBlueGemCarrier.Write(blueGemCarrier);
        packetBlueGemCarrier.Write("");
        packetBlueGemCarrier.Send();

        redGemCarrier = "At Base";
        ModPacket packetRedGemCarrier = mod.GetPacket();
        packetRedGemCarrier.Write((byte)MessageType.UpdateRedGemCarrier);
        packetRedGemCarrier.Write(redGemCarrier);
        packetRedGemCarrier.Write("");
        packetRedGemCarrier.Send();

        BlueTeam.UpdateTeam();
        RedTeam.UpdateTeam();
        foreach (Player player in Main.player)
        {
            if (!player.active) continue;

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.ServerGameStart);
            packet.Send(toClient: player.whoAmI);

            ModPacket clearInvPacket = mod.GetPacket();
            clearInvPacket.Write((byte)MessageType.ClearInventory);
            clearInvPacket.Write(player.whoAmI);
            clearInvPacket.Send();

            if (player.team == 0)
            {
                SetPlayerSpectator(player.whoAmI, true);
                //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} is not on a team!"), Microsoft.Xna.Framework.Color.Olive);
                Console.WriteLine($"Auto-spectating player {player.name} (not on a team)");
                continue; // Use continue instead of return to handle all players
            }

            // Directly call startPlayerClassSelection instead of sending a packet

            startPlayerClassSelection(player.whoAmI, true);

        }

        GameMap.UseBetaMaps = betaConfig;   // the beta plays each map's -b version

        if (isMapPicked)
        {            
            PreloadLava();
            Map.LoadMap(result);
 
            mapName = result.ToString();

            ModPacket packetMapName = mod.GetPacket();
            packetMapName.Write((byte)MessageType.UpdateMapName);
            packetMapName.Write(mapName);
            packetMapName.Send();
        }
        else
        {
            //derive amount of maps from the enum rather than hardcoding
            var mapCount = Enum.GetValues(typeof(MapTypes)).Length;
            var randomMap = (MapTypes)CTG2.randomGenerator.Next(0, mapCount);

            PreloadLava();
            Map.LoadMap(randomMap);
            
            mapName = randomMap.ToString();

            ModPacket packetMapName = mod.GetPacket();
            packetMapName.Write((byte)MessageType.UpdateMapName);
            packetMapName.Write(mapName);
            packetMapName.Send();
        }

        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"Game has started! The map is {mapName}."), Color.Cyan);
    }

    // Pauses/Unpauses game
    public void PauseGame()
    {
        pause = true;

        var mod = ModContent.GetInstance<CTG2>();
        ModPacket pausedPacket = mod.GetPacket();
        pausedPacket.Write((byte)MessageType.UpdatePaused);
        pausedPacket.Write(pause);
        pausedPacket.Send();
    }
    public void UnpauseGame()
    {
        pause = false;

        var mod = ModContent.GetInstance<CTG2>();
        ModPacket pausedPacket = mod.GetPacket();
        pausedPacket.Write((byte)MessageType.UpdatePaused);
        pausedPacket.Write(pause);
        pausedPacket.Send();
    }

    public void changetimer(int timeinseconds)
    {
        timeinseconds = Math.Max(0, timeinseconds);
        int maxSeconds = Math.Max(0, (int.MaxValue - matchStartTime) / 60);
        timeinseconds = Math.Min(timeinseconds, maxSeconds);

        MatchTime = matchStartTime + timeinseconds * 60;

        var mod = ModContent.GetInstance<CTG2>();

        ModPacket packetMatchTime = mod.GetPacket();
        packetMatchTime.Write((byte)MessageType.RequestMatchTime);
        packetMatchTime.Write(MatchTime);
        packetMatchTime.Send();

        if (timeinseconds < 10 * 60 && isOvertime)
        {
            isOvertime = false;

            ModPacket packetOvertime = mod.GetPacket();
            packetOvertime.Write((byte)MessageType.UpdateOvertime);
            packetOvertime.Write(false);
            packetOvertime.Send();
        }
    }

    public void EndGame()
    {
        var mod = ModContent.GetInstance<CTG2>();

        Console.WriteLine("GameManager: Starting EndGame sequence");

        // Queue payload to be sent
        ScrimsDataTracker.CaptureAndQueueRound(this, winner);

        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"Game has ended!"), Color.Cyan);

        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"Gem captures: [c/0077B6:{blueCaptures}] v [c/FF0000:{redCaptures}]"), Color.Yellow);
        
        winner = 0;

        matchStage = 0;
        MatchTime = 0;
        intPercentageBlue = 0;
        intPercentageRed = 0;
        blueGemCarrier = "Waiting for new game...";
        redGemCarrier = "Waiting for new game...";
        isOvertime = false;
        mapName = "";
        blueTeamSize = 0;
        redTeamSize = 0;
        matchStartTime = 0;
        blueCaptures = 0;
        redCaptures = 0;
        blueFurthest = 0;
        redFurthest = 0;
        pause = false;
        blueCarrierName = "";
        redCarrierName = "";

        resetEndGame = true;
        endGameCalled = true;
        IsGameActive = false;
        RealMatch = false;
        HasRoundStarted = false;
        pause = false;

        // clear the bans from the current round
        ResetClassBans();

        // Reset gems
        BlueGem.Reset();
        RedGem.Reset();
        
        ModPacket packetIsCaptured = mod.GetPacket();
        packetIsCaptured.Write((byte)MessageType.UpdateIsCaptured);
        packetIsCaptured.Write(1);
        packetIsCaptured.Write(false);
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

        ModPacket packetIsCaptured2 = mod.GetPacket();
        packetIsCaptured2.Write((byte)MessageType.UpdateIsCaptured);
        packetIsCaptured2.Write(2);
        packetIsCaptured2.Write(false);
        packetIsCaptured2.Send();

        ModPacket packetIsHeld2 = mod.GetPacket();
        packetIsHeld2.Write((byte)MessageType.UpdateIsHeld);
        packetIsHeld2.Write(2);
        packetIsHeld2.Write(false);
        packetIsHeld2.Send();

        ModPacket packetHeldBy2 = mod.GetPacket();
        packetHeldBy2.Write((byte)MessageType.UpdateHeldBy);
        packetHeldBy2.Write(2);
        packetHeldBy2.Write(-1);
        packetHeldBy2.Send();

        Console.WriteLine("GameManager: Reset gems");

        ModPacket packet = mod.GetPacket();
        packet.Write((byte)MessageType.SyncGameInformation);
        packet.Write(matchStage);
        packet.Write(MatchTime);
        packet.Write(isOvertime);
        packet.Write(intPercentageBlue);
        packet.Write(intPercentageRed);
        packet.Write(blueGemCarrier);
        packet.Write(redGemCarrier);
        packet.Write(mapName);
        packet.Write(blueTeamSize);
        packet.Write(redTeamSize);
        packet.Write(matchStartTime);
        packet.Write(blueCaptures);
        packet.Write(redCaptures);
        packet.Write(blueFurthest);
        packet.Write(redFurthest);
        packet.Write(pause);
        packet.Write(blueCarrierName);
        packet.Write(redCarrierName);
        packet.Send();

        // Handle all active players
        foreach (Player player in Main.player)
        {
            if (!player.active) continue;

            Console.WriteLine($"GameManager: Processing player {player.whoAmI} ({player.name}) for game end");

            // Reset player state to None
            var playerManager = PlayerManager.GetPlayerManager(player.whoAmI);
            playerManager.playerState = PlayerManager.PlayerState.None;

            ModPacket statePacket = mod.GetPacket();
            statePacket.Write((byte)MessageType.UpdatePlayerState);
            statePacket.Write(player.whoAmI);
            statePacket.Write((byte)PlayerManager.PlayerState.None);
            statePacket.Send(toClient: player.whoAmI);

            player.respawnTimer = 0;

            ModPacket respawnPacket = mod.GetPacket();
            respawnPacket.Write((byte)MessageType.UpdateRespawnTime);
            respawnPacket.Write(player.whoAmI);
            respawnPacket.Write(player.respawnTimer);
            respawnPacket.Send();

            if (player.team == 1)
            {
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[c/FF0000:{player.name}]: {playerManager.kills} Kills, {playerManager.deaths} Deaths, {playerManager.damage} Damage, {playerManager.damageTaken} Damage Taken, {playerManager.gemPickups} Gem Pickups, {playerManager.gemCaptures} Gem Captures"), Color.Yellow);
            }
            else if (player.team == 3)
            {
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[c/0077B6:{player.name}]: {playerManager.kills} Kills, {playerManager.deaths} Deaths, {playerManager.damage} Damage, {playerManager.damageTaken} Damage Taken, {playerManager.gemPickups} Gem Pickups, {playerManager.gemCaptures} Gem Captures"), Color.Yellow);
            }

            playerManager.kills = 0;
            playerManager.deaths = 0;
            playerManager.lavaDeaths = 0;
            playerManager.damage = 0;
            playerManager.damageTaken = 0;
            playerManager.gemCaptures = 0;
            playerManager.gemPickups = 0;

            ModPacket kdrPacket = mod.GetPacket();
            kdrPacket.Write((byte)MessageType.UpdatePlayerKDR);
            kdrPacket.Write(player.whoAmI);
            kdrPacket.Write(0);
            kdrPacket.Write(0);
            kdrPacket.Write(0);
            kdrPacket.Send(toClient: player.whoAmI);

            // Clear any spectator status
            player.ghost = false;
            player.respawnTimer = 0;

            // Reset ability attributes
            player.GetModPlayer<Abilities>().cooldown = 0;
            player.GetModPlayer<Abilities>().cooldown2 = 0;
            player.GetModPlayer<Abilities>().cooldown3 = 0;
            player.GetModPlayer<Abilities>().class1UsedLuminite = true;
            player.GetModPlayer<Abilities>().class2PassiveCounter = 0;
            player.GetModPlayer<Abilities>().class2AbilityTimer = -1;
            player.GetModPlayer<Abilities>().class3SpawnTimer = -1;
            player.GetModPlayer<Abilities>().class3PendingSpawn = false;
            player.GetModPlayer<Abilities>().class4BuffTimer = 0;
            player.GetModPlayer<Abilities>().class4PendingBuffs = false;
            player.GetModPlayer<Abilities>().class5EndTimer = -1;
            player.GetModPlayer<Abilities>().class5PendingBuffs = false;
            player.GetModPlayer<Abilities>().class7HitCounter = 0;
            player.GetModPlayer<Abilities>().class7EndTimer = -1;
            player.GetModPlayer<Abilities>().class8HP = 0;
            player.GetModPlayer<Abilities>().psychicActive = false;
            player.GetModPlayer<Abilities>().class11EndTimer = -1;
            player.GetModPlayer<Abilities>().class12SwapTimer = -1;
            player.GetModPlayer<Abilities>().class12ClosestDist = 99999;
            player.GetModPlayer<Abilities>().class13EndTimer = -1;
            player.GetModPlayer<Abilities>().class15AbilityTimer = -1;
            player.GetModPlayer<Abilities>().mutantState = 1;
            player.GetModPlayer<Abilities>().class17EndTimer = -1;
            
            ModPacket abilityPacket = mod.GetPacket();
            abilityPacket.Write((byte)MessageType.SyncAbilityAttributes);
            abilityPacket.Write(player.whoAmI);
            abilityPacket.Write(0);
            abilityPacket.Write(0);
            abilityPacket.Write(0);
            abilityPacket.Write(true);
            abilityPacket.Write(0);
            abilityPacket.Write(-1);
            abilityPacket.Write(-1);
            abilityPacket.Write(false);
            abilityPacket.Write(0);
            abilityPacket.Write(false);
            abilityPacket.Write(-1);
            abilityPacket.Write(false);
            abilityPacket.Write(0);
            abilityPacket.Write(-1);
            abilityPacket.Write(0);
            abilityPacket.Write(false);
            abilityPacket.Write(-1);
            abilityPacket.Write(-1);
            abilityPacket.Write(99999);
            abilityPacket.Write(-1);
            abilityPacket.Write(-1);
            abilityPacket.Write(1);
            abilityPacket.Write(-1);
            abilityPacket.Send(toClient: player.whoAmI);

            // Reset classsystem attributes
            player.GetModPlayer<ClassSystem>().blockCounter = 1800;
            player.GetModPlayer<ClassSystem>().bombCounter = 0;
            player.GetModPlayer<ClassSystem>().fishCounter = 3600;
            player.GetModPlayer<ClassSystem>().bugCounter = 3600;

            ModPacket classSystemPacket = mod.GetPacket();
            classSystemPacket.Write((byte)MessageType.SyncClassSystemAttributes);
            classSystemPacket.Write(player.whoAmI);
            classSystemPacket.Write(1800);
            classSystemPacket.Write(0);
            classSystemPacket.Write(3600);
            classSystemPacket.Write(3600);
            classSystemPacket.Send(toClient: player.whoAmI);

            // Remove from spectator tracking if they were spectating
            if (playerSpectatorStatus.GetValueOrDefault(player.whoAmI, false))
            {
                ModPacket spectatorPacket = mod.GetPacket();
                spectatorPacket.Write((byte)MessageType.ServerSpectatorUpdate);
                spectatorPacket.Write(player.whoAmI);
                spectatorPacket.Write(false);
                spectatorPacket.Send(toClient: player.whoAmI);
            }

            // Teleport all players to spectator area
            // web first
            CTG2.WebPlayer(player.whoAmI, 60);

            //can write out bool for player winner in the future to only tp losers to top
            ModPacket teleportPacket = mod.GetPacket();
            teleportPacket.Write((byte)MessageType.ServerTeleport);
            teleportPacket.Write(player.whoAmI);
            teleportPacket.Write((int)11152);
            teleportPacket.Write((int)4128);
            teleportPacket.Send(toClient: player.whoAmI);

            // Clear inventory and reset player stats
            player.statLife = player.statLifeMax;
            player.statMana = player.statManaMax;

            // Clear all player inventory and equipment
            //ClearPlayerInventory(player);
            ModPacket clearInvPacket = mod.GetPacket();
            clearInvPacket.Write((byte)MessageType.ClearInventory);
            clearInvPacket.Write(player.whoAmI);
            clearInvPacket.Send();

            ModPacket mobilityPacket = mod.GetPacket();
            mobilityPacket.Write((byte)MessageType.GiveLobbyMobility);
            mobilityPacket.Write(player.whoAmI);
            mobilityPacket.Send();

            Console.WriteLine($"GameManager: Reset player {player.whoAmI} state and teleported to spectator area");
        }

        // Clear all tracking dictionaries
        playerSpectatorStatus.Clear();
        spectatorOriginalTeams.Clear();

        // Update team lists
        BlueTeam.UpdateTeam();
        RedTeam.UpdateTeam();

        Console.WriteLine("GameManager: Cleared all spectator tracking and updated teams");

        // Send ServerGameEnd packet to all clients
        ModPacket endPacket = mod.GetPacket();
        endPacket.Write((byte)MessageType.ServerGameEnd);
        endPacket.Send();

        // Broadcast game end message
        //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[GAME] Game has ended! New game starting in 15 seconds..."), Microsoft.Xna.Framework.Color.Yellow);

        Console.WriteLine("GameManager: EndGame sequence completed");
        ClearFloatingItems();

        // Start the 15-second timer for new game
        isWaitingForNewGame = true;
        if (pubsConfig)
            newGameTimer = 15 * 60; // 15 seconds * 60 ticks per second

        // Scrims are best of 3 — start the next round's ban phase right away
        if (scrimsConfig)
            Hooks.StartScrimsGame();
    }

    // Runs every frame while game running. Runs all gem checks, draws timer and gem status.
    public void UpdateGame()
    {
        if (pause)
        {
            return;
        }
        // force set team/pvp
        BlueTeam.EnforceTeam();
        RedTeam.EnforceTeam();

        var mod = ModContent.GetInstance<CTG2>();

        // Additional PvP enforcement
        //EnsureAllPlayersHavePvP();

        if (MatchTime == matchStartTime)
        {
            // this code will handle class selection and stuff
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"The match is starting!"), Color.Cyan);

            BlueTeam.SendToBase();
            RedTeam.SendToBase();
        }
        // Increase match duration by 1 tick
        MatchTime++;

        if (MatchTime >= matchStartTime)
        {
            // Updates holding/capturing status of both gems.
            BlueGem.Update(RedGem, RedTeam.Players);
            RedGem.Update(BlueGem, BlueTeam.Players);

            // Beta gamemode: XP for carrying a gem, 10 per second (1 XP every 6 ticks; see LevelingRules.GemHoldXpPerSecond).
            if (global::CTG2.Content.Leveling.LevelingRules.Enabled && MatchTime % 6 == 0)
            {
                foreach (Gem gem in new[] { BlueGem, RedGem })
                {
                    if (gem.IsHeld && gem.HeldBy >= 0 && gem.HeldBy < Main.maxPlayers && Main.player[gem.HeldBy].active)
                        Main.player[gem.HeldBy].GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().ServerAddGemHoldXp(1);
                }
            }

            // fire works test?

            if (BlueGem.IsHeld)
            {
                blueGemFireworkTimer++;

                if (blueGemFireworkTimer >= FIREWORK_INTERVAL)
                {
                    blueGemFireworkTimer = 0;
                    var holder = Main.player[BlueGem.HeldBy];

                    int projectileIndex = Projectile.NewProjectile(
                        Entity.GetSource_NaturalSpawn(),
                        holder.Center,
                        new Vector2(0f, -8f),
                        ProjectileID.RocketFireworkBlue,
                        0,
                        0f,
                        Main.myPlayer
                    );

                    if (projectileIndex >= 0 && projectileIndex < Main.maxProjectiles)
                    {
                        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projectileIndex);
                    }
                }
            }
            else
            {
                blueGemFireworkTimer = 0;
            }

            if (RedGem.IsHeld)
            {
                redGemFireworkTimer++;

                if (redGemFireworkTimer >= FIREWORK_INTERVAL)
                {
                    redGemFireworkTimer = 0;
                    var holder = Main.player[RedGem.HeldBy];

                    int projectileIndex = Projectile.NewProjectile(
                        Entity.GetSource_NaturalSpawn(),
                        holder.Center,
                        new Vector2(0f, -8f),
                        ProjectileID.RocketFireworkRed,
                        0,
                        0f,
                        Main.myPlayer
                    );

                    if (projectileIndex >= 0 && projectileIndex < Main.maxProjectiles)
                    {
                        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projectileIndex);
                    }
                }
            }
            else
            {
                redGemFireworkTimer = 0; // Reset
            }
        }
        else
        {
            bool endEarly = true;
            foreach (Player plyr in Main.player)
            {
                if ((plyr.team == 1 || plyr.team == 3) && plyr.active && !PlayerManager.GetPlayerManager(plyr.whoAmI).pickedClass)
                    endEarly = false;
            }

            // Only trigger the early start if more than the 5s buffer remains on the countdown
            if (endEarly && !hasStartedEarly && MatchTime < matchStartTime - 300)
            {
                var modCTG = ModContent.GetInstance<CTG2>();
                
                foreach (Player pp in Main.player)
                {
                    if ((pp.team == 1 || pp.team == 3) && pp.active)
                    {
                        PlayerManager.GetPlayerManager(pp.whoAmI).classSelectionTimer = 300;
                        ModPacket selPacket = modCTG.GetPacket();
                        selPacket.Write((byte)MessageType.SetClassSelectionTime);
                        selPacket.Write(pp.whoAmI);
                        selPacket.Write((double) 300.0); // class selection time
                        selPacket.Send(toClient: pp.whoAmI);
                    }
                }

                hasStartedEarly = true;
                matchStartTime = MatchTime + 300;

                ModPacket packetMatchStartTime = mod.GetPacket();
                packetMatchStartTime.Write((byte)MessageType.UpdateMatchStartTime);
                packetMatchStartTime.Write(MatchTime + 300);
                packetMatchStartTime.Send();

                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"All players have selected classes. Starting the game in 5 seconds!"), Color.Cyan);
            }
        }

        // Send updated GameInfo to clients every 6 ticks (every 0.1s)

        ModPacket packetMatchTime = mod.GetPacket();
        packetMatchTime.Write((byte)MessageType.RequestMatchTime);
        packetMatchTime.Write((int)MatchTime);
        packetMatchTime.Send();

        blueTeamSize = 0;
        redTeamSize = 0;

        if (MatchTime % 6 == 0)
        {
            foreach (Player p in Main.player)
            {
                if (p.team == 1) redTeamSize++;
                else if (p.team == 3) blueTeamSize++;
            }

            ModPacket packetRedTeamSize = mod.GetPacket();
            packetRedTeamSize.Write((byte)MessageType.UpdateRedTeamSize);
            packetRedTeamSize.Write(redTeamSize);
            packetRedTeamSize.Send();

            ModPacket packetBlueTeamSize = mod.GetPacket();
            packetBlueTeamSize.Write((byte)MessageType.UpdateBlueTeamSize);
            packetBlueTeamSize.Write(blueTeamSize);
            packetBlueTeamSize.Send();
        }

        // Determine match stage based on game state
        if (MatchTime < matchStartTime && (matchStage == 0 || matchStage == 3))
        {
            matchStage = 1; // Class Selection phase
            ModPacket packetMatchStage = mod.GetPacket();
            packetMatchStage.Write((byte)MessageType.UpdateMatchStage);
            packetMatchStage.Write(matchStage);
            packetMatchStage.Send();
        }
        else if (MatchTime >= matchStartTime && matchStage == 1)
        {
            matchStage = 2; // Active Gameplay phase
            HasRoundStarted = true; // class selection is over; this round now counts as played
            ModPacket packetMatchStage = mod.GetPacket();
            packetMatchStage.Write((byte)MessageType.UpdateMatchStage);
            packetMatchStage.Write(matchStage);
            packetMatchStage.Send();
        }

        //packet.Write(isOvertime);
        //packet.Write(isOvertime ? overtimeTimer : 0);

        // Blue and red Gem X positions
        var distBetweenGems = Math.Abs(RedGem.Position.X - BlueGem.Position.X);
        if (BlueGem.IsHeld && MatchTime % 6 == 0)
        {
            // send % of the way the gem is to enemy base as an integer
            var distFromGem = Main.player[BlueGem.HeldBy].position.X - BlueGem.Position.X;
            intPercentageBlue = (int)Math.Round(distFromGem / distBetweenGems * 100);
            intPercentageBlue = Math.Clamp(intPercentageBlue, 0, 100);
            float floatPercentage = (float)Math.Round(Math.Clamp(distFromGem / distBetweenGems * 100, 0f, 100f), 2);
            if (floatPercentage > redFurthest)
            {
                redFurthest = floatPercentage;

                ModPacket packetRedFurthest = mod.GetPacket();
                packetRedFurthest.Write((byte)MessageType.UpdateRedFurthest);
                packetRedFurthest.Write(redFurthest);
                packetRedFurthest.Send();
            }
            ModPacket packetBlueGemX = mod.GetPacket();
            packetBlueGemX.Write((byte)MessageType.UpdateBlueGemX);
            packetBlueGemX.Write(intPercentageBlue);
            packetBlueGemX.Send();

            blueGemCarrier = $"{Main.player[BlueGem.HeldBy].name}: [c/00FFFF:{Main.player[BlueGem.HeldBy].statLife}/{Main.player[BlueGem.HeldBy].statLifeMax2}]";
            ModPacket packetBlueGemCarrier = mod.GetPacket();
            packetBlueGemCarrier.Write((byte)MessageType.UpdateBlueGemCarrier);
            packetBlueGemCarrier.Write(blueGemCarrier);
            packetBlueGemCarrier.Write(Main.player[BlueGem.HeldBy].name);
            packetBlueGemCarrier.Send();
        }
        else if (!BlueGem.IsHeld && blueWasHeld)
        {
            ModPacket packetBlueGemX = mod.GetPacket();
            packetBlueGemX.Write((byte)MessageType.UpdateBlueGemX);
            packetBlueGemX.Write(0);
            packetBlueGemX.Send();
        }

        if (RedGem.IsHeld && MatchTime % 6 == 0)
        {
            // send % of the way the gem is to enemy base as an integer
            // dist from gem is negative for red
            var distFromGem = -(Main.player[RedGem.HeldBy].position.X - RedGem.Position.X);
            intPercentageRed = (int)Math.Round(distFromGem / distBetweenGems * 100);
            intPercentageRed = Math.Clamp(intPercentageRed, 0, 100);
            float floatPercentage = (float)Math.Round(Math.Clamp(distFromGem / distBetweenGems * 100, 0f, 100f), 2);
            if (floatPercentage > blueFurthest)
            {
                blueFurthest = floatPercentage;

                ModPacket packetBlueFurthest = mod.GetPacket();
                packetBlueFurthest.Write((byte)MessageType.UpdateBlueFurthest);
                packetBlueFurthest.Write(blueFurthest);
                packetBlueFurthest.Send();
            }
            ModPacket packetRedGemX = mod.GetPacket();
            packetRedGemX.Write((byte)MessageType.UpdateRedGemX);
            packetRedGemX.Write(intPercentageRed);
            packetRedGemX.Send();

            redGemCarrier = $"{Main.player[RedGem.HeldBy].name}: [c/00FFFF:{Main.player[RedGem.HeldBy].statLife}/{Main.player[RedGem.HeldBy].statLifeMax2}]";
            ModPacket packetRedGemCarrier = mod.GetPacket();
            packetRedGemCarrier.Write((byte)MessageType.UpdateRedGemCarrier);
            packetRedGemCarrier.Write(redGemCarrier);
            packetRedGemCarrier.Write(Main.player[RedGem.HeldBy].name);
            packetRedGemCarrier.Send();
        }
        else if (!RedGem.IsHeld && redWasHeld)
        {
            ModPacket packetRedGemX = mod.GetPacket();
            packetRedGemX.Write((byte)MessageType.UpdateRedGemX);
            packetRedGemX.Write(0);
            packetRedGemX.Send();
        }

        // Blue and red gem holders
        if (!BlueGem.IsHeld && blueWasHeld)
        {
            blueGemCarrier = "At Base";
            ModPacket packetBlueGemCarrier = mod.GetPacket();
            packetBlueGemCarrier.Write((byte)MessageType.UpdateBlueGemCarrier);
            packetBlueGemCarrier.Write(blueGemCarrier);
            packetBlueGemCarrier.Write("");
            packetBlueGemCarrier.Send();
        }
        blueWasHeld = BlueGem.IsHeld;

        if (!RedGem.IsHeld && redWasHeld)
        {
            redGemCarrier = "At Base";
            ModPacket packetRedGemCarrier = mod.GetPacket();
            packetRedGemCarrier.Write((byte)MessageType.UpdateRedGemCarrier);
            packetRedGemCarrier.Write(redGemCarrier);
            packetRedGemCarrier.Write("");
            packetRedGemCarrier.Send();
        }
        redWasHeld = RedGem.IsHeld;

        //packet.Write(blueFurthest);
        //packet.Write(redFurthest);

        if (BlueGem.IsCaptured && !endGameCalled)
        {
            Console.WriteLine("Blue gem captured by {0}!", blueGemCarrier);

            redCaptures++;

            ModPacket packetRedCaptures = mod.GetPacket();
            packetRedCaptures.Write((byte)MessageType.UpdateRedCaptures);
            packetRedCaptures.Write(redCaptures);
            packetRedCaptures.Send();

            BlueGem.Reset();
        }

        else if (RedGem.IsCaptured && !endGameCalled)
        {
            Console.WriteLine("Red gem captured by {0}!", redGemCarrier);

            blueCaptures++;

            ModPacket packetBlueCaptures = mod.GetPacket();
            packetBlueCaptures.Write((byte)MessageType.UpdateBlueCaptures);
            packetBlueCaptures.Write(blueCaptures);
            packetBlueCaptures.Send();

            RedGem.Reset();
        }

        bool blueWin = blueCaptures - redCaptures > 1 || (!BlueGem.IsHeld && blueCaptures > redCaptures);
        bool redWin = redCaptures - blueCaptures > 1 || (!RedGem.IsHeld && redCaptures > blueCaptures);

        if (isOvertime && blueWin)
        {
            winner = 1;
            EndGame();
            return;
        }
        else if (isOvertime && redWin)
        {
            winner = 2;
            EndGame();
            return;
        }

        if (!isOvertime && MatchTime >= 60 * 60 * 10 + matchStartTime)
        {
            isOvertime = true;

            if (blueWin)
            {
                winner = 1;
                EndGame();
                return;
            }
            else if (redWin)
            {
                winner = 2;
                EndGame();
                return;
            }
            else
            {
                GameInfo.overtime = true;
                
                ModPacket packetOvertime = mod.GetPacket();
                packetOvertime.Write((byte)MessageType.UpdateOvertime);
                packetOvertime.Write(true);
                packetOvertime.Send();

                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral("[GAME] Overtime has started! The game will end when a team has more captures and their gem is not possessed."), Color.Cyan);
            }
        }

        // Kill all mobs during class selection
        if (GameInfo.matchStage == 1 && killonce == true)
        {
            if (killonce)
            {
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];

                    if (!npc.active)
                        continue;

                    npc.active = false;

                }

                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    Projectile proj = Main.projectile[i];

                    if (!proj.active)
                        continue;

                    proj.active = false;
                }

                killonce = false;
            }
        }
        if (GameInfo.matchStage == 2 && killonce == false)
        {
            killonce = true;
        }
    }

    public void queueMap(MapTypes mapType)
    { // idk what to do here i have a Queue<MapType> here
        mapQueue.Enqueue(mapType);
    }

    public void clearMapQueue()
    {
        mapQueue.Clear();
    }

    public bool IsPlayerSpectator(int playerIndex)
    {
        return playerSpectatorStatus.GetValueOrDefault(playerIndex, false);
    }

    public void SetPlayerSpectator(int playerIndex, bool isSpectator)
    {
        if (!Main.player[playerIndex].active) return;

        var mod = ModContent.GetInstance<CTG2>();

        var player = Main.player[playerIndex];

        if (isSpectator)
        {
            playerSpectatorStatus[playerIndex] = true;

            if (BlueGem.IsHeld && BlueGem.HeldBy == playerIndex)
            {
                Color blueColor = new Color(0, 119, 182);
                BlueGem.Reset();
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has dropped the blue team's gem!"), blueColor);
                Console.WriteLine($"Player {player.name} dropped Blue Gem when entering spectator mode");
            }

            if (RedGem.IsHeld && RedGem.HeldBy == playerIndex)
            {
                RedGem.Reset();
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has dropped the red team's gem!"), Color.Red);
                Console.WriteLine($"Player {player.name} dropped Red Gem when entering spectator mode");
            }

            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.ServerTeleport);
            packet.Write(playerIndex);
            packet.Write((int)spectatorSpawnPoint.X);
            packet.Write((int)spectatorSpawnPoint.Y);
            packet.Send(toClient: playerIndex);

            PlayerManager.GetPlayerManager(player.whoAmI).playerState = PlayerManager.PlayerState.Spectator;

            ModPacket statusPacket = mod.GetPacket();
            statusPacket.Write((byte)MessageType.ServerSpectatorUpdate);
            statusPacket.Write(playerIndex);
            statusPacket.Write(true); // is spectator
            statusPacket.Send(toClient: playerIndex);

            Console.WriteLine($"Player {player.name} entered spectator mode");
        }
        else
        {
            playerSpectatorStatus[playerIndex] = false;

            if (BlueGem.IsHeld && BlueGem.HeldBy == playerIndex)
            {
                Color blueColor = new Color(0, 119, 182);
                BlueGem.Reset();
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has dropped the blue team's gem!"), blueColor);
                Console.WriteLine($"Player {player.name} dropped Blue Gem when exiting spectator mode");
            }

            if (RedGem.IsHeld && RedGem.HeldBy == playerIndex)
            {
                RedGem.Reset();
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has dropped the red team's gem!"), Color.Red);
                Console.WriteLine($"Player {player.name} dropped Red Gem when exitingspectator mode");
            }

            Console.WriteLine($"GameManager: SetPlayerSpectator called with isSpectator=false for player {playerIndex}");
            if (player.team == 0 || MatchTime <= 0)
            {
                ModPacket packet = mod.GetPacket();
                packet.Write((byte)MessageType.ServerTeleport);
                packet.Write(playerIndex);
                packet.Write((int)11152);
                packet.Write((int)4128);
                packet.Send(toClient: playerIndex);

                PlayerManager.GetPlayerManager(player.whoAmI).playerState = PlayerManager.PlayerState.None;

                ModPacket statusPacket = mod.GetPacket();
                statusPacket.Write((byte)MessageType.ServerSpectatorUpdate);
                statusPacket.Write(playerIndex);
                statusPacket.Write(false); // is spectator
                statusPacket.Send(toClient: playerIndex);

                Console.WriteLine($"Player {player.name} exited spectator mode.");
            }
            else
            {
                startPlayerClassSelection(playerIndex, false);

                NetMessage.SendData(MessageID.PlayerTeam, -1, -1, null, playerIndex, player.team);

                Console.WriteLine($"GameManager: Directly calling startPlayerClassSelection for player {playerIndex} (non-game-start)");
            }

            ModPacket statusPacket2 = mod.GetPacket();
            statusPacket2.Write((byte)MessageType.ServerSpectatorUpdate);
            statusPacket2.Write(playerIndex);
            statusPacket2.Write(false);
            statusPacket2.Send();
        }
    }


    public void startPlayerClassSelection(int playerIndex, bool gameStarted)
    {
        // Don't try to access PlayerManager directly on server
        // Instead, get the team from the vanilla Player.team
        Player player = Main.player[playerIndex];
        int team = player.team;

        PlayerManager.GetPlayerManager(player.whoAmI).pickedClass = false;
        var mod = ModContent.GetInstance<CTG2>();
        ModPacket classPacket = mod.GetPacket();
        classPacket.Write((byte)MessageType.UpdatePickedClass);
        classPacket.Write(playerIndex);
        classPacket.Write(false);
        classPacket.Send(toClient: playerIndex);

        //Console.WriteLine($"GameManager: startPlayerClassSelection called for player {playerIndex}, team {team}, gameStarted: {gameStarted}");


        //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[DEBUG] {playerIndex} successfully entered class selection (non game)"), Color.Beige);
        // Send packet to set class selection time on client
        ModPacket timePacket = mod.GetPacket();
        timePacket.Write((byte)MessageType.SetClassSelectionTime);
        timePacket.Write(playerIndex);
        timePacket.Write((double) 1800.0); // class selection time
        timePacket.Send(toClient: playerIndex);
        //Console.WriteLine($"GameManager: Sent SetClassSelectionTime packet to player {playerIndex}");

        if (!intToTeam.ContainsKey(team))
        {
            //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[ERROR] Invalid team {team} for player {playerIndex}"), Color.Red);
            return;
        }

        GameTeam gameTeam = intToTeam[team];
        PlayerManager.GetPlayerManager(player.whoAmI).playerState = PlayerManager.PlayerState.ClassSelection;
        // Send packet to update client-side player state to ClassSelection
        ModPacket statePacket = mod.GetPacket();
        statePacket.Write((byte)MessageType.UpdatePlayerState);
        statePacket.Write(playerIndex);
        statePacket.Write((byte)PlayerManager.PlayerState.ClassSelection);
        statePacket.Send(toClient: playerIndex);
        //Console.WriteLine($"GameManager: Sent UpdatePlayerState packet to player {playerIndex} (ClassSelection)");
        CTG2.WebPlayer(player.whoAmI, 60);
        ModPacket packet = mod.GetPacket();
        packet.Write((byte)MessageType.ServerTeleport);
        packet.Write(playerIndex);
        packet.Write((int)gameTeam.ClassLocation.X);
        packet.Write((int)gameTeam.ClassLocation.Y);
        packet.Send(toClient: playerIndex);
        //Console.WriteLine($"GameManager: Sent ServerTeleport packet to player {playerIndex} to {gameTeam.BaseLocation}");
    }

    
    public void endPlayerClassSelection(int playerIndex)
    {
        // Use vanilla Player.team instead of PlayerManager on server
        Player player = Main.player[playerIndex];
        var playerManager = player.GetModPlayer<PlayerManager>();
        int team = player.team;
        var mod = ModContent.GetInstance<CTG2>();

        if (!intToTeam.ContainsKey(team))
            return;

        if (!playerManager.pickedClass)
        {
            Random random = new Random();

            int bannedForTeam = team == 3 ? blueTeamBannedClassID : redTeamBannedClassID;
            int num = random.Next(1, 18);
            while (num == bannedForTeam)
                num = random.Next(1, 18);

            ModPacket classPacket = mod.GetPacket();
            classPacket.Write((byte)MessageType.SetCurrentClass);
            classPacket.Write(player.whoAmI);
            classPacket.Write(num);
            classPacket.Send(toClient: player.whoAmI);

            if (!rngConfig)
                CTG2.SetPlayerClass(player.whoAmI, CTG2.GetClassByAbilityId(num)?.Name);

            ModPacket classPacket2 = mod.GetPacket();
            classPacket2.Write((byte)MessageType.UpdatePickedClass);
            classPacket2.Write(player.whoAmI);
            classPacket2.Write(true);
            classPacket2.Send(toClient: player.whoAmI);
            playerManager.pickedClass = true;
        }

        GameTeam gameTeam = intToTeam[team];

        PlayerManager.GetPlayerManager(player.whoAmI).playerState = PlayerManager.PlayerState.Active;
        ModPacket statePacket = mod.GetPacket();
        statePacket.Write((byte)MessageType.UpdatePlayerState);
        statePacket.Write(playerIndex);
        statePacket.Write((byte)PlayerManager.PlayerState.Active);
        statePacket.Send(toClient: playerIndex);

        //NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, playerIndex);

        // Force sync player stats to ensure HP displays correctly to other players
        //ForcePlayerStatSync(playerIndex);

        // Send teleport packet to client
        CTG2.WebPlayer(player.whoAmI, 60); //could be overkill
        ModPacket packet = mod.GetPacket();
        packet.Write((byte)MessageType.ServerTeleport);
        packet.Write(playerIndex);
        packet.Write((int)gameTeam.BaseLocation.X);
        packet.Write((int)gameTeam.BaseLocation.Y);
        packet.Send(toClient: playerIndex);

        ModPacket healpacket = Mod.GetPacket(); //do heal server side
        healpacket.Write((byte)MessageType.RequestFullHeal);
        healpacket.Write(player.whoAmI);
        healpacket.Send(toClient: player.whoAmI);
        player.Heal(600);
    }

    
    public override void PostUpdateWorld()
    {
        if (!Main.dedServ) return;

        // Ban phase countdown runs even while paused 
        Hooks.UpdateBanPhase();

        if (pause)
        {
            if (pauseTimer % 6 == 0)
            {
                foreach (Player p in Main.player)
                {
                    if (p.active)
                    {
                        var mod = ModContent.GetInstance<CTG2>();

                        ModPacket packet = mod.GetPacket();
                        packet.Write((byte)MessageType.SyncAddBuff);
                        packet.Write(p.whoAmI);
                        packet.Write(BuffID.Webbed);
                        packet.Write(60);
                        packet.Send();

                        packet = mod.GetPacket();
                        packet.Write((byte)MessageType.SyncAddBuff);
                        packet.Write(p.whoAmI);
                        packet.Write(ModContent.BuffType<FreezeStats>());
                        packet.Write(60);
                        packet.Send();
                    }
                }
            }

            pauseTimer++;
            return;
        }

        if (Main.GameUpdateCount % 10 == 0)
        {
            foreach (Player p in Main.player)
            {
                if (p.active) 
                {
                    // Sync admin/logged in status
                    ForcePlayerStatSync(-1, p.whoAmI);

                    var mod = ModContent.GetInstance<CTG2>();

                    ModPacket packet = mod.GetPacket();
                    packet.Write((byte)MessageType.SyncAuthPlayer);
                    packet.Write(p.whoAmI);
                    packet.Write(p.GetModPlayer<Content.Commands.Auth.AuthPlayer>().IsLoggedIn);
                    packet.Write(p.GetModPlayer<Content.Commands.Auth.AuthPlayer>().IsAdmin);
                    packet.Write(p.name);
                    packet.Send();
                }

                // var modPlayer = p.GetModPlayer<Content.Commands.Auth.AuthPlayer>();

                // if (!modPlayer.IsLoggedIn)
                // {
                //     var mod = ModContent.GetInstance<CTG2>();

                //     ModPacket packet = mod.GetPacket();
                //     packet = mod.GetPacket();
                //     packet.Write((byte)MessageType.SyncAddBuff);
                //     packet.Write(p.whoAmI);
                //     packet.Write(BuffID.Webbed);
                //     packet.Write(120);
                //     packet.Send();
                // }
            }
        }

        if (pubsConfig)
        {
            // Handle new game timer
            if (isWaitingForNewGame)
            {
                if (newGameTimer > 0)
                {
                    if (newGameTimer == 15 * 60)
                    {
                        var mod = ModContent.GetInstance<CTG2>();

                        ModPacket packet = mod.GetPacket();
                        packet.Write((byte)MessageType.SyncGameInformation);
                        packet.Write(3);
                        packet.Write(newGameTimer);
                        packet.Write(false);
                        packet.Write(0);
                        packet.Write(0);
                        packet.Write("Waiting for new game...");
                        packet.Write("Waiting for new game...");
                        packet.Write(mapName);
                        packet.Write(blueTeamSize);
                        packet.Write(redTeamSize);
                        packet.Write(matchStartTime);
                        packet.Write(blueCaptures);
                        packet.Write(redCaptures);
                        packet.Write(blueFurthest);
                        packet.Write(redFurthest);
                        packet.Write(pause);
                        packet.Write("Waiting for new game...");
                        packet.Write("Waiting for new game...");
                        packet.Send();
                    }

                    newGameTimer--;
                
                    // Send game info updates during waiting phase every 6 ticks
                    if (newGameTimer % 6 == 0)
                    {
                        var mod = ModContent.GetInstance<CTG2>();
                        ModPacket packet = mod.GetPacket();
                        packet.Write((byte)MessageType.ServerGameUpdate);
                        packet.Write(newGameTimer); // Send remaining time instead of match time
                        packet.Send();
                    }
                    
                    // Countdown announcements
                    if (newGameTimer == 10 * 60) // 10 seconds left
                    {
                        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"New game starting in 10 seconds..."), Color.Cyan);
                    }
                    else if (newGameTimer == 5 * 60) // 5 seconds left
                    {
                        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[GAME] New game starting in 5 seconds..."), Color.Cyan);
                    }
                    else if (newGameTimer == 3 * 60) // 3 seconds left
                    {
                        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[GAME] 3..."), Color.Cyan);
                    }
                    else if (newGameTimer == 2 * 60) // 2 seconds left
                    {
                        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[GAME] 2..."), Color.Cyan);
                    }
                    else if (newGameTimer == 1 * 60) // 1 second left
                    {
                        ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"[GAME] 1..."), Color.Cyan);
                    }
                    
                    return; // Don't run game logic while waiting for new game
                }
                else
                {
                    // Time to start new game
                    isWaitingForNewGame = false;
                    newGameTimer = 0;
                    
                    ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"Starting a new game!"), Color.Cyan);
                    Console.WriteLine("GameManager: Starting new game after 15-second delay");
                    
                    StartGame();
                    return;
                }
            }
        }

        if (!IsGameActive)
        {
            if (resetEndGame)
            {
                // Send game info updates when game is not active every 6 ticks
                var mod = ModContent.GetInstance<CTG2>();

                ModPacket packet = mod.GetPacket();
                packet.Write((byte)MessageType.SyncGameInformation);
                packet.Write(3);
                packet.Write(newGameTimer);
                packet.Write(false);
                packet.Write(0);
                packet.Write(0);
                packet.Write("Waiting for new game...");
                packet.Write("Waiting for new game...");
                packet.Write(mapName);
                packet.Write(blueTeamSize);
                packet.Write(redTeamSize);
                packet.Write(matchStartTime);
                packet.Write(blueCaptures);
                packet.Write(redCaptures);
                packet.Write(blueFurthest);
                packet.Write(redFurthest);
                packet.Write(pause);
                packet.Write("Waiting for new game...");
                packet.Write("Waiting for new game...");
                packet.Send();

                resetEndGame = false;
            }

            return;
        }

        UpdateGame();

        if (Main.netMode == NetmodeID.Server)
        {
            int newMusicChoice = MusicSelectionLogic();
            if (newMusicChoice != _currentMusicChoice)
            {
            _currentMusicChoice = newMusicChoice;
            var packet = Mod.GetPacket();
            packet.Write((byte)MessageType.SyncBiomeMusic);
            packet.Write(_currentMusicChoice);
            packet.Send(); // Sends to all clients
            }
        }

        base.PostUpdateWorld();
    }

    public int MusicSelectionLogic()
    {
        
        return MusicLoader.GetMusicSlot(Mod, "Assets/Music/clashroyaleOT");
    }

    public void ClearPlayerInventory(int playerIdx)
    {
        Player player = Main.player[playerIdx];
        // Clear main inventory
        player.extraAccessory = false;
        player.extraAccessorySlots = 0;
        
        for (int i = 0; i < player.inventory.Length; i++)
            player.inventory[i] = new Item();

        for (int i = 0; i < player.armor.Length; i++)
            player.armor[i] = new Item();

        for (int i = 0; i < player.miscEquips.Length; i++)
            player.miscEquips[i] = new Item();

        for (int i = 0; i < player.dye.Length; i++)
            player.dye[i] = new Item();

        for (int i = 0; i < player.miscDyes.Length; i++)
            player.miscDyes[i] = new Item();

        player.trashItem = new Item();
        Main.mouseItem = new Item();

        player.usedAegisFruit = false;
        player.usedAegisCrystal = false;
        player.usedGalaxyPearl = false;
        player.usedGummyWorm = false;
        player.usedAmbrosia = false;
        player.ateArtisanBread = true;
        player.usedArcaneCrystal = false;

        Console.WriteLine($"GameManager: Cleared inventory for player {player.whoAmI} ({player.name})");
    }

    public void HandlePlayerTeamChange(int playerIndex, int newTeam)
    {
        if (!Main.player[playerIndex].active) return;

        Player player = Main.player[playerIndex];
        int oldTeam = player.team;

        //Console.WriteLine($"GameManager: HandlePlayerTeamChange called for player {playerIndex} from team {oldTeam} to team {newTeam}");

        // Set the new team
        player.team = newTeam;

        // Update PlayerManager team
        var playerManager = player.GetModPlayer<PlayerManager>();
        playerManager.SetTeam(newTeam);

        // Send team update to all clients
        NetMessage.SendData(MessageID.PlayerTeam, -1, -1, null, playerIndex, newTeam);

        var mod = ModContent.GetInstance<CTG2>();

        // Send packet to update PlayerManager.team on client side
        ModPacket updatePacket = mod.GetPacket();
        updatePacket.Write((byte)MessageType.UpdatePlayerTeam);
        updatePacket.Write(playerIndex);
        updatePacket.Write(newTeam);
        updatePacket.Send(toClient: playerIndex);

        // Handle gem dropping if player was carrying one
        if (BlueGem.IsHeld && BlueGem.HeldBy == playerIndex)
        {
            BlueGem.Reset();
            Color blueColor = new Color(0, 119, 182);
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} dropped the Blue Gem!"), blueColor);
            Console.WriteLine($"Player {player.name} dropped Blue Gem when changing teams");
        }

        if (RedGem.IsHeld && RedGem.HeldBy == playerIndex)
        {
            RedGem.Reset();
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} dropped the Red Gem!"), Color.Red);
            Console.WriteLine($"Player {player.name} dropped Red Gem when changing teams");
        }

        // Update team rosters
        BlueTeam.UpdateTeam();
        RedTeam.UpdateTeam();

        // Handle different scenarios based on new team and game state
        if (newTeam == 0)
        {
            // Player set to no team - make them spectator
            SetPlayerSpectator(playerIndex, true);
            //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has been moved to spectator (no team)"), Microsoft.Xna.Framework.Color.Olive);
            Console.WriteLine($"Player {player.name} moved to spectator due to team change to 0");
        }
        else if (IsGameActive)
        {
            // Remove from spectator if they were spectating
            if (playerSpectatorStatus.GetValueOrDefault(playerIndex, false))
            {
                playerSpectatorStatus[playerIndex] = false;
                ModPacket spectatorPacket = mod.GetPacket();
                spectatorPacket.Write((byte)MessageType.ServerSpectatorUpdate);
                spectatorPacket.Write(playerIndex);
                spectatorPacket.Write(false);
                spectatorPacket.Send(toClient: playerIndex);
            }

            // Start class selection for the player
            startPlayerClassSelection(playerIndex, MatchTime < matchStartTime); // true if during initial game start phase

            // Force sync stats after team change
            //ForcePlayerStatSync(playerIndex);

            //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has been moved to team {newTeam} and entered class selection"), Microsoft.Xna.Framework.Color.Green);
            //Console.WriteLine($"Player {player.name} moved to team {newTeam} and started class selection");
        }
        else
        {
            // No game active - just update team assignment
            //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{player.name} has been assigned to team {newTeam}"), Microsoft.Xna.Framework.Color.Yellow);
            //Console.WriteLine($"Player {player.name} assigned to team {newTeam} (no active game)");
        }
    }

    private void EnsureAllPlayersHavePvP()
    {
        foreach (Player player in Main.player)
        {
            if (player.active && player.team != 0 && !player.hostile)
            {
                player.hostile = true;
                NetMessage.SendData(MessageID.TogglePVP, -1, -1, null, player.whoAmI);
                Console.WriteLine($"GameManager: Forced PvP on for player {player.name}");
            }
        }
    }

    public void PubsConfig()
    {
        
        var manager = ModContent.GetInstance<GameManager>();
        List<Player> activePlayers = new();
        foreach (Player player in Main.player)
        {
            if (player != null && player.active && !player.dead)
            {
                activePlayers.Add(player);
            }
        }

        Random rng = new Random();
        int n = activePlayers.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(n + 1);
            (activePlayers[n], activePlayers[k]) = (activePlayers[k], activePlayers[n]);
        }

        int half = activePlayers.Count / 2;
        for (int i = 0; i < activePlayers.Count; i++)
        {
            int teamID = (i < half) ? 1 : 3; 
            int whoAmI = activePlayers[i].whoAmI;

            manager.HandlePlayerTeamChange(whoAmI, teamID);
        }
    }
    
    public void ScrimsConfig()
    {

    }

    public void RngConfig()
    {

    }

    public static void ForcePlayerStatSync(int toWho, int fromWho)
    {
        if (fromWho < 0 || fromWho >= Main.player.Length) return;

        Player player = Main.player[fromWho];
        if (!player.active) return;

        var classSystem = player.GetModPlayer<ClassSystem>();
        classSystem.SyncPlayerStats(toWho, fromWho);

        //Console.WriteLine($"GameManager: Force synced stats for player {player.name}");
    }

    public static void ClearFloatingItems()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        for (int i = 0; i < Main.maxItems; i++)
        {
            if (Main.item[i].active)
            {
                Main.item[i].TurnToAir();
                NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
            }
        }
    }
    // This info is synced to clients joining the world
    public void SyncGameInfo(int playerIndex)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        var mod = ModContent.GetInstance<CTG2>();
        string currentMode = GetCurrentGamemode();

        // Send gamemode state to the joining client
        ModPacket gamemodePacket = mod.GetPacket();
        gamemodePacket.Write((byte)MessageType.UpdateGamemode);
        gamemodePacket.Write(currentMode);
        gamemodePacket.Send(toClient: playerIndex);

        // Send chat notification
        ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral($"Current gamemode: {currentMode}"), Color.Yellow, playerIndex);

        ModPacket packet = mod.GetPacket();
        packet.Write((byte)MessageType.SyncGameInformation);
        packet.Write(matchStage);
        packet.Write(MatchTime);
        packet.Write(isOvertime);
        packet.Write(intPercentageBlue);
        packet.Write(intPercentageRed);
        packet.Write(blueGemCarrier);
        packet.Write(redGemCarrier);
        packet.Write(mapName);
        packet.Write(blueTeamSize);
        packet.Write(redTeamSize);
        packet.Write(matchStartTime);
        packet.Write(blueCaptures);
        packet.Write(redCaptures);
        packet.Write(blueFurthest);
        packet.Write(redFurthest);
        packet.Write(pause);
        packet.Write(blueCarrierName);
        packet.Write(redCarrierName);
        packet.Send(toClient: playerIndex);

        // Bring any joining players up to date on everyone's class since SyncPlayerClass
        // is only broadcast at pick time.
        for (int i = 0; i < Main.maxPlayers; i++) // Sync EVERY players class
        {
            Player other = Main.player[i];
            if (other == null || !other.active) // Do afk players count as inactive? If so their class wont sync and fix this.
                continue;

            string otherClass = other.GetModPlayer<PlayerManager>().currentClass?.Name;
            if (string.IsNullOrEmpty(otherClass))
                continue;

            ModPacket classPacket = mod.GetPacket();
            classPacket.Write((byte)MessageType.SyncPlayerClass);
            classPacket.Write((byte)i);
            classPacket.Write(otherClass);
            classPacket.Send(toClient: playerIndex);
        }

        // A player rejoining mid-match gets their level back (by name here; by Discord ID when that registers).
        Main.player[playerIndex].GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().TryRestore();

        // ...and everyone's XP, so the joining player's level display and bonuses match.
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player other = Main.player[i];
            if (other == null || !other.active) continue;

            other.GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().Broadcast(playerIndex);
            other.GetModPlayer<global::CTG2.Content.Leveling.PlayerOfferings>().Broadcast(playerIndex);
        }
    }

    private string GetCurrentGamemode()
    {
        if (betaConfig) return "beta";
        if (rngConfig) return "rng";
        if (scrimsConfig) return "scrims";
        if (pubsConfig) return "pubs";
        return "none";
    }
}
