using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling;

/// <summary>
/// A player's XP and level, and the stat bonuses the level gives. The server is the only place XP changes; it tells every client with
/// <see cref="MessageType.SyncPlayerXp"/>, and each machine then applies the same bonuses to its copy of the player.
/// </summary>
public class PlayerLevel : ModPlayer
{
    /// <summary>Total XP this match.</summary>
    public int Xp { get; private set; }

    /// <summary>Mobs this player landed the last hit on this match.</summary>
    public int MobKills { get; private set; }

    /// <summary>XP earned this match from carrying the gem (server only; capped).</summary>
    int m_GemHoldXp;

    public int Level => LevelingRules.LevelOf(Xp);
    public float Bonus => LevelingRules.Enabled ? LevelingRules.BonusFraction(Level) : 0f;

    /// <summary>Multiplier for ability cooldowns: 1 at level 1, down to 0.75 at level 20 (1 outside the beta gamemode).</summary>
    public float CooldownMultiplier => 1f - LevelingRules.MaxCooldownReduction * Bonus;

    // ---- Keeping XP when a player leaves and rejoins during a match (server) ----

    // Saved values by key: "d:<discord id>" or "n:<player name>"; wiped when a match starts.
    record struct SavedStats(int Xp, int MobKills, int Kills, int Deaths, int Damage, int DamageTaken, int GemPickups, int GemCaptures);

    static readonly System.Collections.Generic.Dictionary<string, SavedStats> s_Saved = new();

    public static void ClearSaved() => s_Saved.Clear();

    static System.Collections.Generic.IEnumerable<string> KeysFor(Player player)
    {
        if (Main.netMode == NetmodeID.Server
            && Terraria.ModLoader.ModContent.GetInstance<Content.ServerSide.NeatQueueTeamAssignmentSystem>().TryGetDiscordIdentity(player.whoAmI, out string discordId, out _)
            && !string.IsNullOrEmpty(discordId))
            yield return "d:" + discordId;

        yield return "n:" + player.name;
    }

    /// <summary>Called as a player disconnects: remembers their XP, mob kills and scoreboard stats for this match under their Discord ID and name.</summary>
    public void StashForRejoin()
    {
        if (Main.netMode != NetmodeID.Server || !LevelingRules.Enabled) return;
        var pm = Player.GetModPlayer<global::CTG2.Content.ClientSide.PlayerManager>();
        var stats = new SavedStats(Xp, MobKills, pm.kills, pm.deaths, pm.damage, pm.damageTaken, pm.gemPickups, pm.gemCaptures);
        if (stats == default) return;

        foreach (string key in KeysFor(Player)) s_Saved[key] = stats;
    }

    /// <summary>
    /// Called when a player joins or their Discord ID registers: gives back what they had earlier this match. Only to a player who has
    /// nothing yet, and an entry is used once. The Discord ID is tried before the name.
    /// </summary>
    public void TryRestore()
    {
        if (Main.netMode != NetmodeID.Server || !LevelingRules.Enabled) return;

        var pm = Player.GetModPlayer<global::CTG2.Content.ClientSide.PlayerManager>();
        if (Xp > 0 || MobKills > 0 || pm.kills > 0 || pm.deaths > 0 || pm.damage > 0 || pm.damageTaken > 0 || pm.gemPickups > 0 || pm.gemCaptures > 0) return;

        foreach (string key in KeysFor(Player))
        {
            if (!s_Saved.TryGetValue(key, out var saved)) continue;

            // Both of their keys go, so the old name entry can't restore a second time.
            foreach (string other in KeysFor(Player)) s_Saved.Remove(other);

            Xp = saved.Xp;
            MobKills = saved.MobKills;
            pm.kills = saved.Kills;
            pm.deaths = saved.Deaths;
            pm.damage = saved.Damage;
            pm.damageTaken = saved.DamageTaken;
            pm.gemPickups = saved.GemPickups;
            pm.gemCaptures = saved.GemCaptures;
            Broadcast();

            // The player's own copy of kills, deaths and damage.
            ModPacket kdr = Mod.GetPacket();
            kdr.Write((byte)MessageType.UpdatePlayerKDR);
            kdr.Write(Player.whoAmI);
            kdr.Write(pm.kills);
            kdr.Write(pm.deaths);
            kdr.Write(pm.damage);
            kdr.Send(toClient: Player.whoAmI);
            return;
        }
    }

