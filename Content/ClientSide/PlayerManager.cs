using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ClassesNamespace;
using CTG2.Content.ServerSide;
using CTG2.Content.Systems.Client;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Diagnostics.Tracing;
using Terraria.Chat;
using Terraria.Localization;


namespace CTG2.Content.ClientSide;

public class PlayerManager : ModPlayer
{
    public enum PlayerState
    {
        None, ClassSelection, Active, Spectator
    }
    public bool ShowClassUI = false;
    public bool ShowGameUI = false;
    public bool ShowModUI = false;

    public static int previousMatchStage = 0;
    public int customRespawnTimer = -1;
    public bool awaitingRespawn = false;
    public bool pickedClass = false;
    public ClassConfig currentClass = new ClassConfig();
    public UpgradeConfig currentUpgrade = new UpgradeConfig();
    public GameManager gameManager = ModContent.GetInstance<GameManager>();

    public int kills = 0;
    public int deaths = 0;
    public int lavaDeaths = 0;
    public int damage = 0;
    public int damageTaken = 0;
    public int gemCaptures = 0;
    public int gemPickups = 0;

    public PlayerState playerState = PlayerState.None; // UPDATE THIS EVERY STATE TRANSITION 
    public double classSelectionTimer = -1;
    public bool isGameStartClassSelection = false; // Track if this is game start vs mid-game class selection
    public int team = 0; // TODO: THIS NEEDS TO BE UPDATED IN TEAMSET 
    GemDrawLayer gemLayer = null;
    public Dictionary<int, int> InventoryCounts = new();

    public static PlayerManager GetPlayerManager(int playerIndex)
    {
        if (playerIndex >= 0 && playerIndex < Main.player.Length && Main.player[playerIndex] != null)
        {
            return Main.player[playerIndex].GetModPlayer<PlayerManager>();
        }
        return null;
    }

    public void SetTeam(int newTeam)
    {
        this.team = newTeam;
        Player.team = newTeam;
    }
    //change player state
    public void changePlayerState(PlayerState playerState)
    {
        this.playerState = playerState;

        // Handle UI changes when state changes
        if (playerState == PlayerState.Active)
        {
            ShowClassUI = false;
            ShowGameUI = true;
            //Main.NewText("PlayerManager: Set ShowClassUI to false due to Active state", Microsoft.Xna.Framework.Color.Purple);
        }
        else if (playerState == PlayerState.ClassSelection)
        {
            ShowClassUI = true;
            ShowGameUI = true;
            //Main.NewText("PlayerManager: Set ShowClassUI to true due to ClassSelection state", Microsoft.Xna.Framework.Color.Purple);
        }
        else if (playerState == PlayerState.None || playerState == PlayerState.Spectator)
        {
            ShowClassUI = false;
            ShowGameUI = true;
            // Reset class selection timer when entering None state
            classSelectionTimer = -1;
            isGameStartClassSelection = false;
        }

        //Main.NewText($"PlayerManager: Changed state to {playerState}", Microsoft.Xna.Framework.Color.Purple);
    }
    public static void setPlayerClassSelectionTime(int playerIndex, double val)
    {
        PlayerManager player = PlayerManager.GetPlayerManager(playerIndex);
        player.classSelectionTimer = val;
        //Main.NewText($"PlayerManager: Server set class selection timer to {val} for player {playerIndex}", Microsoft.Xna.Framework.Color.LightBlue);
    }
    // =========================== OVERRIDE METHODS ====================================
    // Set Custom Respawn Times
    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        var modPlayer = Player.GetModPlayer<ClassSystem>();
        var victimManager = Player.GetModPlayer<PlayerManager>();
        int killerIndex = damageSource.SourcePlayerIndex;

        if (pvp && killerIndex >= 0)
        {
            Player killer = Main.player[killerIndex];
            var killerManager = killer.GetModPlayer<PlayerManager>();

            // Fires on every client so check if we are the killer before giving rewards
            if (killerIndex == Main.myPlayer)
            {
                if (killerManager.currentClass.Name == "Gladiator")
                {
                    killer.statLife += 10;
                    killer.HealEffect(10, true);
                }
                else if (killerManager.currentClass.Name == "Fisherman")
                {
                    ModPacket packet = Mod.GetPacket();
                    packet.Write((byte)MessageType.GiveItemToKiller);
                    packet.Write((byte)killerIndex);
                    packet.Write((int)ItemID.AtlanticCod);
                    packet.Write((int)5);
                    packet.Write((byte)0);
                    packet.Send();
                }
            }

            killerManager.kills++;
        }
        victimManager.deaths++;

