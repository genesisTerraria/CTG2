using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Leveling.Mobs;

/// <summary>
/// Shared body of the beta gamemode's two flying mobs. The server runs the behaviour (the movement then reaches clients through the usual
/// NPC sync); killing one pays the last hitter <see cref="LevelingRules.MobKillXp"/> XP and an offering. Sprites are vanilla placeholders.
/// </summary>
public abstract class BetaMob : ModNPC
{
    public const int MobLife = 500;

    /// <summary>The area this mob stays in (pixels); set by the director on the server.</summary>
    public Rectangle Home;

    protected abstract int PlaceholderNpc { get; }
    protected abstract int Frames { get; }
    protected abstract int HitboxWidth { get; }
    protected abstract int HitboxHeight { get; }

    public override string Texture => "Terraria/Images/NPC_" + PlaceholderNpc;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Frames;
    }

    public override void SetDefaults()
    {
        NPC.width = HitboxWidth;
        NPC.height = HitboxHeight;
        NPC.aiStyle = -1;
        NPC.lifeMax = MobLife;
        NPC.life = MobLife;
        NPC.damage = 0;
        NPC.defense = 0;
        NPC.knockBackResist = 0.3f;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
        NPC.value = 0f;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.friendly = false;
        NPC.netAlways = true;
    }

    public override bool CheckActive() => false; // never despawns

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        int hitter = NPC.lastInteraction;
        if (hitter < 0 || hitter >= Main.maxPlayers) return;

        Player player = Main.player[hitter];
        if (player == null || !player.active) return;

        player.GetModPlayer<PlayerLevel>().ServerAddXp(LevelingRules.MobKillXp);
        player.GetModPlayer<PlayerLevel>().ServerAddMobKill();
        player.GetModPlayer<PlayerOfferings>().ServerAdd(1);
    }

    /// <summary>The nearest living player inside the home area (padded a little), or null.</summary>
    protected Player FindTarget(float range)
    {
        Rectangle area = Home;
        area.Inflate(160, 160);

        Player best = null;
        float bestDistance = range;
        foreach (Player player in Main.player)
        {
            if (!player.active || player.dead || player.ghost || player.team == 0) continue;
            if (!area.Contains(player.Center.ToPoint())) continue;

            float distance = Vector2.Distance(player.Center, NPC.Center);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        return best;
    }

    /// <summary>Pulls the mob gently back into its home area when it has drifted out.</summary>
    protected void KeepHome()
    {
        if (Home.Contains(NPC.Center.ToPoint())) return;

        Vector2 back = Home.Center.ToVector2() - NPC.Center;
        back.Normalize();
        NPC.velocity = Vector2.Lerp(NPC.velocity, back * 4f, 0.1f);
    }

    protected void Face(float x)
    {
        if (Math.Abs(x) > 0.1f) NPC.spriteDirection = NPC.direction = x > 0 ? 1 : -1;
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter++;
        int frame = (int)(NPC.frameCounter / 6) % Frames;
        NPC.frame.Y = frame * frameHeight;
    }

    protected bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    /// <summary>Keeps the mob alive and resyncs it a few times a second.</summary>
    protected void Housekeeping()
    {
        NPC.timeLeft = 600;
        if (Main.netMode == NetmodeID.Server && NPC.ai[3]++ % 5 == 0) NPC.netUpdate = true;
    }
}
