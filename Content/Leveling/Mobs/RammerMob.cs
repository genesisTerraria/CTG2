using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace CTG2.Content.Leveling.Mobs;

/// <summary>
/// Waits for a player, winds up (shaking, 0.75 s), charges straight along the locked direction (it does not steer), and then lies stuck for 1.5 s,
/// when it is an easy target. Only hurts while charging.
/// </summary>
public class RammerMob : BetaMob
{
    protected override int PlaceholderNpc => NPCID.DemonEye;
    protected override int Frames => 6;
    protected override int HitboxWidth => 30;
    protected override int HitboxHeight => 32;

    enum State { Idle = 0, Windup = 1, Charge = 2, Stuck = 3 }

    const int WindupTicks = 45;
    const int ChargeTicks = 50;
    const int StuckTicks = 90;
    const float ChargeSpeed = 15f;
    const int RamDamage = 60;

    State Mode { get => (State)(int)NPC.ai[0]; set => NPC.ai[0] = (int)value; }
    ref float Timer => ref NPC.ai[1];

    public override void AI()
    {
        Housekeeping();
        if (!Authority) return;

        NPC.damage = Mode == State.Charge ? RamDamage : 0;

        switch (Mode)
        {
            case State.Idle:
            {
                Player target = FindTarget(600f);
                if (target == null)
                {
                    NPC.velocity *= 0.97f;
                    if (Timer++ % 120 == 0) NPC.velocity += Main.rand.NextVector2Circular(1.5f, 1f);
                    KeepHome();
                    break;
                }

                // Hover toward the target until close, then wind up.
                Vector2 toTarget = target.Center - NPC.Center;
                NPC.velocity = Vector2.Lerp(NPC.velocity, Vector2.Normalize(toTarget) * 3f, 0.05f);
                Face(toTarget.X);
                KeepHome();
                if (toTarget.Length() < 380f)
                {
                    Mode = State.Windup;
                    Timer = 0;
                    NPC.localAI[0] = toTarget.ToRotation();
                    NPC.netUpdate = true;
                }
                break;
            }
            case State.Windup:
            {
                // Hold still and shake; keep tracking the target's direction until the charge starts.
                NPC.velocity *= 0.8f;
                NPC.position.X += Main.rand.NextFloat(-1.5f, 1.5f);
                Player target = FindTarget(800f);
                if (target != null)
                {
                    NPC.localAI[0] = (target.Center - NPC.Center).ToRotation();
                    Face(target.Center.X - NPC.Center.X);
                }

                if (++Timer >= WindupTicks)
                {
                    Mode = State.Charge;
                    Timer = 0;
                    NPC.velocity = NPC.localAI[0].ToRotationVector2() * ChargeSpeed;
                    NPC.netUpdate = true;
                }
                break;
            }
            case State.Charge:
            {
                // Straight line at a fixed speed; a wall ends the charge early.
                Vector2 direction = NPC.localAI[0].ToRotationVector2();
                NPC.velocity = direction * ChargeSpeed;
                Face(direction.X);

                bool hitWall = NPC.collideX || NPC.collideY;
                if (hitWall || ++Timer >= ChargeTicks)
                {
                    Mode = State.Stuck;
                    Timer = 0;
                    NPC.velocity = Vector2.Zero;
                    NPC.netUpdate = true;
                }
                break;
            }
            case State.Stuck:
            {
                NPC.velocity *= 0.8f;
                if (++Timer >= StuckTicks)
                {
                    Mode = State.Idle;
                    Timer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }
        }
    }

    // Charging is the only time it hurts.
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Mode == State.Charge;
}