        // Shares out the kill XP by damage dealt (server / single player only; does nothing when leveling is off).
        global::CTG2.Content.Leveling.DamageCredit.OnVictimKilled(Player);


        if (damageSource.SourceOtherIndex == 2) // lava index from vanilla
            victimManager.lavaDeaths++;

        if (GameInfo.matchStage == 2)
        {
            // Awaiting respawn only matters on the local client
            // If other clients accessed this it would cause players to become invisible
            // Since our client may believe that they are dead
            if (Player.whoAmI == Main.myPlayer)
                awaitingRespawn = true;

            //Player.ghost = true;
            Player.dead = true;
        }

        // How much time has passed since match started
        int timeElapsed = GameInfo.matchTime - GameInfo.matchStartTime; // ticks since game start
        int timeScale = 0;
        if (timeElapsed > 10 * 60 * 60)
        {
            timeScale = (int) (Math.Max(0, (timeElapsed - 10 * 60 * 60) / 30f) + 7.5f * 60f);
        }
        else if (timeElapsed > 5 * 60 * 60)
        {
            timeScale = (int) (Math.Max(0, (timeElapsed - 5 * 60 * 60) / 60f) + 2.5f * 60f);
        }
        else if (timeElapsed > 0)
        {
            timeScale = (int) Math.Max(0, timeElapsed / 120f);
        }

