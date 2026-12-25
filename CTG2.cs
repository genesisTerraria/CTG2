using System;
using Terraria.ModLoader;
using CTG2.ReeseIntegration;
using System.IO;
using System.Text.Json;
using System.Linq;
using ClassesNamespace;
using Terraria;
using CTG2.Content;
using CTG2.Content.Classes;
using CTG2.Content.ClientSide;
using CTG2.Content.GameHooks;
using CTG2.Content.ServerSide;
using CTG2.Content.Commands;
using CTG2.Content.Items;
using CTG2.Content.NPCs;
using CTG2.Content.Commands.Auth;
using CTG2.Content.Systems.Client;
using Microsoft.Xna.Framework;
using Terraria.ID;
using System.Collections.Generic;
using Terraria.Chat;
using Terraria.Localization;
using Terraria.Audio;
using Terraria.GameContent;
using Microsoft.Xna.Framework.Audio;
using MonoMod.Cil;
using Humanizer;
using System.Reflection;
using DirectDashMod.Players;

using Color = Microsoft.Xna.Framework.Color;


using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.Graphics.CameraModifiers;
using System.Drawing;
using System.Collections;




namespace CTG2
{
    public enum MessageType : byte
    {
        RequestStartGame = 0,  // client → server
        RequestEndGame = 1,  // client → server
        ServerGameStart = 2,  // server → client
        ServerGameEnd = 3,  // server → client
        RequestTogglePause = 4,  // client -> server
        ServerGameUpdate = 5,  // server → client
        ServerTeleport = 6, // server -> client
        ServerSetSpawn = 7, // server -> client
        RequestSpawnNpc = 8,
        RequestSpawnProjectile = 9,
        RequestAddBuff = 10,
        RequestNextMap = 11,
        ServerChangeMap = 12,
        RequestTeleport = 13,
        RequestMaxHealth = 14,
        SyncNpcIndex = 15,
        SetNpcTeam = 16,
        RequestTeamChange = 17,
        RequestEnterSpectator = 18, // client → server
        RequestExitSpectator = 19,  // client → server  
        ServerSpectatorUpdate = 20,  // server → client
        EnterClassSelection = 21,
        ExitClassSelection = 22,
        UpdatePlayerTeam = 23,  // server → client
        SetClassSelectionTime = 24,  // server → client
        UpdatePlayerState = 25,  // server → client
        RequestViewMap = 26,
        RequestTeamChat = 27,
        RequestDie = 28,
        RequestKill = 29,
        RequestWeb = 30,
        RequestSyncStats = 31,
        RequestFullHeal = 32,
        //RequestUnpause = 33,
        RequestMute = 34,
        Mute = 35,
        RequestUnmute = 36,
        Unmute = 37,
        LateJoin = 38,
        RequestGamemodeChange = 39,
        UpdateGamemode = 40,
        RequestClassSelection = 41,
        RequestAudio = 42,
        UpdatePickedClass = 43,
        RequestBanPlayer = 44,
        DASH = 45,
        FORCE_JUMP = 46,
        GRAB_KEYS = 47,
        RequestChat = 48,
        RequestMatchTime = 49,
        UpdateMusic = 50,
        ChangeMusic = 51,
        SetCurrentClass = 52,
        RequestAudioToClient = 53,
        RequestAudioToClientPacket = 54,
        SyncBiomeMusic = 55,
        UpdateMatchStage = 56,
        UpdateBlueGemX = 57,
        UpdateRedGemX = 58,
        UpdateBlueGemCarrier = 59,
        UpdateRedGemCarrier = 60,
        UpdateOvertime = 61,
        UpdateMapName = 63,
        UpdateBlueTeamSize = 64,
        UpdateRedTeamSize = 65,
        UpdateMatchStartTime = 66,
        UpdateBlueCaptures = 67,
        UpdateRedCaptures = 68,
        UpdateBlueFurthest = 69,
        UpdateRedFurthest = 70,
        RequestSyncGameInfo = 71,
        SyncGameInformation = 72,
        SyncPlayerArmor = 73,
        RequestChatColored = 74,
        UpdateIsHeld = 75,
        UpdateHeldBy = 76,
        UpdateIsCaptured = 77,
        RequestAudioClientSide = 78,
        AudioClientSide = 79,
        UpdatePlayerKDR = 80,
        RequestDictAddAndSync = 81,
        SyncDict = 82,
        RequestMakeMeAdmin = 83,
        SendNewChatFlair = 84,
        RegisterUuid = 85,
        SyncUuidForPlayer = 86,
        ClearInventory = 87,
        SyncAbilityAttributes = 88,
        SyncClassSystemAttributes = 89,
        BlessingOfTheDragons = 90,
        SyncAddBuff = 91,
        RequestHeal = 92,
        SyncHeal = 93,
        UpdateRespawnTime = 94,
        RequestPlayerPing = 95,
        PingProbe = 96,
        PingProbeReturn = 97,
        PingResult = 98,
        GiveLobbyMobility = 99,
        UpdatePaused = 100,
        RequestKickPlayer = 101,
        SyncModList = 102,
        KickPlayerDifficulty = 103,
        SyncAuthPlayer = 104,
        RequestMana = 105,
        SyncMana = 106,
        SyncLoginData = 107,
        Dash = 108,
        RequestClearBuff = 109,
        SyncClearBuff = 110,
        GiveItemToKiller = 111,
        RequestPickup = 112,
        ConfirmPickup = 113,
        ClearMapQueue = 114,
        LogDiscordIdentity = 115,
        KickDiscordIdentityFailed = 116,
        RequestWhois = 117,
        WhoisResult = 118,
        UpdatedLatched = 119,
        SyncSlimerAttributes = 120,
        RequestDamageBoard = 121,
        SyncDamageBoard = 122,
        TabooArtifact = 123,
        SyncGemState = 124,
        SetNoKnockback = 125,
        RequestMissing = 126,
        MissingResult = 127,
        RequestDiscordIdentityRefresh = 128,
        SendBanUI = 129,        // Shows ban UI to captains
        RequestChangeTimer = 130, // Changes the time (used by command)
        SendBanTimer = 131,     // Start the ban timer for all clients
        RequestForceStartBans = 132, // Forcestartbans even if the full roster isn't present
        SubmitClassBan = 133,   // AbilityID to ban for the opposing team
        SyncClassBans = 134,    // Both teams' banned AbilityIDs
        RequestSyncTeams = 135,  // reassign all online players to their teams
        SyncFlightTime = 136,
        SyncPlayerClass = 137,  // server to clients, tells everyone which class a player picked
        SyncPlayerXp = 138,     // server to clients: a player's total XP this match
        SyncOfferings = 139,    // server to clients: how many offerings a player carries
        AltarProgress = 141,    // server to one client: cash-in channel progress 0..100 (255 = not channeling)
        BarrierFallen = 142,    // server to all clients: a gem barrier went down (team)
    SyncPaladinShield = 143, // client to server to the other clients: a Paladin's shield state (raised, aim, health)
    GrantAvalon = 144,      // client to server to one client: a Paladin's Avalon bolt reached this teammate (byte target)
    SyncTestMode = 145,     // server to all clients: whether /testmode is on
    PaladinDash = 146,      // client to server to the other clients: a Paladin's shield bash dash (active, velocity, position)
    TikiTotemSpend = 147,   // client to server: a Tiki Priest fired a bolt from their totem (npc index, its cost in hundredths of a percent of the totem's maximum health, whether it was the spore cloud)
    TikiThrowTotem = 148,   // client to server: a Tiki Priest throws a new totem (start, target, team, percent of full health and lifetime)
    TikiResummonTotem = 149, // client to server: a Tiki Priest throws their live totem again (start, target)
    SpineHealText = 150,    // client to server to the other clients: a Rotted Spine swing healed its wielder (byte owner, short amount)
        SpineFling = 151        // client to server to the other clients: a Rotted Spine swing is flinging its wielder (active, velocity, position)
    }

    public class CTG2 : Mod
    {
        public static int requestedNpcIndex = 0;
        public static Random randomGenerator = new Random();
        public static ClientConfig config = new ClientConfig();
        public Dictionary<string, PlayerData> PlayerDataDictionary= new Dictionary<string, PlayerData>();
        public static readonly Dictionary<int, string> UuidByWhoAmI = new(); //for mapping
        private static Dictionary<int, (int requester, long startTime)> pendingPings = new();

        public static ModKeybind BlessingOfTheDragonsKeybind;
        public static ModKeybind AdvancedBinocularsKeybind;
        public static ModKeybind Ability1Keybind;
        public static ModKeybind Ability2Keybind;
        public static ModKeybind Ability3Keybind;
        public static ModKeybind TabooArtifactKeybind;
        public static ModKeybind TikiTotemViewKeybind;
        public static ModKeybind DashKeybind { get; private set; }
        public static ModKeybind DamageBoardKeybind { get; private set; }
        //public static int BiomeMusicId = 0; // client side 

        private static string _savedText = "";
        private static int _savedIndex = -1;
        private static Mod _reeseMod;
        private static bool _reeseCompatRegistered;
        private static readonly Action<int, uint, bool> ReeseSnapshotWriterCallback = WriteReeseReplaySnapshot;
        private static readonly Action<uint, string> ReeseStateResetCallback = OnReeseReplayStateReset;


        // Load() reads clientconfig.json on the server too, so the server can turn a class
        // name back into the full ClassConfig without anything extra going over the wire.
        public static ClassConfig GetClassByName(string name)
        {
            if (string.IsNullOrEmpty(name) || config?.Classes == null)
                return null;

            foreach (ClassConfig cls in config.Classes)
            {
                if (cls.Name == name)
                    return cls;
            }

            return null;
        }

        public static ClassConfig GetClassByAbilityId(int abilityId)
        {
            if (config?.Classes == null)
                return null;

            foreach (ClassConfig cls in config.Classes)
            {
                if (cls.AbilityID == abilityId)
                    return cls;
            }

            return null;
        }

        public static void SetPlayerClass(int playerIndex, string className, bool broadcast = true)
        {
            if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
                return;

            Player player = Main.player[playerIndex];
            if (player == null || !player.active)
                return;

            player.GetModPlayer<PlayerManager>().currentClass = GetClassByName(className) ?? new ClassConfig();

            if (!broadcast || Main.netMode != NetmodeID.Server)
                return;

            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.SyncPlayerClass);
            packet.Write((byte)playerIndex);
            packet.Write(className ?? "");
            packet.Send();
        }

        // static methods
        private static string GetTeamName(int teamId)
        {
            return teamId switch
            {
                1 => "RED",
                2 => "GREEN",
                3 => "BLUE",
                4 => "YELLOW",
                5 => "PINK",
                _ => $"TEAM {teamId}"
            };
        }


        private static Color GetTeamColor(int senderID)
        {
            return Main.teamColor[Main.player[senderID].team];
            // Color blueColor = new Color(0, 119, 182);

            // return teamId switch
            // {
            //     1 => Color.Red,
            //     2 => Color.Green,
            //     3 => blueColor,
            //     4 => Color.Yellow,
            //     5 => Color.Pink,
            //     _ => Color.White
            // };
        }
        // overrides

        private static int CaptureSignText(On_Sign.orig_ReadSign orig, int x, int y, bool fromNet)
        {
            int index = orig(x, y, fromNet);

            // Save the current text and index before the player can edit
            if (index >= 0 && Main.sign[index] != null)
            {
                _savedIndex = index;
                _savedText = Main.sign[index].text ?? "";
            }

            Main.editSign = false;
            return index;
        }

        private static void RestoreSignText(On_Sign.orig_TextSign orig, int i, string text)
        {
            // Let vanilla run so it doesn't crash or null the sign
            orig(i, text);

            // Then immediately restore the original text
            if (i >= 0 && i == _savedIndex && Main.sign[i] != null)
            {
                Main.sign[i].text = _savedText;
            }
        }

        public override void Load()
        {
            CtgNativeDiscordLibraryLoader.Register(this);

            // Added by hand, after everything autoloaded, so their IDs come last: saved and hard-coded ID numbers stay put.
            AddContent<global::CTG2.Content.Buffs.RottedRegen>();
            AddContent<global::CTG2.Content.Items.RottedSpineThrust>();
            AddContent<global::CTG2.Content.Items.RottedSpineSwing>();
            AddContent<global::CTG2.Content.Items.RottedSpine>();
            AddContent<global::CTG2.Content.Items.CarnivalBalloon>();
            AddContent<global::CTG2.Content.Items.GlitterBomb>();
            AddContent<global::CTG2.Content.Items.CarnivalTrinkets>();
            AddContent<global::CTG2.Content.Projectiles.ClownFireworkMissile>();
            AddContent<global::CTG2.Content.Projectiles.ClownMirror>();

            //MusicLoader.AddMusic(this, "Assets/Music/clashroyaleOT");
            base.Load();
            // load client config in
            using (var stream = GetFileStream($"Content/Classes/clientconfig.json"))
            using (var fileReader = new StreamReader(stream))
            {
                var jsonData = fileReader.ReadToEnd();
                try
                {
                    config = JsonSerializer.Deserialize<ClientConfig>(jsonData);
                }
                catch
                {
                    //Main.NewText("Failed to load or parse client config file.", Microsoft.Xna.Framework.Color.Red);
                    return;
                }
            }

            BlessingOfTheDragonsKeybind = KeybindLoader.RegisterKeybind(this, "Omni-DirectionalDash", "LeftShift");
            AdvancedBinocularsKeybind = KeybindLoader.RegisterKeybind(this, "AdvancedBinoculars", "Z");
            Ability1Keybind = KeybindLoader.RegisterKeybind(this, "Ability 1", "R");
            Ability2Keybind = KeybindLoader.RegisterKeybind(this, "Ability 2", "F");
            Ability3Keybind = KeybindLoader.RegisterKeybind(this, "Ability 3", "C");
            TabooArtifactKeybind = KeybindLoader.RegisterKeybind(this, "BlackMageDash", "LeftShift");
            TikiTotemViewKeybind = KeybindLoader.RegisterKeybind(this, "TikiTotemView", "LeftControl");
            DashKeybind = KeybindLoader.RegisterKeybind(this, "Dash", "F");
            DamageBoardKeybind = KeybindLoader.RegisterKeybind(this, "Damage Board", "Tab");
            On_Sign.ReadSign += CaptureSignText;
            On_Sign.TextSign += RestoreSignText;
        }

