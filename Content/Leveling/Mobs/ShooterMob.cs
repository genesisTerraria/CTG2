using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace CTG2.Content.Leveling.Mobs;

/// <summary>Hovers at range from the nearest player, strafing, and fires a bolt at them every 1.5 seconds.</summary>
public class ShooterMob : BetaMob
{
    protected override int PlaceholderNpc => NPCID.Harpy;
    protected override int Frames => 6;
    protected override int HitboxWidth => 40;
    protected override int HitboxHeight => 34;

    const int FireTicks = 90;
    const float PreferredRange = 260f;
    const int BoltDamage = 40;
    const float BoltSpeed = 9f;

    public override void AI()
    {
        Housekeeping();
        if (!Authority) return;

        Player target = FindTarget(700f);
        if (target == null)
        {
            // No one around: drift slowly, stay home.
            NPC.velocity *= 0.97f;
            if (NPC.ai[0]++ % 120 == 0) NPC.velocity += Main.rand.NextVector2Circular(1.5f, 1f);
            KeepHome();
            return;
        }

        Vector2 toTarget = target.Center - NPC.Center;
        float distance = toTarget.Length();
        Vector2 direction = toTarget / Math.Max(distance, 1f);
        Vector2 strafe = new(-direction.Y, direction.X);
        float side = (float)Math.Sin(Main.GameUpdateCount * 0.02f + NPC.whoAmI);

        Vector2 wanted = strafe * side * 2.5f + direction * MathHelper.Clamp((distance - PreferredRange) / 60f, -3f, 3f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, wanted, 0.05f);
        Face(toTarget.X);
        KeepHome();

        NPC.ai[1]++;
        if (NPC.ai[1] >= FireTicks && Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1))
        {
            NPC.ai[1] = 0;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, direction * BoltSpeed, ProjectileID.DeathLaser, BoltDamage, 0f, Main.myPlayer);
        }
    }
}
