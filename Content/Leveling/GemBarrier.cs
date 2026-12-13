using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.Shaders;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling;

/// <summary>
/// The barrier around a team's gem (beta gamemode). It is an NPC that only enemy players can hurt, sits exactly over the gem's pickup area
/// and never regenerates. While it stands the gem cannot be picked up. ai[0] = the gem's team (1 red, 3 blue); ai[1], ai[2] = where it stands.
/// </summary>
public class GemBarrier : ModNPC
{
    // Placeholder: the barrier draws itself, this is never shown.
    public override string Texture => "Terraria/Images/NPC_1";

    public int Team => (int)NPC.ai[0];

    /// <summary>True while a barrier of this team's gem is standing (beta gamemode).</summary>
    public static bool IsUp(int gemTeam)
    {
        if (!LevelingRules.Enabled || !LevelingRules.BarrierEnabled) return false;

        foreach (NPC npc in Main.npc)
        {
            if (npc.active && npc.type == ModContent.NPCType<GemBarrier>() && (int)npc.ai[0] == gemTeam && npc.life > 0) return true;
        }

        return false;
    }

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 1;

    public override void SetDefaults()
    {
        NPC.width = 96;   // the gem's 6 x 9 tile pickup area
        NPC.height = 144;
        NPC.aiStyle = -1;
        NPC.lifeMax = LevelingRules.BarrierHealth;
        NPC.life = LevelingRules.BarrierHealth;
        NPC.damage = 0;
        NPC.defense = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.friendly = false;
        NPC.chaseable = false;
        NPC.dontCountMe = true;
        NPC.npcSlots = 0f;
        NPC.value = 0f;
        NPC.netAlways = true;
        NPC.HitSound = SoundID.NPCHit3;
        NPC.DeathSound = SoundID.Shatter;

        // Only the player hits count: no damage over time of any kind.
        for (int i = 0; i < NPC.buffImmune.Length; i++) NPC.buffImmune[i] = true;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        NPC.timeLeft = 600;
        NPC.velocity = Vector2.Zero;
        NPC.Center = new Vector2(NPC.ai[1], NPC.ai[2]);
    }

    // ---- Who can hurt it ----

    // After a hit it ignores further hits for a short while, so a burst of hits (or a fast weapon) can't strip it at once.
    uint m_ImmuneUntil;

    // The same projectile hitting again (a spinning flail, a piercing shot) waits twice as long as a different one.
    int m_LastProjectile = -1;
    uint m_LastProjectileHit;

    bool CanHurt(Player player) =>
        player != null && player.active && player.team != 0 && player.team != Team && Main.GameUpdateCount >= m_ImmuneUntil;

    public override bool? CanBeHitByItem(Player player, Item item) => CanHurt(player);

    public override bool? CanBeHitByProjectile(Projectile projectile)
    {
        // Projectiles of mobs (owner 255) and of the barrier's own team can't hurt it.
        if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers) return false;

        bool sameProjectileTooSoon = projectile.identity == m_LastProjectile
            && Main.GameUpdateCount < m_LastProjectileHit + 2 * LevelingRules.BarrierImmuneTicks;

        return CanHurt(Main.player[projectile.owner]) && !sameProjectileTooSoon;
    }

    /// <summary>Bombs hit the barrier for 60% of their damage (a 100-damage bomb does 60).</summary>
    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (projectile.type == ProjectileID.StickyBomb || projectile.type == ProjectileID.Bomb
            || projectile.type == ProjectileID.BouncyBomb || projectile.type == ProjectileID.ScarabBomb)
            modifiers.FinalDamage *= 0.6f;
    }

    // ---- Counting the damage players deal (only where the hit is authoritative) ----

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) => Record(player.whoAmI, damageDone);

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        m_LastProjectile = projectile.identity;
        m_LastProjectileHit = Main.GameUpdateCount;

        if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers) Record(projectile.owner, damageDone);
    }

    void Record(int player, int damageDone)
    {
        m_ImmuneUntil = Main.GameUpdateCount + LevelingRules.BarrierImmuneTicks;

        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        // Overkill doesn't count: only the health that was actually there.
        int healthBefore = NPC.life + damageDone;
        BarrierSystem.RecordDamage(NPC.whoAmI, player, Math.Min(damageDone, healthBefore));
    }

    // ---- Look ----

    public override void HitEffect(NPC.HitInfo hit)
    {
        Color color = Team == 1 ? new Color(255, 90, 90) : new Color(90, 150, 255);
        int count = NPC.life > 0 ? 6 : 40;
        for (int i = 0; i < count; i++)
        {
            Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.WhiteTorch, 0f, 0f, 100, color, 1.4f);
            dust.noGravity = true;
            dust.velocity *= NPC.life > 0 ? 1f : 3f;
        }
    }

    /// <summary>
    /// The barrier is drawn the way vanilla draws the Celestial Pillars' shield (the "ForceField" shader over the Perlin noise texture,
    /// copied from Main.DrawNPCDirect), at a fraction of the size and tinted by team. It brightens with its health and flashes when hit.
    /// </summary>
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        const float scale = 0.36f; // the pillar's shield region is 600 px wide; this makes it about 215 px, covering the gem
        float health = NPC.life / (float)NPC.lifeMax;
        float flash = Math.Clamp((m_ImmuneUntil - (float)Main.GameUpdateCount) / LevelingRules.BarrierImmuneTicks, 0f, 1f);
        Color tint = Team == 1 ? new Color(255, 110, 100) : new Color(110, 170, 255);

        Texture2D noise = Main.Assets.Request<Texture2D>("Images/Misc/Perlin").Value;
        var data = new DrawData(noise, NPC.Center - screenPos, new Rectangle(0, 0, 600, 600), tint * (health * 0.8f + 0.2f), 0f, new Vector2(300f, 300f), scale * (1f + flash * 0.05f), SpriteEffects.None, 0);

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointWrap, DepthStencilState.Default, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

        GameShaders.Misc["ForceField"].UseColor(new Vector3(1f + flash * 0.5f));
        GameShaders.Misc["ForceField"].Apply(data);
        data.Draw(spriteBatch);

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }
}

