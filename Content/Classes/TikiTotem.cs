using System;
using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Microsoft.Xna.Framework.Audio;
using Terraria.Audio;
using CTG2.Content.Configs;
using CTG2.Content.Items;
using CTG2.Content.Buffs;

namespace CTG2.Content.Classes
{
    public class AllNpcs : GlobalNPC
    {
        public int team = 3;
        private int previousLife = 0;

        SoundStyle totemCrumble = new SoundStyle("CTG2/Content/Classes/TotemCrumble");

        public override bool InstancePerEntity => true;

            public override void AI(NPC npc)
            {
                if (npc.life <= 0 && previousLife > 0) //use this for future sounds to play ondeath for all npcs that decay (no death reason)
                {
                    if (npc.type == ModContent.NPCType<TikiTotem>())
                    {
                        TikiTotem.PlayDeath(npc, totemCrumble);
                    }
                    else if (npc.type == ModContent.NPCType<StationaryBeast>())
                        SoundEngine.PlaySound(SoundID.NPCDeath1, npc.Center);
                }

                previousLife = npc.life;
            }
    }


    public class TikiTotem : ModNPC
    {
        /// <summary>
        /// The totem's death: its old crumble now backed by a spirit wail and a crystal shatter, the wood bursting apart in chips, the green
        /// blessing flaring out in a ring, and a blue spirit leaving it and rising. Run once per totem, whether it was destroyed or decayed.
        /// </summary>
        public static void PlayDeath(NPC npc, SoundStyle crumble)
        {
            if (Main.dedServ || npc.localAI[3] != 0f) return;
            npc.localAI[3] = 1f;

            Vector2 center = npc.Center;
            SoundEngine.PlaySound(crumble.WithVolumeScale(Main.soundVolume * 3f), center);
            SoundEngine.PlaySound(SoundID.DD2_WitherBeastDeath.WithVolumeScale(0.9f).WithPitchOffset(-0.25f), center);
            SoundEngine.PlaySound(SoundID.Item107.WithVolumeScale(0.8f), center);

            // Wood chips thrown out and falling.
            for (int i = 0; i < 22; i++)
            {
                Vector2 velocity = new Vector2(Main.rand.NextFloat(-3.5f, 3.5f), Main.rand.NextFloat(-5f, -0.5f));
                Dust chip = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.WoodFurniture, velocity.X, velocity.Y, 0, default, Main.rand.NextFloat(1f, 1.6f));
                chip.noGravity = false;
            }

            // The blessing flaring outward: a ring in the team's colour, and a burst inside it.
            int teamDust = TeamDust((int)npc.ai[0]);
            for (int i = 0; i < 36; i++)
            {
                Vector2 direction = (MathHelper.TwoPi * i / 36f).ToRotationVector2();
                Dust ring = Dust.NewDustPerfect(center + direction * 8f, teamDust, direction * 5.5f, 100, default, 1.7f);
                ring.noGravity = true;
            }

            for (int i = 0; i < 24; i++)
            {
                Dust burst = Dust.NewDustPerfect(center, teamDust, Main.rand.NextVector2Circular(4f, 4f), 120, default, Main.rand.NextFloat(1.1f, 1.8f));
                burst.noGravity = true;
            }

