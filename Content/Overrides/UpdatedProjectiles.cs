using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.DataStructures;
using CTG2.Content.Items;
using Terraria.Audio;
using CTG2.Content.ClientSide;
using CTG2.Content.Buffs;
using Microsoft.Xna.Framework;
using CTG2;
using CTG2.Content.Projectiles;
using Microsoft.Extensions.Options;
using CTG2.Content;
using CTG2.Content.Classes;


public class ProjectileOverrides : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private bool playedSoundBoomerangs = false;

    public override bool PreKill(Projectile projectile, int timeLeft)
    {
        if (projectile.type == ProjectileID.NebulaArcanum || projectile.type == 706 || projectile.type == 711 || projectile.type == 666)
        {
            projectile.damage = 0;

            return false;
        }

        if (projectile.type == ProjectileID.LovePotion)
        {
            foreach (Player player in Main.player)
            {
                if (player.active && Vector2.Distance(projectile.Center, player.Center) <= 4 * 16 && player.team == Main.player[projectile.owner].team)
                {
                    var mod = ModContent.GetInstance<CTG2.CTG2>();
                    ModPacket buffPacket = mod.GetPacket();
                    buffPacket.Write((byte)MessageType.RequestAddBuff);
                    buffPacket.Write(player.whoAmI);
                    buffPacket.Write(ModContent.BuffType<Restoration>());
                    buffPacket.Write(4 * 60);
                    buffPacket.Send();
                }
            }
        }

        if (projectile.type == ProjectileID.FoulPotion)
        {
            foreach (Player player in Main.player)
            {
                if (player.active && Vector2.Distance(projectile.Center, player.Center) <= 4 * 16 && player.team == Main.player[projectile.owner].team)
                {
                    var mod = ModContent.GetInstance<CTG2.CTG2>();
                    ModPacket buffPacket = mod.GetPacket();
                    buffPacket.Write((byte)MessageType.RequestAddBuff);
                    buffPacket.Write(player.whoAmI);
                    buffPacket.Write(ModContent.BuffType<Resiliance>());
                    buffPacket.Write(7 * 60);
                    buffPacket.Send();
                }
            }
        }

        return true;
    }

    // Nebula Arcanum and the Electrosphere: mobs get the same 40 ticks between hits from one shot that players do (vanilla uses 8, and 20 for the
    // Nebula sub-shots; the Electrosphere only has a 8-tick immunity shared with everything else the player hits with).
    // The vanilla value is written after the hit hooks run, so the hit is noted here and the longer wait applied on the next tick.
    const int NebulaMobHitCooldown = 40;
    bool[] m_NebulaPending;

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (projectile.type == ProjectileID.NebulaArcanum || projectile.type == ProjectileID.NebulaArcanumSubshot || projectile.type == ProjectileID.Electrosphere)
        {
            m_NebulaPending ??= new bool[Main.maxNPCs];
            m_NebulaPending[target.whoAmI] = true;
        }

        // Javelins daze mobs as well as players (1 second).
        if (projectile.type == ProjectileID.JavelinFriendly && !target.friendly && !target.townNPC)
            target.AddBuff(BuffID.Dazed, 60);
    }

    public override void AI(Projectile projectile)
    {
        if (m_NebulaPending != null)
        {
            for (int i = 0; i < m_NebulaPending.Length; i++)
            {
                if (!m_NebulaPending[i]) continue;
                m_NebulaPending[i] = false;
                projectile.localNPCImmunity[i] = NebulaMobHitCooldown;
            }
        }

        Player player = Main.LocalPlayer;
        // if (projectile.type == 280)
        // {
        //     float scale = 0.5f;

        //     Vector2 center = projectile.Center;

        //     projectile.scale = scale;

        //     projectile.width = (int)(projectile.width * scale);
        //     projectile.height = (int)(projectile.height * scale);

        //     projectile.Center = center;
        // }
        // if (projectile.type == 706)
        // {
        //     float scale = 0.75f;

        //     Vector2 center = projectile.Center;

        //     projectile.scale = scale;

        //     projectile.width = (int)(projectile.width * scale);
        //     projectile.height = (int)(projectile.height * scale);

        //     projectile.Center = center;
        // }
        if (projectile.type == ProjectileID.Electrosphere)
        {
            if (projectile.timeLeft > 240)
            {
                projectile.timeLeft = 240;
            }
        }
        if (projectile.type == ProjectileID.Hellwing)
        {
            if (projectile.timeLeft > 300)
            {
                projectile.timeLeft = 300;
            }
        }
        if (projectile.type == ProjectileID.DripplerFlailExtraBall)
        {
            if (projectile.timeLeft > 150)
            {
                projectile.timeLeft = 150;
            }

            projectile.penetrate = 1;
        }
        if (!playedSoundBoomerangs && (projectile.type == ProjectileID.ThornChakram || projectile.type == ProjectileID.Flamarang))
        {
            SoundEngine.PlaySound(SoundID.Item1, projectile.Center);
            playedSoundBoomerangs = true;
        }
        if (projectile.type == 167 || projectile.type == 169)
            projectile.timeLeft = 0;
        if (projectile.type == ProjectileID.ToxicCloud)
        {
            // Force a new timeLeft value (e.g., 120 ticks = 2 seconds)
            if (projectile.timeLeft > 180)
            {
                projectile.timeLeft = 180;
            }
        }
        if (projectile.type == ProjectileID.BouncyGrenade)
        {
            if (projectile.timeLeft > 60)
            {
                projectile.timeLeft = 60;
            }
        }
        if (projectile.type == ProjectileID.SporeCloud)
        {
            // Force a new timeLeft value (e.g., 120 ticks = 2 seconds)
            if (projectile.timeLeft > 180)
            {
                projectile.timeLeft = 180;
            }

            projectile.penetrate = 1;
        }
        if (projectile.type == ProjectileID.EmeraldBolt)
        {
            if (projectile.timeLeft > 45)
            {
                projectile.timeLeft = 45;
            }
        }
        if (projectile.type == ProjectileID.DiamondBolt)
        {
            if (projectile.timeLeft > 70)
            {
                projectile.timeLeft = 70;
            }
        }
        if (projectile.type == ProjectileID.ApprenticeStaffT3Shot)
        {
            // Force a new timeLeft value (e.g., 120 ticks = 2 seconds)
            projectile.penetrate = 5;
        }
        if (projectile.type == ProjectileID.NebulaArcanum)
        {
            if (projectile.timeLeft > 5 * 60)
            {
                projectile.timeLeft = 5 * 60;
            }
        }
        if (projectile.type == ProjectileID.LaserMachinegunLaser)
        {
            if (projectile.timeLeft > 65)
            {
                projectile.timeLeft = 65;
            }
        }
        if (projectile.type == 41)
        {
            projectile.extraUpdates = 1;
        }
        if (projectile.type == 1006) // shimmer arrow
        {
            // Only apply if charge < 30
            if (projectile.localAI[0] < 30f)
            {
                projectile.extraUpdates = 1;
            }
        }
        if (projectile.type == ProjectileID.ThornChakram)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile barrier = Main.projectile[i];

                if (barrier.type == ModContent.ProjectileType<HexagonalBarrierProjectile>())
                {
                    HexagonalBarrierProjectile barrierProj = barrier.ModProjectile as HexagonalBarrierProjectile;
                    if (projectile.Hitbox.Intersects(barrier.Hitbox) && barrierProj.alive && barrierProj.teamCheck)
                    {
                        barrierProj.alive = false;
                        if (projectile.ai[1] > 40)
                        {
                            projectile.ai[0] = 1;
                            projectile.netUpdate = true;
                        }
                        else
                        {
                            projectile.velocity.X *= -1f;
                            projectile.velocity.Y *= -1f;
                        }

                        // Optional: play a sound or spawn dust for feedback
                        SoundEngine.PlaySound(SoundID.Dig, projectile.Center);
                        break;
                    }
                }
            }
        }
        if (projectile.type == ProjectileID.Flamarang || projectile.type == ProjectileID.Bananarang) 
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile barrier = Main.projectile[i];

                if (barrier.type == ModContent.ProjectileType<HexagonalBarrierProjectile>())
                {
                    HexagonalBarrierProjectile barrierProj = barrier.ModProjectile as HexagonalBarrierProjectile;
                    if (projectile.Hitbox.Intersects(barrier.Hitbox) && barrierProj.alive && barrierProj.teamCheck)
                    {
                        barrierProj.alive = false;
                        projectile.ai[0] = 1;
                        projectile.netUpdate = true;
                        projectile.velocity.X *= -0.8f;
                        projectile.velocity.Y *= -0.8f;

                        // Optional: play a sound or spawn dust for feedback
                        SoundEngine.PlaySound(SoundID.Dig, projectile.Center);
                        break;
                    }
                }
            }
        }
        if (projectile.type == ProjectileID.NebulaBlaze2)
        {
            Player owner = Main.player[projectile.owner];
            foreach (Player play in Main.player)
            {
                if (play.active && !play.dead && !play.ghost && play.team != 0 && projectile.Hitbox.Intersects(play.Hitbox))
                {
                    projectile.Kill();

                    if (owner.team == play.team)
                    {
                        var mod = ModContent.GetInstance<CTG2.CTG2>();
                        ModPacket packetBuff = mod.GetPacket();
                        packetBuff.Write((byte)MessageType.RequestAddBuff);
                        packetBuff.Write(play.whoAmI);
                        packetBuff.Write(BuffID.NebulaUpDmg1);
                        packetBuff.Write(3 * 60);
                        packetBuff.Send();
                    }

                    break;
                }
            }
        }
        if (projectile.type == 700) //kill ghast projectiles
        {
            projectile.Kill();
        }
        if (projectile.type == ProjectileID.NebulaArcanumExplosionShot) //Might have to ovveride the subshot shards as well
        {
            projectile.damage = 0; //make explosion 0 damage
            projectile.scale = 0;
            projectile.Kill();
        }
        if (projectile.type == ProjectileID.NebulaArcanumSubshot)
        {
            projectile.damage = 0;
            projectile.scale = 0;
            projectile.Kill();
        }
        if (projectile.type == ProjectileID.NebulaArcanumExplosionShotShard)
        {
            projectile.damage = 0;
            projectile.scale = 0;
            projectile.Kill();
        } //If nebula code doesnt work we have to kill the projectiles onspawn
        
    }


    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        // Spears hit each mob once per thrust. Without this a mob's 10-tick hit immunity ends mid-thrust and the naginata hits twice
        // (players are protected by the projectile's own 40-tick player immunity).
        if (projectile.type == ProjectileID.Electrosphere)
            projectile.usesLocalNPCImmunity = true; // so the wait set in AI below is checked per shot (the hit cooldown itself is not used)

        if (projectile.type == ProjectileID.CobaltNaginata || projectile.type == ModContent.ProjectileType<PolearmProjectile>()
         || projectile.type == ProjectileID.ShadowFlame // the Black Mage's doll: it hit the same mob again every 10 ticks
         || projectile.type == ProjectileID.DD2PhoenixBowShot // the Phoenix's phantom: same
         || projectile.type == ProjectileID.TheRottedFork) // the Rotted Fork's spear: same
        {
            projectile.usesLocalNPCImmunity = true;
            projectile.localNPCHitCooldown = -1;
        }

        if (projectile.type == 700) // Ghast
        {
            projectile.scale = 0f;
            projectile.damage = 0;
            projectile.alpha = 255;
            projectile.tileCollide = false;
            projectile.timeLeft = 1; // dies almost instantly
        }
        if (projectile.type == ProjectileID.NebulaArcanumExplosionShot)
        {
            projectile.damage = 0; //second check in case first fails for nebula epxlosion
            projectile.knockBack = 0f;
            projectile.scale = 0.1f;
        }
        if (projectile.type == 513)
        {
            projectile.damage = 31;
        }
        if (projectile.type == ProjectileID.IceSickle || projectile.type == ProjectileID.ChlorophyteOrb
         || projectile.type == ProjectileID.DemonScythe || projectile.type == ProjectileID.DripplerFlailExtraBall)
        {
            projectile.penetrate = 1;
        }
        
    //     if (projectile.type != ProjectileID.ToxicCloud &&
    //         projectile.type != ProjectileID.ToxicCloud2 &&
    //         projectile.type != ProjectileID.ToxicCloud3)
    //         return;

    //     // Only kill clouds that came from the ToxicFlask projectile
    //    if (source is EntitySource_Parent parentSource &&
    //     parentSource.Entity is Projectile parent &&
    //     parent.type == ProjectileID.ToxicFlask)
    //     {
    //         projectile.active = false;
    //         projectile.timeLeft = 0;
    //         NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, projectile.whoAmI);
    //     }
    }   
}