/// <summary>
/// Server side: spawns each team's barrier when a match starts, decays them from 5:00 to 10:00, remembers who damaged them and pays the
/// bonus when the first one goes down: 6.25 XP for every point of damage a player dealt to it. Nothing is paid for damage over time, for a
/// barrier no player hurt, or for the second barrier.
/// </summary>
public class BarrierSystem : ModSystem
{
    class Entry
    {
        public int Team;
        public int NpcIndex = -1;
        public bool Down;
        public float DecayCarry;
        public readonly Dictionary<int, int> Damage = new();
    }

    static readonly List<Entry> s_Entries = new();
    static int s_Clock;
    static bool s_WasRunning;
    static bool s_BonusPaid;

    public static void RecordDamage(int npcIndex, int player, int damage)
    {
        if (damage <= 0) return;

        foreach (Entry entry in s_Entries)
        {
            if (entry.NpcIndex != npcIndex) continue;

            entry.Damage.TryGetValue(player, out int total);
            entry.Damage[player] = total + damage;
        }
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        var manager = ModContent.GetInstance<Content.ServerSide.GameManager>();
        bool inMatch = LevelingRules.Enabled && LevelingRules.BarrierEnabled && manager.MatchStage == 2;
        if (!inMatch)
        {
            if (s_WasRunning) Clear();
            s_WasRunning = false;
            return;
        }

        if (!s_WasRunning)
        {
            s_WasRunning = true;
            Spawn(manager);
        }

        if (manager.pause) return;

        s_Clock++;
        foreach (Entry entry in s_Entries) Tick(entry);
    }

    static void Spawn(Content.ServerSide.GameManager manager)
    {
        Clear();
        s_Clock = 0;
        s_BonusPaid = false;

        AddBarrier(1, manager.RedGem);
        AddBarrier(3, manager.BlueGem);
    }

    static void AddBarrier(int team, Content.ServerSide.Gem gem)
    {
        if (gem == null) return;

        Vector2 center = gem.Position + new Vector2(gem.Width, gem.Height) / 2f;
        int type = ModContent.NPCType<GemBarrier>();
        // NewNPC places the NPC by its bottom centre.
        int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)center.X, (int)(center.Y + 72f), type, 0, team, center.X, center.Y);
        if (index < 0 || index >= Main.maxNPCs) return;

        Main.npc[index].netUpdate = true;
        s_Entries.Add(new Entry { Team = team, NpcIndex = index });
    }

    static void Tick(Entry entry)
    {
        if (entry.Down) return;

        NPC npc = entry.NpcIndex >= 0 ? Main.npc[entry.NpcIndex] : null;
        bool standing = npc != null && npc.active && npc.type == ModContent.NPCType<GemBarrier>() && npc.life > 0;

        if (standing && s_Clock > LevelingRules.BarrierDecayStartTicks)
        {
            // Steady loss from 5:00 so that it reaches zero at 10:00.
            entry.DecayCarry += LevelingRules.BarrierHealth / (float)(LevelingRules.BarrierDecayEndTicks - LevelingRules.BarrierDecayStartTicks);
            int loss = (int)entry.DecayCarry;
            if (loss > 0)
            {
                entry.DecayCarry -= loss;
                npc.life -= loss;
                npc.netUpdate = true;
                if (npc.life <= 0)
                {
                    npc.life = 0;
                    npc.HitEffect();
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
                    standing = false;
                }
            }
        }

        if (!standing) OnDown(entry);
    }

    /// <summary>
    /// The sound for a barrier going down: a heavy explosion from the Old One's Army set, heard by everyone and unlike the gem capture
    /// fireworks.
    /// </summary>
    public static void PlayFallSound()
    {
        if (Main.dedServ) return;

        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 1f });
        SoundEngine.PlaySound(SoundID.DD2_CrystalCartImpact with { Volume = 0.8f });
    }

    static void OnDown(Entry entry)
    {
        entry.Down = true;

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = ModContent.GetInstance<CTG2>().GetPacket();
            packet.Write((byte)MessageType.BarrierFallen);
            packet.Write((byte)entry.Team);
            packet.Send();
        }
        else
        {
            PlayFallSound();
        }

        string side = entry.Team == 1 ? "Red" : "Blue";
        Terraria.Chat.ChatHelper.BroadcastChatMessage(Terraria.Localization.NetworkText.FromLiteral($"{side}'s gem barrier has fallen!"), entry.Team == 1 ? Color.IndianRed : Color.CornflowerBlue);

        // Only the first barrier to go down pays, and only for damage players dealt to it.
        if (s_BonusPaid) return;
        s_BonusPaid = true;

        foreach (var pair in entry.Damage)
        {
            Player player = Main.player[pair.Key];
            if (player == null || !player.active) continue;

            player.GetModPlayer<PlayerLevel>().ServerAddXp((int)Math.Round(pair.Value * LevelingRules.BarrierXpPerDamage));
        }
    }

    static void Clear()
    {
        // Every barrier, tracked or not, removed on every machine (a barrier left on a client would block that gem for good).
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != ModContent.NPCType<GemBarrier>()) continue;

            npc.active = false;
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }

        s_Entries.Clear();
    }

    public override void OnWorldUnload() => s_Entries.Clear();
}
