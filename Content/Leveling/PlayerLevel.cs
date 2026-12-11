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

    public int Level => LevelingRules.LevelOf(Xp);
    public float Bonus => LevelingRules.Enabled ? LevelingRules.BonusFraction(Level) : 0f;

    /// <summary>
    /// How much faster this player attacks (1 = normal, 1.25 at level 20). What it speeds up depends on the class: mana classes regain
    /// mana faster; weapons with their own delay (the Archer's bow) shoot and draw faster; everything else uses a shorter use time.
    /// </summary>
    public float AttackSpeedMultiplier => 1f + LevelingRules.MaxAttackSpeedBonus * Bonus;

    /// <summary>The class spends mana on its attacks (more than the single point every non-mana class has).</summary>
    public bool UsesMana => Player.GetModPlayer<ClassesNamespace.ClassSystem>().currentMana > 1;

    // Mana regeneration scaling (mana classes).
    float m_LastMana = -1f;
    float m_ManaCarry;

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

        // Damage reduction: 0% at level 1 up to the maximum.
        Player.endurance += LevelingRules.MaxDamageReduction * bonus;

        // Attack speed, up to +25%. Mana classes get it as mana regeneration (see PostUpdate) and the Archer's bow as a shorter delay and
        // faster draw (Charged, ChargedBowProjectile); every other class gets a shorter use time on its weapons.
        if (!UsesMana) Player.GetAttackSpeed(DamageClass.Generic) += LevelingRules.MaxAttackSpeedBonus * bonus;

        // Mining speed: 80% of normal at level 1, up to +100% on top of that. pickSpeed is a use-time multiplier, so lower is faster.
        float miningSpeed = LevelingRules.BaseMiningSpeed * (1f + LevelingRules.MaxMiningSpeedBonus * bonus);
        Player.pickSpeed /= miningSpeed;
    }

    /// <summary>
    /// Mana classes: scales how fast mana comes back by the attack speed bonus. Whatever mana the game regenerated this tick (including the
    /// fraction still building up in manaRegenCount) is increased by the bonus, so regeneration delays and class rules still apply.
    /// Only the owner's copy does this; other machines get the result through the usual mana sync.
    /// </summary>
    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || !LevelingRules.Enabled || !UsesMana)
        {
            m_LastMana = -1f;
            return;
        }

        float now = Player.statMana + Player.manaRegenCount / 120f;
        if (m_LastMana >= 0f && now > m_LastMana)
        {
            m_ManaCarry += (now - m_LastMana) * (AttackSpeedMultiplier - 1f);
            int whole = (int)m_ManaCarry;
            if (whole > 0)
            {
                m_ManaCarry -= whole;
                Player.statMana = System.Math.Min(Player.statManaMax2, Player.statMana + whole);
                now = Player.statMana + Player.manaRegenCount / 120f;
            }
        }

        m_LastMana = now;
    }

    public override void UpdateLifeRegen()
    {
        if (!LevelingRules.Enabled || Player.lifeRegen <= 0) return;

        Player.lifeRegen = (int)System.Math.Ceiling(Player.lifeRegen * (1f + LevelingRules.MaxRegenBonus * LevelingRules.BonusFraction(Level)));
    }
}
