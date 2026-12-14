using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace CTG2.Content.Leveling;

/// <summary>
/// Everything that makes a vanilla enemy into a beta gamemode mob. The director spawns plain vanilla NPCs (a Harpy and an Antlion Swarmer) and
/// marks them; their AI is untouched and only the numbers below are changed. The mark is sent with the NPC so every machine applies the same
/// stats (a player's own client decides how much contact damage it takes from the NPC's copy).
/// </summary>
public static class BetaMobStats
{
    public const int Health = 250;
    /// <summary>Contact damage of the ranged mob.</summary>
    public const int Damage = 15;
    /// <summary>Contact damage of the dashing mob (the Antlion Swarmer).</summary>
    public const int RammerDamage = 20;
    /// <summary>Damage of the projectiles the ranged mob fires.</summary>
    public const int ProjectileDamage = 20;
    /// <summary>The Swarmer moves this many times as fast as vanilla (extra distance each tick, so its own turning is unchanged).</summary>
    public const float RammerSpeedFactor = 1.0f;
    /// <summary>The Harpy moves this many times as fast as vanilla (the same way; below 1 it is held back a little each tick).</summary>
    public const float ShooterSpeedFactor = 0.8f;

    /// <summary>The ranged mob (a courtyard has only this one) and the dashing mob (mid has both).</summary>
    public const int ShooterType = NPCID.Harpy;
    public const int RammerType = NPCID.FlyingAntlion;
}

public class BetaMobGlobal : GlobalNPC
{
    public override bool InstancePerEntity => true;

    /// <summary>True for NPCs the director spawned.</summary>
    public bool IsBeta;

    public static bool Is(NPC npc) => npc.active && npc.TryGetGlobalNPC(out BetaMobGlobal global) && global.IsBeta;

    /// <summary>
    /// Removes every beta mob, and the things they and their spawn markers leave behind (feathers, Spirit Flames), on every machine. Used
    /// whenever a match ends or starts.
    /// </summary>
    public static void RemoveAll()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!Is(npc)) continue;

            npc.active = false;
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }

        foreach (Projectile projectile in Main.projectile)
        {
            if (!projectile.active) continue;

            if (projectile.TryGetGlobalProjectile(out BetaMobProjectiles mobShot) && mobShot.FromBetaMob) projectile.Kill();
            else if (projectile.TryGetGlobalProjectile(out SpawnIndicator marker) && marker.IsMarker(projectile)) projectile.Kill();
        }
    }

    /// <summary>Marks an NPC as a beta mob and applies the stat overrides (server).</summary>
    public static void Mark(NPC npc)
    {
        npc.GetGlobalNPC<BetaMobGlobal>().IsBeta = true;
        ApplyStats(npc);
        npc.life = npc.lifeMax;
        npc.netUpdate = true;
    }

    static void ApplyStats(NPC npc)
    {
        npc.lifeMax = BetaMobStats.Health;
        if (npc.life > npc.lifeMax) npc.life = npc.lifeMax;
        npc.damage = npc.type == BetaMobStats.RammerType ? BetaMobStats.RammerDamage : BetaMobStats.Damage;
        npc.value = 0f;

        // Immune to every buff, but not to debuffs (poison, fire, slow and the rest do work on them).
        for (int i = 0; i < npc.buffImmune.Length; i++) npc.buffImmune[i] = !Main.debuff[i];
        npc.buffImmune[BuffID.ShadowFlame] = true; // the Black Mage's doll doesn't set mobs on fire
        npc.buffImmune[BuffID.Poisoned] = true;
    }

    /// <summary>
    /// The mobs' speed change: after the vanilla AI an NPC also moves a further fraction of its velocity (or, below 1, back by a fraction of it),
    /// stopping at tiles. The velocity itself is left alone, so the AI behaves the same.
    /// </summary>
    public override void PostAI(NPC npc)
    {
        if (!IsBeta) return;

        float factor = npc.type == BetaMobStats.RammerType ? BetaMobStats.RammerSpeedFactor
            : npc.type == BetaMobStats.ShooterType ? BetaMobStats.ShooterSpeedFactor
            : 1f;
        if (factor == 1f) return;

        Microsoft.Xna.Framework.Vector2 extra = npc.velocity * (factor - 1f);
        npc.position += Collision.TileCollision(npc.position, extra, npc.width, npc.height, false, false);
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter) => bitWriter.WriteBit(IsBeta);

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        IsBeta = bitReader.ReadBit();
        if (IsBeta) ApplyStats(npc);
    }

    /// <summary>The mod doubles every NPC's contact damage (DoubleNPCDamage); beta mobs cancel that so they deal exactly <see cref="BetaMobStats.Damage"/>.</summary>
    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        if (!IsBeta) return;

        modifiers.FinalDamage *= 0.5f;
        modifiers.Knockback *= 0f; // mobs never push players
    }

    /// <summary>Beta mobs never despawn.</summary>
    public override bool CheckActive(NPC npc) => !IsBeta;

    /// <summary>The last hitter gets the mob-kill XP, a mob kill on the scoreboard and an offering.</summary>
    public override void OnKill(NPC npc)
    {
        if (!IsBeta || Main.netMode == NetmodeID.MultiplayerClient) return;

        int hitter = npc.lastInteraction;
        if (hitter < 0 || hitter >= Main.maxPlayers) return;

        Player player = Main.player[hitter];
        if (player == null || !player.active) return;

        PlayerLevel level = player.GetModPlayer<PlayerLevel>();
        level.ServerAddXp(LevelingRules.MobKillXp);
        level.ServerAddMobKill();
        player.GetModPlayer<PlayerOfferings>().ServerAdd(1);
    }
}