        public override void PostSetupContent()
        {
            base.PostSetupContent();
            TryRegisterReeseCompat();
        }

        public override void Unload()
        {
            if (_reeseMod != null)
            {
                try
                {
                    _reeseMod.Call("UnregisterReplaySnapshotWriter", ReeseSnapshotWriterCallback);
                    _reeseMod.Call("UnregisterReplayStateResetCallback", ReeseStateResetCallback);
                }
                catch
                {
                    // Ignore unload cleanup errors.
                }
            }

            _reeseMod = null;
            _reeseCompatRegistered = false;

            On_Sign.ReadSign -= CaptureSignText;
            On_Sign.TextSign -= RestoreSignText;
            DamageBoardKeybind = null;
        }

        private static void TryRegisterReeseCompat()
        {
            if (_reeseCompatRegistered)
                return;

            if (!ModLoader.TryGetMod("Reese", out Mod reese))
                return;

            _reeseMod = reese;

            bool snapshotRegistered = false;
            bool resetRegistered = false;

            try
            {
                snapshotRegistered = reese.Call("RegisterReplaySnapshotWriter", ReeseSnapshotWriterCallback) is bool snapshotOk && snapshotOk;
            }
            catch (Exception e)
            {
                ModContent.GetInstance<CTG2>().Logger.Warn($"Failed to register Reese snapshot writer: {e}");
            }

            try
            {
                resetRegistered = reese.Call("RegisterReplayStateResetCallback", ReeseStateResetCallback) is bool resetOk && resetOk;
            }
            catch (Exception e)
            {
                ModContent.GetInstance<CTG2>().Logger.Warn($"Failed to register Reese replay reset callback: {e}");
            }

            _reeseCompatRegistered = snapshotRegistered || resetRegistered;

            if (_reeseCompatRegistered)
                ModContent.GetInstance<CTG2>().Logger.Info($"Registered CTG2 Reese compatibility. Snapshot={snapshotRegistered}, Reset={resetRegistered}");
        }

        private static void WriteReeseReplaySnapshot(int clientId, uint tick, bool initial)
        {
            if (Main.netMode != NetmodeID.Server)
                return;

            GameManager manager = ModContent.GetInstance<GameManager>();
            if (manager?.RedGem == null || manager.BlueGem == null)
                return;

            SendGemStateSnapshot(clientId, 1, manager.RedGem);
            SendGemStateSnapshot(clientId, 2, manager.BlueGem);

            // Also snapshot CTG2's UI/game-info fields into Reese baselines.
            // This is quiet and does not create chat/audio.
            manager.SyncGameInfo(clientId);
        }

