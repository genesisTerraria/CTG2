using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.ServerSide;

namespace CTG2.Content.Leveling;

/// <summary>
/// Server only. Runs the beta gamemode's mobs: one shooter and one rammer per courtyard, and one of each per side of mid. A dead mob comes
/// back 60 seconds later, announced 5 seconds ahead; they keep coming for the whole match. Everything is cleared when a match starts or ends.
/// </summary>
public class BetaDirector : ModSystem
{
    class Slot
    {
        public Rectangle Zone;        // pixels
        public int NpcType;
        public int RespawnTicks;      // after a death, how long until the next one
        public bool RandomType;       // each spawn picks the Ice Elemental or the Swarmer at random
        public int NpcIndex = -1;
        public int SpawnAt;           // tick (of the match clock) when the next one appears
        public bool Announced;
        public Vector2 SpawnPoint;
    }

    readonly List<Slot> m_Slots = new();
    int m_Clock;
    bool m_WasRunning;

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        var manager = ModContent.GetInstance<GameManager>();
        bool running = LevelingRules.Enabled && manager.MatchStage == 2 && !manager.pause;
        bool inMatch = LevelingRules.Enabled && manager.MatchStage == 2;

        if (!inMatch)
        {
            if (m_WasRunning) Reset();
            m_WasRunning = false;
            return;
        }

        if (!m_WasRunning)
        {
            m_WasRunning = true;
            Build(manager.MapName);
        }

        if (!running) return; // paused: the clock and the mobs wait

        m_Clock++;
        foreach (Slot slot in m_Slots) Tick(slot);
    }

    void Build(string mapName)
    {
        Reset();
        MapZones zones = BetaZones.For(mapName);
        if (zones == null) return;

        // One mob per courtyard and one per side of mid, either type at random each time.
        AddRandom(zones.CourtyardBlue, LevelingRules.CourtyardFirstSpawnTicks, LevelingRules.CourtyardRespawnTicks);
        AddRandom(zones.CourtyardRed, LevelingRules.CourtyardFirstSpawnTicks, LevelingRules.CourtyardRespawnTicks);
        AddRandom(zones.MidBlue, LevelingRules.MidFirstSpawnTicks, LevelingRules.MidRespawnTicks);
        AddRandom(zones.MidRed, LevelingRules.MidFirstSpawnTicks, LevelingRules.MidRespawnTicks);
    }

    /// <summary>One mob in the zone, either type at random each time.</summary>
    void AddRandom(ZoneRect zone, int firstSpawn, int respawn)
    {
        if (zone == null || !zone.IsValid) return;

        m_Slots.Add(new Slot { Zone = zone.Pixels, NpcType = BetaMobStats.ShooterType, RandomType = true, SpawnAt = firstSpawn, RespawnTicks = respawn });
    }

    void Tick(Slot slot)
    {
        if (slot.NpcIndex >= 0)
        {
            NPC npc = Main.npc[slot.NpcIndex];
            if (BetaMobGlobal.Is(npc) && npc.type == slot.NpcType) return;

            // It died: the next one arrives a minute later.
            slot.NpcIndex = -1;
            slot.SpawnAt = m_Clock + slot.RespawnTicks;
            slot.Announced = false;
            return;
        }

        int untilSpawn = slot.SpawnAt - m_Clock;
        if (!slot.Announced && untilSpawn <= LevelingRules.MobTelegraphTicks && (untilSpawn <= 0 || m_Clock % 20 == 0))
        {
            Vector2? point = PickSpawnPoint(slot.Zone);
            if (point == null)
            {
                // No free spot right now (blocks placed there): the spawn waits and looks again.
                if (untilSpawn <= 0) slot.SpawnAt = m_Clock + 30;
                return;
            }

            slot.SpawnPoint = point.Value;
            slot.Announced = true;
            Announce(slot.SpawnPoint);
        }

        if (untilSpawn <= 0) Spawn(slot);
    }

    void Spawn(Slot slot)
    {
        // Blocks may have been placed on the announced spot since; pick again if so.
        Vector2? chosen = slot.Announced && IsClear(slot.SpawnPoint) ? slot.SpawnPoint : PickSpawnPoint(slot.Zone);
        if (chosen == null)
        {
            slot.SpawnAt = m_Clock + 60;
            slot.Announced = false;
            return;
        }

        Vector2 point = chosen.Value;
        if (slot.RandomType) slot.NpcType = Main.rand.NextBool() ? BetaMobStats.ShooterType : BetaMobStats.RammerType;
        int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)point.X, (int)point.Y, slot.NpcType);
        if (index < 0 || index >= Main.maxNPCs)
        {
            slot.SpawnAt = m_Clock + 60; // no free slot; try again in a second
            return;
        }

        BetaMobGlobal.Mark(Main.npc[index]);
        slot.NpcIndex = index;
    }

    /// <summary>
    /// A random point in the zone where the mob's whole box is in open air: no tile (solid or not, including platforms) touches it.
    /// Returns null when the zone has no such spot, in which case the spawn is retried later.
    /// </summary>
    static Vector2? PickSpawnPoint(Rectangle zone)
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            var point = new Vector2(
                zone.X + zone.Width * Main.rand.NextFloat(0.1f, 0.9f),
                zone.Y + zone.Height * Main.rand.NextFloat(0.1f, 0.9f));

            if (IsClear(point)) return point;
        }

        return null;
    }

    /// <summary>Spawns keep this many tiles clear of any block, beyond the mob's own size (so 4 tiles from its centre).</summary>
    const int WallClearanceTiles = 3;

    /// <summary>True when no tile of any kind lies within the clearance box around the point: so not inside a wall, nor within 3 blocks of one.</summary>
    static bool IsClear(Vector2 center)
    {
        int reach = WallClearanceTiles + 1;
        int cx = (int)(center.X / 16f);
        int cy = (int)(center.Y / 16f);

        for (int x = cx - reach; x <= cx + reach; x++)
        {
            for (int y = cy - reach; y <= cy + reach; y++)
            {
                if (!WorldGen.InWorld(x, y, 2) || Main.tile[x, y].HasTile) return false;
            }
        }

        return true;
    }

    static void Announce(Vector2 point) => SpawnIndicator.Spawn(point);

    void Reset()
    {
        foreach (Slot slot in m_Slots)
        {
            if (slot.NpcIndex >= 0 && BetaMobGlobal.Is(Main.npc[slot.NpcIndex]) && Main.npc[slot.NpcIndex].type == slot.NpcType)
                Main.npc[slot.NpcIndex].active = false;
        }

        m_Slots.Clear();
        m_Clock = 0;

        // New match (or none): nobody keeps an offering.
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (Main.player[i].active) Main.player[i].GetModPlayer<PlayerOfferings>().ServerClear();
        }
    }
}