public class BetaMobProjectiles : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    /// <summary>True for a projectile fired by a beta mob (the Harpy's feathers).</summary>
    public bool FromBetaMob;

    /// <summary>Marks it and sets the mob's damage on the machine that fired it.</summary>
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC npc } && BetaMobGlobal.Is(npc))
        {
            FromBetaMob = true;
            projectile.damage = BetaMobStats.ProjectileDamage;
            projectile.hostile = true;
            projectile.friendly = false;
        }
    }

    /// <summary>
    /// Aerial Bane arrows split into five sub-arrows when they hit an NPC, unless the arrow's second AI value is -1 (that is how the
    /// sub-arrows themselves are marked). Setting it before the hit on a beta mob means no sub-arrows spawn there.
    /// </summary>
    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (projectile.type == ProjectileID.DD2BetsyArrow && BetaMobGlobal.Is(target)) projectile.ai[1] = -1f;
    }

    static bool IsNebula(Projectile projectile) =>
        projectile.type == ProjectileID.NebulaArcanum || projectile.type == ProjectileID.NebulaArcanumSubshot
        || projectile.type == ProjectileID.NebulaArcanumExplosionShot || projectile.type == ProjectileID.NebulaArcanumExplosionShotShard;

    /// <summary>
    /// Nebula Arcanum shots do not home in on beta mobs: while one runs its AI, the mobs count as "not chaseable" (the flag homing weapons
    /// check), and they are switched back right after. Nothing else is affected.
    /// </summary>
    public override bool PreAI(Projectile projectile)
    {
        if (IsNebula(projectile)) SetMobsChaseable(false);
        return true;
    }

    static void SetMobsChaseable(bool chaseable)
    {
        foreach (NPC npc in Main.npc)
        {
            if (BetaMobGlobal.Is(npc)) npc.chaseable = chaseable;
        }
    }

    /// <summary>Re-applied every tick so every machine's copy (which a player's own client uses to take the hit) has the same damage.</summary>
    /// <summary>
    /// Mob projectiles never push players, and deal what <see cref="BetaMobStats.ProjectileDamage"/> says: the game doubles damage from
    /// enemy projectiles (a 20-damage feather hit for 40), so the hit is halved, as contact damage is for the same reason.
    /// </summary>
    public override void ModifyHitPlayer(Projectile projectile, Player target, ref Player.HurtModifiers modifiers)
    {
        if (!FromBetaMob) return;

        modifiers.FinalDamage *= 0.5f;
        modifiers.Knockback *= 0f;
    }

    public override void PostAI(Projectile projectile)
    {
        if (IsNebula(projectile)) SetMobsChaseable(true);
        if (FromBetaMob) projectile.damage = BetaMobStats.ProjectileDamage;
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter) => bitWriter.WriteBit(FromBetaMob);

    public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader) => FromBetaMob = bitReader.ReadBit();
}

/// <summary>
/// The spawn indicator: a harmless Spirit Flame that stays where a mob is about to appear and ends after <see cref="Ticks"/> (5 seconds).
/// Its own movement is switched off (it just burns in place) and the mark travels with the projectile so everyone ends it together.
/// </summary>
public class SpawnIndicator : GlobalProjectile
{
    public const int Ticks = 5 * 60;

    public override bool InstancePerEntity => true;

    /// <summary>Set in the projectile's third AI value when it is spawned, so every machine knows it from the first tick.</summary>
    const float Marker = 7777f;

    int m_Age;
    Microsoft.Xna.Framework.Vector2? m_Anchor;

    bool IsIndicator(Projectile projectile) => projectile.ai[2] == Marker;

    public bool IsMarker(Projectile projectile) => IsIndicator(projectile);

    /// <summary>Spawns the indicator (server or single player).</summary>
    public static void Spawn(Microsoft.Xna.Framework.Vector2 position)
    {
        int index = Projectile.NewProjectile(new EntitySource_WorldEvent(), position, Microsoft.Xna.Framework.Vector2.Zero, ProjectileID.SpiritFlame, 0, 0f, Main.myPlayer, 0f, 0f, Marker);
        if (index < 0 || index >= Main.maxProjectiles) return;

        Projectile projectile = Main.projectile[index];
        projectile.timeLeft = Ticks + 30;
        projectile.netUpdate = true;
    }

    public override bool PreAI(Projectile projectile)
    {
        if (!IsIndicator(projectile)) return true;

        // It stands still: zero velocity, and held at the spot it appeared in whatever else tries to move it.
        m_Anchor ??= projectile.Center;
        projectile.Center = m_Anchor.Value;
        projectile.velocity = Microsoft.Xna.Framework.Vector2.Zero;
        projectile.friendly = false;
        projectile.hostile = false;
        projectile.damage = 0;
        projectile.tileCollide = false;
        projectile.scale = 1.6f;
        projectile.alpha = 0;
        projectile.timeLeft = Ticks + 30;

        // Animate by hand since the vanilla movement is off.
        int frames = Main.projFrames[projectile.type];
        if (frames > 1 && ++projectile.frameCounter >= 4)
        {
            projectile.frameCounter = 0;
            projectile.frame = (projectile.frame + 1) % frames;
        }

        if (++m_Age >= Ticks) projectile.Kill();
        return false;
    }
}
