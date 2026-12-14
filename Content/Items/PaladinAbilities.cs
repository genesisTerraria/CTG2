using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using CTG2.Content.Buffs;
using CTG2.Content.ClientSide;

namespace CTG2.Content.Items
{
    /// <summary>
    /// The Paladin's two abilities: ability 1, the shield bash dash, and ability 2, Avalon. It also owns the slow
    /// health regeneration both of them can grant (the dash returns damage taken during it, a scabbard returns half the hit that broke it).
    /// The owner's client is the authority for all of it.
    /// </summary>
    public class PaladinAbilityPlayer : ModPlayer
    {
        // Same speed and length as the Shield of Cthulhu's dash (14.5 for 15 ticks), but in any direction.
        // The Shield of Cthulhu's speed is 14.5; this is 30% slower, so it lasts longer (21 ticks) to cover the same ground.
        public const float DashSpeed = 14.5f * 0.7f;
        public const int DashTicks = 21;
        public const int BashDamage = 30;
        public const float BashShieldRestore = 15f;
        public const int RegenSeconds = 5;

        public const float AvalonSpeed = 14f;
        public const float AvalonMaxTravel = 38f * 16f;      // 38 blocks, straight through anything
        public const float AvalonHomingRange = 16f * 16f;    // 16 blocks
        public const int AvalonBuffTicks = 3 * 60;
        public const float AvalonMaxReturn = 0.75f;   // share of the breaking hit returned when it lands right after getting the buff
        public const float AvalonMinReturn = 0.25f;   // ...and right before the buff runs out

        private int m_DashTicksLeft;
        private Vector2 m_DashDirection;

        private float m_RegenPool;
        private float m_RegenPerTick;
        private float m_RegenAccumulated;
        private int m_RegenTimer;

        public bool Dashing => m_DashTicksLeft > 0;

        // Other players' dashes: the owner sends its velocity and position every dash tick (like the omni-directional dash accessory).
        private int m_RemoteDashTicks;
        private Vector2 m_RemoteVelocity;

