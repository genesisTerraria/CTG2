using System;
using System.IO;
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
    /// Saving Grace, the Paladin's shield. Hold left click to raise it toward the cursor; it never uses the normal item-use pipeline,
    /// <see cref="PaladinShieldPlayer"/> reads the mouse itself.
    /// </summary>
    public class SavingGrace : ModItem
    {
        public override string Texture => "Terraria/Images/Item_" + ItemID.PaladinsShield;

        private static readonly Color Glow = new Color(255, 232, 140, 0);

        // The item icon glows: a soft pulsing golden copy drawn additively over and slightly around the sprite.
        private static void DrawGlow(SpriteBatch spriteBatch, Texture2D texture, Rectangle? source, Vector2 center, Vector2 origin, float scale, float rotation)
        {
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f);
            for (int i = 0; i < 3; i++)
            {
                float grow = 1f + 0.025f * (i + 1);
                spriteBatch.Draw(texture, center, source, Glow * (0.4f - 0.1f * i + 0.15f * pulse), rotation, origin, scale * grow, SpriteEffects.None, 0f);
            }
        }

        public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
        {
            Texture2D texture = TextureAssets.Item[Item.type].Value;
            DrawGlow(spriteBatch, texture, frame, position, origin, scale, 0f);
        }

        public override void PostDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation, float scale, int whoAmI)
        {
            Texture2D texture = TextureAssets.Item[Item.type].Value;
            DrawGlow(spriteBatch, texture, null, Item.Center - Main.screenPosition, texture.Size() / 2f, scale, rotation);
        }

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 32;
            Item.damage = 0;
            Item.useStyle = ItemUseStyleID.None;
            Item.useTime = 1;
            Item.useAnimation = 1;
            Item.noUseGraphic = true;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Yellow;
        }

        public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
            {
                if (line.Mod == "Terraria" && line.Name == "ItemName")
                    line.OverrideColor = Color.Lerp(new Color(255, 215, 90), Color.White, 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f));
            }
        }

        // Raising the shield is handled by PaladinShieldPlayer, so never start a normal use.
        public override bool CanUseItem(Player player) => false;
    }

    /// <summary>
    /// Shield state for one player. The owner's client is the authority for the shield's health; everyone else gets a copy
    /// (<see cref="MessageType.SyncPaladinShield"/>) so they can draw it and reduce the damage they predict.
    /// </summary>
    public class PaladinShieldPlayer : ModPlayer
    {
        public const float MaxHealth = 45f;
        public const float MinToRaise = 16f;
        public const float RegenPerSecond = 8f;
        public const float ShieldShare = 0.75f;      // the shield takes this much of a blocked hit, the player the rest
        public const int RegenDelayTicks = 60;       // the shield's health starts coming back this long after it stops blocking
        public const int CooldownTicks = 48;         // after lowering the shield (let go, or it broke)
        public const float WalkSpeedFactor = 0.5f;   // same slow as the Archer's charged luminite arrow
        public const int SlowRampTicks = 30;         // the slow builds up over 0.5s after raising, so a quick block costs almost no speed
        // A hit blocks when its source is within this angle of where the shield points.
        public static readonly float FrontHalfAngle = MathHelper.ToRadians(80f);
        private const int ResendTicks = 30;

        public float Health = MaxHealth;
        public bool Up;
        public float AimAngle;

        private int m_Cooldown;
        private int m_UpTicks;
        private int m_RegenDelay;
        private bool m_NeedRelease;   // the shield broke while the button was held: the button must be let go first
        private int m_ResendTimer;
        private bool m_SentUp;
        private byte m_SentAim;
        private byte m_SentHealth = (byte)MaxHealth;

        /// <summary>True while the shield bash is under way: the shield is drawn out front, but it is not raised (it blocks nothing).</summary>
        public bool Bashing;
        private bool m_SentBashing;

        public bool Visible => (Up || Bashing) && !Player.dead && !Player.ghost;

        /// <summary>How much of the cooldown after lowering the shield has passed, 0 to 1. Zero when there is no cooldown.</summary>
        public float CooldownProgress => m_Cooldown > 0 ? 1f - m_Cooldown / (float)CooldownTicks : 0f;
        public bool OnCooldown => m_Cooldown > 0;
        public float HealthFraction => MathHelper.Clamp(Health / MaxHealth, 0f, 1f);

        /// <summary>True when Saving Grace is anywhere in the player's inventory (the bars only show then).</summary>
        public bool HasItem()
        {
            int type = ModContent.ItemType<SavingGrace>();
            foreach (Item item in Player.inventory)
                if (item.type == type) return true;
            return false;
        }

        private bool HoldingShield => Player.HeldItem.type == ModContent.ItemType<SavingGrace>();

        public override void ResetEffects()
        {
            if (!Up)
            {
                m_UpTicks = 0;
                return;
            }

            // Slower walk, but momentum is kept: only the speed caps drop, nothing is zeroed. The slow ramps in linearly over 0.5s.
            float slow = MathHelper.Lerp(1f, WalkSpeedFactor, Math.Min(1f, ++m_UpTicks / (float)SlowRampTicks));
            Player.moveSpeed *= slow;
            Player.maxRunSpeed *= slow;
        }

        public override void PostUpdateEquips()
        {
            if (Up) Player.noKnockback = true;
        }

        public override void PostUpdate()
        {
            if (Player.whoAmI == Main.myPlayer)
                UpdateOwner();

            if (Visible)
                PoseArm();

            if (Visible && !Main.dedServ)
                SpawnParticles();
        }

        /// <summary>The front arm reaches out toward the shield. The arms are reset every tick, so this is set every tick.</summary>
        private void PoseArm()
        {
            if (Player.whoAmI != Main.myPlayer)
                Player.direction = Math.Cos(AimAngle) >= 0 ? 1 : -1;

            // A composite arm's rotation is the world angle it points along, minus a quarter turn, whichever way the player faces.
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, AimAngle - MathHelper.PiOver2);
        }

        /// <summary>Where the shield is held: just past the front hand.</summary>
        public Vector2 HeldPosition()
            => Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, AimAngle - MathHelper.PiOver2) + AimAngle.ToRotationVector2() * 10f;

        private void SpawnParticles()
        {
            Vector2 facing = AimAngle.ToRotationVector2();
            Vector2 across = new Vector2(-facing.Y, facing.X);

            // Bright white motes shed from the face of the shield, drifting outward and up.
            if (Main.rand.NextBool(2))
            {
                Vector2 position = Player.Center + facing * 24f + across * Main.rand.NextFloat(-14f, 14f);
                Dust dust = Dust.NewDustPerfect(position, DustID.WhiteTorch, facing * Main.rand.NextFloat(0.2f, 1.2f) + new Vector2(0f, -0.4f), 0, Color.White, Main.rand.NextFloat(1.0f, 1.6f));
                dust.noGravity = true;
                dust.fadeIn = 1.1f;
            }

            Lighting.AddLight(Player.Center + facing * 24f, 1.0f, 0.9f, 0.55f);
        }

        private void UpdateOwner()
        {
            bool alive = !Player.dead && !Player.ghost;
            bool wantUp = alive && HoldingShield && (Player.controlUseItem || Player.controlUseTile) && !Player.mouseInterface && !Bashing;

            if (!wantUp) m_NeedRelease = false;

            // Health only comes back once the shield has been down for a moment (any raised time or blocked hit restarts the wait).
            if (Up) m_RegenDelay = RegenDelayTicks;
            else if (m_RegenDelay > 0) m_RegenDelay--;
            else Health = Math.Min(MaxHealth, Health + RegenPerSecond / 60f);

            if (m_Cooldown > 0 && --m_Cooldown == 0 && alive)
                SoundEngine.PlaySound(SoundID.MaxMana.WithVolumeScale(Main.soundVolume * 2f), Player.Center);

            if (Up)
            {
                if (!wantUp || Health <= 0f)
                {
                    Lower(brokeWhileHeld: wantUp);
                }
                else
                {
                    Vector2 aim = Main.MouseWorld - Player.MountedCenter;
                    if (aim != Vector2.Zero) AimAngle = aim.ToRotation();

                    Player.direction = Math.Cos(AimAngle) >= 0 ? 1 : -1;
                }
            }
            else if (wantUp && !m_NeedRelease && m_Cooldown == 0 && Health >= MinToRaise)
            {
                Up = true;
                Vector2 aim = Main.MouseWorld - Player.MountedCenter;
                AimAngle = aim == Vector2.Zero ? 0f : aim.ToRotation();
            }

            SendIfChanged();
        }

        /// <summary>Lowers the shield and starts the cooldown. Other abilities call this too (the dash drops the shield).</summary>
        public void Lower(bool brokeWhileHeld = false)
        {
            if (!Up) return;

            Up = false;
            m_Cooldown = CooldownTicks;
            m_NeedRelease = brokeWhileHeld;
        }

        public override void OnRespawn()
        {
            Reset();
        }

        public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
        {
            Reset();
        }

        public void Reset()
        {
            Up = false;
            Bashing = false;
            Health = MaxHealth;
            m_Cooldown = 0;
            m_RegenDelay = 0;
            m_NeedRelease = false;
        }

        // ---- damage ----------------------------------------------------------------------------------------------------------

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (!Up) return;

            modifiers.Knockback *= 0f;

            if (!IsFromFront(modifiers.DamageSource)) return;

            // The final damage is only known after defense, so the split happens when the hit is built.
            modifiers.ModifyHurtInfo += SplitHit;
        }

        private void SplitHit(ref Player.HurtInfo info)
        {
            int total = info.Damage;
            int wanted = (int)Math.Round(total * ShieldShare);
            float absorbed = Math.Min(wanted, Health);
            if (absorbed <= 0f) return;

            // A bright chime whenever the shield stops a hit (a touch lower than the original pitch).
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29.WithPitchOffset(0.2f).WithVolumeScale(Main.soundVolume * 1.4f), Player.Center);

            // Only the owner changes the real health; other clients just show the reduced hit.
            if (Player.whoAmI == Main.myPlayer)
            {
                Health -= absorbed;
                m_RegenDelay = RegenDelayTicks;
            }

            info.Damage = Math.Max(1, total - (int)Math.Round(absorbed));
        }

        /// <summary>True when whatever hit the player was in front of the shield. Hits from unknown sources are not blocked.</summary>
        private bool IsFromFront(PlayerDeathReason source)
        {
            Vector2? origin = null;

            int projIndex = source.SourceProjectileLocalIndex;
            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
            {
                Projectile proj = Main.projectile[projIndex];
                if (proj.active && proj.type == source.SourceProjectileType)
                    origin = proj.Center;
            }

            if (origin == null && source.SourcePlayerIndex >= 0 && source.SourcePlayerIndex < Main.maxPlayers)
                origin = Main.player[source.SourcePlayerIndex].Center;

            if (origin == null && source.SourceNPCIndex >= 0 && source.SourceNPCIndex < Main.maxNPCs)
                origin = Main.npc[source.SourceNPCIndex].Center;

            if (origin == null) return false;

            Vector2 toSource = origin.Value - Player.Center;
            if (toSource == Vector2.Zero) return true;

            Vector2 facing = AimAngle.ToRotationVector2();
            float cos = Vector2.Dot(Vector2.Normalize(toSource), facing);
            return cos >= (float)Math.Cos(FrontHalfAngle);
        }

        // ---- sync ------------------------------------------------------------------------------------------------------------

        private static byte QuantizeAim(float angle)
        {
            float turns = MathHelper.WrapAngle(angle) / MathHelper.TwoPi + 0.5f;
            return (byte)Math.Clamp((int)(turns * 255f), 0, 255);
        }

        private static float DequantizeAim(byte value) => (value / 255f - 0.5f) * MathHelper.TwoPi;

        private void SendIfChanged()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) return;

            byte aim = QuantizeAim(AimAngle);
            byte health = (byte)Math.Clamp((int)Math.Round(Health), 0, 255);

            bool changed = Up != m_SentUp
                || Bashing != m_SentBashing
                || ((Up || Bashing) && Math.Abs(aim - m_SentAim) >= 2)
                || Math.Abs(health - m_SentHealth) >= 3;

            // A heartbeat keeps late joiners right while the shield is up or still recharging.
            bool heartbeat = (Up || Bashing || health < MaxHealth) && ++m_ResendTimer >= ResendTicks;

            if (!changed && !heartbeat) return;

            m_ResendTimer = 0;
            m_SentUp = Up;
            m_SentBashing = Bashing;
            m_SentAim = aim;
            m_SentHealth = health;

            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)MessageType.SyncPaladinShield);
            packet.Write((byte)Player.whoAmI);
            packet.Write(Up);
            packet.Write(Bashing);
            packet.Write(aim);
            packet.Write(health);
            packet.Send();
        }

        public void Receive(BinaryReader reader)
        {
            Up = reader.ReadBoolean();
            Bashing = reader.ReadBoolean();
            AimAngle = DequantizeAim(reader.ReadByte());
            Health = reader.ReadByte();
        }
    }

    /// <summary>Draws the raised shield in front of the player, plus a thin health bar under it.</summary>
    public class PaladinShieldLayer : PlayerDrawLayer
    {

        private static Texture2D s_Texture;
        private static Rectangle s_Source;

        /// <summary>
        /// The Paladin's Shield as it looks when worn (its accessory sprite). That texture is a body-frame sheet, so the
        /// frame with the most shield pixels is found once and cropped to its visible area.
        /// </summary>
        private static bool TryGetShieldSprite(out Texture2D texture, out Rectangle source)
        {
            if (s_Texture == null)
            {
                int slot = ContentSamples.ItemsByType[ItemID.PaladinsShield].shieldSlot;
                if (slot < 0) { texture = null; source = default; return false; }

                Main.instance.LoadAccShield(slot);
                Texture2D sheet = TextureAssets.AccShield[slot].Value;

                int frameHeight = sheet.Height % 56 == 0 ? 56 : sheet.Height / 20;
                int frames = Math.Max(1, sheet.Height / frameHeight);
                var pixels = new Color[sheet.Width * frameHeight];

                int bestCount = -1;
                Rectangle best = new Rectangle(0, 0, sheet.Width, frameHeight);
                for (int f = 0; f < frames; f++)
                {
                    sheet.GetData(0, new Rectangle(0, f * frameHeight, sheet.Width, frameHeight), pixels, 0, pixels.Length);

                    int count = 0, minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i].A < 16) continue;

                        int x = i % sheet.Width, y = i / sheet.Width;
                        count++;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }

                    if (count > bestCount && maxX >= 0)
                    {
                        bestCount = count;
                        best = new Rectangle(minX, f * frameHeight + minY, maxX - minX + 1, maxY - minY + 1);
                    }
                }

                s_Texture = sheet;
                s_Source = best;
            }

            texture = s_Texture;
            source = s_Source;
            return true;
        }

        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
            => drawInfo.drawPlayer.GetModPlayer<PaladinShieldPlayer>().Visible;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            var shield = player.GetModPlayer<PaladinShieldPlayer>();

            if (!TryGetShieldSprite(out Texture2D texture, out Rectangle source)) return;
            Vector2 origin = source.Size() / 2f;
            const float spriteScale = 1.35f * 0.8f;

            float angle = shield.AimAngle;
            Vector2 position = shield.HeldPosition() + new Vector2(0f, player.gfxOffY);

            // The same turn on both sides: aimed left it faces out correctly, so aimed right it must use that turn too.
            float rotation = angle;

            float healthFraction = MathHelper.Clamp(shield.Health / PaladinShieldPlayer.MaxHealth, 0f, 1f);
            Color tint = Color.Lerp(new Color(255, 120, 120), Color.White, healthFraction);

            drawInfo.DrawDataCache.Add(new DrawData(
                texture,
                position - Main.screenPosition,
                source,
                tint,
                rotation,
                origin,
                spriteScale,
                SpriteEffects.None));

            // Glow: warm golden copies drawn additively (alpha 0) around and over the shield, pulsing slowly.
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 4f + player.whoAmI);
            for (int i = 0; i < 4; i++)
            {
                float grow = 1.1f + 0.14f * i + 0.05f * pulse;
                float alpha = (0.55f - 0.1f * i) * (0.75f + 0.25f * pulse) * (0.4f + 0.6f * healthFraction);
                drawInfo.DrawDataCache.Add(new DrawData(
                    texture,
                    position - Main.screenPosition,
                    source,
                    new Color(255, 236, 150, 0) * alpha,
                    rotation,
                    origin,
                    spriteScale * grow,
                    SpriteEffects.None));
            }
            drawInfo.DrawDataCache.Add(new DrawData(
                texture,
                position - Main.screenPosition,
                source,
                new Color(255, 255, 255, 0) * (0.35f + 0.25f * pulse),
                rotation,
                origin,
                spriteScale,
                SpriteEffects.None));
        }
    }
}