public class ModifyHurtModPlayer : ModPlayer
{
    public override bool CanHitPvp(Item item, Player target)
    {
        if (target.ghost)
            return false;

        return base.CanHitPvp(item, target);
    }


    public override bool CanHitPvpWithProj(Projectile proj, Player target)
    {
        if (target.ghost)
            return false;

        return base.CanHitPvpWithProj(proj, target);
    }

    /// <summary>Projectiles that never knock a player back. Checked on the victim's own client, against the hit's own damage source, so it needs no packet.</summary>
    private static bool NoKnockbackProjectile(int type)
        => type == ProjectileID.EmeraldBolt || type == ModContent.ProjectileType<SpaceSplitterProjectile>()
        || type == ModContent.ProjectileType<SittingDuckBobber>() || type == ProjectileID.ThunderSpearShot
        || type == ProjectileID.Electrosphere || type == ProjectileID.ElectrosphereMissile
        || type == ProjectileID.ChlorophyteOrb;

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        var source = modifiers.DamageSource;

        if (NoKnockbackProjectile(source.SourceProjectileType))
            modifiers.Knockback *= 0f;

        if (source.SourceProjectileLocalIndex >= 0 && source.SourceProjectileLocalIndex < Main.maxProjectiles)
        {
            Projectile proj = Main.projectile[source.SourceProjectileLocalIndex];

            if (proj.active
                && proj.type == source.SourceProjectileType
                && proj.ModProjectile is AmalgamatedHandProjectile1 flail)
            {
                if (flail.IsSpinning)
                {
                    modifiers.SourceDamage *= 0.5f;
                    modifiers.Knockback *= 0f; // no knockback while spinning
                }
                else
                {
                    // Chained throws do less (see AmalgamatedHandPlayer); the penalty rides on the flail so this client sees the owner's value.
                    modifiers.SourceDamage *= 1f - flail.CurDamagePenalty / AmalgamatedHandProjectile1.DamagePenaltyScale;
                }
            }
        }
    }

    [System.Obsolete]
    public override void OnHurt(Player.HurtInfo info)
    {
        var modPlayer = Player.GetModPlayer<PlayerManager>();
        int attackerIndex = info.DamageSource.SourcePlayerIndex;
        int projIndex = info.DamageSource.SourceProjectileLocalIndex;

        // OnHurt re-fires on the server and on every remote client. Now that it's synced, gate them so they still fire once
        bool attackerIsLocal = attackerIndex == Main.myPlayer;

        // Fisherman: being hit cancels a hook that has caught on something, like foliage tendrils (a Miner pickaxe hit doesn't).
        bool hitByPickaxe = attackerIndex >= 0 && attackerIndex < Main.maxPlayers
            && (Main.player[attackerIndex].HeldItem.type == ModContent.ItemType<UpgradedShardstonePickaxe>()
                || Main.player[attackerIndex].HeldItem.type == ModContent.ItemType<ShardstonePickaxe>());
        if (!hitByPickaxe && Player.whoAmI == Main.myPlayer)
        {
            foreach (Projectile hook in Main.projectile)
            {
                if (hook.active && hook.owner == Player.whoAmI && hook.type == ProjectileID.FishHook && hook.ai[0] == 2f)
                    hook.Kill();
            }
        }

        // attackerIndex is -1 (or 255) for projectiles fired by NPCs, which have no attacking player to look at.
        if (projIndex >= 0 && projIndex < Main.maxProjectiles && attackerIndex >= 0 && attackerIndex < Main.maxPlayers)
        {
            Projectile proj = Main.projectile[projIndex];

            if (Main.player[attackerIndex].HeldItem.type != ModContent.ItemType<UpgradedShardstonePickaxe>()
             && Main.player[attackerIndex].HeldItem.type != ModContent.ItemType<ShardstonePickaxe>())
            {
                foreach (Projectile proje in Main.projectile)
                {
                    if (proje.active && proje.owner == Player.whoAmI && proje.type == ModContent.ProjectileType<FoliageTendrilsProjectile>())
                    {
                        var tendril = proje.ModProjectile as FoliageTendrilsProjectile;
                        if (tendril != null && tendril.latched)
                        {
                            proje.Kill();
                        }
                    }
                }
            }
        }

        bool isPickaxe = info.DamageSource.SourceItem != null && (
            info.DamageSource.SourceItem.type == ModContent.ItemType<ShardstonePickaxe>() ||
            info.DamageSource.SourceItem.type == ModContent.ItemType<UpgradedShardstonePickaxe>()
        );

        // if (Player.HasBuff(ModContent.BuffType<Kenophobia>()) && Player.HasBuff(ModContent.BuffType<Stygiophobia>()) && !isPickaxe && Player.statLife > 0)
        // {
        //     int initialHealth = Player.statLife;

        //     Player.statLife -= 3;

        //     CombatText.NewText(Player.getRect(), Color.Red, 3);

        //     if (initialHealth <= 3)
        //     {
        //         PlayerDeathReason reason = PlayerDeathReason.ByCustomReason("Archer passive ability extra damage");
        //         reason.SourceItem = info.DamageSource.SourceItem;
        //         reason.SourcePlayerIndex = info.DamageSource.SourcePlayerIndex;
        //         reason.SourceProjectileType = info.DamageSource.SourceProjectileType;

        //         Player.KillMe(reason, 3, 0);
        //     }
        // }

        // Ninja section
        if (attackerIndex >= 0 && attackerIndex < Main.maxPlayers && info.DamageSource.SourceProjectileType == ModContent.ProjectileType<ThrowingStarsProjectile>() && Player.whoAmI == Main.myPlayer)
        {
            Player attacker = Main.player[attackerIndex];
            attacker.AddBuff(ModContent.BuffType<Hypervision>(), 60);

            ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
            packet.Write((byte)CTG2.MessageType.RequestAddBuff);
            packet.Write(attacker.whoAmI);
            packet.Write(ModContent.BuffType<Hypervision>());
            packet.Write(60);
            packet.Send();

            ModPacket packetMana = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
            packetMana.Write((byte)CTG2.MessageType.RequestMana);
            packetMana.Write(attacker.whoAmI);
            packetMana.Write(7);
            packetMana.Send();
        }

        // Alchemist section
        if (info.DamageSource.SourceProjectileType == ModContent.ProjectileType<SpaceSplitterProjectile>())
        {
            if (projIndex >= 0 && projIndex < Main.maxProjectiles)
            {
                Projectile hurtProjectile = Main.projectile[projIndex];

                if (hurtProjectile.active && hurtProjectile.type == ModContent.ProjectileType<SpaceSplitterProjectile>())
                {
                    Player owner = Main.player[info.DamageSource.SourcePlayerIndex];
                    Vector2 dest = Player.position;

                    var mod = ModContent.GetInstance<CTG2.CTG2>();
                    ModPacket packet = mod.GetPacket();
                    packet.Write((byte)MessageType.RequestTeleport);
                    packet.Write(owner.whoAmI);
                    packet.Write((int)dest.X);
                    packet.Write((int)dest.Y);
                    packet.Send();

                    SoundEngine.PlaySound(SoundID.Item8, owner.Center);

                    hurtProjectile.Kill();
                }
            }
        }

        if (info.DamageSource.SourceItem != null && info.DamageSource.SourceItem.type == ItemID.TragicUmbrella)
        {
            Player.AddBuff(ModContent.BuffType<Endangered>(), 15 * 60);
        }

        if (Player.HasBuff(ModContent.BuffType<Endangered>()) && !isPickaxe && Player.statLife > 0 && info.Damage >= 8)
        {
            int initialHealth = Player.statLife;

            Player.statLife -= 4;

            CombatText.NewText(Player.getRect(), Color.Red, 4);

            if (initialHealth <= 4)
            {
                PlayerDeathReason reason = PlayerDeathReason.ByCustomReason("Ninja umbrella extra damage");
                reason.SourceItem = info.DamageSource.SourceItem;
                reason.SourcePlayerIndex = info.DamageSource.SourcePlayerIndex;
                reason.SourceProjectileType = info.DamageSource.SourceProjectileType;

                Player.KillMe(reason, 4, 0);
            }
        }

        if (Player.whoAmI == Main.myPlayer && modPlayer.currentClass.Name == "Paladin")
        {
            if (Player.HeldItem.type == 4760 && Main.mouseRight) // Paladin buffs when hit
            {
                Player.AddBuff(BuffID.Honey, 400);
                Player.AddBuff(BuffID.Regeneration, 400); //check if honey buff even works later
                Player.AddBuff(ModContent.BuffType<Retaliation>(), 30);
            }
        }
        if (info.DamageSource.SourceProjectileType == 229)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Tiki Priest")
            {
                // Each orb hit fills nature energy and sends a leaf to heal the nearest teammate (if there is one close enough).
                attacker.GetModPlayer<TikiPlayer>().AddNature(TikiPlayer.NaturePerOrbHit);

                TikiLeaf.Spawn(attacker, Player.Center);
            }
            Player.ClearBuff(BuffID.Poisoned);
        }
        if (info.DamageSource.SourceProjectileType == ProjectileID.EmeraldBolt)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Tree")
            {
                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestHeal);
                packet.Write(attacker.whoAmI);
                packet.Write(6);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == ProjectileID.ApprenticeStaffT3Shot)
        {
            Player.AddBuff(ModContent.BuffType<Transmutated>(), 60);
            Player.AddBuff(BuffID.Cursed, 60);
        }
        if (info.DamageSource.SourceProjectileType == 732)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Psychic")
            {
                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestMana);
                packet.Write(attacker.whoAmI);
                packet.Write(10);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == ProjectileID.LaserMachinegunLaser
         || info.DamageSource.SourceProjectileType == ProjectileID.ElectrosphereMissile)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Astronaut")
            {
                int amount = attacker.HasBuff(BuffID.MagicPower) ? 4 : 2;
                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestMana);
                packet.Write(attacker.whoAmI);
                packet.Write(amount);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == ProjectileID.JavelinFriendly)
        {
            Player.AddBuff(BuffID.Dazed, 60);
        }
        if (info.DamageSource.SourceProjectileType == 153)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Mutant")
            {
                attacker.AddBuff(2, 120);
                attacker.AddBuff(48, 240);
                attacker.AddBuff(58, 120);

                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(2);
                packet.Write(120);
                packet.Send();

                packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(48);
                packet.Write(240);
                packet.Send();

                packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(58);
                packet.Write(120);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == ModContent.ProjectileType<PolearmProjectile>())
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Gladiator")
            {
                attacker.AddBuff(BuffID.Ironskin, 120);

                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(5);
                packet.Write(120);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == ProjectileID.DD2FlameBurstTowerT2Shot)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Phoenix")
            {
                attacker.AddBuff(BuffID.StarInBottle, 120);

                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(158);
                packet.Write(120);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == 273)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Leech")
            {
                attacker.AddBuff(58, 90);

                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(58);
                packet.Write(90);
                packet.Send();
            }
        }
        if (info.DamageSource.SourceProjectileType == 304)
        {
            Player attacker = Main.player[attackerIndex];
            var attackerPlayer = attacker.GetModPlayer<PlayerManager>();
            if (attackerIsLocal && attackerPlayer.currentClass.Name == "Leech")
            {
                attacker.AddBuff(2, 90);
                attacker.AddBuff(5, 90);
                attacker.AddBuff(7, 90);
                attacker.AddBuff(114, 90);

                ModPacket packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(2);
                packet.Write(90);
                packet.Send();

                packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(5);
                packet.Write(90);
                packet.Send();

                packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(7);
                packet.Write(90);
                packet.Send();

                packet = ModContent.GetInstance<CTG2.CTG2>().GetPacket();
                packet.Write((byte)CTG2.MessageType.RequestAddBuff);
                packet.Write(attacker.whoAmI);
                packet.Write(114);
                packet.Write(90);
                packet.Send();
            }
        }

        Player.ClearBuff(BuffID.Ichor);
        Player.ClearBuff(BuffID.Poisoned);
    }
}
