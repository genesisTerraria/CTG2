using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Items
{
    /// <summary>
    /// The Paladin's weapon. Left click: a spear thrust that can be charged for up to 0.4 seconds (22 to 32 damage).
    /// Right click: after every third spear hit, one heavy overhead "judgment" hammer swing (36 damage, and each player it hits takes 2 seconds off Avalon's cooldown).
    /// The spear and hammer each have their own cooldown, so they can be chained. The swings themselves are the two projectiles below.
    /// </summary>
    public class Verdict : ModItem
    {
        public const int SpearBaseDamage = 24;
        public const float SpearFullChargeDamage = 32f;
        public const float HammerDamage = 36f;
        public const int HammerAvalonCooldownCut = 2 * 60;   // ticks off Avalon's cooldown per player hit

        public override string Texture => "Terraria/Images/Item_3836"; // the spear's icon

        private static readonly Color Glow = new Color(255, 232, 140, 0);

        public override void SetDefaults()
        {
            Item.width = 44;
            Item.height = 44;
            Item.damage = SpearBaseDamage;
            Item.DamageType = DamageClass.Melee;
            Item.knockBack = 4f;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = 1;
            Item.useAnimation = 1;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.channel = true;
            Item.autoReuse = true;
            Item.shootSpeed = 1f;
            Item.shoot = ModContent.ProjectileType<VerdictSpear>();
            Item.rare = ItemRarityID.Yellow;
            Item.UseSound = null;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            var verdict = player.GetModPlayer<VerdictPlayer>();
            if (verdict.SwingOut) return false;

            // The hammer needs three spear hits stored up, and has its own cooldown apart from the spear's.
            if (player.altFunctionUse == 2) return verdict.HammerReady && !verdict.HammerOnCooldown;

            return !verdict.SpearOnCooldown;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            var verdict = player.GetModPlayer<VerdictPlayer>();
            Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(new Vector2(player.direction, 0f));

            if (player.altFunctionUse == 2 && verdict.HammerReady)
            {
                verdict.SpendHammer();
                Projectile.NewProjectile(source, player.MountedCenter, aim,
                    ModContent.ProjectileType<VerdictHammer>(), (int)Math.Round(damage * HammerDamage / SpearBaseDamage), knockback, player.whoAmI);
            }
            else
            {
                Projectile.NewProjectile(source, player.MountedCenter, aim,
                    ModContent.ProjectileType<VerdictSpear>(), damage, knockback, player.whoAmI);
            }

            return false;
        }

        // The icon glows gold while the hammer is ready.
        public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
        {
            if (!Main.LocalPlayer.GetModPlayer<VerdictPlayer>().HammerReady) return;

            Texture2D texture = TextureAssets.Item[Item.type].Value;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 4f);
            for (int i = 0; i < 3; i++)
                spriteBatch.Draw(texture, position, frame, Glow * (0.4f - 0.1f * i + 0.15f * pulse), 0f, origin, scale * (1f + 0.025f * (i + 1)), SpriteEffects.None, 0f);
        }
    }

    /// <summary>Spear hit count, the hammer, and the cooldown the two swings share. The owner's client is the authority for all of it.</summary>
    public class VerdictPlayer : ModPlayer
    {
        public const int HitsForHammer = 3;
        public const int SpearCooldownTicks = 30;
        public const int HammerCooldownTicks = 30;

        public int Hits;
        private int m_SpearCooldown;
        private int m_HammerCooldown;

        public bool HammerReady => Hits >= HitsForHammer;
        public float HitProgress => Math.Min(Hits, HitsForHammer) / (float)HitsForHammer;

        public bool SpearOnCooldown => m_SpearCooldown > 0;
        public bool HammerOnCooldown => m_HammerCooldown > 0;

        /// <summary>True while either swing is still out (the two never overlap, but each has its own cooldown afterwards).</summary>
        public bool SwingOut
            => Player.ownedProjectileCounts[ModContent.ProjectileType<VerdictSpear>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<VerdictHammer>()] > 0;

        public bool HasItem()
        {
            int type = ModContent.ItemType<Verdict>();
            foreach (Item item in Player.inventory)
                if (item.type == type) return true;
            return false;
        }

        public void AddHit()
        {
            if (Hits >= HitsForHammer) return;

            Hits++;
            if (Hits == HitsForHammer)
                // A rising swell, nothing like the shield's block chime.
                SoundEngine.PlaySound(SoundID.DD2_DefenseTowerSpawn.WithPitchOffset(0.1f).WithVolumeScale(Main.soundVolume * 1.1f), Player.Center);
        }

        public void SpendHammer() => Hits = Math.Max(0, Hits - HitsForHammer);

        public void StartSpearCooldown() => m_SpearCooldown = SpearCooldownTicks;

        public void StartHammerCooldown() => m_HammerCooldown = HammerCooldownTicks;

        private int m_LastMatchStage = -1;

        public override void PostUpdate()
        {
            // A new match stage (class selection, the match, the lobby again) starts the hammer's charge from nothing.
            if (Player.whoAmI == Main.myPlayer)
            {
                int stage = global::CTG2.Content.ClientSide.GameInfo.matchStage;
                if (stage != m_LastMatchStage)
                {
                    if (m_LastMatchStage != -1) Reset();
                    m_LastMatchStage = stage;
                }
            }

            if (m_SpearCooldown > 0) m_SpearCooldown--;
            if (m_HammerCooldown > 0) m_HammerCooldown--;
        }

        public override void OnRespawn() => Reset();

        public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource) => Reset();

        public void Reset()
        {
            Hits = 0;
            m_SpearCooldown = 0;
            m_HammerCooldown = 0;
        }
    }

    /// <summary>Shared behaviour for the two held swings: stays on the player, draws an item sprite from the grip.</summary>
    public abstract class VerdictSwing : ModProjectile
    {
        protected Player Owner => Main.player[Projectile.owner];

        public override void SetDefaults()
        {
            Projectile.width = 24;
            Projectile.height = 24;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;   // each target is hit once per swing
            Projectile.timeLeft = 600;
            Projectile.netImportant = true;
        }

        public override bool? CanCutTiles() => false;

        /// <summary>Switching to another item (or losing Verdict) cancels the swing, so it can never be left half-charged and out of sync.</summary>
        public override bool PreAI()
        {
            if (Projectile.owner == Main.myPlayer && Owner.HeldItem.type != ModContent.ItemType<Verdict>())
            {
                Projectile.Kill();
                return false;
            }

            return true;
        }

        /// <summary>
        /// How far a swing can reach from <paramref name="origin"/> along <paramref name="direction"/> before it runs into a solid block
        /// (at most <paramref name="max"/>). Swings are clipped to this, so they cannot hit through walls but are never blocked by terrain
        /// that is not actually in the way, however tight the tunnel.
        /// </summary>
        protected static float ClearDistance(Vector2 origin, Vector2 direction, float max)
        {
            const float step = 6f;
            for (float distance = step; distance <= max; distance += step)
            {
                Vector2 point = origin + direction * distance;
                if (Collision.SolidCollision(point - new Vector2(2f, 2f), 4, 4))
                    return distance - step;
            }

            return max;
        }

        /// <summary>Keeps the owner holding the swing so the arm and facing follow it.</summary>
        protected void Hold(float rotation, int holdTicks = 2, Player.CompositeArmStretchAmount frontArm = Player.CompositeArmStretchAmount.Full)
        {
            Player player = Owner;
            Projectile.Center = player.MountedCenter;
            player.heldProj = Projectile.whoAmI;
            player.itemTime = holdTicks;
            player.itemAnimation = holdTicks;
            player.itemRotation = MathHelper.WrapAngle(rotation - (player.direction < 0 ? MathHelper.Pi : 0f));

            // Both hands on the weapon, reaching along it (the arms are reset every tick, so this is set every tick).
            // A composite arm's rotation is the world angle it points along, minus a quarter turn, whichever way the player faces.
            player.SetCompositeArmFront(true, frontArm, rotation - MathHelper.PiOver2);
            player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, rotation - MathHelper.PiOver2);
        }

        /// <summary>Where the front hand is, for lining the weapon up with it.</summary>
        protected Vector2 FrontHand(float rotation, Player.CompositeArmStretchAmount frontArm = Player.CompositeArmStretchAmount.Full)
            => Owner.GetFrontHandPosition(frontArm, rotation - MathHelper.PiOver2);

        public override void OnKill(int timeLeft)
        {
            if (Projectile.owner == Main.myPlayer)
                StartCooldown(Owner.GetModPlayer<VerdictPlayer>());
        }

        /// <summary>Starts this swing's own cooldown (the spear and hammer each have one).</summary>
        protected abstract void StartCooldown(VerdictPlayer verdict);

        /// <summary>Draws an item sprite so its handle sits at <paramref name="grip"/> and its tip points along <paramref name="angle"/>.</summary>
        protected void DrawSprite(int itemType, Vector2 grip, float angle, bool flip, float scale, Color color)
        {
            Main.instance.LoadItem(itemType);
            Texture2D texture = TextureAssets.Item[itemType].Value;

            // Item art points up and to the right; turn it so the tip leads along the angle.
            float rotation = flip ? angle + MathHelper.ToRadians(135f) : angle + MathHelper.PiOver4;
            Vector2 origin = flip ? new Vector2(texture.Width, texture.Height) : new Vector2(0f, texture.Height);

            Main.EntitySpriteDraw(texture, grip - Main.screenPosition, null, color, rotation, origin, scale,
                flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }
    }

    /// <summary>The spear thrust. Hold to pull back (up to 0.4 seconds), release to thrust; the thrust's damage grows with the charge.</summary>
    public class VerdictSpear : VerdictSwing
    {
        private const int MaxCharge = 24;   // 0.4 seconds
        private const int ThrustTicks = 14;
        private const float HitLength = 84f;      // the sharp end that can hurt
        private const float SpriteScale = 1.45f;  // the icon art's size (its original thickness)
        private const float RestTip = 100f;        // distance of the tip from the player at rest
        private const float PulledBackTip = 78f;
        private const float ThrustTip = 166f;   // 1.5 tiles further than before (142)

        // ai[0] = charge ticks, ai[1] = 0 charging / 1 thrusting, ai[2] = ticks into the thrust
        private ref float Charge => ref Projectile.ai[0];
        private ref float State => ref Projectile.ai[1];
        private ref float ThrustTimer => ref Projectile.ai[2];

        public override string Texture => "Terraria/Images/Item_3836";

        protected override void StartCooldown(VerdictPlayer verdict) => verdict.StartSpearCooldown();

        private float m_BaseDamage;

        public override void AI()
        {
            Player player = Owner;
            if (!player.active || player.dead)
            {
                Projectile.Kill();
                return;
            }

            if (m_BaseDamage == 0f) m_BaseDamage = Projectile.damage;

            if (Projectile.owner == Main.myPlayer)
            {
                if (State == 0f)
                {
                    Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Projectile.velocity);
                    Projectile.velocity = aim;

                    if (player.channel && Charge < MaxCharge)
                    {
                        Charge++;
                        if (Projectile.timeLeft % 3 == 0) Projectile.netUpdate = true;
                    }

                    // Let go, or the 0.4 seconds are up: either way the thrust goes out on its own.
                    if (!player.channel || Charge >= MaxCharge)
                    {
                        // Released: thrust. 22 damage with no charge, 32 with a full 0.4 seconds.
                        float fraction = Charge / MaxCharge;
                        float damage = MathHelper.Lerp(Verdict.SpearBaseDamage, Verdict.SpearFullChargeDamage, fraction);
                        Projectile.damage = (int)Math.Round(m_BaseDamage * damage / Verdict.SpearBaseDamage);
                        State = 1f;
                        ThrustTimer = 0f;
                        Projectile.netUpdate = true;
                        // A sharp staff whoosh, deeper and heavier with more charge.
                        SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing.WithPitchOffset(0.35f - 0.6f * fraction).WithVolumeScale(Main.soundVolume * 1.3f), player.Center);
                    }
                }
            }

            if (State == 1f)
            {
                ThrustTimer++;
                if (ThrustTimer >= ThrustTicks && Projectile.owner == Main.myPlayer)
                {
                    Projectile.Kill();
                    return;
                }
            }

            player.direction = Projectile.velocity.X >= 0f ? 1 : -1;
            Hold(Projectile.velocity.ToRotation(), 1, SpearFrontArm());   // 1 so the item can be switched the moment the thrust ends
        }

        // The front arm draws in as the spear is pulled back.
        private Player.CompositeArmStretchAmount SpearFrontArm()
            => State == 0f && Charge >= MaxCharge / 2f ? Player.CompositeArmStretchAmount.ThreeQuarters : Player.CompositeArmStretchAmount.Full;

        /// <summary>How far the spear's tip is from the player's center, in pixels.</summary>
        private float TipDistance()
        {
            if (State == 0f)
                return MathHelper.Lerp(RestTip, PulledBackTip, Charge / MaxCharge);

            float t = Math.Clamp(ThrustTimer / ThrustTicks, 0f, 1f);
            return MathHelper.Lerp(PulledBackTip, ThrustTip, (float)Math.Sin(t * MathHelper.Pi));
        }

        private Vector2 Tip => Owner.MountedCenter + Projectile.velocity * TipDistance();

        public override bool? CanHitNPC(NPC target) => State == 1f && ThrustTimer >= 2f ? null : false;

        public override bool CanHitPlayer(Player target) => State == 1f && ThrustTimer >= 2f;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (State != 1f) return false;

            // The sharp end, clipped where the spear meets a solid block.
            Vector2 aim = Projectile.velocity;
            float tipDistance = TipDistance();
            float endDistance = Math.Min(tipDistance, ClearDistance(Owner.MountedCenter, aim, tipDistance));
            float startDistance = Math.Min(Math.Max(0f, tipDistance - HitLength), endDistance);

            Vector2 start = Owner.MountedCenter + aim * startDistance;
            Vector2 end = Owner.MountedCenter + aim * endDistance;
            float point = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 28f, ref point);
        }

        // Hits on players are counted by PaladinAbilityPlayer.OnHurt (a player-versus-player projectile never calls OnHitPlayer).
        // Only counts in test mode (/testmode), so the hammer can be tried without other players.
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Projectile.owner == Main.myPlayer && global::CTG2.Content.Commands.TestMode.Enabled)
                Owner.GetModPlayer<VerdictPlayer>().AddHit();
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // The icon art keeps its original thickness; a plain wooden shaft fills the gap back to the player so the
            // spear stays connected to the body however far it is thrust.
            Main.instance.LoadItem(3836);
            Texture2D art = TextureAssets.Item[3836].Value;
            float artLength = SpriteScale * (float)Math.Sqrt(art.Width * art.Width + art.Height * art.Height);

            Vector2 aim = Projectile.velocity;
            float angle = aim.ToRotation();

            // The whole spear is drawn along a line through the front hand, so the hand is gripping it at every point of the thrust.
            Vector2 hand = FrontHand(angle, SpearFrontArm());
            Vector2 lineShift = hand - (Owner.MountedCenter + aim * Vector2.Dot(hand - Owner.MountedCenter, aim));
            Vector2 grip = Tip + lineShift - aim * artLength;
            Color light = Lighting.GetColor((int)(Tip.X / 16f), (int)(Tip.Y / 16f));

            Vector2 shaftStart = hand - aim * 6f;
            float shaftLength = Vector2.Dot(grip + aim * 4f - shaftStart, aim);
            if (shaftLength > 0f)
            {
                Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, shaftStart - Main.screenPosition, new Rectangle(0, 0, 1, 1),
                    new Color(110, 85, 60).MultiplyRGBA(light), angle, new Vector2(0f, 0.5f), new Vector2(shaftLength, 3f), SpriteEffects.None, 0);
            }

            DrawSprite(3836, grip, angle, false, SpriteScale, light);
            // Gold glow while the hammer is ready, and a faint brightening as the charge fills.
            var verdict = Owner.GetModPlayer<VerdictPlayer>();
            float glow = verdict.HammerReady ? 0.45f : 0f;
            if (State == 0f) glow = Math.Max(glow, 0.35f * Charge / MaxCharge);
            if (glow > 0f)
                DrawSprite(3836, grip, angle, false, SpriteScale * 1.05f, new Color(255, 232, 140, 0) * glow);

            return false;
        }
    }

    /// <summary>The heavy overhead hammer swing: raised behind the head, then brought down in front.</summary>
    public class VerdictHammer : VerdictSwing
    {
        private const int WindUpTicks = 10;
        private const int SwingTicks = 14;
        private const float HammerLength = 112f;
        private const float SpriteScale = 2.2f;
        private static readonly float StartAngle = MathHelper.ToRadians(-165f);  // up and behind (facing right)
        private static readonly float EndAngle = MathHelper.ToRadians(35f);      // down and in front

        // ai[0] = ticks since the swing began, ai[1] = side it swings toward (1 right, -1 left)
        private ref float Timer => ref Projectile.ai[0];
        private ref float Side => ref Projectile.ai[1];

        public override string Texture => "Terraria/Images/Item_" + ItemID.PaladinsHammer;

        protected override void StartCooldown(VerdictPlayer verdict) => verdict.StartHammerCooldown();

        public override void AI()
        {
            Player player = Owner;
            if (!player.active || player.dead)
            {
                Projectile.Kill();
                return;
            }

            if (Side == 0f)
            {
                // First tick: face whichever way the cursor is.
                if (Projectile.owner != Main.myPlayer) { Hold(CurrentAngle()); return; }

                Side = Projectile.velocity.X >= 0f ? 1f : -1f;
                Projectile.netUpdate = true;
                SoundEngine.PlaySound(SoundID.Item71.WithPitchOffset(-0.5f), player.Center);
            }

            Timer++;

            if (Timer == WindUpTicks + SwingTicks / 2 && Projectile.owner == Main.myPlayer)
                SoundEngine.PlaySound(SoundID.Item1.WithPitchOffset(-0.6f).WithVolumeScale(1.4f), player.Center);

            if (Timer >= WindUpTicks + SwingTicks + 4 && Projectile.owner == Main.myPlayer)
            {
                Projectile.Kill();
                return;
            }

            player.direction = Side >= 0f ? 1 : -1;
            Hold(CurrentAngle());

            // Impact flash at the bottom of the swing.
            if (Timer == WindUpTicks + SwingTicks - 2 && !Main.dedServ)
            {
                Vector2 tip = Owner.MountedCenter + CurrentAngle().ToRotationVector2() * HammerLength;
                for (int i = 0; i < 12; i++)
                {
                    Dust dust = Dust.NewDustPerfect(tip, DustID.WhiteTorch, Main.rand.NextVector2Circular(3.5f, 3.5f), 0, Color.White, 1.5f);
                    dust.noGravity = true;
                }
            }
        }

        private bool Striking => Timer >= WindUpTicks && Timer <= WindUpTicks + SwingTicks;

        /// <summary>The direction the hammer points: eases up and back during the wind-up, then accelerates through the swing.</summary>
        private float CurrentAngle()
        {
            float start = StartAngle;
            float resting = MathHelper.ToRadians(-110f);   // where it begins before the wind-up lifts it
            float angle;

            if (Timer < WindUpTicks)
            {
                float t = Timer / WindUpTicks;
                angle = MathHelper.Lerp(resting, start, 1f - (1f - t) * (1f - t));
            }
            else
            {
                float t = Math.Clamp((Timer - WindUpTicks) / SwingTicks, 0f, 1f);
                angle = MathHelper.Lerp(start, EndAngle, t * t);
            }

            // Angles above are for the right side; mirror them across the vertical axis for the left.
            return Side >= 0f ? angle : MathHelper.Pi - angle;
        }

        public override bool? CanHitNPC(NPC target) => Striking ? null : false;

        public override bool CanHitPlayer(Player target) => Striking;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!Striking) return false;

            Vector2 start = Owner.MountedCenter;
            Vector2 direction = CurrentAngle().ToRotationVector2();
            Vector2 end = start + direction * ClearDistance(start, direction, HammerLength);
            float point = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 46f, ref point);
        }

        // Player hits are handled by PaladinAbilityPlayer.OnHurt; in test mode a mob hit restores the shield too.
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Projectile.owner == Main.myPlayer && global::CTG2.Content.Commands.TestMode.Enabled)
                ApplyHitEffect(target.Center);
        }

        /// <summary>On-hit effect: Avalon's cooldown shrinks by 2 seconds (the owner's client only).</summary>
        public static void ApplyHitEffect(Vector2 position)
        {
            // Stops at 1 (not 0) so the ability-ready sound still plays when the cut finishes the cooldown.
            var abilities = Main.LocalPlayer.GetModPlayer<global::CTG2.Content.Abilities>();
            if (abilities.cooldown2 > 1)
                abilities.cooldown2 = Math.Max(1, abilities.cooldown2 - Verdict.HammerAvalonCooldownCut);

            for (int i = 0; i < 14; i++)
            {
                Dust dust = Dust.NewDustPerfect(position + Main.rand.NextVector2Circular(12f, 12f), DustID.GoldFlame, Main.rand.NextVector2Circular(4f, 4f), 0, default, 1.5f);
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float angle = CurrentAngle();
            bool flip = Side < 0f;
            Vector2 grip = FrontHand(angle);
            Color color = Lighting.GetColor((int)(grip.X / 16f), (int)(grip.Y / 16f));

            DrawSprite(ItemID.PaladinsHammer, grip, angle, flip, SpriteScale, color);

            // Gold glow, strongest while it comes down.
            float glow = Striking ? 0.7f : 0.3f;
            DrawSprite(ItemID.PaladinsHammer, grip, angle, flip, SpriteScale * 1.06f, new Color(255, 225, 120, 0) * glow);

            return false;
        }
    }
}
