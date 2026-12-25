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
    /// The Clown's weapon. Left click throws the chakram (the Thorn Chakram projectile, drawn as a Light Disc); right click
    /// lobs a Glitter Bomb, which the chakram can then knock flying. Switching between the two is quicker than repeating one.
    /// </summary>
    // Added by hand in CTG2.Load, so it takes the last ID and shifts no other item.
    [Autoload(false)]
    public class CarnivalTrinkets : ModItem
    {
        private const int ChakramDelay = 55;    // ticks before the chakram again
        private const int SwitchDelay = 25;     // ticks before the other click
        private uint nextChakram;               // the game tick the chakram is ready again; the bomb's wait is the player's
        private const int BombDamage = 38;
        private const float BombThrowSpeed = 7f;

        public override void SetDefaults()
        {
            Item.width = 40;
            Item.height = 40;
            Item.rare = ItemRarityID.LightRed;
            Item.damage = 35;
            Item.DamageType = DamageClass.Magic;
            Item.knockBack = 3.25f;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = SwitchDelay;
            Item.useAnimation = SwitchDelay;
            Item.autoReuse = true;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            // Not the chakram: the game bars an item that shoots a boomerang from being used at all while one is out, which
            // would bar the bomb too. Shoot throws the chakram itself.
            Item.shoot = ModContent.ProjectileType<GlitterBomb>();
            Item.shootSpeed = 11f;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            if (player.altFunctionUse != 2)
                return Main.GameUpdateCount >= nextChakram && player.ownedProjectileCounts[ProjectileID.ThornChakram] == 0;

            return player.GetModPlayer<CarnivalTrinketsPlayer>().BombTicksLeft <= 0 && player.ownedProjectileCounts[ModContent.ProjectileType<GlitterBomb>()] == 0;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse != 2)
            {
                nextChakram = Main.GameUpdateCount + ChakramDelay;
                Projectile.NewProjectile(source, position, velocity, ProjectileID.ThornChakram, damage, knockback, player.whoAmI);
                return false;
            }

            player.GetModPlayer<CarnivalTrinketsPlayer>().StartBombCooldown();

            int bombDamage = (int)player.GetTotalDamage(Item.DamageType).ApplyTo(BombDamage);
            Projectile.NewProjectile(source, position, velocity.SafeNormalize(Vector2.UnitX) * BombThrowSpeed,
                ModContent.ProjectileType<GlitterBomb>(), bombDamage, knockback, player.whoAmI);
            return false;
        }
    }

    /// <summary>The wait between Glitter Bombs, shown with the ability icons and under the player.</summary>
    public class CarnivalTrinketsPlayer : ModPlayer
    {
        private const int BombCooldown = 5 * 60;
        private int bombCooldownLength = BombCooldown;

        public int BombTicksLeft { get; private set; }
        public float BombCharge => 1f - BombTicksLeft / (float)bombCooldownLength;

        public void StartBombCooldown()
        {
            // As the abilities do: a second in test mode.
            bombCooldownLength = global::CTG2.Content.Commands.TestMode.Enabled ? 60 : BombCooldown;
            BombTicksLeft = bombCooldownLength;
        }

        public override void PostUpdate() => Recharge();

        public override void UpdateDead() => Recharge();

        private void Recharge()
        {
            if (BombTicksLeft > 0 && --BombTicksLeft == 0 && Player.whoAmI == Main.myPlayer)
                SoundEngine.PlaySound(SoundID.MaxMana);
        }
    }

    /// <summary>
    /// The Glitter Bomb. It is lobbed a short way, sticks where it lands, and goes off after two seconds or when an enemy
    /// touches it. Its owner's chakram knocks it flying once, leaving it at most one second. It breaks no tiles.
    /// </summary>
    [Autoload(false)]
    public class GlitterBomb : ModProjectile
    {
        private const int Flying = 0, Stuck = 1, Launched = 2, Exploding = 3;
        private const int FuseTicks = 120;
        private const int HitFuseTicks = 60;     // once knocked flying it has at most this long left
        private const float Bounce = 0.15f;      // how much of its speed it keeps off a wall or ceiling
        private const int ArmTicks = 8;          // so a chakram coming back to the hand does not set it off as it leaves
        private const int WarnTicks = 45;        // the last part of the fuse, when it blinks
        private const int DropTicks = 5;         // how long a throw flies flat before it starts to fall
        private const float ThrownGravity = 0.45f, LaunchedGravity = 0.2f;
        private const float LaunchSpeed = 13f;
        private const float MinLift = 0.1f;      // the least upward part of its heading when knocked off the ground
        private const int BlastPadding = 37;     // added to each side of the bomb for the blast

        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.HappyBomb;

        private int State
        {
            get => (int)Projectile.ai[0];
            set => Projectile.ai[0] = value;
        }

        public override void SetDefaults()
        {
            // A quarter bigger than the clown enemy's bomb, which it borrows the sprite of. The game multiplies the size by
            // the scale after this, so the size here is the unscaled one.
            Projectile.width = 22;
            Projectile.height = 22;
            Projectile.scale = 1.25f;
            Projectile.friendly = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 600;
            Projectile.netImportant = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override void AI()
        {
            if (State == Exploding)
            {
                Projectile.velocity = Vector2.Zero;
                Projectile.tileCollide = false;
                if (Projectile.localAI[0] == 0f)
                {
                    Projectile.localAI[0] = 1f;
                    Projectile.timeLeft = 4;
                    BlastEffects();
                }
                return;
            }

            // Played by the bomb rather than the throw, which only the thrower's game runs.
            if (Projectile.localAI[2] == 0f)
            {
                Projectile.localAI[2] = 1f;
                if (Projectile.ai[1] == 0f)
                    SoundEngine.PlaySound(SoundID.Item1, Projectile.Center);
            }

            // ai[1] is the fuse, ai[2] counts the times the chakram has bounced off it (the first knocks it flying).
            Projectile.ai[1]++;
            if (Projectile.ai[2] > Projectile.localAI[1])
            {
                Projectile.localAI[1] = Projectile.ai[2];
                SoundEngine.PlaySound(SoundID.Dig, Projectile.Center);    // what the chakram sounds like off a block
                CarnivalChakram.BounceSparks(Projectile, Projectile.velocity);
            }

            // A box that starts a move inside a block is not stopped by it, so it is put back outside first.
            Unbury();

            if (State == Stuck)
            {
                Projectile.velocity = Vector2.Zero;
                // What it was resting on is gone.
                if (!Collision.SolidCollision(Projectile.position + new Vector2(0f, 2f), Projectile.width, Projectile.height, true))
                    State = Flying;
            }
            else
            {
                if (State == Launched || Projectile.ai[1] > DropTicks)
                    Projectile.velocity.Y = MathHelper.Min(Projectile.velocity.Y + (State == Launched ? LaunchedGravity : ThrownGravity), 16f);
                Projectile.rotation += Projectile.velocity.X * 0.06f;
            }

            if (Projectile.owner != Main.myPlayer)
                return;

            if (Projectile.ai[1] > ArmTicks || Projectile.ai[2] > 0f)
                MeetChakram();

            if (Projectile.ai[1] >= FuseTicks || TouchingEnemy())
            {
                State = Exploding;
                Projectile.netUpdate = true;
            }
        }

        // Sent somewhere by the mirror: it travels as a knocked bomb does, falling less than a lobbed one.
        internal void SendFlying() => State = Launched;

        // Moves the bomb the shortest way out of any block it has ended up inside: up first, then to either side.
        private void Unbury()
        {
            if (!Buried(Projectile.position))
                return;

            for (int distance = 1; distance <= 24; distance++)
            {
                foreach (Vector2 way in new[] { -Vector2.UnitY, -Vector2.UnitX, Vector2.UnitX, Vector2.UnitY })
                {
                    if (Buried(Projectile.position + way * distance))
                        continue;

                    Projectile.position += way * distance;
                    return;
                }
            }
        }

        // Whether the box overlaps a block. Slopes and platforms are left to the game's own collision, which rests the
        // bomb on their surface even though that is inside their tile.
        private bool Buried(Vector2 position)
        {
            const float Touching = 0.5f;    // resting flush against a face is not inside it
            int left = (int)((position.X + Touching) / 16f), right = (int)((position.X + Projectile.width - Touching) / 16f);
            int top = (int)((position.Y + Touching) / 16f), bottom = (int)((position.Y + Projectile.height - Touching) / 16f);

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    if (!WorldGen.InWorld(x, y))
                        continue;

                    Tile tile = Main.tile[x, y];
                    if (!tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType] || tile.Slope != SlopeType.Solid)
                        continue;

                    if (!tile.IsHalfBlock || position.Y + Projectile.height - Touching > y * 16 + 8)
                        return true;
                }
            }

            return false;
        }

        // The chakram bounces off the bomb, knocking it flying the first time.
        private void MeetChakram()
        {
            foreach (Projectile chakram in Main.ActiveProjectiles)
            {
                if (chakram.type != ProjectileID.ThornChakram || chakram.owner != Projectile.owner || !chakram.Hitbox.Intersects(Projectile.Hitbox))
                    continue;

                bool outbound = chakram.ai[0] == 0f;
                bool launching = Projectile.ai[2] == 0f;
                // Already moving away, or on its way home past a spent bomb: bouncing again would trap it.
                if (Vector2.Dot(chakram.velocity, Projectile.Center - chakram.Center) <= 0f && !launching || !outbound && !launching)
                    continue;

                Vector2 incoming = chakram.velocity;
                if (launching)
                {
                    Vector2 heading = incoming.SafeNormalize(-Vector2.UnitY);
                    // Off the ground it always goes up: sent along or into the floor, it would stick again where it lay.
                    if (State == Stuck)
                        heading = new Vector2(heading.X, -System.Math.Max(System.Math.Abs(heading.Y), MinLift)).SafeNormalize(-Vector2.UnitY);
                    Projectile.velocity = heading * LaunchSpeed;
                    State = Launched;
                    Projectile.ai[1] = System.Math.Max(Projectile.ai[1], FuseTicks - HitFuseTicks);
                }

                Projectile.ai[2]++;
                Projectile.netUpdate = true;

                // As off an enemy: it turns back the way it came and heads home.
                chakram.velocity = -incoming;
                chakram.ai[0] = 1f;
                chakram.netUpdate = true;
                return;
            }
        }

        private bool TouchingEnemy()
        {
            Player owner = Main.player[Projectile.owner];
            foreach (Player other in Main.ActivePlayers)
            {
                if (other.whoAmI == owner.whoAmI || other.dead || other.ghost || !other.hostile || !owner.hostile)
                    continue;
                if ((other.team == 0 || other.team != owner.team) && other.Hitbox.Intersects(Projectile.Hitbox))
                    return true;
            }

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!npc.friendly && !npc.townNPC && !npc.dontTakeDamage && npc.Hitbox.Intersects(Projectile.Hitbox))
                    return true;
            }

            return false;
        }

        public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
        {
            fallThrough = false;
            return true;
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (oldVelocity.Y > 0f && Projectile.velocity.Y != oldVelocity.Y)
            {
                State = Stuck;
                // The velocity left after the collision is the last step down to the floor, and is applied after this.
                // The stuck state stops it from the next tick.
                Projectile.netUpdate = true;
                return false;
            }

            // Walls and ceilings only knock it back.
            if (Projectile.velocity.X != oldVelocity.X)
                Projectile.velocity.X = -oldVelocity.X * Bounce;
            if (Projectile.velocity.Y != oldVelocity.Y)
                Projectile.velocity.Y = -oldVelocity.Y * Bounce;
            return false;
        }

        // Only the blast hurts.
        public override bool? CanDamage() => State == Exploding ? null : false;

        public override bool CanHitPvp(Player target) => State == Exploding;

        public override void ModifyDamageHitbox(ref Rectangle hitbox)
        {
            if (State == Exploding)
                hitbox.Inflate(BlastPadding, BlastPadding);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (State == Exploding)
                return false;

            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Vector2 centre = Projectile.Center - Main.screenPosition;
            // The picture has a fuse above the ball. Turn and place it about the ball, or it rolls up off the floor.
            Vector2 origin = new Vector2(texture.Width / 2f, texture.Height - texture.Width / 2f);
            float left = FuseTicks - Projectile.ai[1];

            // About to go off: it swells and flashes solid red, then white, blinking faster to the end.
            int blink = left > 20f ? 7 : left > 8f ? 4 : 2;     // ticks on, then the same off
            bool warning = left <= WarnTicks;
            bool lit = warning && (int)(left / blink) % 2 == 0;
            float scale = Projectile.scale * (lit ? 1.18f : 1f);

            Main.EntitySpriteDraw(texture, centre, null, lit ? Color.Red : lightColor, Projectile.rotation, origin, scale, SpriteEffects.None);

            // Before that it only warms, glowing a little more as the fuse burns.
            float burnt = MathHelper.Clamp(Projectile.ai[1] / FuseTicks, 0f, 1f);
            Color glow = lit ? new Color(255, 255, 255, 0) : new Color(255, 190, 120, 0) * (warning ? 0f : burnt * 0.6f);
            for (int i = 0; i < (lit ? 2 : 1); i++)
                Main.EntitySpriteDraw(texture, centre, null, glow, Projectile.rotation, origin, scale, SpriteEffects.None);
            Lighting.AddLight(Projectile.Center, lit ? new Vector3(1.2f, 0.4f, 0.3f) : glow.ToVector3() * 0.8f);
            return false;
        }

        private void BlastEffects()
        {
            SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);
            Vector2 corner = Projectile.Center - new Vector2(16f);
            for (int i = 0; i < 20; i++)
            {
                Dust smoke = Dust.NewDustDirect(corner, 32, 32, DustID.Smoke, 0f, 0f, 100, default, 1.6f);
                smoke.velocity *= 1.6f;
            }
            for (int i = 0; i < 36; i++)
            {
                // Party colours: the five firework sparks sit next to each other in the dust sheet.
                Dust spark = Dust.NewDustPerfect(Projectile.Center, DustID.FireworkFountain_Red + i % 5, Main.rand.NextVector2Circular(6f, 6f));
                spark.noGravity = true;
            }
        }
    }

    /// <summary>
    /// Makes the Clown's chakram look like a Light Disc: sprite, glow, trail, light and bounce sparks, with no leaf dust.
    /// Its movement, hitbox and hits are still the Thorn Chakram's, except that it only bounces off blocks twice.
    /// </summary>
    public class CarnivalChakram : GlobalProjectile
    {
        private const int LeafDust = 40;
        private const int MaxBounces = 2;
        // Damage lost on reaching each bounce: 5 below a fresh throw after the first, 10 below after the second.
        private static readonly int[] BouncePenalty = { 0, 5, 10 };
        private const float DrawScale = 1.06f;    // makes the 32 pixel disc as big as the chakram's 34 pixel hitbox
        private int bounces;

        public override bool InstancePerEntity => true;

        public override bool AppliesToEntity(Projectile projectile, bool lateInstantiation) => projectile.type == ProjectileID.ThornChakram;

        public override void SetStaticDefaults()
        {
            // The trail is drawn from the projectile's past positions, which the chakram does not record by itself.
            ProjectileID.Sets.TrailCacheLength[ProjectileID.ThornChakram] = ProjectileID.Sets.TrailCacheLength[ProjectileID.LightDisc];
            ProjectileID.Sets.TrailingMode[ProjectileID.ThornChakram] = ProjectileID.Sets.TrailingMode[ProjectileID.LightDisc];
        }

        public override void PostAI(Projectile projectile)
        {
            if (Main.dedServ)
                return;

            Lighting.AddLight(projectile.Center, 0f, 0.2f, 0.4f);

            // Takes back the leaves the chakram's movement has just shed.
            Rectangle area = projectile.Hitbox;
            area.Inflate(8, 8);
            for (int i = 0; i < Main.maxDust; i++)
            {
                Dust dust = Main.dust[i];
                if (dust.active && dust.type == LeafDust && area.Contains(dust.position.ToPoint()))
                    dust.active = false;
            }
        }

        public override bool OnTileCollide(Projectile projectile, Vector2 oldVelocity)
        {
            BounceSparks(projectile, oldVelocity);
            if (++bounces <= MaxBounces)
            {
                // The thrower's game deals the damage, so it alone takes it off; the others are told.
                if (projectile.owner == Main.myPlayer)
                {
                    projectile.damage = System.Math.Max(1, projectile.damage - (BouncePenalty[bounces] - BouncePenalty[bounces - 1]));
                    projectile.netUpdate = true;
                }

                return true;
            }

            // Out of bounces: it turns for home, which it does through blocks.
            projectile.ai[0] = 1f;
            projectile.velocity = -oldVelocity;
            projectile.tileCollide = false;
            projectile.netUpdate = true;
            SoundEngine.PlaySound(SoundID.Dig, projectile.Center);
            return false;
        }

        public override void OnHitPlayer(Projectile projectile, Player target, Player.HurtInfo info) => BounceSparks(projectile, projectile.velocity);

        public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone) => BounceSparks(projectile, projectile.velocity);

        // The same sparks a Light Disc throws off what it bounces from.
        internal static void BounceSparks(Projectile projectile, Vector2 incoming)
        {
            Vector2 heading = incoming.SafeNormalize(Vector2.UnitX);
            for (int i = 0; i < 4; i++)
            {
                Vector2 velocity = -heading.RotatedBy(MathHelper.PiOver4 * Main.rand.NextFloatDirection()) * 8f * Main.rand.NextFloat();
                Dust spark = Dust.NewDustPerfect(projectile.Center + heading * 8f, DustID.SparkForLightDisc, velocity, 200, default, 1.6f);
                spark.color = Color.Lerp(new Color(219, 253, 0), Color.Cyan, Main.rand.NextFloat());
                Dust core = Dust.CloneDust(spark);
                core.color = Color.White;
                core.scale = 1f;
                core.alpha = 50;
            }
        }

        public override bool PreDraw(Projectile projectile, ref Color lightColor)
        {
            default(Terraria.Graphics.LightDiscDrawer).Draw(projectile);

            Main.instance.LoadProjectile(ProjectileID.LightDisc);
            Texture2D texture = TextureAssets.Projectile[ProjectileID.LightDisc].Value;
            Texture2D glow = TextureAssets.LightDisc.Value;
            Vector2 centre = projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(texture, centre, null, Color.White, projectile.rotation, texture.Size() / 2f, DrawScale, SpriteEffects.None);
            Main.EntitySpriteDraw(glow, centre, null, new Color(200, 200, 200, 0), projectile.rotation, glow.Size() / 2f, DrawScale, SpriteEffects.None);
            return false;
        }
    }
}
