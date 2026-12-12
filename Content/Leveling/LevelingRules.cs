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
    public const int XpPerLevel = 1000;
    public const int MaxXp = (MaxLevel - 1) * XpPerLevel;

    // Stat bonuses at level L are (L - 1) / (MaxLevel - 1) of these maximums.
    public const float MaxDamageBonus = 0.65f;
    public const float MaxHealthBonus = 0.65f;
    public const float MaxRegenBonus = 0.65f;
    public const float MaxMiningSpeedBonus = 0.65f;
    /// <summary>Ability cooldowns shrink by up to this fraction at level 20.</summary>
    public const float MaxCooldownReduction = 0.25f;
    /// <summary>Damage reduction at the maximum level, as a fraction of damage taken (0.25 = 25% less).</summary>
    public const float MaxDamageReduction = 0.25f;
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
    /// <summary>Respawn seconds that give a x1.0 multiplier, and how much the multiplier drops per extra second.</summary>
    public const float NeutralRespawnSeconds = 10f;
    public const float RespawnMultiplierPerSecond = 0.2f;
    public const float MinMultiplier = 0.6f;
    public const float MaxMultiplier = 1.2f;

    /// <summary>Levels and XP only exist in the beta gamemode.</summary>
    public static bool Enabled => ModContent.GetInstance<GameManager>()?.betaConfig ?? false;

    public static int LevelOf(int xp) => Math.Min(MaxLevel, 1 + Math.Max(0, xp) / XpPerLevel);

    /// <summary>0 at level 1, 1 at the maximum level.</summary>
    public static float BonusFraction(int level) => (Math.Clamp(level, 1, MaxLevel) - 1) / (float)(MaxLevel - 1);

    /// <summary>XP multiplier for killing a class with this respawn time (longer respawn pays less).</summary>
    public static float RespawnMultiplier(int respawnSeconds) =>
        1f - RespawnMultiplierPerSecond * (respawnSeconds - NeutralRespawnSeconds);

    /// <summary>Catch-up: killing someone above your own level pays more, below pays less.</summary>
    public static float CatchUpMultiplier(int victimLevel, int contributorLevel) =>
        1f + CatchUpPerLevel * (victimLevel - contributorLevel);

    public static float ClampMultiplier(float multiplier) => Math.Clamp(multiplier, MinMultiplier, MaxMultiplier);
}
