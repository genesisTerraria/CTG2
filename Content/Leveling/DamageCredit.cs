using System;
using System.Collections.Generic;
using System.Linq;
using CTG2.Content.ClientSide;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling;

/// <summary>
/// Who hurt whom, for kill XP. Every enemy hit adds credit for the attacker on the victim, and as the victim regains health every
/// attacker's credit shrinks with it (26 damage, then 26 seconds at 1 health per second, leaves nothing). When the victim dies the XP
/// pool is split by the credit that is left, not by who landed the last hit. Runs on the server (or in single player) only.
/// </summary>
public class DamageCredit : ModSystem
{
    // victim whoAmI -> (attacker whoAmI -> credit)
    static readonly Dictionary<int, Dictionary<int, float>> s_Credit = new();
    static readonly int[] s_LastLife = new int[Main.maxPlayers];

    static bool Authoritative => Main.netMode != NetmodeID.MultiplayerClient;

    public static void Clear()
    {
        s_Credit.Clear();
        Array.Clear(s_LastLife, 0, s_LastLife.Length);
    }

    public override void OnWorldLoad() => Clear();

    /// <summary>An enemy player hit the victim for this much real damage (already limited to the victim's remaining life).</summary>
    public static void Record(Player victim, int attackerIndex, int damage)
    {
        if (!Authoritative || !LevelingRules.Enabled || damage <= 0) return;
        if (attackerIndex < 0 || attackerIndex >= Main.maxPlayers || attackerIndex == victim.whoAmI) return;

        Player attacker = Main.player[attackerIndex];
        if (attacker == null || !attacker.active || attacker.team == victim.team) return;

        if (!s_Credit.TryGetValue(victim.whoAmI, out Dictionary<int, float> byAttacker))
        {
            byAttacker = new Dictionary<int, float>();
            s_Credit[victim.whoAmI] = byAttacker;
        }

        byAttacker.TryGetValue(attackerIndex, out float existing);
        byAttacker[attackerIndex] = existing + damage;
    }

    /// <summary>Counts health regained by each victim since the last tick and shrinks every attacker's credit by that much, in proportion.</summary>
    public override void PostUpdateWorld()
    {
        if (!Authoritative || !LevelingRules.Enabled || s_Credit.Count == 0) return;

        List<int> finished = null;
        foreach (KeyValuePair<int, Dictionary<int, float>> entry in s_Credit)
        {
            Player victim = Main.player[entry.Key];
            if (victim == null || !victim.active)
            {
                (finished ??= new List<int>()).Add(entry.Key);
                continue;
            }

            int life = victim.statLife;
            int regained = life - s_LastLife[entry.Key];
            s_LastLife[entry.Key] = life;
            if (regained <= 0 || victim.dead) continue;

            Dictionary<int, float> byAttacker = entry.Value;
            float total = byAttacker.Values.Sum();
            if (total <= 0f) continue;

            float remaining = Math.Max(0f, total - regained);
            float scale = remaining / total;
            foreach (int attacker in byAttacker.Keys.ToList()) byAttacker[attacker] *= scale;
            if (remaining <= 0.01f) (finished ??= new List<int>()).Add(entry.Key);
        }

        if (finished != null) foreach (int victim in finished) s_Credit.Remove(victim);
    }

    /// <summary>
    /// The victim died: shares out the XP and forgets the credit. The pool is KillPool plus a small bonus for each extra real contributor;
    /// each contributor's part is their share of the credit times the victim-class respawn multiplier and the level catch-up bonus,
    /// together limited to 0.6x to 1.2x.
    /// </summary>
    public static void OnVictimKilled(Player victim)
    {
        if (!Authoritative || !LevelingRules.Enabled) return;
        if (!s_Credit.TryGetValue(victim.whoAmI, out Dictionary<int, float> byAttacker)) return;

        s_Credit.Remove(victim.whoAmI);
        s_LastLife[victim.whoAmI] = 0;

        float total = byAttacker.Values.Sum();
        if (total <= 0f) return;

        // Contributors that hold a real share of the credit raise the pool; chip damage does not.
        int real = byAttacker.Count(pair => pair.Value / total >= LevelingRules.MinShareForPoolBonus);
        float poolBonus = Math.Min(LevelingRules.PoolBonusCap, LevelingRules.PoolBonusPerExtraContributor * Math.Max(0, real - 1));
        float pool = LevelingRules.KillPool * (1f + poolBonus);

        PlayerManager victimManager = victim.GetModPlayer<PlayerManager>();
        int respawnSeconds = victimManager.currentClass?.RespawnTime ?? (int)LevelingRules.NeutralRespawnSeconds;
        float respawn = LevelingRules.RespawnMultiplier(respawnSeconds);
        int victimLevel = victim.GetModPlayer<PlayerLevel>().Level;

        foreach (KeyValuePair<int, float> pair in byAttacker)
        {
            Player attacker = Main.player[pair.Key];
            if (attacker == null || !attacker.active) continue;

            PlayerLevel level = attacker.GetModPlayer<PlayerLevel>();
            float multiplier = LevelingRules.ClampMultiplier(respawn * LevelingRules.CatchUpMultiplier(victimLevel, level.Level));
            int xp = (int)Math.Round(pool * (pair.Value / total) * multiplier);
            level.ServerAddXp(xp);
            Console.WriteLine($"[Leveling] {attacker.name} gets {xp} XP for killing {victim.name} (share {pair.Value / total:P0}, x{multiplier:0.00}).");
        }
    }
}