            // The spirit: blue wisps lifting off the totem.
            for (int i = 0; i < 16; i++)
            {
                Dust wisp = Dust.NewDustPerfect(center + new Vector2(Main.rand.NextFloat(-8f, 8f), Main.rand.NextFloat(-14f, 10f)), DustID.GemSapphire,
                    new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), -Main.rand.NextFloat(1.2f, 3f)), 110, default, Main.rand.NextFloat(1.1f, 1.7f));
                wisp.noGravity = true;
                wisp.fadeIn = 1.1f;
            }

            Lighting.AddLight(center, 0.5f, 1f, 0.6f);
        }

        public override void OnKill() => PlayDeath(NPC, new SoundStyle("CTG2/Content/Classes/TotemCrumble"));

        public const int AuraRadiusTiles = 14;
        public const float AuraRadiusPixels = AuraRadiusTiles * 16f;
        private const float AuraRadiusPixelsSquared = AuraRadiusPixels * AuraRadiusPixels;

        private float healFrameGap = 120;
        //private int hitCounter = 0;
        private float frameCount = 0;
        private float firstFrame = 0;
        private int totemTeam = 0;
        private int maxHP = 120;


        // The glow when the owner fires: how many frames are left, which colour, and the last firing counter seen in ai[2].
        private int flashFrames;
        private bool flashSpore;
        private float firingSeen = -1f;
        private const int FlashDuration = 22;

        private const int PulseEvery = 220;     // frames between the blue pulses
        private const int PulseLength = 55;

        /// <summary>0 between pulses; swells to 1 and fades back to 0 over a pulse.</summary>
        private float SpiritPulse
        {
            get
            {
                float phase = frameCount % PulseEvery;
                if (phase >= PulseLength) return 0f;
                return MathF.Sin(phase / PulseLength * MathHelper.Pi);
            }
        }

        SoundStyle totemCrumble = new SoundStyle("CTG2/Content/Classes/TotemCrumble");


        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = 1;
        }


        /// <summary>The owner (a player index) of a totem, or -1 for one nobody owns. Stored in ai[1] as owner + 1 so an unset slot reads as nobody.</summary>
        public static int OwnerOf(NPC npc) => (int)npc.ai[1] - 1;

        /// <summary>The most a totem can last: 30 seconds, for a Tiki who spent a full bar of nature energy.</summary>
        public const int MaxLifetimeTicks = 30 * 60;

        // ---- The throw ----
        /// <summary>How far a totem is thrown from its owner at most: 10 blocks.</summary>
        public const float MaxThrowPixels = 10f * 16f;
        private const float ThrowSpeed = 20f * 16f / 60f;   // 20 blocks a second, in pixels per tick: the longest throw takes half a second
        private const int MaxFlightTicks = (int)(MaxThrowPixels / ThrowSpeed) + 2;

        /// <summary>Server: ticks of flight left. Only the server counts them; the clients are told where the totem is.</summary>
        private int m_FlightTicks;

        /// <summary>The colour a team's totem effects take (alpha 0, so they add light): red, blue, or the old green for no team.</summary>
        public static Color TeamTint(int team) => team switch
        {
            1 => new Color(255, 80, 70, 0),
            3 => new Color(80, 140, 255, 0),
            _ => new Color(70, 240, 130, 0)
        };

        /// <summary>The gem dust that goes with <see cref="TeamTint"/>.</summary>
        public static int TeamDust(int team) => team switch
        {
            1 => DustID.GemRuby,
            3 => DustID.GemSapphire,
            _ => DustID.GemEmerald
        };

        /// <summary>
        /// Server: raises a new totem for <paramref name="owner"/> that flies from <paramref name="start"/> toward <paramref name="target"/>
        /// (at most 10 blocks, stopping at the first solid tile). It exists, can be hit and can fire from the moment it leaves the hand.
        /// </summary>
        public static NPC Throw(int owner, int team, int percent, Vector2 start, Vector2 target)
        {
            if (owner < 0 || owner >= Main.maxPlayers || !Main.player[owner].active) return null;

            int index = NPC.NewNPC(Main.player[owner].GetSource_Misc("TikiTotemThrow"), (int)start.X, (int)start.Y, ModContent.NPCType<TikiTotem>(), 0, team);
            if (index < 0 || index >= Main.maxNPCs) return null;

            NPC npc = Main.npc[index];
            Claim(npc, owner, percent);
            Launch(npc, start, target);
            return npc;
        }

        /// <summary>Server: the owner's live totem flies again from the owner to a new spot; its health and remaining lifetime stay as they are.</summary>
        public static void Resummon(int owner, Vector2 start, Vector2 target)
        {
            if (owner < 0 || owner >= Main.maxPlayers || !Main.player[owner].active || Main.player[owner].dead) return;

            int type = ModContent.NPCType<TikiTotem>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.type != type || npc.life <= 0 || OwnerOf(npc) != owner) continue;

                Launch(npc, start, target);
                return;
            }
        }

        /// <summary>Puts the totem at <paramref name="start"/> and sets it flying toward <paramref name="target"/>, clipped to the throw range and to the first solid tile.</summary>
        private static void Launch(NPC npc, Vector2 start, Vector2 target)
        {
            npc.Center = start;
            npc.velocity = Vector2.Zero;

            Vector2 delta = target - start;
            float wanted = delta.Length();
            if (npc.ModNPC is TikiTotem totem && wanted >= 1f)
            {
                Vector2 direction = delta / wanted;
                float distance = ClearDistance(npc, start, direction, Math.Min(wanted, MaxThrowPixels));
                int ticks = (int)Math.Ceiling(distance / ThrowSpeed);
                if (ticks > 0)
                {
                    totem.m_FlightTicks = ticks;
                    npc.velocity = direction * (distance / ticks);   // lands exactly on the last tick
                }
            }

            npc.netUpdate = true;
        }

        /// <summary>How far a totem-sized box can travel from <paramref name="start"/> along <paramref name="direction"/> before it would overlap a solid tile.</summary>
        private static float ClearDistance(NPC npc, Vector2 start, Vector2 direction, float max)
        {
            const float step = 4f;
            Vector2 half = new Vector2(npc.width, npc.height) / 2f;
            for (float distance = step; distance <= max; distance += step)
            {
                if (Collision.SolidCollision(start + direction * distance - half, npc.width, npc.height))
                    return distance - step;
            }

            return max;
        }

        /// <summary>Server: marks a freshly spawned totem as <paramref name="owner"/>'s. It lasts <paramref name="percent"/> / 100 of 30 seconds and starts with that share of its 120 health, then destroys itself.</summary>
        public static void Claim(NPC npc, int owner, int percent)
        {
            npc.ai[1] = owner + 1;
            npc.life = System.Math.Max(1, (int)System.Math.Round(npc.lifeMax * System.Math.Clamp(percent, 1, 100) / 100f));   // health scales with the energy spent too
            npc.ai[3] = System.Math.Max(1, (int)System.Math.Round(MaxLifetimeTicks * System.Math.Clamp(percent, 1, 100) / 100f));
            npc.netUpdate = true;
        }

        /// <summary>Time left in ticks (ai[3]), for the icon's bar.</summary>
        public static float LifetimeLeft(NPC npc) => npc.ai[3];

        /// <summary>
        /// Server: a bolt fired from the totem costs this share of its full health, in hundredths of a percent (1667 = 16.67%). Only the owner can spend it, and a totem that cannot
        /// afford the whole bolt is broken by it. ai[2] counts the shots (times two, plus one for a spore cloud) so every client can flash the totem.
        /// </summary>
        public static void Spend(NPC npc, int sender, int basisPoints, bool spore)
        {
            if (!npc.active || npc.ModNPC is not TikiTotem || OwnerOf(npc) != sender) return;

            npc.ai[2] = ((int)npc.ai[2] / 2 + 1) * 2 + (spore ? 1 : 0);

            int cost = (int)System.Math.Round(npc.lifeMax * basisPoints / 10000f);
            if (basisPoints >= 10000 || npc.life <= cost)
            {
                npc.life = 0;
                npc.StrikeInstantKill();
                return;
            }

            npc.life -= cost;
            npc.netUpdate = true;
        }


        public override void SetDefaults()
        {   
            totemTeam = (int)NPC.ai[0];
            NPC.width = 22;
            NPC.height = 42;
            NPC.damage = 0; 
            NPC.defense = 0;
            NPC.lifeMax = maxHP;
            NPC.knockBackResist = 0; //make this higher for more knockback

            NPC.aiStyle = -1; 
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            NPC.friendly = false;
            NPC.chaseable = false;
        }

        public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            // 1. Force the projectile to use local immunity logic if it isn't already
            projectile.usesLocalNPCImmunity = true;

            // 2. Set the immunity buffer specifically for THIS projectile on THIS NPC
            // This creates a unique "cooldown" just for this specific spear/bolt/arrow
            projectile.localNPCImmunity[NPC.whoAmI] = 40;

            // 3. Reset the global NPC immunity so other projectiles aren't blocked
            NPC.immune[projectile.owner] = 0; 
        }
                
        
        public override void ModifyHitByItem(Player player, Item item, ref NPC.HitModifiers modifiers)
        {
            int tikiTeam = (int)NPC.ai[0];

            if (player.whoAmI >= 0 && player.whoAmI < Main.maxPlayers && tikiTeam == player.team)
                modifiers.SetMaxDamage(0);
        }


        public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
        {
            int tikiTeam = (int)NPC.ai[0];

            if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
            {
                Player player = Main.player[projectile.owner];

                if (tikiTeam == player.team)
                    modifiers.SetMaxDamage(0);
            }
        }

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            int tikiTeam = (int)NPC.ai[0];

            if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
            {
                Player player = Main.player[projectile.owner];

                if (tikiTeam == player.team)
                    return false;
            }

            return true;
        }


        public override bool? CanBeHitByItem (Player player, Item item)
        {
            // Only enemies can hit it: not its owner, not the owner's team, not even with a pickaxe.
            int tikiTeam = (int)NPC.ai[0];

            if (player.whoAmI >= 0 && player.whoAmI < Main.maxPlayers && tikiTeam == player.team)
                return false;

            return true;
        }


        public override void HitEffect(NPC.HitInfo hit)
        {
            int tikiTeam = (int)NPC.ai[0];

            if (NPC.life > 0)
            {
                if (tikiTeam == 1)
                    for (int i = 0; i < 5; i++)
                        Dust.NewDust(NPC.position, NPC.width, NPC.height, 90);
                else if (tikiTeam == 3)
                    for (int i = 0; i < 5; i++)
                        Dust.NewDust(NPC.position, NPC.width, NPC.height, 88);
            }

            // A killing hit: the hit effect is what every client gets (OnKill is the server's and a single player's), so the death plays here.
            if (NPC.life <= 0)
            {
                PlayDeath(NPC, new SoundStyle("CTG2/Content/Classes/TotemCrumble"));
                return;
            }

            SoundEngine.PlaySound(SoundID.NPCHit42, NPC.Center);

            //hitCounter = 1;
        }


        public override void AI()
        {
            // Clients normally glide an NPC from its old spot to a newly received position (netOffset, up to 800 pixels away). For a totem that
            // is a lie: it was thrown or moved, and it must be drawn and fire from where it really is, so the glide is switched off.
            NPC.netOffset = Vector2.Zero;

            // No health decay: it lasts a fixed time set when it was raised (ai[3] counts it down on every machine) and then destroys itself.
            // A totem nobody claimed gets the full time. The server (or a single player) ends it; clients see the kill.
            if (frameCount == 0 && NPC.ai[3] == 0f) NPC.ai[3] = MaxLifetimeTicks;
            if (NPC.ai[3] > 0f && --NPC.ai[3] <= 0f && Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.StrikeInstantKill();
                return;
            }

            // It stays exactly where it landed. Only the server counts a flight; the clients are sent where the totem is when it stops, and
            // zero its speed themselves if that message is ever late, so it can never drift off.
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (m_FlightTicks > 0)
                {
                    if (--m_FlightTicks == 0)
                    {
                        NPC.velocity = Vector2.Zero;
                        NPC.netUpdate = true;
                    }
                }
                else
                {
                    NPC.velocity = Vector2.Zero;
                }
            }
            else if (NPC.velocity != Vector2.Zero)
            {
                if (++NPC.localAI[0] > MaxFlightTicks + 6)
                    NPC.velocity = Vector2.Zero;
            }
            else
            {
                NPC.localAI[0] = 0f;
            }

            TrackFiring();
            if (!Main.dedServ) SpawnAmbientEffects();

            foreach (Player player in Main.player)
            {
                if (!player.active || player.dead)
                    continue;
                // ai[0] stores tiki's team
                if (player.team != (int)NPC.ai[0])
                    continue;

                // if (Vector2.Distance(NPC.Center, player.Center) <= 8 * 16 && frameCount % healFrameGap == 0) // 14 block radius
                // {
                //     player.Heal(1);
                // }
                if (Vector2.DistanceSquared(NPC.Center, player.Center) <= AuraRadiusPixelsSquared)
                {
                    var mod = ModContent.GetInstance<CTG2>();
                    ModPacket packet = mod.GetPacket();
                    packet.Write((byte)MessageType.RequestAddBuff);
                    packet.Write(player.whoAmI);
                    packet.Write(ModContent.BuffType<NaturesBlessing>());
                    packet.Write(10);
                    packet.Send();

                    packet = mod.GetPacket();
                    packet.Write((byte)MessageType.RequestAddBuff);
                    packet.Write(player.whoAmI);
                    packet.Write(BuffID.Wrath);
                    packet.Write(10);
                    packet.Send();
                }
            }

            for (int i = 0; i < NPC.maxBuffs; i++) // Remove all debuffs
            {
                if (NPC.buffType[i] != 0)
                {
                    NPC.DelBuff(i);
                    i--; // important: re-check index after removal
                }
            }

            frameCount++;
        }


        /// <summary>Notices a new shot (the server bumps ai[2]) and starts the flash; the shot's kind picks the colour.</summary>
        private void TrackFiring()
        {
            if (flashFrames > 0) flashFrames--;

            if (firingSeen < 0f)
            {
                firingSeen = NPC.ai[2];   // a totem seen for the first time does not flash for shots already fired
                return;
            }

            if (NPC.ai[2] == firingSeen) return;

            firingSeen = NPC.ai[2];
            flashFrames = FlashDuration;
            flashSpore = (int)NPC.ai[2] % 2 == 1;

            if (Main.dedServ) return;

            for (int i = 0; i < 16; i++)
            {
                Vector2 velocity = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 5f);
                Dust dust = Dust.NewDustPerfect(NPC.Center, flashSpore ? DustID.GemSapphire : TeamDust((int)NPC.ai[0]), velocity, 100, default, 1.5f);
                dust.noGravity = true;
            }

            Lighting.AddLight(NPC.Center, flashSpore ? new Vector3(0.3f, 0.6f, 1.2f) : TeamTint((int)NPC.ai[0]).ToVector3() * 1.2f);
        }

        /// <summary>Motes of green light rising out of the ground at the edge of the aura, and a few drifting up the totem.</summary>
        private void SpawnAmbientEffects()
        {
            if (frameCount % 5 == 0 && ModContent.GetInstance<CTG2Config>().EnabledTikiTotemRangeRing)
            {
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                float radius = AuraRadiusPixels * Main.rand.NextFloat(0.55f, 1f);
                Dust mote = Dust.NewDustPerfect(NPC.Center + angle.ToRotationVector2() * radius, TeamDust((int)NPC.ai[0]), new Vector2(0f, -Main.rand.NextFloat(0.3f, 0.9f)), 150, default, Main.rand.NextFloat(0.7f, 1.1f));
                mote.noGravity = true;
                mote.fadeIn = 0.6f;
            }

            if (frameCount % PulseEvery == 0)
            {
                for (int i = 0; i < 8; i++)
                {
                    Dust wisp = Dust.NewDustPerfect(NPC.Center + new Vector2(Main.rand.NextFloat(-8f, 8f), Main.rand.NextFloat(-16f, 14f)), DustID.GemSapphire, new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), -Main.rand.NextFloat(0.6f, 1.4f)), 120, default, 1.1f);
                    wisp.noGravity = true;
                }
            }

            if (frameCount % 9 == 0)
            {
                Dust spark = Dust.NewDustPerfect(NPC.Center + new Vector2(Main.rand.NextFloat(-9f, 9f), 12f), TeamDust((int)NPC.ai[0]), new Vector2(0f, -0.8f), 120, default, 0.9f);
                spark.noGravity = true;
            }

            Lighting.AddLight(NPC.Center, TeamTint((int)NPC.ai[0]).ToVector3() * 0.5f);

            // A short trail while it is thrown.
            if (NPC.velocity != Vector2.Zero)
            {
                Dust trail = Dust.NewDustPerfect(NPC.Center, TeamDust((int)NPC.ai[0]), -NPC.velocity * 0.2f, 120, default, 1.2f);
                trail.noGravity = true;
            }
        }


        public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            if (ModContent.GetInstance<CTG2Config>().EnabledTikiTotemRangeRing)
                TotemFx.DrawAura(spriteBatch, NPC.Center - screenPos, AuraRadiusPixels, frameCount, TeamTint((int)NPC.ai[0]));

            TotemFx.DrawGlow(spriteBatch, NPC.Center - screenPos, 46f + 4f * MathF.Sin(frameCount * 0.05f), TeamTint((int)NPC.ai[0]) * 0.35f);

            if (flashFrames > 0)
            {
                float t = flashFrames / (float)FlashDuration;
                Color flash = flashSpore ? new Color(70, 170, 255, 0) : TeamTint((int)NPC.ai[0]);
                TotemFx.DrawGlow(spriteBatch, NPC.Center - screenPos, 40f + 90f * (1f - t), flash * (0.9f * t));
                TotemFx.DrawGlow(spriteBatch, NPC.Center - screenPos, 26f + 30f * (1f - t), Color.White with { A = 0 } * (0.5f * t));
            }

            Texture2D texture = TextureAssets.Npc[NPC.type].Value;
            Rectangle frame = NPC.frame;
            Vector2 origin = new Vector2(frame.Width / 2f, frame.Height / 2f);
            Color teamColar = Color.Gray;

            //float pulseTime = 48;

            int tikiTeam = (int)NPC.ai[0];
            if (tikiTeam == 1)
                teamColar = new Color(255, 0, 0, 155);
            else if (tikiTeam == 3)
                teamColar = new Color(0, 0, 255, 155);
            // if (hitCounter > 0 && hitCounter <= pulseTime / 2)
            // {
            //     if (tikiTeam == 1)
            //         teamColar = new Color(255, 50 * hitCounter / (pulseTime / 2), 50 * hitCounter / (pulseTime / 2), 155);
            //     else if (tikiTeam == 3)
            //         teamColar = new Color(50 * hitCounter / (pulseTime / 2), 50 * hitCounter / (pulseTime / 2), 255, 155);
            // }
            // else if (hitCounter > pulseTime / 2)
            // {
            //     if (tikiTeam == 1)
            //         teamColar = new Color(255, 50 - 50 * (hitCounter - pulseTime / 2) / (pulseTime / 2), 50 - 50 * (hitCounter - pulseTime / 2) / (pulseTime / 2), 155);
            //     else if (tikiTeam == 3)
            //         teamColar = new Color(50 - 50 * (hitCounter - pulseTime / 2) / (pulseTime / 2), 50 - 50 * (hitCounter - pulseTime / 2) / (pulseTime / 2), 255, 155);
            // }
            // else
            // {
            //     if (tikiTeam == 1)
            //         teamColar = new Color(255, 0, 0, 155);
            //     else if (tikiTeam == 3)
            //         teamColar = new Color(0, 0, 255, 155);
            // }

            Vector2 drawPosition = NPC.Center - screenPos + new Vector2(0, 2.8f);

            spriteBatch.Draw(
                texture,
                drawPosition,
                frame,
                teamColar,
                NPC.rotation,
                origin,
                NPC.scale,
                SpriteEffects.None,
                0f
            );

            // Every few seconds it pulses blue, like something not quite of this world: the sprite lights up and a pale ring swells out of it.
            float pulse = SpiritPulse;
            if (pulse > 0f)
            {
                Color spirit = new Color(90, 170, 255, 0);
                spriteBatch.Draw(texture, drawPosition, frame, spirit * (0.75f * pulse), NPC.rotation, origin, NPC.scale * (1f + 0.06f * pulse), SpriteEffects.None, 0f);
                TotemFx.DrawGlow(spriteBatch, NPC.Center - screenPos, 34f + 40f * (1f - pulse), spirit * (0.5f * pulse));
            }

            // if (hitCounter > 0 && hitCounter < pulseTime) hitCounter++;
            // else if (hitCounter >= pulseTime) hitCounter = 0;
        }
    }
}
