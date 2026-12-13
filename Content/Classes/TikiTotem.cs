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
                        SoundEngine.PlaySound(totemCrumble.WithVolumeScale(Main.soundVolume * 3f), npc.Center);

                        int tikiTeam = (int)npc.ai[0];

                        if (tikiTeam == 1)
                            for (int i = 0; i < 5; i++)
                                Dust.NewDust(npc.position, npc.width, npc.height, 90);
                        else if (tikiTeam == 3)
                            for (int i = 0; i < 5; i++)
                                Dust.NewDust(npc.position, npc.width, npc.height, 88);
                    }
                    else if (npc.type == ModContent.NPCType<StationaryBeast>())
                        SoundEngine.PlaySound(SoundID.NPCDeath1, npc.Center);
                }

                previousLife = npc.life;
            }
    }


    public class TikiTotem : ModNPC
    {
        public const int AuraRadiusTiles = 14;
        public const float AuraRadiusPixels = AuraRadiusTiles * 16f;
        private const float AuraRadiusPixelsSquared = AuraRadiusPixels * AuraRadiusPixels;

        private float healFrameGap = 120;
        //private int hitCounter = 0;
        private float frameCount = 0;
        private float firstFrame = 0;
        private int totemTeam = 0;
        private int maxHP = 200;

        /// <summary>Frames between 1 HP of decay: a full totem lasts 200 x 9 = 1800 frames, 30 seconds, and a part-full one proportionally less.</summary>
        private const int DecayFrames = 9;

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

        /// <summary>Server: marks a freshly spawned totem as <paramref name="owner"/>'s, starting at <paramref name="percent"/> of its full health.</summary>
        public static void Claim(NPC npc, int owner, int percent)
        {
            npc.ai[1] = owner + 1;
            if (percent > 0 && percent < 100)
                npc.life = System.Math.Max(1, (int)System.Math.Round(npc.lifeMax * percent / 100f));
            npc.netUpdate = true;
        }

        /// <summary>
        /// Server: a bolt fired from the totem costs this percent of its full health. Only the owner can spend it, and a totem that cannot
        /// afford the whole bolt is broken by it.
        /// </summary>
        public static void Spend(NPC npc, int sender, int percent, bool spore)
        {
            if (!npc.active || npc.ModNPC is not TikiTotem || OwnerOf(npc) != sender) return;

            // ai[2] counts the shots (times two, plus one for a spore cloud) so every client can flash the totem when it changes.
            npc.ai[2] = ((int)npc.ai[2] / 2 + 1) * 2 + (spore ? 1 : 0);

            int cost = (int)System.Math.Round(npc.lifeMax * percent / 100f);
            if (percent >= 100 || npc.life <= cost)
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

            SoundEngine.PlaySound(SoundID.NPCHit42, NPC.Center);

            //hitCounter = 1;
        }


        public override void AI()
        {
            if (frameCount % DecayFrames == 0) NPC.life--;

            // It stays exactly where it was raised.
            NPC.velocity = Vector2.Zero;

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
                Dust dust = Dust.NewDustPerfect(NPC.Center, flashSpore ? DustID.GemSapphire : DustID.GemEmerald, velocity, 100, default, 1.5f);
                dust.noGravity = true;
            }

            Lighting.AddLight(NPC.Center, flashSpore ? new Vector3(0.3f, 0.6f, 1.2f) : new Vector3(0.3f, 1.2f, 0.5f));
        }

        /// <summary>Motes of green light rising out of the ground at the edge of the aura, and a few drifting up the totem.</summary>
        private void SpawnAmbientEffects()
        {
            if (frameCount % 5 == 0 && ModContent.GetInstance<CTG2Config>().EnabledTikiTotemRangeRing)
            {
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                float radius = AuraRadiusPixels * Main.rand.NextFloat(0.55f, 1f);
                Dust mote = Dust.NewDustPerfect(NPC.Center + angle.ToRotationVector2() * radius, DustID.GemEmerald, new Vector2(0f, -Main.rand.NextFloat(0.3f, 0.9f)), 150, default, Main.rand.NextFloat(0.7f, 1.1f));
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
                Dust spark = Dust.NewDustPerfect(NPC.Center + new Vector2(Main.rand.NextFloat(-9f, 9f), 12f), DustID.GemEmerald, new Vector2(0f, -0.8f), 120, default, 0.9f);
                spark.noGravity = true;
            }

            Lighting.AddLight(NPC.Center, 0.12f, 0.5f, 0.2f);
        }


        public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            if (ModContent.GetInstance<CTG2Config>().EnabledTikiTotemRangeRing)
                TotemFx.DrawAura(spriteBatch, NPC.Center - screenPos, AuraRadiusPixels, frameCount);

            TotemFx.DrawGlow(spriteBatch, NPC.Center - screenPos, 46f + 4f * MathF.Sin(frameCount * 0.05f), new Color(60, 255, 120, 0) * 0.35f);

            if (flashFrames > 0)
            {
                float t = flashFrames / (float)FlashDuration;
                Color flash = flashSpore ? new Color(70, 170, 255, 0) : new Color(90, 255, 130, 0);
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