    // ---- Changing XP (server, or single player) ----

    /// <summary>Adds XP and tells everyone. Does nothing on a client.</summary>
    public void ServerAddXp(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || amount <= 0 || !LevelingRules.Enabled) return;

        int before = Xp;
        Xp = System.Math.Min(LevelingRules.MaxXp, Xp + amount);
        if (Xp == before) return;

        Broadcast();
        if (Main.netMode == NetmodeID.SinglePlayer) ShowGain(Xp - before, before);
    }

    /// <summary>Gives XP for carrying the gem, up to the per-match cap. Does nothing on a client.</summary>
    public void ServerAddGemHoldXp(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !LevelingRules.Enabled) return;

        int give = System.Math.Min(amount, LevelingRules.GemHoldXpCap - m_GemHoldXp);
        if (give <= 0) return;

        m_GemHoldXp += give;
        ServerAddXp(give);
    }

    public void ServerAddMobKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !LevelingRules.Enabled) return;

        MobKills++;
        Broadcast();
    }

    /// <summary>Sets XP outright (the test command). Does nothing on a client.</summary>
    public void ServerSetXp(int xp)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        Xp = System.Math.Clamp(xp, 0, LevelingRules.MaxXp);
        Broadcast();
    }

    public void ServerReset()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        Xp = 0;
        MobKills = 0;
        m_GemHoldXp = 0;
        Broadcast();
    }

    /// <summary>Sends this player's XP to everyone, or to one client (a player who just joined).</summary>
    public void Broadcast(int toClient = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;

        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)MessageType.SyncPlayerXp);
        packet.Write((byte)Player.whoAmI);
        packet.Write(Xp);
        packet.Write((ushort)System.Math.Min(MobKills, ushort.MaxValue));
        packet.Send(toClient);
    }

    /// <summary>A client received the server's value.</summary>
    public void ReceiveXp(int xp, int mobKills)
    {
        MobKills = mobKills;
        int before = Xp;
        Xp = System.Math.Clamp(xp, 0, LevelingRules.MaxXp);
        if (Player.whoAmI == Main.myPlayer && Xp > before) ShowGain(Xp - before, before);
    }

    void ShowGain(int amount, int before)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer) return;

        CombatText.NewText(Player.Hitbox, new Color(120, 200, 255), $"+{amount} XP");
        if (LevelingRules.LevelOf(Xp) > LevelingRules.LevelOf(before))
        {
            CombatText.NewText(Player.Hitbox, new Color(255, 230, 90), $"Level {Level}!", true);
            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.8f });
        }
    }

    // ---- The stat bonuses ----

    public override void PostUpdateEquips()
    {
        if (!LevelingRules.Enabled) return;

        float bonus = LevelingRules.BonusFraction(Level);

        // Damage and health scale up to +100%.
        Player.GetDamage(DamageClass.Generic) += LevelingRules.MaxDamageBonus * bonus;
        Player.statLifeMax2 = (int)(Player.statLifeMax2 * (1f + LevelingRules.MaxHealthBonus * bonus));


        // Mining speed: 80% of normal at level 1, up to +100% on top of that. pickSpeed is a use-time multiplier, so lower is faster.
        float miningSpeed = LevelingRules.BaseMiningSpeed * (1f + LevelingRules.MaxMiningSpeedBonus * bonus);
        Player.pickSpeed /= miningSpeed;
    }

    public override void UpdateLifeRegen()
    {
        if (!LevelingRules.Enabled || Player.lifeRegen <= 0) return;

        Player.lifeRegen = (int)System.Math.Ceiling(Player.lifeRegen * (1f + LevelingRules.MaxRegenBonus * LevelingRules.BonusFraction(Level)));
    }
}
