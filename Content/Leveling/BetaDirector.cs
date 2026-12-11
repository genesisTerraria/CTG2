using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.Leveling.Mobs;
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

        AddPair(zones.CourtyardBlue, LevelingRules.CourtyardFirstSpawnTicks);
        AddPair(zones.CourtyardRed, LevelingRules.CourtyardFirstSpawnTicks);
        AddPair(zones.MidBlue, LevelingRules.MidFirstSpawnTicks);
        AddPair(zones.MidRed, LevelingRules.MidFirstSpawnTicks);
    }

    void AddPair(ZoneRect zone, int firstSpawn)
    {
        if (zone == null || !zone.IsValid) return;

        m_Slots.Add(new Slot { Zone = zone.Pixels, NpcType = ModContent.NPCType<ShooterMob>(), SpawnAt = firstSpawn });
        m_Slots.Add(new Slot { Zone = zone.Pixels, NpcType = ModContent.NPCType<RammerMob>(), SpawnAt = firstSpawn });
    }

    void Tick(Slot slot)
    {
        if (slot.NpcIndex >= 0)
        {
            NPC npc = Main.npc[slot.NpcIndex];
            if (npc.active && npc.type == slot.NpcType) return;

            // It died: the next one arrives a minute later.
            slot.NpcIndex = -1;
            slot.SpawnAt = m_Clock + LevelingRules.MobRespawnTicks;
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
            Announce(slot.SpawnPoint, Math.Max(1, untilSpawn / 60));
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
        int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)point.X, (int)point.Y, slot.NpcType);
        if (index < 0 || index >= Main.maxNPCs)
        {
            slot.SpawnAt = m_Clock + 60; // no free slot; try again in a second
            return;
        }

        if (Main.npc[index].ModNPC is BetaMob mob) mob.Home = slot.Zone;
        slot.NpcIndex = index;
        Main.npc[index].netUpdate = true;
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

    /// <summary>True when no tile of any kind lies within the 64x64 px box around the point (a margin beyond the mob's own size).</summary>
    static bool IsClear(Vector2 center)
    {
        int left = (int)((center.X - 32f) / 16f);
        int right = (int)((center.X + 32f) / 16f);
        int top = (int)((center.Y - 32f) / 16f);
        int bottom = (int)((center.Y + 32f) / 16f);

        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                if (!WorldGen.InWorld(x, y, 2) || Main.tile[x, y].HasTile) return false;
            }
        }

        return true;
    }

    static void Announce(Vector2 point, int seconds)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.MobTelegraph);
            packet.Write(point.X);
            packet.Write(point.Y);
            packet.Write((byte)Math.Min(seconds, 255));
            packet.Send();
        }
        else
        {
            MobTelegraphs.Add(point, seconds * 60);
        }
    }

    void Reset()
    {
        foreach (Slot slot in m_Slots)
        {
            if (slot.NpcIndex >= 0 && Main.npc[slot.NpcIndex].active && Main.npc[slot.NpcIndex].type == slot.NpcType)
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

/// <summary>Client side: shows a swirl of dust where a mob is about to appear.</summary>
public class MobTelegraphs : ModSystem
{
    static readonly List<(Vector2 Position, int TicksLeft)> s_Active = new();

    public static void Add(Vector2 position, int ticks) => s_Active.Add((position, ticks));

    public override void PostUpdateEverything()
    {
        if (Main.dedServ) return;

        for (int i = s_Active.Count - 1; i >= 0; i--)
        {
            var (position, ticksLeft) = s_Active[i];
            if (ticksLeft <= 0)
            {
                s_Active.RemoveAt(i);
                continue;
            }

            s_Active[i] = (position, ticksLeft - 1);
            if (ticksLeft % 3 != 0) continue;

            float angle = Main.GameUpdateCount * 0.15f;
            float radius = 10f + ticksLeft / 300f * 30f;
            Dust dust = Dust.NewDustPerfect(position + angle.ToRotationVector2() * radius, DustID.PurpleTorch, Vector2.Zero, 100, default, 1.4f);
            dust.noGravity = true;
        }
    }
}