        private static void SendGemStateSnapshot(int toClient, int gemId, Gem gem)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.SyncGemState);
            packet.Write(gemId);
            packet.Write(gem.IsHeld);
            packet.Write(gem.IsHeld ? gem.HeldBy : -1);
            packet.Write(gem.IsCaptured);
            packet.Send(toClient: toClient);
        }

        private static void OnReeseReplayStateReset(uint tick, string reason)
        {
            // This callback is for replay playback/local state cleanup.
            // Do not let a dedicated server reset an active match because of this.
            if (Main.dedServ)
                return;

            GameManager manager = ModContent.GetInstance<GameManager>();
            manager?.ResetGemStateForReplay();

            GameInfo.blueGemX = 0;
            GameInfo.redGemX = 0;
            GameInfo.blueGemCarrier = "At Base";
            GameInfo.redGemCarrier = "At Base";
            GameInfo.blueGemCarrierName = "";
            GameInfo.redGemCarrierName = "";
        }

        private static void ApplyGemStateSnapshot(int gemId, bool isHeld, int heldBy, bool isCaptured)
        {
            GameManager manager = ModContent.GetInstance<GameManager>();
            if (manager?.RedGem == null || manager.BlueGem == null)
                return;

            Gem gem = gemId == 1 ? manager.RedGem : manager.BlueGem;

            gem.IsHeld = isHeld;
            gem.HeldBy = isHeld ? heldBy : -1;
            gem.IsCaptured = isCaptured;
            gem.IsPickupPending = false;
        }

        public bool ApplyGamemodeChange(string mode, string source = "unknown")
        {
            string normalizedMode = mode?.Trim().ToLowerInvariant();
            var managerForServer = ModContent.GetInstance<GameManager>();

            switch (normalizedMode)
            {
                case "pubs":
                    managerForServer.pubsConfig = true;
                    managerForServer.scrimsConfig = false;
                    managerForServer.rngConfig = false;
                    managerForServer.betaConfig = false;
                    break;
                case "scrims":
                    managerForServer.pubsConfig = false;
                    managerForServer.scrimsConfig = true;
                    managerForServer.rngConfig = false;
                    managerForServer.betaConfig = false;
                    break;
                case "rng":
                    managerForServer.pubsConfig = true;
                    managerForServer.scrimsConfig = false;
                    managerForServer.rngConfig = true;
                    managerForServer.betaConfig = false;
                    break;
                case "beta":
                    // Scrims rules (no auto start, ban phase, best of 3) plus levels and XP.
                    managerForServer.pubsConfig = false;
                    managerForServer.scrimsConfig = true;
                    managerForServer.rngConfig = false;
                    managerForServer.betaConfig = true;
                    break;
                default:
                    return false;
            }

            Logger.Info($"Gamemode set to {normalizedMode}. Source: {source}");

            if (Main.netMode == NetmodeID.Server)
            {
                ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"Gamemode set to {normalizedMode}."), Color.Green);

                ModPacket syncPacket = GetPacket();
                syncPacket.Write((byte)MessageType.UpdateGamemode);
                syncPacket.Write(normalizedMode);
                syncPacket.Send();
            }

            return true;
        }

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            // GameManager
            var manager = ModContent.GetInstance<GameManager>();
            var mod = ModContent.GetInstance<CTG2>();

            byte msgType = reader.ReadByte();
            //mod.Logger.Info($"Received packet: {msgType}");

            
            try
            {
            switch (msgType)
            {
                // Client -> Server Packets (these cases will run on the Server)
                case (byte)MessageType.RequestStartGame:
                {
                    bool realMatch = reader.ReadBoolean();

                    if (Main.netMode != NetmodeID.Server)
                        break;

                    if (whoAmI < 0 || whoAmI >= Main.player.Length || !Main.player[whoAmI].active)
                        break;

                    if (!Main.player[whoAmI].GetModPlayer<AuthPlayer>().IsAdmin)
                    {
                        Logger.Warn($"Rejected start request from non-admin player {whoAmI} ({Main.player[whoAmI].name}).");
                        break;
                    }

                    if (manager.IsGameActive)
                    {
                        ChatHelper.SendChatMessageToClient(
                            NetworkText.FromLiteral("You must end the current game to start a new game."),
                            Color.Red,
                            whoAmI);
                        break;
                    }

                    if (Hooks.BanPhaseActive)
                    {
                        // If banphase is active any missing bans should be randomized
                        // Ban timer is also set to 0 to let the game ui take precedence
                        Console.WriteLine("Server Received Game Start Request during ban phase; force-completing bans.");
                        Hooks.ForceCompleteBanPhase(realMatch);
                        break;
                    }
                    manager.StartGame(realMatch);
                    Console.WriteLine($"Server Received Game Start Request! realMatch={realMatch}");
                    break;
                }

                case (byte)MessageType.LogDiscordIdentity:
                {
                    int senderPlayerIndex = reader.ReadInt32(); // read for stream alignment only
                    long discordId = reader.ReadInt64();
                    string discordUsername = reader.ReadString();

                    // Use the authoritative whoAmI from HandlePacket — never trust client-supplied index.
                    string terrariaName = whoAmI >= 0 && whoAmI < Main.player.Length
                        ? Main.player[whoAmI].name
                        : "(unknown)";
                    Console.WriteLine($"[Discord] Player '{terrariaName}' (player {whoAmI}) -> discord username={discordUsername}, id={discordId}");

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModContent.GetInstance<NeatQueueTeamAssignmentSystem>()
                            .RegisterDiscordIdentity(whoAmI, discordId.ToString(), discordUsername);
                    }
                    break;
                }

                case (byte)MessageType.RequestDiscordIdentityRefresh:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        ModContent.GetInstance<CtgDiscordSdk>().LogCurrentUserIdentity(force: true);
                    }
                    break;
                }
                
                case (byte)MessageType.SendBanUI:
                {
                    if(Main.netMode == NetmodeID.MultiplayerClient)
                    {
                    bool showBanUI = reader.ReadBoolean();
                    if(showBanUI){BanUI.ShowBanUI();}
                    else{BanUI.HideBanUI();}
                    }
                    break;
                }

                case (byte)MessageType.SendBanTimer:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        int banTimerTicks = reader.ReadInt32();
                        if (banTimerTicks > 0)
                            BanTimer.ShowBanTimer(banTimerTicks);
                        else
                            BanTimer.HideBanTimer();
                    }
                    break;
                }

                case (byte)MessageType.SubmitClassBan:
                {
                    int bannedClassID = reader.ReadInt32();

                    if (Main.netMode != NetmodeID.Server)
                        break;

                    // Use the authoritative whoAmI from HandlePacket — never trust a client-supplied index.
                    Player banner = Main.player[whoAmI];
                    if (!banner.active)
                        break;

                    var assignmentSystem = ModContent.GetInstance<NeatQueueTeamAssignmentSystem>();
                    if (!assignmentSystem.TryGetCaptainStatus(whoAmI, out bool isCaptain) || !isCaptain)
                        Console.WriteLine($"[Bans] Warning: '{banner.name}' submitted a class ban but is not a registered captain.");

                    var gmBans = ModContent.GetInstance<GameManager>();
                    string bannerTeamName;
                    if (banner.team == 1) // red captain bans a class for blue players
                    {
                        gmBans.blueTeamBannedClassID = bannedClassID;
                        bannerTeamName = "Red";
                    }
                    else if (banner.team == 3) // blue captain bans a class for red players
                    {
                        gmBans.redTeamBannedClassID = bannedClassID;
                        bannerTeamName = "Blue";
                    }
                    else
                    {
                        Console.WriteLine($"[Bans] Ignored class ban from '{banner.name}' — not on a team.");
                        break;
                    }

                    Console.WriteLine($"[Bans] {bannerTeamName} team's captain '{banner.name}' banned class {bannedClassID} for the opposing team.");

                    // Once both captains have banned, end the ban timer and start the game
                    Hooks.TryCompleteBanPhase();
                    break;
                }

                case (byte)MessageType.SyncClassBans:
                {
                    int redBanID = reader.ReadInt32();
                    int blueBanID = reader.ReadInt32();

                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        GameInfo.redTeamBannedClassID = redBanID;
                        GameInfo.blueTeamBannedClassID = blueBanID;
                    }
                    break;
                }

                case (byte)MessageType.KickDiscordIdentityFailed:
                {
                    _ = reader.ReadInt32(); // read for stream alignment only
                    int kickPlayerIndex = whoAmI;
                    if (kickPlayerIndex >= 0 && kickPlayerIndex < Main.player.Length && Main.player[kickPlayerIndex].active)
                    {
                        Console.WriteLine($"[Discord] Kicking player '{Main.player[kickPlayerIndex].name}' (player {kickPlayerIndex}) — Discord identity could not be resolved.");
                        NetMessage.BootPlayer(kickPlayerIndex, NetworkText.FromLiteral("Please open Discord, wait two minutes and try again."));
                        return;
                    }
                    break;
                }

                case (byte)MessageType.RequestWhois:
                {
                    if (Main.netMode == NetmodeID.Server)
                    {
                        int targetPlayerIndex = reader.ReadInt32();

                        bool success = false;
                        string targetName = "(unknown)";
                        string discordUsername = string.Empty;
                        string failureReason = "Player not found or not online.";

                        if (targetPlayerIndex >= 0 && targetPlayerIndex < Main.player.Length && Main.player[targetPlayerIndex].active)
                        {
                            targetName = Main.player[targetPlayerIndex].name;

                            if (ModContent.GetInstance<NeatQueueTeamAssignmentSystem>()
                                .TryGetDiscordUsername(targetPlayerIndex, out discordUsername))
                            {
                                success = true;
                                failureReason = string.Empty;
                            }
                            else
                            {
                                failureReason = $"No Discord username is registered for {targetName}.";
                            }
                        }

                        ModPacket resultPacket = mod.GetPacket();
                        resultPacket.Write((byte)MessageType.WhoisResult);
                        resultPacket.Write(success);
                        resultPacket.Write(targetName);
                        resultPacket.Write(discordUsername ?? string.Empty);
                        resultPacket.Write(failureReason);
                        resultPacket.Send(whoAmI);
                    }
                    break;
                }

                case (byte)MessageType.RequestMissing:
                {
                    if (Main.netMode == NetmodeID.Server)
                    {
                        string resultMessage = ModContent.GetInstance<NeatQueueTeamAssignmentSystem>()
                            .BuildMissingReport();

                        ModPacket resultPacket = mod.GetPacket();
                        resultPacket.Write((byte)MessageType.MissingResult);
                        resultPacket.Write(resultMessage);
                        resultPacket.Send(whoAmI);
                    }
                    break;
                }

                case (byte)MessageType.RequestDamageBoard:
                {
                    if (Main.netMode != NetmodeID.Server)
                        break;
                    
                    List<PlayerManager> blue = new();
                    List<PlayerManager> red = new();

                    foreach (Player p in Main.player)
                    {
                        if (p == null || !p.active) continue;
                        if (p.team != 1 && p.team != 3) continue;

                        var pm = p.GetModPlayer<PlayerManager>();
                        if (p.team == 3) blue.Add(pm);
                        else red.Add(pm);
                    }

                    blue.Sort((a, b) => b.damage.CompareTo(a.damage));
                    red.Sort((a, b) => b.damage.CompareTo(a.damage));

                    ModPacket response = GetPacket();
                    response.Write((byte)MessageType.SyncDamageBoard);

                    response.Write(blue.Count);
                    foreach (var pm in blue)
                    {
                        response.Write(pm.Player.name);
                        response.Write(pm.Player.team);
                        response.Write(pm.kills);
                        response.Write(pm.deaths);
                        response.Write(pm.damage);
                        response.Write(pm.damageTaken);
                    }

                    response.Write(red.Count);
                    foreach (var pm in red)
                    {
                        response.Write(pm.Player.name);
                        response.Write(pm.Player.team);
                        response.Write(pm.kills);
                        response.Write(pm.deaths);
                        response.Write(pm.damage);
                        response.Write(pm.damageTaken);
                    }

                    response.Send(toClient: whoAmI);
                    break;
                }

                case (byte)MessageType.RequestEndGame:
                    manager.EndGame();
                    Console.WriteLine("Server Received Game End Request!");
                    break;
                case (byte)MessageType.RequestTogglePause:
                    ChatHelper.BroadcastChatMessage(!manager.pause ? NetworkText.FromLiteral($"Game paused.") : NetworkText.FromLiteral($"Game unpaused."), Color.Yellow);

                    if (!manager.pause)
                        manager.PauseGame();
                    else
                        manager.UnpauseGame();

                    break;
                case (byte)MessageType.RequestChangeTimer:
                {
                    if (Main.netMode != NetmodeID.Server)
                        break;

                    int timeInSeconds = reader.ReadInt32();
                    if (whoAmI < 0 || whoAmI >= Main.player.Length || !Main.player[whoAmI].active)
                        break;

                    if (!Main.player[whoAmI].GetModPlayer<AuthPlayer>().IsAdmin)
                        break;

                    manager.changetimer(timeInSeconds);
                    ChatHelper.BroadcastChatMessage(
                        NetworkText.FromLiteral($"Match timer set to {timeInSeconds / 60}:{timeInSeconds % 60:D2}."),
                        Color.Yellow);
                    break;
                }
                case (byte)MessageType.RequestForceStartBans:
                {
                    if (Main.netMode != NetmodeID.Server)
                        break;

                    if (whoAmI < 0 || whoAmI >= Main.player.Length || !Main.player[whoAmI].active)
                        break;

                    if (!Main.player[whoAmI].GetModPlayer<AuthPlayer>().IsAdmin)
                        break;

                    Hooks.StartBanTimer();
                    ChatHelper.BroadcastChatMessage(
                        NetworkText.FromLiteral("Ban timer force-started. Both teams have 3 minutes to ban."),
                        Color.Yellow);
                    break;
                }
                case (byte)MessageType.RequestSyncTeams:
                {
                    if (Main.netMode != NetmodeID.Server)
                        break;

                    if (whoAmI < 0 || whoAmI >= Main.player.Length || !Main.player[whoAmI].active)
                        break;

                    if (!Main.player[whoAmI].GetModPlayer<AuthPlayer>().IsAdmin)
                        break;

                    string syncResult = ModContent.GetInstance<NeatQueueTeamAssignmentSystem>()
                        .SyncTeamsToRoster();
                    ChatHelper.SendChatMessageToClient(
                        NetworkText.FromLiteral(syncResult), Color.CornflowerBlue, whoAmI);
                    break;
                }
                case (byte)MessageType.RequestSpawnNpc:
                {
                    var npcX = reader.ReadInt32();
                    var npcY = reader.ReadInt32();
                    var npcType = reader.ReadInt32();

                    // use ai0 to store spawning player's team.
                    float ai0 = (float)reader.ReadInt32();
                    int mobTeam = reader.ReadInt32();
                    int mobSpawner = reader.ReadInt32();
                    int npcIndex = NPC.NewNPC(Main.LocalPlayer.GetSource_Misc("SpawnNPC"), npcX, npcY, npcType, 0, ai0);

                    var mob = Main.npc[npcIndex];

                    if (mobSpawner != -1 && mob.ModNPC is SlimerClone slimerClone)
                    {
                        slimerClone.team = mobTeam;
                        slimerClone.spawner = mobSpawner;

                        if (Main.netMode == NetmodeID.Server)
                        {
                            ModPacket packet = GetPacket();
                            packet.Write((byte)MessageType.SyncSlimerAttributes);
                            packet.Write(npcIndex);
                            packet.Write(mobTeam);
                            packet.Write(mobSpawner);
                            packet.Send(-1, whoAmI); 
                        }
                    }
                    else if (mob.ModNPC is TikiTotem && mobSpawner >= 0 && mobSpawner < Main.maxPlayers)
                    {
                        // A Tiki Priest's totem: mobTeam carries the percent of full health it starts with, mobSpawner its owner.
                        TikiTotem.Claim(mob, mobSpawner, mobTeam);
                    }

                    break;
                }

                case (byte)MessageType.SyncSlimerAttributes:
                {
                    var mobIndex = reader.ReadInt32();
                    var mobTeam = reader.ReadInt32();
                    var mobSpawner = reader.ReadInt32();

                    var mob = Main.npc[mobIndex];

                    if (mobSpawner != -1 && mob.ModNPC is SlimerClone slimerClone)
                    {
                        slimerClone.team = mobTeam;
                        slimerClone.spawner = mobSpawner;
                    }

                    break;
                }

                case (byte)MessageType.SyncNpcIndex:
                    int syncedNpcIndex = reader.ReadInt32();
                    CTG2.requestedNpcIndex = syncedNpcIndex;
                    break;
                case (byte)MessageType.SetNpcTeam:
                    int NpcIndex = reader.ReadInt32();
                    int npcTeam = reader.ReadInt32();
                    Main.npc[NpcIndex].GetGlobalNPC<AllNpcs>().team = npcTeam;
                    break;
                case (byte)MessageType.RequestSpawnProjectile:
                    var spawnPos = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    var velocity = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    var projType = reader.ReadInt32();
                    var damage = reader.ReadInt32();
                    var knockback = reader.ReadSingle();

                    int projectileIndex = Projectile.NewProjectile(Main.LocalPlayer.GetSource_Misc("Class15Ability"), spawnPos, velocity, projType, damage, knockback);
                    break;
                    
                case (byte)MessageType.RequestAddBuff:
                {
                    // CLIENT -> SERVER ONLY
                    // if (Main.netMode != NetmodeID.Server)
                    //     break;
                
                    int playerID = reader.ReadInt32();
                    int buffType = reader.ReadInt32();
                    int time = reader.ReadInt32();
                
                    Player player = Main.player[playerID];
                    if (!player.active)
                        break;
                
                    // Server applies the buff
                    player.AddBuff(buffType, time);
                
                    // Sync to all clients (including sender)
                    ModPacket packet = GetPacket();
                    packet.Write((byte)MessageType.SyncAddBuff);
                    packet.Write(playerID);
                    packet.Write(buffType);
                    packet.Write(time);
                    packet.Send();
                
                    break;
                }
                case (byte)MessageType.RequestClearBuff:
                {
                    // CLIENT -> SERVER ONLY
                    // if (Main.netMode != NetmodeID.Server)
                    //     break;
                
                    int playerID = reader.ReadInt32();
                    int buffType = reader.ReadInt32();
                
                    Player player = Main.player[playerID];
                    if (!player.active)
                        break;
                
                    // Server deletes the buff
                    player.ClearBuff(buffType);
                
                    // Sync to all clients (including sender)
                    ModPacket packet = GetPacket();
                    packet.Write((byte)MessageType.SyncClearBuff);
                    packet.Write(playerID);
                    packet.Write(buffType);
                    packet.Send();
                
                    break;
                }
                case (byte)MessageType.Dash:
                    DashInputSystem.HandlePacket(reader, whoAmI);
                    break;
                case (byte)MessageType.SyncAddBuff:
                {
                    // SERVER -> CLIENTS ONLY
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                        break;
                
                    int playerID = reader.ReadInt32();
                    int buffType = reader.ReadInt32();
                    int time = reader.ReadInt32();
                
                    Player player = Main.player[playerID];
                    if (!player.active)
                        break;
                
                    player.AddBuff(buffType, time);
                    break;
                }
                case (byte)MessageType.SyncClearBuff:
                {
                    // SERVER -> CLIENTS ONLY
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                        break;
                
                    int playerID = reader.ReadInt32();
                    int buffType = reader.ReadInt32();
                
                    Player player = Main.player[playerID];
                    if (!player.active)
                        break;
                
                    player.ClearBuff(buffType);
                    break;
                }
                
                case (byte)MessageType.SetCurrentClass:
                    int play = reader.ReadInt32();
                    int classNum = reader.ReadInt32();
                    string className = "";
                    Player ppp = Main.player[play];
                    var playerMnger = ppp.GetModPlayer<PlayerManager>();

                    var gmServer = ModContent.GetInstance<GameManager>();
                    if (classNum == 18 && !gmServer.rngConfig)
                    {
                        break;
                    }
                    if (classNum != 18 && gmServer.rngConfig)
                    {
                        break;
                    }

                    switch (classNum)
                    {
                        case 1:
                            className = "Archer";
                            break;
                        case 2:
                            className = "Ninja";
                            break;
                        case 3:
                            className = "Alchemist";
                            break;
                        case 4:
                            className = "Gladiator";
                            break;
                        case 5:
                            className = "Paladin";
                            break;
                        case 6:
                            className = "Fisherman";
                            break;
                        case 7:
                            className = "Black Mage";
                            break;
                        case 8:
                            className = "Psychic";
                            break;
                        case 9:
                            className = "White Mage";
                            break;
                        case 10:
                            className = "Miner";
                            break;
                        case 11:
                            className = "Fish";
                            break;
                        case 12:
                            className = "Clown";
                            break;
                        case 13:
                            className = "Flame Bunny";
                            break;
                        case 14:
                            className = "Tiki Priest";
                            break;
                        case 15:
                            className = "Tree";
                            break;
                        case 16:
                            className = "Mutant";
                            break;
                        case 17:
                            className = "Leech";
                            break;
                        case 18:
                            className = "Rng Man";
                            break;
                        case 19:
                            className = "Astronaut";
                            break;
                    }

                    foreach (var classes in CTG2.config.Classes)
                    {
                        if (classes.Name == className)
                        {
                            var cls = classes;

                            playerMnger.currentClass = cls;

                            var classPlayer = ppp.GetModPlayer<ClassSystem>();
                            classPlayer.setClass();

                            Console.WriteLine("Succesfully picked random class");
                            break;
                        }
                    }

                    if (!playerMnger.pickedClass)
                        Console.WriteLine("Failed to pick random class");

                    break;
                case (byte)MessageType.RequestNextMap:
                    string receivedMapName = reader.ReadString();

                    if (Enum.TryParse<MapTypes>(receivedMapName, true, out MapTypes mapType))
                    {
                        manager.queueMap(mapType);
                    }
                    break;
                case (byte)MessageType.ClearMapQueue:
                    manager.clearMapQueue();
                    break;
                case (byte)MessageType.RequestChat:
                    string message = reader.ReadString();
                    ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(message), Microsoft.Xna.Framework.Color.Green);
                    break;
                case (byte)MessageType.RequestChatColored:
                    string msg = reader.ReadString();
                    uint clrVal = reader.ReadUInt32();
                    Color clr = new Color();
                    clr.PackedValue = clrVal;
                    ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), clr);
                    break;
                case (byte)MessageType.UpdateIsHeld:
                    int gemType1 = reader.ReadInt32();
                    bool isHeld = reader.ReadBoolean();

                    // 1. Update the local state (this happens on Server or the receiving Clients)
                    var manager1 = ModContent.GetInstance<GameManager>();
                    Gem gem1 = gemType1 == 1 ? manager1.RedGem : manager1.BlueGem;
                    bool wasHeld = gem1.IsHeld;
                    bool wasCaptured = gem1.IsCaptured;
                    int previousHeldBy = gem1.HeldBy;

                    gem1.IsHeld = isHeld;
                    if (!isHeld)
                    {
                        if (Main.netMode == NetmodeID.Server && wasHeld && !wasCaptured && previousHeldBy >= 0)
                        {
                            ReeseTimelineEvents.GemDropped(gemType1, previousHeldBy);
                        }

                        gem1.HeldBy = -1;
                        gem1.IsPickupPending = false;
                    }

                    // 2. If the Server received this from a client, it must tell all other clients
                    if (Main.netMode == NetmodeID.Server) {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.UpdateIsHeld);
                        packet.Write(gemType1);
                        packet.Write(isHeld);
                        // ignoreClient: whoAmI ensures we don't send the data back to the person who just sent it to us
                        packet.Send(-1, whoAmI); 
                    }
                    break;
                case (byte)MessageType.UpdateHeldBy:
                    int gemType2 = reader.ReadInt32();
                    int heldBy = reader.ReadInt32();

                    // 1. Update the local state (this happens on Server or the receiving Clients)
                    var manager2 = ModContent.GetInstance<GameManager>();
                    Gem gem2 = gemType2 == 1 ? manager2.RedGem : manager2.BlueGem;
                    gem2.HeldBy = heldBy;
                    if (heldBy == -1)
                        gem2.IsPickupPending = false;

                    // 2. If the Server received this from a client, it must tell all other clients
                    if (Main.netMode == NetmodeID.Server) {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.UpdateHeldBy);
                        packet.Write(gemType2);
                        packet.Write(heldBy);
                        // ignoreClient: whoAmI ensures we don't send the data back to the person who just sent it to us
                        packet.Send(-1, whoAmI); 
                    }
                    break;
                case (byte)MessageType.UpdateIsCaptured:
                    int gemType3 = reader.ReadInt32();
                    bool isCaptured = reader.ReadBoolean();

                    // 1. Update the local state (this happens on Server or the receiving Clients)
                    var manager3 = ModContent.GetInstance<GameManager>();
                    Gem capturedGem = gemType3 == 1 ? manager3.RedGem : manager3.BlueGem;
                    bool captureWasCaptured = capturedGem.IsCaptured;
                    int capturePreviousHeldBy = capturedGem.HeldBy;

                    if (gemType3 == 1)
                        manager3.RedGem.IsCaptured = isCaptured;
                    else
                        manager3.BlueGem.IsCaptured = isCaptured;

                    if (Main.netMode == NetmodeID.Server && isCaptured && !captureWasCaptured && capturePreviousHeldBy >= 0)
                    {
                        ReeseTimelineEvents.GemCaptured(gemType3, capturePreviousHeldBy);
                        manager3.RecordGemCapture(capturePreviousHeldBy);
                    }

                    // 2. If the Server received this from a client, it must tell all other clients
                    if (Main.netMode == NetmodeID.Server) {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.UpdateIsCaptured);
                        packet.Write(gemType3);
                        packet.Write(isCaptured);
                        // ignoreClient: whoAmI ensures we don't send the data back to the person who just sent it to us
                        packet.Send(-1, whoAmI); 
                    }
                    break;
                case (byte)MessageType.SyncGemState:
                {
                    int gemId = reader.ReadInt32();
                    bool snapshotIsHeld = reader.ReadBoolean();
                    int snapshotHeldBy = reader.ReadInt32();
                    bool snapshotIsCaptured = reader.ReadBoolean();

                    ApplyGemStateSnapshot(gemId, snapshotIsHeld, snapshotHeldBy, snapshotIsCaptured);
                    break;
                }


                case (byte)MessageType.ClearInventory:
                    int playerIdxx = reader.ReadInt32();
                    var manager4 = ModContent.GetInstance<GameManager>();

                    manager4.ClearPlayerInventory(playerIdxx);

                     if (Main.netMode == NetmodeID.Server) {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.ClearInventory);
                        packet.Write(playerIdxx);
                        // ignoreClient: whoAmI ensures we don't send the data back to the person who just sent it to us
                        packet.Send(-1, whoAmI); 
                    }
                    break;

                case (byte)MessageType.GiveLobbyMobility:
                {
                    int mobilityPlayerIndex = reader.ReadInt32();
                    Main.player[mobilityPlayerIndex].armor[3] = new Item(158, 1);
                    Main.player[mobilityPlayerIndex].armor[4] = new Item(987, 1);
                    Main.player[mobilityPlayerIndex].armor[5] = new Item(3097, 1);

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.GiveLobbyMobility);
                        packet.Write(mobilityPlayerIndex);
                        packet.Send(-1, whoAmI);
                    }

                    break;
                }

                // mainly used for clown ability
                case (byte)MessageType.RequestTeleport:
                    // teleport on server
                    var id2 = reader.ReadInt32();
                    int tpX2 = reader.ReadInt32();
                    int tpY2 = reader.ReadInt32();
                    var ply = Main.player[id2];
                    ply.Teleport(new Vector2(tpX2, tpY2));
                    Console.WriteLine("Server Received Teleport!");
                    // then tell all clients they were teleported
                    ModPacket packet2 = mod.GetPacket();
                    packet2.Write((byte)MessageType.ServerTeleport);
                    packet2.Write(ply.whoAmI);
                    packet2.Write(tpX2);
                    packet2.Write(tpY2);
                    packet2.Send(-1);
                    break;

                case (byte)MessageType.RequestMaxHealth:
                    // teleport on server
                    int sender = reader.ReadInt32();
                    int newMax = reader.ReadInt32();
                    var playerToEdit = Main.player[sender];
                    playerToEdit.statLifeMax = newMax;
                    playerToEdit.statLifeMax2 = newMax;
                    break;
                case (byte)MessageType.UpdatePickedClass:
                    int plyrIndx = reader.ReadInt32();
                    bool pickedClass = reader.ReadBoolean();
                    var playerManage = Main.player[plyrIndx].GetModPlayer<PlayerManager>();
                    playerManage.pickedClass = pickedClass;
                    break;
                case (byte)MessageType.RequestTeamChange:
                    int target = reader.ReadInt32();
                    int requestedTeam = reader.ReadInt32();

                    if (requestedTeam == -1) //If call is for pubsconfig (gives random team)
                    {
                        int red = 0, blue = 0;
                        foreach (Player p in Main.player)
                        {
                            if (p.active && !p.dead && p.whoAmI != target)
                            {
                                if (p.team == 1) red++;
                                else if (p.team == 3) blue++;
                            }
                        }
                        requestedTeam = red < blue ? 1 : (blue < red ? 3 : (Main.rand.NextBool() ? 1 : 3));
                    }

                    ModContent.GetInstance<GameManager>().HandlePlayerTeamChange(target, requestedTeam);
                    Console.WriteLine($"[TeamChange] Player team changed by COMMAND: {Main.player[target].name} (player {target}) to {GetTeamName(requestedTeam)}");
                    break;

                case (byte)MessageType.RequestEnterSpectator:
                    int spectatorPlayerIndex = reader.ReadInt32();
                    manager.SetPlayerSpectator(spectatorPlayerIndex, true);
                    Console.WriteLine($"Server Received Enter Spectator Request from player {spectatorPlayerIndex}!");
                    break;

                case (byte)MessageType.RequestExitSpectator:
                    int exitSpectatorPlayerIndex = reader.ReadInt32();
                    manager.SetPlayerSpectator(exitSpectatorPlayerIndex, false);
                    Console.WriteLine($"Server Received Exit Spectator Request from player {exitSpectatorPlayerIndex}!");
                    break;

                case (byte)MessageType.ExitClassSelection:
                    int exitClassPlayerIndex = reader.ReadInt32();
                    manager.endPlayerClassSelection(exitClassPlayerIndex);
                    Console.WriteLine($"Server Received Exit Class Selection from player {exitClassPlayerIndex}!");
                    break;

                case (byte)MessageType.EnterClassSelection:
                    int enterClassIndex = reader.ReadInt32();
                    bool enterGameStart = reader.ReadBoolean();
                    manager.startPlayerClassSelection(enterClassIndex, enterGameStart);
                    Console.WriteLine($"Server Received Enter Class Selection from player {enterClassIndex}, gameStart: {enterGameStart}!");
                    break;

                // Server->Client Packets (these cases will run on the Client)
                case (byte)MessageType.ServerGameStart:
                    GameInfo.matchStage = 1;
                    Console.WriteLine("Client Received Game Start!");
                    break;
                case (byte)MessageType.ServerGameEnd:
                    GameInfo.matchStage = 0;
                    Console.WriteLine("Client Received Game End!");
                    break;
                case (byte)MessageType.ServerTeleport:
                    var id = reader.ReadInt32();
                    int tpX = reader.ReadInt32();
                    int tpY = reader.ReadInt32();
                    //Main.NewText($"CLIENT: Received ServerTeleport packet for player {id} to ({tpX}, {tpY}), myPlayer: {Main.myPlayer}", Color.Yellow);
                    if (id == Main.myPlayer)
                    {
                        Vector2 oldPos = Main.player[id].position;
                        Main.player[id].Teleport(new Vector2(tpX, tpY));
                        Vector2 newPos = Main.player[id].position;
                        // Others only hear where a player is when that player's controls change, so say it now.
                        NetMessage.SendData(MessageID.PlayerControls, number: id);
                        //Main.NewText($"CLIENT: Teleported from {oldPos} to {newPos}!", Color.Green);
                    }
                    else
                    {
                        //Main.NewText($"CLIENT: Ignoring teleport packet - not for local player", Color.Orange);
                    }
                    break;
                case (byte)MessageType.ServerSetSpawn:
                    var localPlayer = Main.player[Main.myPlayer];
                    int spawnX = reader.ReadInt32();
                    int spawnY = reader.ReadInt32();
                    localPlayer.ChangeSpawn(spawnX, spawnY);
                    Console.WriteLine("Client Received Spawn Update!");
                    break;

                // Gems Status Updates
                case (byte)MessageType.ServerGameUpdate:
                    // Populate GameInfo fields
                    GameInfo.matchTime = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateMatchStage:
                    GameInfo.matchStage = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateBlueGemX:
                    GameInfo.blueGemX = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateRedGemX:
                    GameInfo.redGemX = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateBlueGemCarrier:
                {
                    string blueGemCarrier = reader.ReadString();
                    string blueGemCarrierName = reader.ReadString();
                    GameInfo.blueGemCarrier = blueGemCarrier;
                    GameInfo.blueGemCarrierName = blueGemCarrierName;

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket updateCarrier = mod.GetPacket();
                        updateCarrier.Write((byte)MessageType.UpdateBlueGemCarrier);
                        updateCarrier.Write(blueGemCarrier);
                        updateCarrier.Write(blueGemCarrierName);
                        updateCarrier.Send();
                    }
                    break;
                }
                case (byte)MessageType.UpdateRedGemCarrier:
                {
                    string redGemCarrier = reader.ReadString();
                    string redGemCarrierName = reader.ReadString();
                    GameInfo.redGemCarrier = redGemCarrier;
                    GameInfo.redGemCarrierName = redGemCarrierName;

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket updateCarrier = mod.GetPacket();
                        updateCarrier.Write((byte)MessageType.UpdateRedGemCarrier);
                        updateCarrier.Write(redGemCarrier);
                        updateCarrier.Write(redGemCarrierName);
                        updateCarrier.Send();
                    }

                    break;
                }
                case (byte)MessageType.UpdateOvertime:
                    GameInfo.overtime = reader.ReadBoolean();
                    break;
                case (byte)MessageType.UpdateMapName:
                    GameInfo.mapName = reader.ReadString();
                    break;
                case (byte)MessageType.UpdateBlueTeamSize:
                    GameInfo.blueTeamSize = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateRedTeamSize:
                    GameInfo.redTeamSize = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateMatchStartTime:
                    GameInfo.matchStartTime = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateBlueCaptures:
                    GameInfo.blueCaptures = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateRedCaptures:
                    GameInfo.redCaptures = reader.ReadInt32();
                    break;
                case (byte)MessageType.UpdateBlueFurthest:
                    GameInfo.blueFurthest = reader.ReadSingle();
                    break;
                case (byte)MessageType.UpdateRedFurthest:
                    GameInfo.redFurthest = reader.ReadSingle();
                    break;
                case (byte)MessageType.UpdatePaused:
                    GameInfo.paused = reader.ReadBoolean();
                    break;
                case (byte)MessageType.RequestMatchTime:
                    GameInfo.matchTime = reader.ReadInt32();
                    break;
                case (byte)MessageType.RequestSyncGameInfo:
                    int playerCalling = reader.ReadInt32();
                    ModContent.GetInstance<GameManager>().SyncGameInfo(playerCalling);
                    break;
                case (byte)MessageType.SyncGameInformation:
                    GameInfo.matchStage = reader.ReadInt32();
                    GameInfo.matchTime = reader.ReadInt32();
                    GameInfo.overtime = reader.ReadBoolean();
                    GameInfo.blueGemX = reader.ReadInt32();
                    GameInfo.redGemX = reader.ReadInt32();
                    GameInfo.blueGemCarrier = reader.ReadString();
                    GameInfo.redGemCarrier = reader.ReadString();
                    GameInfo.mapName = reader.ReadString();
                    GameInfo.blueTeamSize = reader.ReadInt32();
                    GameInfo.redTeamSize = reader.ReadInt32();
                    GameInfo.matchStartTime = reader.ReadInt32();
                    GameInfo.blueCaptures = reader.ReadInt32();
                    GameInfo.redCaptures = reader.ReadInt32();
                    GameInfo.blueFurthest = reader.ReadSingle();
                    GameInfo.redFurthest = reader.ReadSingle();
                    GameInfo.paused = reader.ReadBoolean();
                    GameInfo.blueGemCarrierName = reader.ReadString();
                    GameInfo.redGemCarrierName = reader.ReadString();

                    break;
                case (byte)MessageType.SyncAbilityAttributes:
                    int playerindd = reader.ReadInt32();
                    int cooldown = reader.ReadInt32();
                    int cooldown2 = reader.ReadInt32();
                    int cooldown3 = reader.ReadInt32();
                    bool class1UsedLuminite = reader.ReadBoolean();
                    int class2PassiveCounter = reader.ReadInt32();
                    int class2AbilityTimer = reader.ReadInt32();
                    int class3SpawnTimer = reader.ReadInt32();
                    bool class3PendingSpawn = reader.ReadBoolean();
                    int class4BuffTimer = reader.ReadInt32();
                    bool class4PendingBuffs = reader.ReadBoolean();
                    int class5EndTimer = reader.ReadInt32();
                    bool class5PendingBuffs = reader.ReadBoolean();
                    int class7HitCounter = reader.ReadInt32();
                    int class7EndTimer = reader.ReadInt32();
                    int class8HP = reader.ReadInt32();
                    bool psychicActive = reader.ReadBoolean();
                    int class11EndTimer = reader.ReadInt32();
                    int class12SwapTimer = reader.ReadInt32();
                    int class12ClosestDist = reader.ReadInt32();
                    int class13EndTimer = reader.ReadInt32();
                    int class15AbilityTimer = reader.ReadInt32();
                    int mutantState = reader.ReadInt32();
                    int class17EndTimer = reader.ReadInt32();

                    if (playerindd == Main.myPlayer)
                    {
                        var abils = Main.player[playerindd].GetModPlayer<Abilities>();

                        abils.cooldown = cooldown;
                        abils.cooldown2 = cooldown2;
                        abils.cooldown3 = cooldown3;
                        abils.class1UsedLuminite = class1UsedLuminite;
                        abils.class2PassiveCounter = class2PassiveCounter;
                        abils.class2AbilityTimer = class2AbilityTimer;
                        abils.class3SpawnTimer = class3SpawnTimer;
                        abils.class3PendingSpawn = class3PendingSpawn;
                        abils.class4BuffTimer = class4BuffTimer;
                        abils.class4PendingBuffs = class4PendingBuffs;
                        abils.class5EndTimer = class5EndTimer;
                        abils.class5PendingBuffs = class5PendingBuffs;
                        abils.class7HitCounter = class7HitCounter;
                        abils.class7EndTimer = class7EndTimer;
                        abils.class8HP = class8HP;
                        abils.psychicActive = psychicActive;
                        abils.class11EndTimer = class11EndTimer;
                        abils.class12SwapTimer = class12SwapTimer;
                        abils.class12ClosestDist = class12ClosestDist;
                        abils.class13EndTimer = class13EndTimer;
                        abils.class15AbilityTimer = class15AbilityTimer;
                        abils.mutantState = mutantState;
                        Main.player[playerindd].GetModPlayer<MutantAbilityPlayer>().ResetState();
                        abils.class17EndTimer = class17EndTimer;
                    }
                    break;
                case (byte)MessageType.SyncClassSystemAttributes:
                    int playerIndd = reader.ReadInt32();
                    int blockCounter = reader.ReadInt32();
                    int bombCounter = reader.ReadInt32();
                    int fishCounter = reader.ReadInt32();
                    int bugCounter = reader.ReadInt32();

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket classSystemPacket = ModContent.GetInstance<CTG2>().GetPacket();
                        classSystemPacket.Write((byte)MessageType.SyncClassSystemAttributes);
                        classSystemPacket.Write(playerIndd);
                        classSystemPacket.Write(blockCounter);
                        classSystemPacket.Write(bombCounter);
                        classSystemPacket.Write(fishCounter);
                        classSystemPacket.Write(bugCounter);
                        classSystemPacket.Send(toClient: playerIndd);
                    }

                    var sys = Main.player[playerIndd].GetModPlayer<ClassSystem>();

                    sys.blockCounter = blockCounter;
                    sys.bombCounter = bombCounter;
                    sys.fishCounter = fishCounter;
                    sys.bugCounter = bugCounter;

                    break;
            
                case (byte)MessageType.ServerSpectatorUpdate:
                    int playerIndex = reader.ReadInt32();
                    bool isSpectator = reader.ReadBoolean();
                    if (playerIndex == Main.myPlayer)
                    {
                        Main.player[playerIndex].ghost = isSpectator;
                        if (isSpectator)
                        {
                            Main.player[playerIndex].respawnTimer = 9999;
                            Main.player[playerIndex].team = 0;
                        }
                        else
                        {
                            Main.player[playerIndex].respawnTimer = 0;
                        }
                    }
                    Console.WriteLine($"Client Received Spectator Update: Player {playerIndex} is now {(isSpectator ? "spectator" : "active")}!");
                    break;

                case (byte)MessageType.UpdatePlayerTeam:
                    int playerIdx = reader.ReadInt32();
                    int newTeamID = reader.ReadInt32();
                    if (playerIdx == Main.myPlayer)
                    {
                        var playerManager = Main.player[playerIdx].GetModPlayer<PlayerManager>();
                        playerManager.team = newTeamID;
                        Console.WriteLine($"Client: Updated PlayerManager team to {newTeamID}");
                    }
                    break;

                case (byte)MessageType.SetClassSelectionTime:
                    int targetPlayerIdx = reader.ReadInt32();
                    double classTime = reader.ReadDouble();
                    if (targetPlayerIdx == Main.myPlayer)
                    {
                        PlayerManager.setPlayerClassSelectionTime(targetPlayerIdx, classTime);
                        Console.WriteLine($"Client: Set class selection time to {classTime}");
                    }
                    break;

                case (byte)MessageType.UpdatePlayerState:
                    int statePlayerIdx = reader.ReadInt32();
                    byte newState = reader.ReadByte();
                    //Main.NewText($"CLIENT: Received UpdatePlayerState packet for player {statePlayerIdx}, state: {(PlayerManager.PlayerState)newState}, myPlayer: {Main.myPlayer}", Color.Yellow);
                    if (statePlayerIdx == Main.myPlayer)
                    {
                        var playerManager = Main.player[statePlayerIdx].GetModPlayer<PlayerManager>();
                        var targetState = (PlayerManager.PlayerState)newState;

                        // If entering ClassSelection state, determine if this is game start based on match stage
                        if (targetState == PlayerManager.PlayerState.ClassSelection)
                        {
                            bool isGameStart = (GameInfo.matchStage == 1); // Stage 1 = Class Selection during game start
                            playerManager.HandleEnterClassSelection(isGameStart);
                            //Main.NewText($"CLIENT: Entering class selection, isGameStart: {isGameStart}, matchStage: {GameInfo.matchStage}", Color.Cyan);
                        }
                        else if (targetState == PlayerManager.PlayerState.Active)
                        {
                            playerManager.HandleExitClassSelection();
                        }
                        else
                        {
                            playerManager.changePlayerState(targetState);
                        }

                        //Main.NewText($"CLIENT: Updated player state to {targetState}", Color.Green);
                    }
                    else
                    {
                        //Main.NewText($"CLIENT: Ignoring state update packet - not for local player", Color.Orange);
                    }
                    break;

                case (byte)MessageType.UpdatePlayerKDR:
                    int statePlayerIdxx = reader.ReadInt32();
                    int newKills = reader.ReadInt32();
                    int newDeaths = reader.ReadInt32();
                    int newDamage = reader.ReadInt32();

                    if (statePlayerIdxx == Main.myPlayer)
                    {
                        var playerManager = Main.player[statePlayerIdxx].GetModPlayer<PlayerManager>();

                        playerManager.kills = newKills;
                        playerManager.deaths = newDeaths;
                        playerManager.damage = newDamage;
                    }
                    break;

                case (byte)MessageType.SyncDamageBoard:
                {
                    DamageBoardData.Players.Clear();

                    int blueCount = reader.ReadInt32();
                    for (int i = 0; i < blueCount; i++)
                    {
                        DamageBoardData.Players.Add(new DamageBoardData.DamageBoardEntry
                        {
                            Name = reader.ReadString(),
                            Team = reader.ReadInt32(),
                            Kills = reader.ReadInt32(),
                            Deaths = reader.ReadInt32(),
                            Damage = reader.ReadInt32(),
                            DamageTaken = reader.ReadInt32()
                        });
                    }

                    int redCount = reader.ReadInt32();
                    for (int i = 0; i < redCount; i++)
                    {
                        DamageBoardData.Players.Add(new DamageBoardData.DamageBoardEntry
                        {
                            Name = reader.ReadString(),
                            Team = reader.ReadInt32(),
                            Kills = reader.ReadInt32(),
                            Deaths = reader.ReadInt32(),
                            Damage = reader.ReadInt32(),
                            DamageTaken = reader.ReadInt32()
                        });
                    }

                    DamageBoardData.Visible = true;
                    break;
                }

                case (byte)MessageType.UpdateRespawnTime:
                {
                    int playerIndexRespawn = reader.ReadInt32();
                    int respawnTime = reader.ReadInt32();

                    if (playerIndexRespawn == Main.myPlayer)
                    {
                        Main.player[playerIndexRespawn].respawnTimer = respawnTime;
                    }
                    break;
                }
                case (byte)MessageType.RequestViewMap:
                    int playerMapView = reader.ReadInt32();

                    // Get the map queue
                    var mapArray = manager.mapQueue.ToArray();

                    if (mapArray.Length == 0)
                    {
                        ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral("Map queue is empty."), Color.Gray, playerMapView);
                    }
                    else
                    {
                        ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral($"=== Map Queue ({mapArray.Length} maps) ==="), Color.Yellow, playerMapView);

                        for (int i = 0; i < mapArray.Length; i++)
                        {
                            ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral($"{i + 1}. {mapArray[i]}"), Color.Yellow, playerMapView);
                        }
                    }

                    Console.WriteLine($"Server: Sent map queue ({mapArray.Length} maps) to player {playerMapView}");
                    break;
                case (byte)MessageType.RequestTeamChat:
                {
                    if (Main.netMode != NetmodeID.Server)
                        return;

                    int playerWhoTalked = reader.ReadInt32(); // use sender
                    string teamMessage = reader.ReadString();

                    Player senderPlayer = Main.player[playerWhoTalked];

                    if (!senderPlayer.active)
                        return;

                    int senderTeam = senderPlayer.team;

                    if (senderTeam == 0)
                    {
                        ChatHelper.SendChatMessageToClient(
                            NetworkText.FromLiteral("You are not on a team!"),
                            Color.Red,
                            playerWhoTalked
                        );
                        return;
                    }

                    int senderID = senderPlayer.whoAmI;

                    Color teamColor = GetTeamColor(senderID);

                    string formattedMessage = $"[TEAM CHAT] <{senderPlayer.name}> {teamMessage}";

                    foreach (Player teamPlayer in Main.player)
                    {
                        if (teamPlayer.active && teamPlayer.team == senderTeam)
                        {
                            ChatHelper.SendChatMessageToClient(
                                NetworkText.FromLiteral(formattedMessage),
                                teamColor,
                                teamPlayer.whoAmI
                            );
                        }
                    }

                    break;
                }
                case (byte)MessageType.RequestClassSelection:
                    int playerSelecting = reader.ReadInt32();
                    string classSelected = reader.ReadString();

                    // Get the player who sent the message
                    var selectingPlayer = Main.player[playerSelecting];
                    if (!selectingPlayer.active)
                    {
                        Console.WriteLine($"Invalid player {playerSelecting} tried to pick a class");
                        break;
                    }

                    int team = selectingPlayer.team;

                    // Record the pick on the server and mirror it to every client, so class-dependent
                    // logic is no longer limited to the picking player's own client.
                    SetPlayerClass(playerSelecting, classSelected);

                    string formattedMsg = $"{selectingPlayer.name} picked {classSelected}";

                    foreach (Player team_player in Main.player)
                    {
                        if (team_player.active && team_player.team == team)
                            ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral(formattedMsg), Color.Yellow, team_player.whoAmI);
                    }
                    break;
                case (byte)MessageType.SyncPlayerClass:
                {
                    int classPlayerIndex = reader.ReadByte();
                    string syncedClassName = reader.ReadString();

                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        SetPlayerClass(classPlayerIndex, syncedClassName, broadcast: false);

                    break;
                }
                case (byte)MessageType.SyncOfferings:
                {
                    int offeringsPlayer = reader.ReadByte();
                    int offeringCount = reader.ReadByte();

                    if (Main.netMode == NetmodeID.MultiplayerClient && offeringsPlayer < Main.maxPlayers)
                        Main.player[offeringsPlayer].GetModPlayer<global::CTG2.Content.Leveling.PlayerOfferings>().Receive(offeringCount);

                    break;
                }
                case (byte)MessageType.SyncTestMode:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        global::CTG2.Content.Commands.TestMode.Receive(reader);

                    break;
                }
                case (byte)MessageType.GrantAvalon:
                {
                    int avalonTarget = reader.ReadByte();
                    if (avalonTarget >= Main.maxPlayers) break;

                    if (Main.netMode == NetmodeID.Server)
                    {
                        // Only a Paladin on the target's own team can grant it (the sender is whoAmI, never a client-supplied index).
                        Player caster = Main.player[whoAmI];
                        Player buffed = Main.player[avalonTarget];
                        if (!buffed.active || buffed.dead || caster.team == 0 || caster.team != buffed.team || avalonTarget == whoAmI) break;

                        ModPacket grant = mod.GetPacket();
                        grant.Write((byte)MessageType.GrantAvalon);
                        grant.Write((byte)avalonTarget);
                        grant.Send(avalonTarget);
                    }
                    else
                    {
                        Main.LocalPlayer.AddBuff(ModContent.BuffType<global::CTG2.Content.Buffs.WardOfAvalon>(), PaladinAbilityPlayer.AvalonBuffTicks);
                    }

                    break;
                }
                case (byte)MessageType.SpineHealText:
                {
                    int healed = reader.ReadByte();
                    int amount = reader.ReadInt16();
                    if (Main.netMode == NetmodeID.Server) healed = whoAmI; // never a client-supplied index
                    if (healed >= Main.maxPlayers) break;

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket healRelay = mod.GetPacket();
                        healRelay.Write((byte)MessageType.SpineHealText);
                        healRelay.Write((byte)healed);
                        healRelay.Write((short)amount);
                        healRelay.Send(-1, healed);
                    }
                    else
                    {
                        global::CTG2.Content.Items.RottedSpinePlayer.ShowHeal(Main.player[healed], amount);
                    }

                    break;
                }
                case (byte)MessageType.SpineFling:
                {
                    int flung = reader.ReadByte();
                    bool flinging = reader.ReadBoolean();
                    Vector2 flingSpeed = reader.ReadVector2();
                    Vector2 flingPosition = reader.ReadVector2();
                    if (Main.netMode == NetmodeID.Server) flung = whoAmI; // never a client-supplied index
                    if (flung >= Main.maxPlayers) break;

                    Main.player[flung].GetModPlayer<global::CTG2.Content.Items.RottedSpinePlayer>().ApplyRemoteFling(flinging, flingSpeed, flingPosition);

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket flingRelay = mod.GetPacket();
                        flingRelay.Write((byte)MessageType.SpineFling);
                        flingRelay.Write((byte)flung);
                        flingRelay.Write(flinging);
                        flingRelay.WriteVector2(flingSpeed);
                        flingRelay.WriteVector2(flingPosition);
                        flingRelay.Send(-1, flung);
                    }

                    break;
                }
                case (byte)MessageType.PaladinDash:
                {
                    int dashOwner = Main.netMode == NetmodeID.Server ? whoAmI : reader.ReadByte();
                    if (Main.netMode == NetmodeID.Server) reader.ReadByte();
                    if (dashOwner >= Main.maxPlayers) break;

                    bool dashActive = reader.ReadBoolean();
                    Vector2 dashVelocity = reader.ReadVector2();
                    Vector2 dashPosition = reader.ReadVector2();

                    Main.player[dashOwner].GetModPlayer<global::CTG2.Content.Items.PaladinAbilityPlayer>().ApplyRemoteDash(dashActive, dashVelocity, dashPosition);

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket dashRelay = mod.GetPacket();
                        dashRelay.Write((byte)MessageType.PaladinDash);
                        dashRelay.Write((byte)dashOwner);
                        dashRelay.Write(dashActive);
                        dashRelay.WriteVector2(dashVelocity);
                        dashRelay.WriteVector2(dashPosition);
                        dashRelay.Send(-1, dashOwner);
                    }

                    break;
                }
                case (byte)MessageType.TikiTotemSpend:
                {
                    int totemIndex = reader.ReadInt32();
                    int basisPoints = reader.ReadUInt16();
                    bool spore = reader.ReadBoolean();
                    if (Main.netMode != NetmodeID.Server) break;
                    if (totemIndex < 0 || totemIndex >= Main.maxNPCs) break;

                    TikiTotem.Spend(Main.npc[totemIndex], whoAmI, basisPoints, spore);
                    break;
                }
                case (byte)MessageType.TikiThrowTotem:
                {
                    Vector2 throwStart = reader.ReadVector2();
                    Vector2 throwTarget = reader.ReadVector2();
                    int throwTeam = reader.ReadInt32();
                    int throwPercent = reader.ReadInt32();
                    if (Main.netMode != NetmodeID.Server) break;

                    TikiTotem.Throw(whoAmI, throwTeam, throwPercent, throwStart, throwTarget);
                    break;
                }
                case (byte)MessageType.TikiResummonTotem:
                {
                    Vector2 resummonStart = reader.ReadVector2();
                    Vector2 resummonTarget = reader.ReadVector2();
                    if (Main.netMode != NetmodeID.Server) break;

                    TikiTotem.Resummon(whoAmI, resummonStart, resummonTarget);
                    break;
                }
                case (byte)MessageType.SyncPaladinShield:
                {
                    // The sender is authoritative for its own shield; never trust a client-supplied index.
                    int shieldOwner = Main.netMode == NetmodeID.Server ? whoAmI : reader.ReadByte();
                    if (Main.netMode == NetmodeID.Server) reader.ReadByte();

                    var shieldState = Main.player[shieldOwner].GetModPlayer<global::CTG2.Content.Items.PaladinShieldPlayer>();
                    shieldState.Receive(reader);

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket relay = mod.GetPacket();
                        relay.Write((byte)MessageType.SyncPaladinShield);
                        relay.Write((byte)shieldOwner);
                        relay.Write(shieldState.Up);
                        relay.Write(shieldState.Bashing);
                        relay.Write((byte)Math.Clamp((int)Math.Round((shieldState.AimAngle / MathHelper.TwoPi + 0.5f) * 255f), 0, 255));
                        relay.Write((byte)Math.Clamp((int)Math.Round(shieldState.Health), 0, 255));
                        relay.Send(-1, shieldOwner);
                    }

                    break;
                }
                case (byte)MessageType.BarrierFallen:
                {
                    reader.ReadByte(); // the barrier's team, for later use

                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        global::CTG2.Content.Leveling.BarrierSystem.PlayFallSound();

                    break;
                }
                case (byte)MessageType.AltarProgress:
                {
                    int percent = reader.ReadByte();

                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        global::CTG2.Content.Leveling.AltarSystem.ReceiveProgress(percent);

                    break;
                }
                case (byte)MessageType.SyncPlayerXp:
                {
                    int xpPlayerIndex = reader.ReadByte();
                    int syncedXp = reader.ReadInt32();
                    int syncedMobKills = reader.ReadUInt16();

                    if (Main.netMode == NetmodeID.MultiplayerClient && xpPlayerIndex >= 0 && xpPlayerIndex < Main.maxPlayers)
                        Main.player[xpPlayerIndex].GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().ReceiveXp(syncedXp, syncedMobKills);

                    break;
                }
                case (byte)MessageType.RequestAudio:
                {
                    string filepath = reader.ReadString();

                    if (Main.netMode == NetmodeID.Server)
                    {
                        // Forward to all clients
                        ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
                        packet.Write((byte)MessageType.RequestAudio);
                        packet.Write(filepath);
                        packet.Send(); // -1 = all clients
                    }
                    else
                    {
                        SoundStyle sound = new SoundStyle(filepath);
                        SoundEngine.PlaySound(sound);
                    }
                    break;
                }
                case (byte)MessageType.RequestAudioClientSide:
                    string filepathh = reader.ReadString();
                    var audoMod = ModContent.GetInstance<CTG2>();
                    ModPacket audoPacket = audoMod.GetPacket();
                    audoPacket.Write((byte)MessageType.AudioClientSide);
                    audoPacket.Write(filepathh);
                    audoPacket.Send();
                    break;
                case (byte)MessageType.AudioClientSide:
                    string filepathhh = reader.ReadString();
                    SoundStyle sounddd = new SoundStyle(filepathhh);
                    SoundEngine.PlaySound(sounddd);
                    break;
                case (byte)MessageType.RequestAudioToClient:
                    string filepa = reader.ReadString();
                    int playerIndx = reader.ReadInt32();

                    var audMod = ModContent.GetInstance<CTG2>();
                    ModPacket audioPacket = audMod.GetPacket();
                    audioPacket.Write((byte)MessageType.RequestAudioToClientPacket);
                    audioPacket.Write(filepa);
                    audioPacket.Send(toClient: playerIndx);
                    break;
                case (byte)MessageType.RequestAudioToClientPacket:
                    string filep = reader.ReadString();
                    SoundStyle soun = new SoundStyle(filep);
                    SoundEngine.PlaySound(soun);
                    break;
                case (byte)MessageType.RequestDie:
                    int playerWhoDies = reader.ReadInt32();

                    // Get the player who wants to die
                    var dyingPlayer = Main.player[playerWhoDies];
                    if (!dyingPlayer.active)
                    {
                        Console.WriteLine($"Invalid player {playerWhoDies} tried to die");
                        break;
                    }


                    dyingPlayer.KillMe(Terraria.DataStructures.PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{dyingPlayer.name} committed suicide")), 9999, 0);

                    // Sync the death to all clients
                    NetworkText deathText = NetworkText.FromLiteral($"{dyingPlayer.name} committed suicide");
                    NetMessage.SendData(MessageID.PlayerDeathV2, -1, -1, deathText, playerWhoDies, 0f, 0f, 0f);
                    Console.WriteLine($"Server: Player {dyingPlayer.name} killed themselves");
                    break;

                case (byte)MessageType.RequestKill:
                    int adminPlayer = reader.ReadInt32();
                    string targetPlayerName = reader.ReadString();

                    // Find the target player by name
                    Player targetPlayer = null;
                    foreach (Player p in Main.player)
                    {
                        if (p.active && p.name.Equals(targetPlayerName, StringComparison.Ordinal))
                        {
                            targetPlayer = p;
                            break;
                        }
                    }

                    if (targetPlayer == null)
                    {
                        ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral($"Player '{targetPlayerName}' not found or not online."), Color.Red, adminPlayer);
                        break;
                    }

                    var adminPlayerObj = Main.player[adminPlayer];


                    targetPlayer.KillMe(Terraria.DataStructures.PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{targetPlayer.name} was killed by admin {adminPlayerObj.name}")), 9999, 0);

                    // Sync the death to all clients
                    NetworkText killDeathText = NetworkText.FromLiteral($"{targetPlayer.name} was killed by admin {adminPlayerObj.name}");
                    NetMessage.SendData(MessageID.PlayerDeathV2, -1, -1, killDeathText, targetPlayer.whoAmI, 0f, 0f, 0f);

                    ChatHelper.SendChatMessageToClient(NetworkText.FromLiteral($"Killed player {targetPlayer.name}"), Color.Green, adminPlayer);

                    Console.WriteLine($"Server: Admin {adminPlayerObj.name} killed player {targetPlayer.name}");
                    break;
                case (byte)MessageType.RequestWeb:
                    int webPlayerIndex = reader.ReadInt32();
                    int webTimeInTicks = reader.ReadInt32();

                    // Get the player to web
                    var playerToWeb = Main.player[webPlayerIndex];
                    if (!playerToWeb.active)
                    {
                        Console.WriteLine($"Invalid player {webPlayerIndex} tried to be webbed");
                        break;
                    }


                    playerToWeb.AddBuff(BuffID.Webbed, webTimeInTicks);
                    NetMessage.SendData(MessageID.AddPlayerBuff, -1, -1, null, webPlayerIndex, BuffID.Webbed, webTimeInTicks);

                    Console.WriteLine($"Server: Webbed player {playerToWeb.name} for {webTimeInTicks / 60} seconds");
                    break;

                case (byte)MessageType.RequestSyncStats:
                {
                    int fromWho = reader.ReadInt32();
                    var modPlayer = Main.player[fromWho].GetModPlayer<ClassSystem>();
                    modPlayer.ReceiveSync(reader);

                    if (Main.netMode == NetmodeID.Server)
                    {
                        modPlayer.SyncPlayer(-1, fromWho);
                    }
                    //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"sync called once"), Color.Orange);
                    break;
                }
                case (byte)MessageType.SyncFlightTime:
                {
                    int playerID = reader.ReadInt32();
                    int duration = reader.ReadInt32();

                    var fuel = Main.player[playerID].GetModPlayer<PlanetaryExplorationGearPlayer>();
                    fuel.flightTimeRemaining = duration;

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket audioPacketSelf = mod.GetPacket();
                        audioPacketSelf.Write((byte)MessageType.SyncFlightTime);
                        audioPacketSelf.Write(playerID);
                        audioPacketSelf.Write(duration);
                        audioPacketSelf.Send(-1);

                    }
                    //ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"sync called once"), Color.Orange);
                    break;
                }
                case (byte)MessageType.SyncPlayerArmor:
                    byte playerIDd = reader.ReadByte();
                    Player targetd = Main.player[playerIDd];
                    for (int i = 0; i < targetd.armor.Length; i++)
                    {
                        short netID = reader.ReadInt16();
                        byte prefix = reader.ReadByte();
                        targetd.armor[i].SetDefaults(netID);
                        targetd.armor[i].Prefix(prefix);
                    }
                    for (int j = 0; j < targetd.dye.Length; j++)
                    {
                        short netID = reader.ReadInt16();
                        targetd.dye[j].SetDefaults(netID);
                    }
                    break;
                case (byte)MessageType.RequestFullHeal:
                    {
                        int plyrindex = reader.ReadInt32();
                        Main.player[plyrindex].Heal(200);
                        Main.player[plyrindex].statMana = Main.player[plyrindex].statManaMax2;
                    }
                    break;
                case (byte)MessageType.RequestHeal:
                {
                    if (Main.netMode != NetmodeID.Server)
                        break;
                
                    int plyrindex = reader.ReadInt32();
                    int amt = reader.ReadInt32();
                
                    Player player = Main.player[plyrindex];
                    if (!player.active)
                        break;
                
                    // Server heals
                    player.Heal(amt);
                
                    // Sync to all clients (including sender)
                    ModPacket packet = GetPacket();
                    packet.Write((byte)MessageType.SyncHeal);
                    packet.Write(plyrindex);
                    packet.Write(amt);
                    packet.Send();

                    break;
                }

                case (byte)MessageType.SyncHeal:
                {
                    // SERVER -> CLIENTS ONLY
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                        break;
                
                    int playerID = reader.ReadInt32();
                    int amount = reader.ReadInt32();
                
                    Player player = Main.player[playerID];
                    if (!player.active)
                        break;
                
                    player.Heal(amount);
                    break;
                }

                case (byte)MessageType.RequestMana:
                {
                    if (Main.netMode != NetmodeID.Server)
                        break;
                
                    int plyrindex = reader.ReadInt32();
                    int amt = reader.ReadInt32();
                
                    Player player = Main.player[plyrindex];
                    if (!player.active)
                        break;
                
                    // Server heals
                    player.statMana = Math.Min(player.statManaMax2, player.statMana + amt);
                
                    // Sync to all clients (including sender)
                    ModPacket packet = GetPacket();
                    packet.Write((byte)MessageType.SyncMana);
                    packet.Write(plyrindex);
                    packet.Write(amt);
                    packet.Send();

                    break;
                }

                case (byte)MessageType.SyncMana:
                {
                    // SERVER -> CLIENTS ONLY
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                        break;
                
                    int playerID = reader.ReadInt32();
                    int amount = reader.ReadInt32();
                
                    Player player = Main.player[playerID];
                    if (!player.active)
                        break;
                
                    player.statMana = Math.Min(player.statManaMax2, player.statMana + amount);
                    break;
                }

                // ...existing code...
                case (byte)MessageType.RequestMute:
                {
                    int mutedPlayer = reader.ReadInt32();

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
                        packet.Write((byte)MessageType.Mute);
                        packet.Write(mutedPlayer);
                        packet.Send(-1);
                    }

                    break;
                }
                case (byte)MessageType.Mute:
                {
                    int mutedPlayer = reader.ReadInt32();

                    if (mutedPlayer == Main.myPlayer)
                    {
                        Main.NewText("You have been muted.", Color.Red);
                    }

                    Main.player[mutedPlayer].GetModPlayer<ChatPlayer>().IsMuted = true;

                    break;
                }
                case (byte)MessageType.RequestUnmute:
                {
                    int unmutedPlayer = reader.ReadInt32();

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
                        packet.Write((byte)MessageType.Unmute);
                        packet.Write(unmutedPlayer);
                        packet.Send(-1);
                    }

                    break;
                }
                case (byte)MessageType.Unmute:
                {
                    int unmutedPlayer = reader.ReadInt32();

                    if (unmutedPlayer == Main.myPlayer)
                    {
                        Main.NewText("You have been unmuted.", Color.Green);
                    }

                    Main.player[unmutedPlayer].GetModPlayer<ChatPlayer>().IsMuted = false;

                    break;
                }
                case (byte)MessageType.LateJoin:
                    {
                        int joiningPlayer = reader.ReadInt32();
                        if (manager.pubsConfig)
                        {
                            int redCount = 0, blueCount = 0;
                            foreach (Player p in Main.player)
                            {
                                if (p.active && !p.dead)
                                {
                                    if (p.team == 1) redCount++;
                                    else if (p.team == 3) blueCount++;
                                }
                            }

                            int teamno;
                            if (redCount < blueCount)
                                teamno = 1;
                            else if (blueCount < redCount)
                                teamno = 3;
                            else
                                teamno = Main.rand.NextBool() ? 1 : 3;

                            var teammod = ModContent.GetInstance<CTG2>();
                            ModPacket packet = teammod.GetPacket();
                            packet.Write((byte)MessageType.RequestTeamChange);
                            packet.Write(joiningPlayer);
                            packet.Write(teamno);
                            packet.Send();

                            manager.startPlayerClassSelection(joiningPlayer, true);
                        }
                        break;
                    }
                case (byte)MessageType.RequestGamemodeChange:
                    {
                        // Read the mode once
                        string mode = reader.ReadString();

                        if (Main.netMode == NetmodeID.Server)
                        {
                            ApplyGamemodeChange(mode, $"packet from player {whoAmI}");
                        }
                        else
                        {
                            var gmLocal = ModContent.GetInstance<GameManager>();
                            gmLocal.pubsConfig = mode == "pubs";
                            gmLocal.scrimsConfig = mode == "scrims" || mode == "beta";
                            gmLocal.rngConfig = mode == "rng";
                            gmLocal.betaConfig = mode == "beta";
                        }

                        break;
                    }
                case (byte)MessageType.UpdateGamemode:
                    {
                        string mode = reader.ReadString();
                        var gmClient = ModContent.GetInstance<GameManager>();
                        gmClient.pubsConfig = false;
                        gmClient.scrimsConfig = false;
                        gmClient.rngConfig = false;
                        gmClient.betaConfig = false;

                        if (mode == "pubs")
                            gmClient.pubsConfig = true;
                        else if (mode == "beta")
                        {
                            gmClient.betaConfig = true;
                            gmClient.scrimsConfig = true;
                        }
                        else if (mode == "scrims")
                            gmClient.scrimsConfig = true;
                        else if (mode == "rng")
                        {
                            gmClient.rngConfig = true;
                            gmClient.pubsConfig = true;
                        }

                        break;
                    }
                case (byte)MessageType.RequestBanPlayer:
                    ProcessRequestBanPlayer(ref reader, whoAmI);
                    break;
                case (byte)MessageType.RequestKickPlayer:
                    ProcessRequestKickPlayer(ref reader, whoAmI);
                    break;

                case (byte)MessageType.BlessingOfTheDragons:
                        byte plyNum = reader.ReadByte();
                        Player plyy = Main.player[plyNum];
                        BlessingOfTheDragonsPlayer dashPly = plyy.GetModPlayer<BlessingOfTheDragonsPlayer>();

                        dashPly.ReceiveDash(plyy, reader);

                        if (Main.netMode == NetmodeID.Server)
                            dashPly.SendDash(plyy.velocity, -1, whoAmI);

                        break;

                case (byte)MessageType.DASH:
                    {
                        byte plyNum1 = reader.ReadByte();
                        Player ply1 = Main.player[plyNum1];
                        DashPlayer3 dashPlyy = ply1.GetModPlayer<DashPlayer3>();
                        dashPlyy.RecieveDash(ply1, reader);
                        if (Main.netMode == 2)
                        {
                            dashPlyy.SendDash(-1, whoAmI);
                        }
                        break;
                    }

                case (byte)MessageType.FORCE_JUMP:
                    byte plyNum2 = reader.ReadByte();
                    Player ply2 = Main.player[plyNum2];
                    ply2.GetModPlayer<WallJumpPlayer>().RecieveForceJump(ply2, reader, whoAmI);
                    break;
                case (byte)MessageType.GRAB_KEYS:
                    {
                        byte plyNum3 = reader.ReadByte();
                        Player ply3 = Main.player[plyNum3];
                        WallJumpPlayer jumpPly = ply3.GetModPlayer<WallJumpPlayer>();
                        jumpPly.RecieveGrabKeys(ply3, reader);
                        if (Main.netMode == 2)
                        {
                            jumpPly.SendGrabKeys(-1, whoAmI);
                        }
                        break;
                    }

                case (byte)MessageType.UpdateMusic:
                    // if (Main.netMode == NetmodeID.MultiplayerClient)
                    // {
                    //     // Read the music path sent by the server.
                    //     string musicPath = reader.ReadString();
                    //     int newMusicId = -1;

                    //     if (!string.IsNullOrEmpty(musicPath) && ModContent.HasAsset(musicPath))
                    //     {
                    //         // Get the integer ID for the music path.
                    //         newMusicId = MusicLoader.GetMusicSlot(this, musicPath);
                    //     }
                    //     else
                    //     {
                    //         Logger.WarnFormat("errorM");
                    //     }

                    //     // Update the static variable in our biome.
                    //         GameMusicBiome.ChangeMusic(newMusicId);

                    //     // Manually trigger the music fade. This is important!
                    //     // Just changing the biome's property won't work if the biome is already active.
                    //     if (Main.curMusic != newMusicId)
                    //     {
                    //         Main.newMusic = newMusicId;
                    //     }
                    // }
                    break;
                case (byte)MessageType.SyncBiomeMusic:
                    int newMusicId = reader.ReadInt32();
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        //Main.newMusic = newMusicId;
                    }

                    break;
                    
                case (byte)MessageType.RequestDictAddAndSync:
                    string uuid = reader.ReadString();
                    if (!PlayerDataDictionary.ContainsKey(uuid)) //add and sync
                    {
                        PlayerData newPlayer = new PlayerData(uuid);
                        PlayerDataDictionary.Add(uuid, newPlayer);
                        ModPacket packet3 = ModContent.GetInstance<CTG2>().GetPacket();
                        packet3.Write((byte)MessageType.SyncDict);
                        packet3.Write(PlayerDataDictionary.Count);
                        foreach (var kv in PlayerDataDictionary)
                        {
                            packet3.Write(kv.Key);          
                            kv.Value.NetSend(packet3);      
                        }
                        packet3.Send(); //send new synced dictionary to all
                    }
                    else
                    { //only sync dont add
                        ModPacket packet4 = ModContent.GetInstance<CTG2>().GetPacket();
                        packet4.Write((byte)MessageType.SyncDict);
                        packet4.Write(PlayerDataDictionary.Count);
                        foreach (var kv in PlayerDataDictionary)
                        {
                            packet4.Write(kv.Key);          
                            kv.Value.NetSend(packet4);      
                        }
                        packet4.Send(toClient: whoAmI); //since player already existed just send current dictionary 
                    }
                    break;

                case (byte)MessageType.SyncDict:
                    int n = reader.ReadInt32();
                    PlayerDataDictionary.Clear();
                    for (int i = 0; i < n; i++) {
                        string key = reader.ReadString();
                        var val = PlayerData.NetReceive(reader);
                        PlayerDataDictionary[key] = val;
                    }
                    //Main.NewText("Received Dictionary Sync successfuly");
                    break; 
                // In your HandlePacket / ModSystem that processes packets:

                case (byte)MessageType.RequestPickup:
                {
                    int gemId = reader.ReadInt32();
                    _ = reader.ReadInt32();
                    int requestingPlayer = Main.netMode == NetmodeID.Server ? whoAmI : -1;

                    var gem = gemId == 1 
                        ? ModContent.GetInstance<GameManager>().RedGem 
                        : ModContent.GetInstance<GameManager>().BlueGem;

                    // Beta gamemode: the gem can't be taken while its barrier stands.
                    bool barrierUp = global::CTG2.Content.Leveling.GemBarrier.IsUp(gemId == 1 ? 1 : 3);

                    if (Main.netMode == NetmodeID.Server && !gem.IsHeld && !barrierUp)
                    {
                        // Server is the single source of truth — first request wins
                        gem.IsHeld = true;
                        gem.HeldBy = requestingPlayer;
                        ReeseTimelineEvents.GemPickedUp(gemId, requestingPlayer);
                        ModContent.GetInstance<GameManager>().RecordGemPickup(requestingPlayer);

                        // Broadcast confirmation to ALL clients
                        ModPacket confirm = mod.GetPacket();
                        confirm.Write((byte)MessageType.ConfirmPickup);
                        confirm.Write(gemId);
                        confirm.Write(requestingPlayer);
                        confirm.Send(); // no toClient = broadcasts to everyone

                        Player carrier = Main.player[requestingPlayer];

                        if (gemId == 1)
                        {
                            ModPacket packetText = mod.GetPacket();
                            packetText.Write((byte)MessageType.RequestChatColored);
                            packetText.Write($"{carrier.name} has picked up the red team's gem!");
                            packetText.Write(Color.Red.PackedValue);
                            packetText.Send(); //send chat pickup text
                        }
                        else
                        {
                            Color blueColor = new Color(0, 119, 182);

                            ModPacket packetText = mod.GetPacket();
                            packetText.Write((byte)MessageType.RequestChatColored);
                            packetText.Write($"{carrier.name} has picked up the blue team's gem!");
                            packetText.Write(blueColor.PackedValue);
                            packetText.Send(); //send chat pickup text
                        }

                        ModPacket packetAudio = mod.GetPacket();
                        packetAudio.Write((byte)MessageType.RequestAudio);
                        packetAudio.Write("CTG2/Content/ServerSide/GemPickup");
                        packetAudio.Send(); //send gem pickup audio
                    }
                    // If gem.IsHeld is already true, the request is silently rejected.
                    // The requesting client's IsPickupPending will stay true until
                    // they receive a ConfirmPickup for someone else, resetting it.
                    break;
                }
                case (byte)MessageType.ConfirmPickup:
                {
                    int gemId = reader.ReadInt32();
                    int heldByPlayer = reader.ReadInt32();

                    var gem = gemId == 1 
                        ? ModContent.GetInstance<GameManager>().RedGem 
                        : ModContent.GetInstance<GameManager>().BlueGem;

                    gem.IsHeld = true;
                    gem.HeldBy = heldByPlayer;

                    gem.IsPickupPending = false; // clear pending on all clients

                    break;
                }
                case (byte)MessageType.GiveItemToKiller:
                {
                    byte killerIndex = reader.ReadByte();
                    int itemID      = reader.ReadInt32();
                    int stack       = reader.ReadInt32();
                    byte prefix     = reader.ReadByte();

                    if (Main.netMode == NetmodeID.Server)
                    {
                        // Forward the packet to the killer's client only
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.GiveItemToKiller);
                        packet.Write(killerIndex);
                        packet.Write(itemID);
                        packet.Write(stack);
                        packet.Write(prefix);
                        packet.Send(toClient: killerIndex); // ← send ONLY to killer
                    }
                    else
                    {
                        // We are the killer's client — safe to modify our own inventory
                        Player killer = Main.player[killerIndex];
                        GiveItemToPlayer(killer, itemID, stack, prefix);
                    }
                    break;
                }

                case (byte)MessageType.RequestMakeMeAdmin:
                {
                    string uuid2 = reader.ReadString();

                    if (!PlayerDataDictionary.TryGetValue(uuid2, out var pd)) {
                        pd = new PlayerData(uuid2);
                        PlayerDataDictionary[uuid2] = pd;
                    }
                    pd.setAdmin();

                    var p = ModContent.GetInstance<CTG2>().GetPacket();
                    p.Write((byte)MessageType.SyncDict);
                    p.Write(PlayerDataDictionary.Count);
                    foreach (var kv in PlayerDataDictionary) {
                        p.Write(kv.Key);
                        kv.Value.NetSend(p);
                    }
                    p.Send(); 
                    break;
                }
                case (byte)MessageType.SendNewChatFlair:
                {
                    string uuid3 = reader.ReadString();
                    int itemId = reader.ReadInt32();

                    if (!PlayerDataDictionary.TryGetValue(uuid3, out var pd)) {
                        pd = new PlayerData(uuid3);
                        PlayerDataDictionary[uuid3] = pd;
                    }
                    pd.chatFlairItemId = itemId;
                    var p = GetPacket();
                    p.Write((byte)MessageType.SyncDict);
                    p.Write(PlayerDataDictionary.Count);
                    foreach (var kv in PlayerDataDictionary) {
                        p.Write(kv.Key);
                        kv.Value.NetSend(p);
                    }
                    p.Send();
                    break;
                }
                case (byte)MessageType.RegisterUuid:
                {
                    string uuid4 = reader.ReadString();
                    int idx = whoAmI;

                    CTG2.UuidByWhoAmI[idx] = uuid4;
                    if (!PlayerDataDictionary.TryGetValue(uuid4, out var pd))
                        PlayerDataDictionary[uuid4] = new PlayerData(uuid4);

                    var mp = GetPacket();
                    mp.Write((byte)MessageType.SyncUuidForPlayer);
                    mp.Write(idx);
                    mp.Write(uuid4);
                    mp.Send();
                    break;
                }
                case (byte)MessageType.SyncUuidForPlayer:
                {
                    int idx = reader.ReadInt32();
                    string uuid5 = reader.ReadString();
                    UuidByWhoAmI[idx] = uuid5;
                    break;
                }
                
                case (byte)MessageType.RequestPlayerPing:
                {
                    if (Main.netMode == NetmodeID.Server)
                    {
                        int targetIndex = reader.ReadInt32();
                        //bool print = reader.ReadBoolean();

                        long now = DateTime.UtcNow.Ticks;

                        pendingPings[targetIndex] = (whoAmI, now);

                        ModPacket probe = mod.GetPacket();
                        probe.Write((byte)MessageType.PingProbe);
                        //probe.Write(print);
                        probe.Send(targetIndex);
                    }
                    break;
                }

                // Target client receives probe → echoes back
                case (byte)MessageType.PingProbe:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        //bool print = reader.ReadBoolean();

                        ModPacket returnPacket = mod.GetPacket();
                        returnPacket.Write((byte)MessageType.PingProbeReturn);
                        //returnPacket.Write(print);
                        returnPacket.Send();
                    }
                    break;
                }

                case (byte)MessageType.SyncAuthPlayer:
                {
                    int playerIndexxx = reader.ReadInt32();
                    bool isLoggedIn = reader.ReadBoolean();
                    bool isAdmin = reader.ReadBoolean();
                    string username = reader.ReadString();

                    var authPlayer = Main.player[playerIndexxx].GetModPlayer<AuthPlayer>();
                    authPlayer.IsLoggedIn = isLoggedIn;
                    authPlayer.IsAdmin = isAdmin;
                    authPlayer.Username = username;

                    // Apply name on all clients
                    if (!string.IsNullOrEmpty(username))
                        Main.player[playerIndexxx].name = username;

                    // If server, forward to all other clients
                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.SyncAuthPlayer);
                        packet.Write(playerIndexxx);
                        packet.Write(isLoggedIn);
                        packet.Write(isAdmin);
                        packet.Write(username);
                        packet.Send(-1, whoAmI);
                    }
                    break;
                }

                // Server receives echo → computes RTT
                case (byte)MessageType.PingProbeReturn:
                {
                    if (Main.netMode == NetmodeID.Server)
                    {
                        //bool print = reader.ReadBoolean();

                        if (!pendingPings.TryGetValue(whoAmI, out var data))
                            break;

                        long startTime = data.startTime;
                        int requester = data.requester;

                        long now = DateTime.UtcNow.Ticks;

                        double pingMs =
                            (now - startTime) / (double)TimeSpan.TicksPerMillisecond;

                        pendingPings.Remove(whoAmI);

                        ModPacket result = mod.GetPacket();
                        result.Write((byte)MessageType.PingResult);
                        result.Write(Main.player[whoAmI].name);
                        result.Write((int)pingMs);
                        //result.Write(print);
                        result.Send(requester);
                    }
                    break;
                }

                // Requesting client receives final result
                case (byte)MessageType.PingResult:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        string name = reader.ReadString();
                        int ping = reader.ReadInt32();
                        //bool print = reader.ReadBoolean();

                        Main.NewText($"{name}'s ping: {ping} ms",
                                ping < 80 ? Color.Green :
                                ping < 150 ? Color.Yellow :
                                Color.Red);
                        // if (print)
                        // {
                        //     Main.NewText($"{name}'s ping: {ping} ms",
                        //         ping < 80 ? Color.Green :
                        //         ping < 150 ? Color.Yellow :
                        //         Color.Red);
                        // }
                        // else
                        // {
                        //     for (int i = 0; i < Main.maxPlayers; i++)
                        //     {
                        //         if (Main.player[i].active && Main.player[i].name == name)
                        //         {
                        //             Main.player[i].GetModPlayer<AutoPingFreezer>().ping = ping;
                        //         }
                        //     }
                        // }
                    }
                    break;
                }

                case (byte)MessageType.WhoisResult:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        bool success = reader.ReadBoolean();
                        string targetName = reader.ReadString();
                        string discordUsername = reader.ReadString();
                        string failureReason = reader.ReadString();

                        if (success)
                        {
                            Main.NewText($"{targetName}'s Discord username: {discordUsername}", Color.CornflowerBlue);
                        }
                        else
                        {
                            Main.NewText(failureReason, Color.Red);
                        }
                    }
                    break;
                }

                case (byte)MessageType.MissingResult:
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        string resultMessage = reader.ReadString();
                        Main.NewText(resultMessage, Color.CornflowerBlue);
                    }
                    break;
                }

                case (byte)MessageType.SyncModList:
                {
                    string playerName = Main.player[whoAmI].name;

                    // Validate player name length
                    if (playerName.Length > 12)
                    {
                        NetMessage.BootPlayer(whoAmI, NetworkText.FromLiteral("Player name cannot exceed 12 characters."));
                        return;
                    }

                    // Validate player name contains only alphanumeric characters
                    if (!playerName.All(char.IsLetterOrDigit))
                    {
                        NetMessage.BootPlayer(whoAmI, NetworkText.FromLiteral("Player name can only contain alphanumeric characters."));
                        return;
                    }

                    string clientModsRaw = reader.ReadString();
                    string[] clientMods = clientModsRaw.Split(',');

                    string[] allowedMods = { "CTG2", "OptimizedCursor", "HighFPSSupport", "TeamSpectate", "ModLoader", "Terraria", "PlayerBars", "Reese", "CalamityModMusic", "CalamityMod", "ThoriumMod","ModReloader", "PvPHub"};

                    foreach (string modName in clientMods)
                    {
                        if (!allowedMods.Contains(modName))
                        {
                            // THE SERVER KICKS HERE
                            NetMessage.BootPlayer(whoAmI, NetworkText.FromLiteral($"Unallowed mod detected: {modName}"));
                            return; 
                        }
                    }

                    break;
                }

                case (byte)MessageType.UpdatedLatched:
                {
                    int hookIndex = reader.ReadInt32();
                    Projectile hookProj = Main.projectile[hookIndex];

                    var tendril = hookProj.ModProjectile as FoliageTendrilsProjectile;
                    if (tendril != null && tendril.latched)
                    {
                        hookProj.Kill();
                    }

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket packet = GetPacket();
                        packet.Write((byte)MessageType.UpdatedLatched);
                        packet.Write(hookIndex);
                        packet.Send(-1, whoAmI);
                    }
                    break;
                }

                case (byte)MessageType.KickPlayerDifficulty:
                {
                    int playerIndexKick = reader.ReadInt32();
                    Player player = Main.player[playerIndexKick];
                    if (player.active && player.difficulty != 0)
                    {
                        NetMessage.BootPlayer(playerIndexKick, NetworkText.FromLiteral("This server only allows softcore characters."));
                        return;
                    } 

                    break;
                }

                default:
                    Logger.WarnFormat("CTG2: Unknown Message type: {0}", msgType);
                    break;

            }
            } //Comment this try catch-out if not debugging
            catch (Exception ex)
            {
                Logger.Error($"CTG2: Exception handling packet msgType={msgType} ({(MessageType)msgType}) from player {whoAmI}", ex);
            }
        }
        private static void ProcessRequestBanPlayer(ref BinaryReader reader, int playerNumber)
        {
            string playertoban = reader.ReadString();
            string reason = ReadOptionalModerationReason(reader);
            string requesterName = GetModerationRequesterName(playerNumber);

            for (int k = 0; k < 255; k++)
            {
                if (Main.player[k].active && Main.player[k].name == playertoban)
                {
                    ChatHelper.BroadcastChatMessage(
                        NetworkText.FromLiteral($"{Main.player[k].name} was banned by {requesterName}. Reason: {reason}"),
                        Color.OrangeRed);

                    Netplay.AddBan(k);
                    NetMessage.SendData(
                        MessageID.Kick,
                        k,
                        -1,
                        NetworkText.FromLiteral($"You have been banned by an admin. Reason: {reason}"),
                        0,
                        0f,
                        0f,
                        0f,
                        0,
                        0,
                        0);
                }
            }
        }

        private static void ProcessRequestKickPlayer(ref BinaryReader reader, int playerNumber)
        {
            string playerToKick = reader.ReadString();
            string reason = ReadOptionalModerationReason(reader);
            string requesterName = GetModerationRequesterName(playerNumber);

            for (int k = 0; k < 255; k++)
            {
                if (Main.player[k].active && Main.player[k].name == playerToKick)
                {
                    ChatHelper.BroadcastChatMessage(
                        NetworkText.FromLiteral($"{Main.player[k].name} was kicked by {requesterName}. Reason: {reason}"),
                        Color.OrangeRed);

                    NetMessage.BootPlayer(
                        Main.player[k].whoAmI,
                        NetworkText.FromLiteral($"You have been kicked by an admin. Reason: {reason}"));
                }
            }
        }

        private static string ReadOptionalModerationReason(BinaryReader reader)
        {
            if (reader.BaseStream.CanSeek && reader.BaseStream.Position < reader.BaseStream.Length)
                return NormalizeModerationReason(reader.ReadString());

            return "none";
        }

        private static string NormalizeModerationReason(string reason)
        {
            return string.IsNullOrWhiteSpace(reason) ? "none" : reason.Trim();
        }

        private static string GetModerationRequesterName(int playerNumber)
        {
            if (playerNumber >= 0 && playerNumber < Main.player.Length && Main.player[playerNumber].active)
                return Main.player[playerNumber].name;

            return "an admin";
        }

        public void setRequestedNpcIndex(int index)
        {
            CTG2.requestedNpcIndex = index;
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.SyncNpcIndex);
            packet.Write(index);
            packet.Send();
        }

        public static void SendEnterSpectatorRequest(int playerIndex) // for spectate command
        {
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestEnterSpectator);
            packet.Write(playerIndex);
            packet.Send();
        }

        public static void SendExitSpectatorRequest(int playerIndex)
        {
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestExitSpectator);
            packet.Write(playerIndex);
            packet.Send();
        }

        public static void WebPlayer(int playerIndex, int timeIntTicks)
        {
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestWeb);
            packet.Write(playerIndex);
            packet.Write(timeIntTicks);
            packet.Send();
        }

        public static void GiveItemToPlayer(Player player, int itemID, int stack, byte prefix)
        {
            // first, see if can combine stacks
            for (int i = 0; i < 50; i++)
            {
                if (player.inventory[i].type == itemID)
                {
                    player.inventory[i].stack  += stack;
                    player.inventory[i].prefix = prefix;

                    return;
                }
            }

            // next, prioritize slot 9
            if (player.inventory[9].IsAir)
            {
                player.inventory[9].SetDefaults(itemID);
                player.inventory[9].stack  = stack;
                player.inventory[9].prefix = prefix;

                return;
            }

            // search first 8 slots
            for (int i = 0; i < 9; i++)
            {
                if (player.inventory[i].IsAir)
                {
                    player.inventory[i].SetDefaults(itemID);
                    player.inventory[i].stack  = stack;
                    player.inventory[i].prefix = prefix;

                    return;
                }
            }

            // search rest of inventory
            for (int i = 10; i < 50; i++)
            {
                if (player.inventory[i].IsAir)
                {
                    player.inventory[i].SetDefaults(itemID);
                    player.inventory[i].stack  = stack;
                    player.inventory[i].prefix = prefix;

                    return;
                }
            }
        }
    }
}