        private void SendDash(bool active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) return;

            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.PaladinDash);
            packet.Write((byte)Player.whoAmI);
            packet.Write(active);
            packet.WriteVector2(Player.velocity);
            packet.WriteVector2(Player.position);
            packet.Send();
        }

        public void ApplyRemoteDash(bool active, Vector2 velocity, Vector2 position)
        {
            if (Player.whoAmI == Main.myPlayer) return;

            Player.velocity = velocity;
            // Close enough to keep moving on its own; far off (a late or dropped packet) snaps to where the owner is.
            if (Vector2.DistanceSquared(Player.position, position) > 24f * 24f)
                Player.position = position;

            m_RemoteVelocity = velocity;
            m_RemoteDashTicks = active ? 4 : 0;
        }

        // The Paladin has no mana at all, whatever the kit gives it (the Mana Regeneration Band, for one).
        public override void PostUpdateEquips()
        {
            if (Player.GetModPlayer<PlayerManager>().currentClass?.Name != "Paladin") return;

            Player.statManaMax2 = 0;
            Player.statMana = 0;
        }

        // ---- shield bash -----------------------------------------------------------------------------------------------------

        public void StartDash()
        {
            Vector2 aim = Main.MouseWorld - Player.Center;
            m_DashDirection = aim.SafeNormalize(new Vector2(Player.direction, 0f));
            m_DashTicksLeft = DashTicks;
            CancelItemUse();

            var shield = Player.GetModPlayer<PaladinShieldPlayer>();
            shield.Bashing = true;
            shield.AimAngle = m_DashDirection.ToRotation();

            // Dashing brings the shield down; the dash itself costs it nothing.
            shield.Lower();

            Projectile.NewProjectile(Player.GetSource_Misc("PaladinBash"), Player.Center, Vector2.Zero,
                ModContent.ProjectileType<PaladinBashHit>(), BashDamage, 0f, Player.whoAmI);

            SoundEngine.PlaySound(SoundID.Item92.WithPitchOffset(-0.1f), Player.Center);
            for (int i = 0; i < 14; i++)
            {
                Dust dust = Dust.NewDustPerfect(Player.Center, DustID.GoldFlame, -m_DashDirection * Main.rand.NextFloat(1f, 5f) + Main.rand.NextVector2Circular(1.5f, 1.5f), 0, default, 1.5f);
                dust.noGravity = true;
            }
        }

        // No item can be used while dashing.
        public override bool CanUseItem(Item item) => !Dashing;

        /// <summary>Cuts short anything the player was in the middle of using, as the dash starts.</summary>
        private void CancelItemUse()
        {
            Player.itemAnimation = 0;
            Player.itemTime = 0;
            Player.channel = false;

            int spear = ModContent.ProjectileType<VerdictSpear>();
            int hammer = ModContent.ProjectileType<VerdictHammer>();
            foreach (Projectile projectile in Main.projectile)
                if (projectile.active && projectile.owner == Player.whoAmI && (projectile.type == spear || projectile.type == hammer))
                    projectile.Kill();
        }

        /// <summary>Ends the dash early and stops all momentum.</summary>
        public void StopDash()
        {
            if (!Dashing) return;

            m_DashTicksLeft = 0;
            Player.velocity = Vector2.Zero;
            Player.GetModPlayer<PaladinShieldPlayer>().Bashing = false;
            EndBashHit();
            SendDash(false);
        }

        private void EndBashHit()
        {
            int type = ModContent.ProjectileType<PaladinBashHit>();
            foreach (Projectile projectile in Main.projectile)
                if (projectile.active && projectile.owner == Player.whoAmI && projectile.type == type)
                    projectile.Kill();
        }

        public override void PreUpdateMovement()
        {
            if (Player.whoAmI != Main.myPlayer)
            {
                // Someone else's dash: keep the last velocity they sent, with the afterimages, until the packets stop.
                if (m_RemoteDashTicks > 0)
                {
                    m_RemoteDashTicks--;
                    Player.velocity = m_RemoteVelocity;
                    Player.fallStart = (int)(Player.position.Y / 16f);
                    Player.armorEffectDrawShadow = true;
                }
                return;
            }

            if (!Dashing) return;

            Player.velocity = m_DashDirection * DashSpeed;
            Player.fallStart = (int)(Player.position.Y / 16f);   // no fall damage after a downward dash
            Player.armorEffectDrawShadow = true;
            Player.direction = m_DashDirection.X >= 0f ? 1 : -1;

            bool lastTick = --m_DashTicksLeft <= 0;
            if (lastTick)
            {
                Player.velocity *= 0.35f;
                Player.GetModPlayer<PaladinShieldPlayer>().Bashing = false;
                EndBashHit();
            }

            SendDash(!lastTick);
        }

        // ---- damage taken: regeneration -------------------------------------------------------------------------------------

        public override void OnHurt(Player.HurtInfo info)
        {
            CountHitFromLocalPaladin(info);

            if (Player.whoAmI != Main.myPlayer) return;

            // Hit during the dash: all of that damage comes back over 5 seconds.
            if (Dashing)
                AddRegen(info.Damage);

            // Hit while wearing the scabbard: part of the hit comes back over 5 seconds. The scabbard stays until it runs out.
            int avalon = ModContent.BuffType<WardOfAvalon>();
            int avalonIndex = Player.FindBuffIndex(avalon);
            if (avalonIndex >= 0)
            {
                // The sooner after getting it you are hit, the more comes back: 3/4 of the hit at first, down to 1/4 just before it expires.
                // (Every hit while it lasts returns its share; the buff is not used up.)
                float timeLeft = MathHelper.Clamp(Player.buffTime[avalonIndex] / (float)AvalonBuffTicks, 0f, 1f);
                float share = MathHelper.Lerp(AvalonMinReturn, AvalonMaxReturn, timeLeft);

                AddRegen(info.Damage * share);
                SoundEngine.PlaySound(SoundID.Item50.WithPitchOffset(0.3f), Player.Center);
            }
        }

        /// <summary>
        /// A player-versus-player projectile never calls its own OnHitPlayer, but the victim's Hurt runs on the attacker's client too.
        /// So the Paladin's player hits (spear count, hammer and shield bash effects) are read here, on the victim, when the source is the local player.
        /// </summary>
        private void CountHitFromLocalPaladin(Player.HurtInfo info)
        {
            if (Main.dedServ || Player.whoAmI == Main.myPlayer) return;

            PlayerDeathReason source = info.DamageSource;
            if (source.SourcePlayerIndex != Main.myPlayer) return;

            int type = source.SourceProjectileType;
            Player attacker = Main.LocalPlayer;

            if (type == ModContent.ProjectileType<VerdictSpear>())
            {
                attacker.GetModPlayer<VerdictPlayer>().AddHit();
            }
            else if (type == ModContent.ProjectileType<VerdictHammer>())
            {
                VerdictHammer.ApplyHitEffect(Player.Center);
            }
            else if (type == ModContent.ProjectileType<PaladinBashHit>())
            {
                PaladinBashHit.ImpactParticles(Player.Center);
                attacker.AddBuff(BuffID.Swiftness, 2 * 60);

                var shield = attacker.GetModPlayer<PaladinShieldPlayer>();
                shield.Health = Math.Min(PaladinShieldPlayer.MaxHealth, shield.Health + BashShieldRestore);
            }
        }

        /// <summary>Adds health to be returned evenly over the next 5 seconds (anything still unpaid is spread out again too).</summary>
        public void AddRegen(float amount)
        {
            if (amount <= 0f) return;

            m_RegenPool += amount;
            m_RegenPerTick = m_RegenPool / (RegenSeconds * 60f);

            // The buff shows the payout (gold motes) and lasts as long as it does.
            Player.AddBuff(ModContent.BuffType<Wellspring>(), RegenSeconds * 60);
        }

        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer) return;

            if (Player.dead)
            {
                m_RegenPool = 0f;
                m_RegenAccumulated = 0f;
                m_DashTicksLeft = 0;
                Player.GetModPlayer<PaladinShieldPlayer>().Bashing = false;
                return;
            }

            if (m_RegenPool <= 0f && m_RegenAccumulated <= 0f) return;

            float step = Math.Min(m_RegenPool, m_RegenPerTick);
            m_RegenPool -= step;
            m_RegenAccumulated += step;
            m_RegenTimer++;

            // Heal in small batches (a few times a second, without floating numbers) to keep the network traffic low.
            if (m_RegenTimer >= 10 || m_RegenPool <= 0f)
            {
                m_RegenTimer = 0;
                int heal = (int)m_RegenAccumulated;
                if (heal > 0)
                {
                    m_RegenAccumulated -= heal;
                    Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + heal);
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
                }

                if (m_RegenPool <= 0f) m_RegenAccumulated = 0f;
            }
        }

        public override void OnRespawn() => ClearAll();

        public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource) => ClearAll();

        private void ClearAll()
        {
            m_DashTicksLeft = 0;
            m_RegenPool = 0f;
            m_RegenAccumulated = 0f;
            Player.ClearBuff(ModContent.BuffType<Wellspring>());
        }

        // ---- Avalon ----------------------------------------------------------------------------------------------------------

        public void CastAvalon()
        {
            Vector2 toCursor = Main.MouseWorld - Player.Center;
            Vector2 direction = toCursor.SafeNormalize(new Vector2(Player.direction, 0f));
            float travel = Math.Min(toCursor.Length(), AvalonMaxTravel);

            Projectile.NewProjectile(Player.GetSource_Misc("Avalon"), Player.Center, direction * AvalonSpeed,
                ModContent.ProjectileType<AvalonBolt>(), 0, 0f, Player.whoAmI, 0f, travel);

            // Three layers, all well above normal volume: a sharp blade-slash, a crackle of energy as it leaves the hand,
            // and a high sparkle ringing over both.
            SoundEngine.PlaySound(SoundID.DD2_SonicBoomBladeSlash.WithPitchOffset(0.1f).WithVolumeScale(1.8f), Player.Center);
            SoundEngine.PlaySound(SoundID.DD2_LightningAuraZap.WithPitchOffset(0.25f).WithVolumeScale(1.4f), Player.Center);
            SoundEngine.PlaySound(SoundID.Item4.WithPitchOffset(0.5f).WithVolumeScale(1.3f), Player.Center);
        }

        /// <summary>Gives a teammate the Avalon buff. The target's own client adds it (a client can only buff another player through the server).</summary>
        public static void GrantAvalon(int target)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                Main.player[target].AddBuff(ModContent.BuffType<WardOfAvalon>(), AvalonBuffTicks);
                return;
            }

            ModPacket packet = ModContent.GetInstance<global::CTG2.CTG2>().GetPacket();
            packet.Write((byte)MessageType.GrantAvalon);
            packet.Write((byte)target);
            packet.Send();
        }
    }

    /// <summary>An invisible hitbox that rides along with the dash: 30 damage, no knockback, and each player it hits restores 15 shield health.</summary>
    public class PaladinBashHit : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.None;

        public override void SetDefaults()
        {
            Projectile.width = 44;
            Projectile.height = 64;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
            Projectile.timeLeft = PaladinAbilityPlayer.DashTicks + 3;
            Projectile.knockBack = 0f;
            Projectile.alpha = 255;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }

            Projectile.Center = owner.Center;
        }

        public override bool PreDraw(ref Color lightColor) => false;

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) => modifiers.Knockback *= 0f;

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            ImpactParticles(target.Center);

            // Hitting a player gives Swiftness for 2 seconds; a mob only does in test mode (/testmode).
            if (Projectile.owner == Main.myPlayer && global::CTG2.Content.Commands.TestMode.Enabled)
                Main.player[Projectile.owner].AddBuff(BuffID.Swiftness, 2 * 60);
        }

        /// <summary>A burst of white and golden sparks where the shield slams into someone.</summary>
        internal static void ImpactParticles(Vector2 position)
        {
            if (Main.dedServ) return;

            for (int i = 0; i < 22; i++)
            {
                bool white = i % 2 == 0;
                Dust dust = Dust.NewDustPerfect(position + Main.rand.NextVector2Circular(10f, 10f), white ? DustID.WhiteTorch : DustID.GoldFlame,
                    Main.rand.NextVector2Circular(6f, 6f), 0, white ? Color.White : default, Main.rand.NextFloat(1.2f, 2f));
                dust.noGravity = true;
            }
        }

        public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers) => modifiers.Knockback *= 0f;

    }

    /// <summary>
    /// A golden bolt that flies straight through anything toward the cursor (38 blocks at most), then homes in on the nearest teammate
    /// within 16 blocks and gives them the Avalon buff. It cannot hit enemies or yourself, and no block or enemy stops it.
    /// </summary>
    public class AvalonBolt : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.None;

        /// <summary>Test mode (/testmode): home in on mobs instead of teammates, so it can be tried without other players.</summary>
        private static bool HomeOnMobsForTesting => global::CTG2.Content.Commands.TestMode.Enabled;

        // ai[0] = 0 flying straight / 1 homing, ai[1] = how far to fly straight, ai[2] = what it is homing on (a teammate, or a mob while testing)
        private ref float Phase => ref Projectile.ai[0];
        private ref float Travel => ref Projectile.ai[1];
        private ref float Target => ref Projectile.ai[2];

        private float m_Flown;

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 240;
            Projectile.light = 0.9f;
            Projectile.netImportant = true;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }

            if (Phase == 0f)
            {
                m_Flown += Projectile.velocity.Length();

                if (m_Flown >= Travel && Projectile.owner == Main.myPlayer)
                {
                    int target = HomeOnMobsForTesting ? NearestMob() : NearestTeammate(owner);
                    if (target < 0)
                    {
                        Projectile.Kill();
                        return;
                    }

                    Phase = 1f;
                    Target = target;
                    Projectile.netUpdate = true;
                }
            }
            else if (Target >= 0f)
            {
                Vector2? targetCenter = null;
                if (HomeOnMobsForTesting)
                {
                    if (Target < Main.maxNPCs && IsTestTarget(Main.npc[(int)Target])) targetCenter = Main.npc[(int)Target].Center;
                }
                else if (Target < Main.maxPlayers)
                {
                    Player homing = Main.player[(int)Target];
                    if (homing.active && !homing.dead) targetCenter = homing.Center;
                }

                if (targetCenter == null)
                {
                    if (Projectile.owner == Main.myPlayer) Projectile.Kill();
                    return;
                }

                // Steer toward it, turning quickly but not instantly.
                Vector2 desired = (targetCenter.Value - Projectile.Center).SafeNormalize(Projectile.velocity) * PaladinAbilityPlayer.AvalonSpeed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.25f);
                if (Projectile.owner == Main.myPlayer && Projectile.timeLeft % 2 == 0) Projectile.netUpdate = true;
            }

            // The owner decides who it touches, since only the owner's client can buff through the server.
            if (Projectile.owner == Main.myPlayer)
            {
                if (HomeOnMobsForTesting)
                {
                    foreach (NPC npc in Main.npc)
                    {
                        if (!IsTestTarget(npc) || !npc.Hitbox.Intersects(Projectile.Hitbox)) continue;

                        Projectile.Kill();
                        return;
                    }
                }

                foreach (Player other in Main.player)
                {
                    if (!other.active || other.dead || other.whoAmI == owner.whoAmI) continue;
                    if (other.team == 0 || other.team != owner.team) continue;
                    if (!other.Hitbox.Intersects(Projectile.Hitbox)) continue;

                    PaladinAbilityPlayer.GrantAvalon(other.whoAmI);
                    Projectile.Kill();
                    return;
                }
            }

            // Always point the way it is flying (no spinning).
            Projectile.rotation = Projectile.velocity.ToRotation();

            if (!Main.dedServ)
            {
                if (Main.rand.NextBool(2))
                {
                    Dust dust = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(6f, 6f), DustID.GoldFlame, -Projectile.velocity * 0.1f, 0, default, 1.3f);
                    dust.noGravity = true;
                }

                if (Main.rand.NextBool(3))
                {
                    Dust sparkle = Dust.NewDustPerfect(Projectile.Center, DustID.WhiteTorch, Main.rand.NextVector2Circular(1.2f, 1.2f), 0, Color.White, 1f);
                    sparkle.noGravity = true;
                }
            }
        }

        /// <summary>A mob the Avalon bolt may home on in test mode: any living hostile, non-town NPC that can be damaged (not a gem barrier).</summary>
        private static bool IsTestTarget(NPC npc)
            => npc.active && !npc.friendly && !npc.townNPC && npc.lifeMax > 5 && !npc.dontTakeDamage && npc.ModNPC?.GetType().Name != "GemBarrier";

        /// <summary>The closest test-mode mob within 16 blocks of the bolt, or -1 (testing only).</summary>
        private int NearestMob()
        {
            int best = -1;
            float bestDistance = PaladinAbilityPlayer.AvalonHomingRange;

            foreach (NPC npc in Main.npc)
            {
                if (!IsTestTarget(npc)) continue;

                float distance = Vector2.Distance(npc.Center, Projectile.Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = npc.whoAmI;
                }
            }

            return best;
        }

        /// <summary>The closest living teammate (never the caster) within 16 blocks of the bolt, or -1.</summary>
        private int NearestTeammate(Player owner)
        {
            int best = -1;
            float bestDistance = PaladinAbilityPlayer.AvalonHomingRange;

            foreach (Player other in Main.player)
            {
                if (!other.active || other.dead || other.whoAmI == owner.whoAmI) continue;
                if (other.team == 0 || other.team != owner.team) continue;

                float distance = Vector2.Distance(other.Center, Projectile.Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = other.whoAmI;
                }
            }

            return best;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D glow = TextureAssets.Extra[98].Value;
            Vector2 center = Projectile.Center - Main.screenPosition;
            Vector2 origin = glow.Size() / 2f;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 12f);

            // A comet pointing along its flight: long golden glow, bright core, white heart. About twice the old size.
            Vector2 stretched = new Vector2(1.9f, 0.9f);
            float size = 1f + 0.1f * pulse;
            Main.EntitySpriteDraw(glow, center, null, new Color(255, 200, 70, 0) * 0.9f, Projectile.rotation, origin, stretched * size, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(glow, center, null, new Color(255, 240, 170, 0), Projectile.rotation, origin, stretched * 0.55f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(glow, center, null, new Color(255, 255, 255, 0), Projectile.rotation, origin, new Vector2(0.4f, 0.3f), SpriteEffects.None, 0);

            return false;
        }
    }

    /// <summary>A golden Flying Knife floating above the head of anyone carrying the Avalon buff (the scabbard).</summary>
    public class AvalonScabbardLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
            => drawInfo.drawPlayer.HasBuff(ModContent.BuffType<WardOfAvalon>()) && !drawInfo.drawPlayer.dead;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;

            float bob = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f + player.whoAmI) * 3f;
            Vector2 center = player.Top + new Vector2(0f, -20f + bob * 0.6f + player.gfxOffY) - Main.screenPosition;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 5f);

            // Soft glow behind it.
            Texture2D glowTexture = TextureAssets.Extra[98].Value;
            drawInfo.DrawDataCache.Add(new DrawData(glowTexture, center, null, new Color(255, 215, 90, 0) * (0.5f + 0.25f * pulse), 0f, glowTexture.Size() / 2f, 0.38f, SpriteEffects.None));

            // The Flying Knife minion's sprite recolored gold (Content/Items/AvalonKnife.png), hanging upright over the head with a
            // slow sway, a bright golden aura copy over it and a white sheen.
            Texture2D knife = ModContent.Request<Texture2D>("CTG2/Content/Items/AvalonKnife").Value;
            Vector2 origin = knife.Size() / 2f;
            float rotation = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2f + player.whoAmI) * 0.12f;
            const float scale = 0.7f;   // still much smaller than the player (about 24 pixels tall)

            drawInfo.DrawDataCache.Add(new DrawData(knife, center, null, Color.White, rotation, origin, scale, SpriteEffects.None));
            drawInfo.DrawDataCache.Add(new DrawData(knife, center, null, new Color(255, 225, 120, 0) * (0.45f + 0.25f * pulse), rotation, origin, scale * 1.08f, SpriteEffects.None));
            drawInfo.DrawDataCache.Add(new DrawData(knife, center, null, new Color(255, 255, 255, 0) * 0.25f, rotation, origin, scale, SpriteEffects.None));
        }
    }
}