        // customRespawnTimer must never tick on someone else's copy of this player.
        if (Player.whoAmI == Main.myPlayer)
        {
            customRespawnTimer = currentClass.RespawnTime * 60 + timeScale;

            Player.respawnTimer = customRespawnTimer;
        }
    }

    // Set Custom Spawn Points
    public override void OnRespawn()
    {

        awaitingRespawn = false;
        customRespawnTimer = -1;

        Player.immune = false;
        Player.immuneTime = 0;

        int blueBaseX = CTG2.config.BlueBase[0] / 16;
        int blueBaseY = CTG2.config.BlueBase[1] / 16;
        int redBaseX = CTG2.config.RedBase[0] / 16;
        int redBaseY = CTG2.config.RedBase[1] / 16;
        int lobbyX = CTG2.config.Lobby[0] / 16;
        int lobbyY = CTG2.config.Lobby[0] / 16;

        int spectatorSpawnX = (13332 + 19316) / 32;
        int spectatorSpawnY = 11000 / 32;
        if (Player.ghost)
        {
            Player.SpawnX = spectatorSpawnX;
            Player.SpawnY = spectatorSpawnY;
            return;
        }
        switch (this.playerState)
        {
            case PlayerState.None:
                break;
            case PlayerState.Active:
                if (Player.team == 3)
                {
                    Player.SpawnX = blueBaseX;
                    Player.SpawnY = blueBaseY;
                }
                else if (Player.team == 1)
                {
                    Player.SpawnX = redBaseX;
                    Player.SpawnY = redBaseY;
                }
                else
                {
                    Player.SpawnX = lobbyX;
                    Player.SpawnY = lobbyY;
                }
                break;
            case PlayerState.ClassSelection:
                if (Player.team == 3)
                {
                    Player.SpawnX = (int)gameManager.BlueTeam.ClassLocation.X / 16;
                    Player.SpawnY = (int)gameManager.BlueTeam.ClassLocation.Y / 16;
                }
                else if (Player.team == 1)
                {
                    Player.SpawnX = (int)gameManager.RedTeam.ClassLocation.X / 16;
                    Player.SpawnY = (int)gameManager.RedTeam.ClassLocation.Y / 16;
                }
                break;

        }
    }

    // Lock team/pvp, Enable/disable UI
    public override void PreUpdate()
    {
        EnforceTeamLock(); // lock team

        // wecan probably delete (state transitions handle all of this)
        if (this.playerState == PlayerState.ClassSelection)
        {
            ShowClassUI = true;
            if (!Player.hostile) //this is client side only btw should be fine but might need to be synced later
            {
                Player.hostile = true;
                NetMessage.SendData(MessageID.TogglePVP, -1, -1, null, Player.whoAmI);
            }
        }
        else if (this.playerState == PlayerState.Active)
        {
            ShowClassUI = false;
            if (!Player.hostile)
            {
                Player.hostile = true;
                NetMessage.SendData(MessageID.TogglePVP, -1, -1, null, Player.whoAmI);
            }
        }
        else
        {
            // For None or Spectator states, keep UI hidden
            ShowClassUI = false;
        }

        if (classSelectionTimer > 0 && !isGameStartClassSelection)
        { //custom 
            if (GameInfo.matchStage == 3)
                return; // Don't decrement ability/buff timers
            if (pickedClass && classSelectionTimer > 300)
                classSelectionTimer = 300;
            classSelectionTimer--;
        }
        else if (classSelectionTimer == 0 && !isGameStartClassSelection) // class selection time expired
        {
            // END CLASS SELECTION 
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket statusPacket = mod.GetPacket();
            statusPacket.Write((byte)MessageType.ExitClassSelection);
            statusPacket.Write(Player.whoAmI);  // Use Player.whoAmI instead of player
            statusPacket.Send();

            //Main.NewText($"PlayerManager: Sent ExitClassSelection packet for player {Player.whoAmI}", Microsoft.Xna.Framework.Color.Purple);

            // Reset timer so this doesn't fire again
            classSelectionTimer = -1;

        }
        else
        {
            // DO NOTHING - either timer is not active, or this is a game start class selection handled by server
            if (classSelectionTimer > 0 && isGameStartClassSelection)
            {

            }
        }
        if (GameInfo.matchStage == 3)
            return; // Don't decrement ability/buff timers

        if (awaitingRespawn && Player.whoAmI == Main.myPlayer) 
        {
            customRespawnTimer--;

            if (customRespawnTimer <= 0)
            {
                awaitingRespawn = false;
                Player.dead = true;
            }
        }



    }

    //Below is code to make ghost not get hit 
    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) //Try to intercept damage before its done
    {
        if (Player.ghost)
        {
            return true;
        }

        return false;
    }


    public override void OnHurt(Player.HurtInfo info) //Fallback in case immuneto doesnt work
    {
        if (Player.ghost)
        {
            info.Damage = 0;
            info.Knockback = 0f;
            info.HitDirection = 0;
            info.DamageSource = default;
        }

        int attackerIndex = info.DamageSource.SourcePlayerIndex;
        if (attackerIndex != -1)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerManager = attacker.GetModPlayer<PlayerManager>();

            attackerManager.damage += Math.Min(Player.statLife, info.Damage);

            // Kill XP is shared by damage dealt: real damage is what was taken off the victim's life (not overkill).
            int dealt = Math.Max(0, Math.Min(info.Damage, info.Damage + Player.statLife));
            global::CTG2.Content.Leveling.DamageCredit.Record(Player, attackerIndex, dealt);
        }

        // Track damage taken by this player
        this.damageTaken += info.Damage;
    }


    public override void OnEnterWorld()
    {
        if (ModContent.GetInstance<GameManager>().pubsConfig && GameInfo.matchStage != 1 && !GameInfo.overtime && GameInfo.matchStage != 0)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.RequestTeamChange);
            packet.Write(Main.myPlayer);
            packet.Write(-1); 
            packet.Send();
        }

        ModPacket packetSync = ModContent.GetInstance<CTG2>().GetPacket();
        packetSync.Write((byte)MessageType.RequestSyncGameInfo);
        packetSync.Write(Main.myPlayer);
        packetSync.Send();

        ModContent.GetInstance<CtgDiscordSdk>().LogCurrentUserIdentity();
    }

    // When a player disconnects, this hook can clean up their data.
    public override void PlayerDisconnect()
    {
        // Don't let a synced class linger on a slot that a different player may reuse
        currentClass = new ClassConfig();

        var gameManager = ModContent.GetInstance<GameManager>();

        if (gameManager.BlueGem.IsHeld && gameManager.BlueGem.HeldBy == Player.whoAmI)
        {
            Color blueColor = new Color(0, 119, 182);
            gameManager.BlueGem.Reset();
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{Player.name} has dropped the blue team's gem!"), blueColor);
            Console.WriteLine($"Player {Main.player[Player.whoAmI].name} dropped Blue Gem when entering spectator mode");
        }

        if (gameManager.RedGem.IsHeld && gameManager.RedGem.HeldBy == Player.whoAmI)
        {
            gameManager.RedGem.Reset();
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral($"{Player.name} has dropped the red team's gem!"), Color.Red);
            Console.WriteLine($"Player {Main.player[Player.whoAmI].name} dropped Red Gem when entering spectator mode");
        }
    }

    // Packet handlers for client-side state updates
    public void HandleEnterClassSelection(bool gameStarted)
    {
        changePlayerState(PlayerState.ClassSelection);
        isGameStartClassSelection = gameStarted;

        if (!gameStarted)
        {
            classSelectionTimer = 1800;
            //Main.NewText($"PlayerManager: Started client-controlled class selection timer (1800)", Microsoft.Xna.Framework.Color.Green);
        }
        else
        {
            classSelectionTimer = 1800;
            //Main.NewText($"PlayerManager: Started server-controlled class selection timer (1800)", Microsoft.Xna.Framework.Color.Orange);
        }
    }

    public void HandleExitClassSelection()
    {
        changePlayerState(PlayerState.Active);
        classSelectionTimer = -1;
        isGameStartClassSelection = false;
        //Main.NewText($"PlayerManager: Exited class selection", Microsoft.Xna.Framework.Color.Green);

        InventoryCounts.Clear();
        foreach (var item in Player.inventory)
        {
            if (item != null && item.type > ItemID.None && item.stack > 0)
            {
                if (!InventoryCounts.ContainsKey(item.type))
                    InventoryCounts[item.type] = 0;
                InventoryCounts[item.type] += item.stack;
            }
        }
    }
    public void SetItemCount(int itemType, int newCount)
    {
        for (int i = 0; i < Player.inventory.Length; i++)
        {
            if (Player.inventory[i].type == itemType)
            {
                Player.inventory[i].TurnToAir();
            }
        }

        int maxStack = ContentSamples.ItemsByType[itemType].maxStack;
        int left = newCount;
        for (int i = 0; i < Player.inventory.Length && left > 0; i++)
        {
            if (Player.inventory[i].type == ItemID.None)
            {
                int give = Math.Min(left, maxStack);
                Player.inventory[i].SetDefaults(itemType);
                Player.inventory[i].stack = give;
                left -= give;
            }
        }
        InventoryCounts[itemType] = newCount;
    }
    public void AddItemCount(int itemType, int addAmount)
    {
        if (addAmount <= 0) return;

        int maxStack = ContentSamples.ItemsByType[itemType].maxStack;
        int left = addAmount;

        for (int i = 0; i < Player.inventory.Length && left > 0; i++)
        {
            var item = Player.inventory[i];
            if (item.type == itemType && item.stack < maxStack)
            {
                int space = maxStack - item.stack;
                int toAdd = Math.Min(space, left);
                item.stack += toAdd;
                left -= toAdd;
            }
        }

        for (int i = 0; i < Player.inventory.Length && left > 0; i++)
        {
            var item = Player.inventory[i];
            if (item.type == ItemID.None)
            {
                int toAdd = Math.Min(left, maxStack);
                item.SetDefaults(itemType);
                item.stack = toAdd;
                left -= toAdd;
            }
        }

        if (!InventoryCounts.ContainsKey(itemType))
            InventoryCounts[itemType] = 0;
        InventoryCounts[itemType] += addAmount - left;
    }
    
    public override bool OnPickup(Item item)
    {
        if (item != null && item.type > ItemID.None && item.stack > 0)
        {
            if (!InventoryCounts.ContainsKey(item.type))
                InventoryCounts[item.type] = 0;
            InventoryCounts[item.type] += item.stack;
        }
        return base.OnPickup(item);
    }

    public void LockTeam()
    {


        if (gameManager != null && gameManager.IsGameActive)
        {
            int blueTeamId = 3;
            int redTeamId = 1;
            int oldteam = Player.team;

            if (Player.team != blueTeamId && Player.team != redTeamId)
            {

                Player.team = 0;
                this.team = 0;
                if (Main.netMode != NetmodeID.SinglePlayer)
                {
                    NetMessage.SendData(MessageID.PlayerTeam, -1, -1, null, Player.whoAmI, 0);
                }
            }
            else if ((GameInfo.matchStage == 2 || GameInfo.matchStage == 1) && !Player.ghost)
            {
                int currentTeam = Player.team;
                Player.team = currentTeam;
                this.team = currentTeam;

                if (Main.netMode != NetmodeID.SinglePlayer)
                {
                    NetMessage.SendData(MessageID.PlayerTeam, -1, -1, null, Player.whoAmI, currentTeam);
                }
            }
        }
    }

    public override void Initialize()
    {
        // We only need to create the layer for the client, not the server.
        if (!Main.dedServ)
        {
            gemLayer = new GemDrawLayer();
        }
    }

    public override void ModifyDrawLayerOrdering(IDictionary<PlayerDrawLayer, PlayerDrawLayer.Position> positions)
    {
        if (gemLayer == null)
        {
            return;
        }
        if (gemLayer != null)
        {
            positions[gemLayer] = gemLayer.GetDefaultPosition();
        }
    }

    private void EnforceTeamLock()
    {
        LockTeam();
    }
    
}
