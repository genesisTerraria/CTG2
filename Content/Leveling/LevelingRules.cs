using System;
using CTG2.Content.ServerSide;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling;

/// <summary>
/// Every number of the leveling and XP rules in one place (see Docs/EconomyAndLeveling.md in the CTG3 project). XP is the only
/// currency. Change values here, not at the call sites.
/// </summary>
public static class LevelingRules
{
    public const int MaxLevel = 20;
    /// <summary>XP needed to go from level 1 to 2, and how much more each following level costs than the one before.</summary>
    public const int FirstLevelXp = 500;
    public const int XpIncreasePerLevel = 100;

    /// <summary>XP it takes to go from this level to the next.</summary>
    public static int XpToNext(int level) => FirstLevelXp + XpIncreasePerLevel * (Math.Clamp(level, 1, MaxLevel) - 1);

    /// <summary>Total XP at which this level is reached.</summary>
    public static int XpForLevel(int level)
    {
        int total = 0;
        for (int l = 1; l < Math.Clamp(level, 1, MaxLevel); l++) total += XpToNext(l);
        return total;
    }

    public static int MaxXp => XpForLevel(MaxLevel);

    // Stat bonuses at level L are (L - 1) / (MaxLevel - 1) of these maximums.
    public const float MaxDamageBonus = 0.75f;
    public const float MaxHealthBonus = 0.75f;
    public const float MaxRegenBonus = 0.5f;
    public const float MaxMiningSpeedBonus = 1.0f;
    /// <summary>Ability cooldowns shrink by up to this fraction at level 20.</summary>
    public const float MaxCooldownReduction = 0.25f;
    /// <summary>Pickaxe speed at level 1, as a fraction of the normal speed.</summary>
    public const float BaseMiningSpeed = 0.8f;

    // Player kills.
    public const int MobKillXp = 50;
    public const int BaseOfferingXp = 400;
    public const int MidOfferingXp = 600;
    /// <summary>Seconds a player stands still at an altar to cash in one offering.</summary>
    public const int CashInTicks = 105;
    public const int CourtyardRespawnTicks = 30 * 60;
    public const int MidRespawnTicks = 45 * 60;
    public const int MobTelegraphTicks = 5 * 60;
    public const int CourtyardFirstSpawnTicks = 45 * 60;
    public const int MidFirstSpawnTicks = 120 * 60;

    /// <summary>Gem barriers are switched off for now (the code stays): the gem can be taken from the start, as in pubs and scrims.</summary>
    public static bool BarrierEnabled => false;

    /// <summary>XP a player earns per second while carrying the gem, and the most they can earn that way in a match.</summary>
    public const int GemHoldXpPerSecond = 10;
    public const int GemHoldXpCap = 1000;
    /// <summary>XP for capturing the gem: at most this, and it counts toward <see cref="GemHoldXpCap"/>, so it is less once the cap is near.</summary>
    public const int GemCaptureXp = 500;

    /// <summary>Gem barrier: health, XP per point of player damage dealt to it, and the window over which it decays away.</summary>
    public const int BarrierHealth = 1000;
    /// <summary>The bonus for a barrier that took full player damage; each player gets their share of it (pool / health XP per point).</summary>
    public const int BarrierXpPool = 2500;
    public const float BarrierXpPerDamage = BarrierXpPool / (float)BarrierHealth;
    /// <summary>After a hit the barrier ignores further hits for this long.</summary>
    public const int BarrierImmuneTicks = 20;
    public const int BarrierDecayStartTicks = 5 * 60 * 60;
    public const int BarrierDecayEndTicks = 10 * 60 * 60;

    /// <summary>XP for a player kill with one contributor; the same for every class. Grows with contributors, split by damage share.</summary>
    public const float KillPool = 900f;
    public const float PoolBonusPerExtraContributor = 0.1f;
    public const float PoolBonusCap = 0.4f;
    /// <summary>A contributor only counts toward the pool bonus if they hold at least this share of the total credit.</summary>
    public const float MinShareForPoolBonus = 0.1f;
    public const float CatchUpPerLevel = 0.1f;
    /// <summary>
    /// Early-game rush: a kill is worth less the lower the victim's own level is, whatever the killer's level. A level 1 victim pays this
    /// fraction of the normal amount, rising evenly to the full amount at <see cref="FullValueLevel"/>. Applied after the catch-up clamp,
    /// so it is not cancelled by it.
    /// </summary>
    public const float LowLevelFloor = 0.7f;
    public const int FullValueLevel = 6;
    /// <summary>Respawn seconds that give a x1.0 multiplier, and how much the multiplier drops per extra second.</summary>
    public const float NeutralRespawnSeconds = 10f;
    public const float RespawnMultiplierPerSecond = 0.2f;
    public const float MinMultiplier = 0.6f;
    public const float MaxMultiplier = 1.2f;

    /// <summary>Levels and XP only exist in the beta gamemode.</summary>
    public static bool Enabled => ModContent.GetInstance<GameManager>()?.betaConfig ?? false;

    public static int LevelOf(int xp)
    {
        int level = 1;
        while (level < MaxLevel && xp >= XpForLevel(level + 1)) level++;
        return level;
    }

    /// <summary>0 at level 1, 1 at the maximum level.</summary>
    public static float BonusFraction(int level) => (Math.Clamp(level, 1, MaxLevel) - 1) / (float)(MaxLevel - 1);

    /// <summary>XP multiplier for killing a class with this respawn time (longer respawn pays less).</summary>
    public static float RespawnMultiplier(int respawnSeconds) =>
        1f - RespawnMultiplierPerSecond * (respawnSeconds - NeutralRespawnSeconds);

    /// <summary>Catch-up: killing someone above your own level pays more, below pays less.</summary>
    public static float CatchUpMultiplier(int victimLevel, int contributorLevel) =>
        1f + CatchUpPerLevel * (victimLevel - contributorLevel);

    /// <summary>XP multiplier for the victim's own level: <see cref="LowLevelFloor"/> at level 1 up to 1.0 at <see cref="FullValueLevel"/>.</summary>
    public static float VictimLevelMultiplier(int victimLevel) =>
        LowLevelFloor + (1f - LowLevelFloor) * Math.Clamp((victimLevel - 1) / (float)(FullValueLevel - 1), 0f, 1f);

    public static float ClampMultiplier(float multiplier) => Math.Clamp(multiplier, MinMultiplier, MaxMultiplier);
}
