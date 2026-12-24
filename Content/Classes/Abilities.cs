using ClassesNamespace;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures; 
using Terraria.GameContent;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Audio;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Runtime.CompilerServices;
using CTG2.Content.ClientSide;
using CTG2.Content.ServerSide;
using CTG2.Content.Functionality;
using CTG2.Content.Buffs;
using CTG2.Content.Classes;
using CTG2.Content.Items;
using CTG2.Content.NPCs;

namespace CTG2.Content
{
    public class Abilities : ModPlayer
    {
        public const int ClownSwapRadiusTiles = 20;
        public const float ClownSwapRadiusPixels = ClownSwapRadiusTiles * 16f;
        public const float ClownSwapRadiusPixelsSquared = ClownSwapRadiusPixels * ClownSwapRadiusPixels;
        public const int WhiteMageHealRadiusTiles = 16;
        public const float WhiteMageHealRadiusPixels = WhiteMageHealRadiusTiles * 16f;
        public const float WhiteMageHealRadiusPixelsSquared = WhiteMageHealRadiusPixels * WhiteMageHealRadiusPixels;
        private const int PsychicChaosLockoutTicks = 10 * 60;
        private static readonly int[] PsychicBuffs = new int[] { 178, 196, 117, 7 };

        public int cooldown = 0;
        public int cooldown2 = 0;
        public int cooldown3 = 0;
        private bool playedSound = false;
        public uint class1LastUsedCounter = 0;
        public bool class1UsedLuminite = true;
        private int class1EndTimer = -1;
        public int class2PassiveCounter = 0;
        public int class2AbilityTimer = -1;

        public int class3SpawnTimer = -1;
        public bool class3PendingSpawn = false;

        public int class4BuffTimer = -1;
        public bool class4PendingBuffs = false;
        public bool class4PowerShot = false;

        public int class5EndTimer = -1;
        public bool class5PendingBuffs = false;

        public int class7HitCounter = 0;
        public int class7EndTimer = -1;

        public int class8HP = 0;
        public bool psychicActive = false;
        public float class10PendingMinecart = 0f; // 0 = no pending boost, ±1 = direction

        public int class11EndTimer = -1;

        public int class12SwapTimer = -1;
        public int class12ClosestDist = 99999;
        public Player class12ClosestPlayer = null;

        public int class13EndTimer = -1;

        public int class15AbilityTimer = -1;

        public CtgClass class16RushData;
        public CtgClass class16RegenData;

        public int class17EndTimer = -1;
        public int class18EndTimer = -1;

        public bool initializedMutant;
        public int mutantState = 1;

        SoundStyle abilityReady = new SoundStyle("CTG2/Content/Classes/AbilityReady");
        SoundStyle ability2Ready = new SoundStyle("CTG2/Content/Classes/Ability2Ready");
        SoundStyle ability3Ready = new SoundStyle("CTG2/Content/Classes/Ability3Ready");

        private bool IsPlayerWithinClownSwapRadius(Player other)
        {
            if (!other.active || other.dead || other.whoAmI == Player.whoAmI)
                return false;

            return Vector2.DistanceSquared(Player.Center, other.Center) <= ClownSwapRadiusPixelsSquared;
        }

        public bool IsValidClownSwapTarget(Player other)
        {
            if (!IsPlayerWithinClownSwapRadius(other) || other.ghost || other.team == 0 || Player.team == 0)
                return false;

            return Player.team != other.team;
        }

        public bool HasClownSwapTargetInRange()
        {
            foreach (Player other in Main.player)
            {
                if (IsValidClownSwapTarget(other))
                    return true;
            }

            return false;
        }

        private bool IsPlayerWithinWhiteMageHealRadius(Player other)
        {
            if (!other.active || other.dead || other.whoAmI == Player.whoAmI)
                return false;

            return Vector2.DistanceSquared(Player.Center, other.Center) <= WhiteMageHealRadiusPixelsSquared;
        }

        public bool IsValidWhiteMageHealTarget(Player other)
        {
            return IsPlayerWithinWhiteMageHealRadius(other) && Player.team == other.team;
        }

        public bool HasWhiteMageHealTargetInRange()
        {
            foreach (Player other in Main.player)
            {
                if (IsValidWhiteMageHealTarget(other))
                    return true;
            }

            return false;
        }


        private int GetItemIDByName(string itemName)
        {
            for (int i = 5546; i < ItemLoader.ItemCount; i++)
            {
                ModItem modItem = ItemLoader.GetItem(i);
                if (modItem != null && modItem.Name.Equals(itemName.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private void SetInventory(CtgClass classData, bool rmoot)
        {
            // Max health is left alone: it comes from the class's health plus the level bonus (setting it to the class's 100 here clamped a levelled-up Mutant down to 100).
            Player.statManaMax2 = classData.ManaPoints;

            List<ItemData> classItems = classData.InventoryItems;

            for (int b = 0; b < Player.inventory.Length; b++)
            {
                if (Player.inventory[b].type == ModContent.ItemType<RottedSpine>() && rmoot)
                {
                    Item newItem = new Item();
                    newItem.SetDefaults(GetItemIDByName("Amalgamated Hand"));
                    newItem.stack = 1;
                    Player.inventory[b] = newItem;
                }
                else if (Player.inventory[b].type == ModContent.ItemType<AmalgamatedHand>() && !rmoot) //use GetItemIDByName for Amalgamated Hand
                {
                    Item newItem = new Item();
                    newItem.SetDefaults(ModContent.ItemType<RottedSpine>());
                    newItem.stack = 1;
                    Player.inventory[b] = newItem;
                }
                else if (Player.inventory[b].type == ItemID.AnkletoftheWind || Player.inventory[b].type == ItemID.CrimsonHelmet || Player.inventory[b].type == ItemID.CrimsonScalemail || Player.inventory[b].type == ItemID.CrimsonGreaves ||
                         Player.inventory[b].type == ItemID.CharmofMyths || Player.inventory[b].type == ItemID.WormScarf || Player.inventory[b].type == ItemID.FireGauntlet || Player.inventory[b].type == ItemID.FrozenTurtleShell ||
                         Player.inventory[b].type == ItemID.BlizzardinaBottle || Player.inventory[b].type == ItemID.EoCShield || Player.inventory[b].type == ItemID.Magiluminescence || Player.inventory[b].type == ItemID.DestroyerEmblem ||
                         Player.inventory[b].type == ItemID.DevilHorns || Player.inventory[b].type == ItemID.FlowerBoyShirt || Player.inventory[b].type == ItemID.FlowerBoyPants || Player.inventory[b].type == ItemID.LizardTail ||
                         Player.inventory[b].type == ItemID.ApprenticeScarf || Player.inventory[b].type == ItemID.Yoraiz0rDarkness || Player.inventory[b].type == 5558 || Player.inventory[b].type == 4772 || 
                         Player.inventory[b].type == 1839 || Player.inventory[b].type == 1748 || Player.inventory[b].type == ItemID.Mushroom || Player.inventory[b].type == 4663 || Player.inventory[b].type == 1007 ||
                         Player.inventory[b].type == 1019 || Player.inventory[b].type == 1018 || Player.inventory[b].type == 3016 || Player.inventory[b].type == 926)
                {
                    Item newItem = new Item();
                    newItem.TurnToAir();
                    Player.inventory[b] = newItem;
                }
            }

            // The Anklet must not be stashed through a swap in the trash slot or on the cursor either.
            if (Player.trashItem.type == ItemID.AnkletoftheWind)
                Player.trashItem.TurnToAir();

            if (Player.whoAmI == Main.myPlayer && Main.mouseItem.type == ItemID.AnkletoftheWind)
                Main.mouseItem.TurnToAir();

            for (int c = 0; c < Player.armor.Length; c++)
            {
                var itemData = classItems[Player.inventory.Length + c];
                Item newItem = new Item();
                newItem.SetDefaults(itemData.Type);
                newItem.stack = itemData.Stack;
                newItem.Prefix(itemData.Prefix);

                Player.armor[c] = newItem;
                // if (Player.armor[c].type == ItemID.EoCShield && Player.GetModPlayer<ClassSystem>().simpleDashSelected) {
                //     Item simpledash = new Item(5558,1,0);
                //     Player.armor[c] = simpledash;
                // }
            }

            for (int cc = 0; cc < Player.dye.Length; cc++)
            {
                var itemData = classItems[Player.inventory.Length + Player.armor.Length + cc];
                Item newItem = new Item();
                newItem.SetDefaults(itemData.Type);
                newItem.stack = itemData.Stack;
                newItem.Prefix(itemData.Prefix);

                Player.dye[cc] = newItem;
            }

            for (int d = 0; d < Player.miscEquips.Length; d++)
            {
                var itemData = classItems[Player.inventory.Length + Player.dye.Length +Player.armor.Length + d];
                Item newItem = new Item();
                newItem.SetDefaults(itemData.Type);
                newItem.stack = itemData.Stack;
                newItem.Prefix(itemData.Prefix);

                Player.miscEquips[d] = newItem;
            }

            for (int e = 0; e < Player.miscDyes.Length; e++)
            {
                var itemData = classItems[Player.inventory.Length +Player.armor.Length + Player.dye.Length + Player.miscEquips.Length + e];
                Item newItem = new Item();
                newItem.SetDefaults(itemData.Type);
                newItem.stack = itemData.Stack;
                newItem.Prefix(itemData.Prefix);

                Player.miscDyes[e] = newItem;
            }

            Player.trashItem = new Item();
            Main.mouseItem = new Item();
        }

        private int TryAddItemToInventory(Player target, int itemType, int amount)
        {
            if (amount <= 0)
                return 0;

            int remaining = amount;
            int maxStack = ContentSamples.ItemsByType[itemType].maxStack;

            bool isCoin = itemType == ItemID.CopperCoin
                         || itemType == ItemID.SilverCoin
                         || itemType == ItemID.GoldCoin
                         || itemType == ItemID.PlatinumCoin;
            bool isAmmo = ContentSamples.ItemsByType[itemType].ammo > 0;

            // Top off existing stacks of the same item (anywhere)
            for (int i = 0; i < target.inventory.Length && remaining > 0; i++)
            {
                Item it = target.inventory[i];
                if (it != null && it.type == itemType && it.stack < maxStack)
                {
                    int space = maxStack - it.stack;
                    int take = Math.Min(space, remaining);
                    it.stack += take;
                    remaining -= take;
                }
            }

            const int reservedCoins = 4;
            const int reservedAmmo = 4;
            const int preferredCoinStartIndex = 50; // first coin slot index
            int invLen = target.inventory.Length;
            int coinStart;
            int ammoStart;

            if (invLen > preferredCoinStartIndex + reservedCoins + reservedAmmo - 1)
            {
                coinStart = preferredCoinStartIndex;
                ammoStart = coinStart + reservedCoins;
            }
            else
            {
                int totalReserved = reservedCoins + reservedAmmo;
                coinStart = Math.Max(0, invLen - totalReserved);
                ammoStart = coinStart + reservedCoins;
            }

            coinStart = Math.Min(Math.Max(0, coinStart), invLen);
            ammoStart = Math.Min(Math.Max(coinStart, ammoStart), invLen);

            // Fill non-reserved slots first (never touch reserved coin/ammo slots for non-coin/non-ammo items)
            for (int i = 0; i < coinStart && remaining > 0; i++)
            {
                Item it = target.inventory[i];
                if (it == null || it.type == ItemID.None)
                {
                    int give = Math.Min(remaining, maxStack);
                    Item newItem = new Item();
                    newItem.SetDefaults(itemType);
                    newItem.stack = give;
                    target.inventory[i] = newItem;
                    remaining -= give;
                }
            }

            // If item is a coin, try coin reserved slots (only coins)
            if (remaining > 0 && isCoin)
            {
                for (int i = coinStart; i < Math.Min(coinStart + reservedCoins, invLen) && remaining > 0; i++)
                {
                    Item it = target.inventory[i];
                    if (it != null && it.type == itemType && it.stack < maxStack)
                    {
                        int space = maxStack - it.stack;
                        int take = Math.Min(space, remaining);
                        it.stack += take;
                        remaining -= take;
                    }
                    else if (it == null || it.type == ItemID.None)
                    {
                        int give = Math.Min(remaining, maxStack);
                        Item newItem = new Item();
                        newItem.SetDefaults(itemType);
                        newItem.stack = give;
                        target.inventory[i] = newItem;
                        remaining -= give;
                    }
                }
            }

            // If item is ammo, try ammo reserved slots (only ammo)
            if (remaining > 0 && isAmmo)
            {
                for (int i = ammoStart; i < Math.Min(ammoStart + reservedAmmo, invLen) && remaining > 0; i++)
                {
                    Item it = target.inventory[i];
                    if (it != null && it.type == itemType && it.stack < maxStack)
                    {
                        int space = maxStack - it.stack;
                        int take = Math.Min(space, remaining);
                        it.stack += take;
                        remaining -= take;
                    }
                    else if (it == null || it.type == ItemID.None)
                    {
                        int give = Math.Min(remaining, maxStack);
                        Item newItem = new Item();
                        newItem.SetDefaults(itemType);
                        newItem.stack = give;
                        target.inventory[i] = newItem;
                        remaining -= give;
                    }
                }
            }

            // Server sync if anything changed
            if (remaining != amount && Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, target.whoAmI);
            }

            return remaining;
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            int projectileType = info.DamageSource.SourceProjectileType;
            int attackerIndex = info.DamageSource.SourcePlayerIndex;

            if (attackerIndex >= 0 && attackerIndex < Main.maxPlayers)
            {
                Player attacker = Main.player[attackerIndex];
                if (attacker.active && !attacker.dead)
                {
                    var attackerManager = attacker.GetModPlayer<PlayerManager>();
                    int selectedClass = attackerManager.currentClass.AbilityID;

                    bool grantRngManHit =
                        selectedClass == 19
                        && attacker.team != Player.team
                        && attackerIndex == Main.myPlayer;

                    if (grantRngManHit)
                    {
                        int itemType = BannedItemGlobal.GetNonBannedRandomItemType();
                        int amount = ContentSamples.ItemsByType[itemType].maxStack;

                        int remaining = TryAddItemToInventory(attacker, itemType, amount);

                        if (remaining > 0)
                        {
                            attacker.QuickSpawnItem(null, itemType, remaining);
                        }
                    }
                }
            }

            if (Player.whoAmI != Main.myPlayer) return;

            var selectedClassPlayer = Player.GetModPlayer<PlayerManager>();

            if (selectedClassPlayer.currentClass.AbilityID == 2 && Player.HasBuff(BuffID.Swiftness))
            {
                Player.ClearBuff(BuffID.Swiftness);
                Player.ClearBuff(BuffID.Weak);
                Player.ClearBuff(BuffID.Silenced);

                NinjaAbilityDeequip();
            }

            if (attackerIndex >= 0 && attackerIndex < Main.maxPlayers)
            {
                Player attacker = Main.player[attackerIndex];
                int damage = info.Damage;
                // var attackerManager = attacker.GetModPlayer<PlayerManager>();

                switch (projectileType)
                {
                    // case ProjectileID.HellfireArrow: // Archer ability
                    //     if (attacker.HasBuff(320) && attacker.team != Player.team)
                    //     {
                    //         Player.AddBuff(30, 60);
                    //         Player.AddBuff(44, 60);
                    //     }
                    //     break;

                    case 273:
                    case 304: // Leech ability
                        if (attacker.HasBuff(320) && attacker.team != Player.team)
                        {
                            int healAmount = damage / 10;
                            attacker.statLife += healAmount;
                            attacker.HealEffect(healAmount);
                        }
                        break;
                }
            }
        }


        /// <summary>Ability cooldowns shrink with level (beta gamemode, up to 25%); unchanged outside it.</summary>
        private int ScaleCooldown(float ticks) =>
            (int)Math.Round(ticks * Player.GetModPlayer<global::CTG2.Content.Leveling.PlayerLevel>().CooldownMultiplier);

        private void SetCooldown(float seconds)
        {
            cooldown = ScaleCooldown(seconds * 60f);
        }

        private void SetCooldown2(int seconds)
        {
            cooldown2 = ScaleCooldown(seconds * 60f);
        }

        private void SetCooldown3(int seconds)
        {
            cooldown3 = ScaleCooldown(seconds * 60f);
        }
        
        private void ArcherOnUse()
        {
            class1UsedLuminite = false;
            
            var mod = ModContent.GetInstance<CTG2>();
            ModPacket audioPacketSelf = mod.GetPacket();
            audioPacketSelf.Write((byte)MessageType.RequestAudioToClient);
            audioPacketSelf.Write("CTG2/Content/Classes/ArcherAbility1");
            audioPacketSelf.Write(Player.whoAmI);
            audioPacketSelf.Send();
        }

        private void ArcherOnUse2()
        {
            SoundEngine.PlaySound(SoundID.Item101, Player.Center);

            Player.AddBuff(ModContent.BuffType<Haste>(), 4 * 60);
            class1EndTimer = 4 * 60;
        }

        private void NinjaPassive()
        {
            if (Player.velocity == Vector2.Zero && !Player.HasBuff(BuffID.Invisibility))
            {
                class2PassiveCounter++;
            }
            else
            {
                class2PassiveCounter = 0;
            }

            // Was 60 (about 3 seconds as it plays); 80 makes the wait a third longer, about 4 seconds.
            if (class2PassiveCounter >= 80)
            {
                Player.AddBuff(BuffID.Invisibility, 25 * 60);

                playedSound = false;

                SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
            }
        }


        private void NinjaAbilityEquip()
        {
            bool placedInsig = false;
            bool placedMag = false;

            for (int i = 3; i < Player.armor.Length; i++)
            {
                if (Player.armor[i].type == ItemID.None && !placedInsig && !placedMag)
                {
                    Player.armor[i].SetDefaults(4989);
                    placedInsig = true;
                }
                else if (Player.armor[i].type == ItemID.None && !placedMag)
                {
                    Player.armor[i].SetDefaults(ItemID.Magiluminescence);
                    placedMag = true;
                    break;
                }
            }
        }


        private void NinjaAbilityDeequip()
        {
            for (int i = 0; i < Player.inventory.Length; i++)
            {
                if (Player.inventory[i].type == 4989 || Player.inventory[i].type == ItemID.Magiluminescence)
                {
                    Player.inventory[i].SetDefaults(ItemID.None);
                }
            }
            for (int i = 0; i < Player.armor.Length; i++)
            {
                if (Player.armor[i].type == 4989 || Player.armor[i].type == ItemID.Magiluminescence)
                {
                    Player.armor[i].SetDefaults(ItemID.None);
                }
            }

            Player.trashItem = new Item();
            Main.mouseItem = new Item();
        }


        private void NinjaOnUse()
        {
            Player.AddBuff(BuffID.Silenced, 6 * 60);

            for (int i = 0; i < Player.MaxBuffs; i++)
            {
                if (Player.buffType[i] == BuffID.Invisibility)
                {
                    if (Player.buffTime[i] < 6 * 60)
                    {
                        Player.buffTime[i] = 6 * 60;
                    }
                    break;
                }
            }

            if (!Player.HasBuff(BuffID.Invisibility))
            {
                Player.AddBuff(BuffID.Invisibility, 6 * 60);
            }

            NinjaAbilityEquip();

            playedSound = false;
            class2AbilityTimer = 6 * 60;
        
            Player.AddBuff(BuffID.Invisibility, 6 * 60);

            SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }

        private void NinjaOnUse2()
        {
            Vector2 direction = Main.MouseWorld - Player.Center;
            direction.Normalize();

            float speed = 13f;
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.RopeCoil,
                0,
                0,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item66, Player.Center);
        }

        private void AlchemistOnUse()
        {
            Vector2 direction = Main.MouseWorld - Player.Center;
            direction.Normalize();

            float speed = 10.5f;
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.LovePotion,
                0,
                0,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item106.WithVolumeScale(Main.soundVolume * 4f), Player.Center);
        }

        private void AlchemistOnUse2()
        {
            Vector2 direction = Main.MouseWorld - Player.Center;
            direction.Normalize();

            float speed = 10.5f;
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.FoulPotion,
                0,
                0,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item106.WithVolumeScale(Main.soundVolume * 4f), Player.Center);
        }

        private void AlchemistOnUse3()
        {
            Vector2 direction = Main.MouseWorld - Player.Center;
            direction.Normalize();

            float speed = 12f;
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.ApprenticeStaffT3Shot,
                15,
                3.0f,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item113.WithVolumeScale(Main.soundVolume * 4f), Player.Center);
        }

        // private void BeastOnUse()
        // {
        //     playedSound = false;

        //     Player.AddBuff(BuffID.Electrified, 30);

        //     var mod = ModContent.GetInstance<CTG2>();
        //     ModPacket packet = mod.GetPacket();
        //     packet.Write((byte)MessageType.RequestAddBuff);
        //     packet.Write(Player.whoAmI);
        //     packet.Write(BuffID.Electrified);
        //     packet.Write(30);
        //     packet.Send();

        //     class3SpawnTimer = 30;
        //     class3PendingSpawn = true;

        //     SoundEngine.PlaySound(SoundID.DD2_BetsySummon.WithVolumeScale(Main.soundVolume * 4f), Player.Center);
        // }


        // private void BeastPostStatus()
        // {
        //     if (class3PendingSpawn)
        //     {
        //         if (class3SpawnTimer <= 0)
        //         {
        //             var mod = ModContent.GetInstance<CTG2>();
        //             ModPacket packet = mod.GetPacket();
        //             packet.Write((byte)MessageType.RequestSpawnNpc);
        //             packet.Write((int)Player.Center.X);
        //             packet.Write((int)Player.Center.Y);
        //             packet.Write(ModContent.NPCType<SlimerClone>());
        //             packet.Write(0);
        //             packet.Write(Player.team);
        //             packet.Write(Player.whoAmI);
        //             packet.Send();

        //             SoundEngine.PlaySound(SoundID.DD2_BetsyScream.WithVolumeScale(Main.soundVolume * 4f), Player.Center);

        //             class3PendingSpawn = false;
        //         }
        //     }
        // }

        private void GladiatorOnUse()
        {
            Player.AddBuff(BuffID.WellFed2, 300);
            Player.AddBuff(BuffID.WitheredArmor, 300);
            Player.AddBuff(BuffID.WeaponImbueGold, 300);
            Player.AddBuff(BuffID.GelBalloonBuff, 300);

            class4BuffTimer = 300;
            class4PendingBuffs = true;

            playedSound = false;

            SoundEngine.PlaySound(SoundID.DD2_KoboldIgnite.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }

        private void GladiatorOnUse2()
        {
            class4PowerShot = true;

            SoundEngine.PlaySound(SoundID.Item77.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }

        private void GladiatorPostStatus()
        {
            if (class4PendingBuffs) // runs 5 second interval
            {
                if (class4BuffTimer <= 0)
                {
                    Player.AddBuff(BuffID.Slimed, 120);
                    Player.AddBuff(BuffID.Slow, 120);
                    Player.AddBuff(BuffID.WitheredArmor, 120);

                    class4PendingBuffs = false;
                }
            }
        }


        private void PaladinOnUse()
        {
            var mod = ModContent.GetInstance<CTG2>();

            // Shield bash: an omni-directional dash toward the cursor (see PaladinAbilityPlayer).
            Player.GetModPlayer<PaladinAbilityPlayer>().StartDash();
        }


        private void PaladinClear()
        {
            for (int i = 0; i < Player.inventory.Length; i++)
            {
                if (Player.inventory[i].type == ItemID.CobaltShield)
                {
                    Player.inventory[i] = new Item();
                }
            }

            for (int i = 0; i < Player.armor.Length; i++)
            {
                if (Player.armor[i].type == ItemID.CobaltShield)
                {
                    Player.armor[i] = new Item();
                }
            }

            Player.trashItem = new Item();
            Main.mouseItem = new Item();
        }

        private void PaladinPostStatus()
        {
            if (class5PendingBuffs) // runs 5 second interval
            {
                if (class5EndTimer <= 0)
                {
                    Player.AddBuff(160, 60);

                    class5PendingBuffs = false;
                }
            }
        }


        private void TankOnUse()
        {
            playedSound = false;
        }
        
        
        private void BlackMageOnUse()
        {
            Player.AddBuff(206, 420);
            Player.AddBuff(137, 420);
            Player.AddBuff(320, 420);

            Player.statMana = Math.Min(Player.statMana + 7, Player.statManaMax2);

            class7EndTimer = 420;
            // if (Player.GetModPlayer<Abilities>().class7HitCounter >= 10)
            // {
            //     Player.AddBuff(176, 15);
            //     Player.AddBuff(206, 420);
            //     Player.AddBuff(137, 420);
            //     Player.AddBuff(320, 420);

            //     class7EndTimer = 420;

            //     Player.GetModPlayer<Abilities>().class7HitCounter = 0;

            //     Main.NewText("Ability activated!");
            // }
            // else
            // {
            //     Main.NewText($"{Player.GetModPlayer<Abilities>().class7HitCounter}/10 hits");
            // }

            playedSound = false;

            SoundEngine.PlaySound(SoundID.Item104.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }


        private void PsychicOnUse()
        {
            Player.AddBuff(178, 54000);
            Player.AddBuff(196, 54000);
            Player.AddBuff(117, 54000);
            Player.AddBuff(7, 54000);

            Player.AddBuff(BuffID.ChaosState, PsychicChaosLockoutTicks);

            psychicActive = true;
            class8HP = Player.statLife;

            playedSound = false;
            SoundEngine.PlaySound(SoundID.Item113.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }
        public override bool CanUseItem(Item item)
        {
            if (psychicActive)
            {
                // Only allow if enough HP
                Player.AddBuff(21, 60);

                if (Player.statLife < class8HP) class8HP = Player.statLife;
                else if (class8HP < Player.statLife) Player.statLife = class8HP;
            }
            return base.CanUseItem(item);
        }
        public override void OnConsumeMana(Item item, int manaConsumed)
        {
            if (psychicActive && manaConsumed > 0)
            {
                int hpCost = 20; //manaConsumed;
                Player.statLife -= hpCost;
                class8HP = Player.statLife;

                if (Player.statLife <= 0)
                {
                    Player.KillMe(PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral($"{Player.name} finished ")), 9999, 0);
                    psychicActive = false;
                    class8HP = 0;
                }

                NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, Player.whoAmI); // Sync HP
            }
        }

        private void WhiteMageOnUse()
        {
            Player.AddBuff(BuffID.Regeneration, 300);

            var mod = ModContent.GetInstance<CTG2>();

            foreach (Player other in Main.player)
            {
                if (IsValidWhiteMageHealTarget(other))
                {
                    ModPacket packet1 = mod.GetPacket();
                    packet1.Write((byte)MessageType.RequestAddBuff);
                    packet1.Write(other.whoAmI);
                    packet1.Write(137);
                    packet1.Write(300);
                    packet1.Send();

                    ModPacket packet2 = mod.GetPacket();
                    packet2.Write((byte)MessageType.RequestAddBuff);
                    packet2.Write(other.whoAmI);
                    packet2.Write(206);
                    packet2.Write(480);
                    packet2.Send();

                    ModPacket audioPacket = mod.GetPacket();
                    audioPacket.Write((byte)MessageType.RequestAudioToClient);
                    audioPacket.Write("CTG2/Content/Classes/WhiteMageHeal");
                    audioPacket.Write(other.whoAmI);
                    audioPacket.Send();
                }
            }

            ModPacket audioPacketSelf = mod.GetPacket();
            audioPacketSelf.Write((byte)MessageType.RequestAudioToClient);
            audioPacketSelf.Write("CTG2/Content/Classes/WhiteMageHeal");
            audioPacketSelf.Write(Player.whoAmI);
            audioPacketSelf.Send();

            playedSound = false;
        }


        private void MinerOnUse()
        {
            int offsetXLow = 0;
            int offsetXHigh = 0;
            int offsetYLow = 0;
            int offsetYHigh = 0;

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                Vector2 mouseOffset = Main.MouseWorld - Player.Center;

                if (Math.Abs(mouseOffset.X) >= Math.Abs(mouseOffset.Y))
                {
                    if (mouseOffset.X > 0)
                    {
                        offsetXLow = 0;
                        offsetXHigh = 13;
                        offsetYLow = -3;
                        offsetYHigh = 1;
                    }
                    else
                    {
                        offsetXLow = -13;
                        offsetXHigh = 0;
                        offsetYLow = -3;
                        offsetYHigh = 1;
                    }
                }
                else
                {
                    if (mouseOffset.Y > 0)
                    {
                        offsetXLow = -2;
                        offsetXHigh = 2;
                        offsetYLow = 0;
                        offsetYHigh = 13;
                    }
                    else
                    {
                        offsetXLow = -2;
                        offsetXHigh = 2;
                        offsetYLow = -13;
                        offsetYHigh = 0;
                    }
                }

                Point playerTile = Player.Center.ToTileCoordinates();

                for (int offsetX = offsetXLow; offsetX <= offsetXHigh; offsetX++)
                {
                    for (int offsetY = offsetYLow; offsetY <= offsetYHigh; offsetY++)
                    {
                        int x = playerTile.X + offsetX;
                        int y = playerTile.Y + offsetY;

                        if (WorldGen.InWorld(x, y))
                        {
                            Tile tile = Main.tile[x, y];
                            if (tile.HasTile && (tile.TileType == TileID.Dirt || tile.TileType == TileID.Mud || tile.TileType == TileID.Grass || tile.TileType == 127))
                            {
                                WorldGen.KillTile(x, y, false, false, true);
                                NetMessage.SendData(MessageID.TileManipulation, -1, -1, null, 0, x, y);
                                Item.NewItem(new EntitySource_TileBreak(x, y), x * 16, y * 16, 16, 16, ItemID.DirtBlock);
                            }
                        }
                    }
                }
            }

            playedSound = false;
            SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact.WithVolumeScale(Main.soundVolume * 6f), Player.Center);
        }


        /// <summary>Sets off the Miner's own live grenade at once (the game explodes a grenade when its timer reaches 3).</summary>
        private void DetonateMinerGrenade()
        {
            foreach (Projectile projectile in Main.projectile)
            {
                if (!projectile.active || projectile.owner != Player.whoAmI || projectile.type != ProjectileID.BouncyGrenade || projectile.timeLeft <= 3) continue;

                projectile.timeLeft = 3;
                projectile.netUpdate = true;
            }
        }

        private void MinerOnUse2()
        {
            Vector2 direction = Main.MouseWorld - Player.Center;

            if (direction != Vector2.Zero)
                direction.Normalize();

            float speed = 5.5f;
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.BouncyGrenade,
                20, // 20 to enemies; the thrower takes half of it (see GrenadeOverrides)
                5.5f,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item1, Player.Center);

            Player.AddBuff(BuffID.Cursed, 21);
        }


        private void FishOnUse()
        {
            Player.AddBuff(1, 120);
            Player.AddBuff(104, 120);
            Player.AddBuff(109, 120);

            playedSound = false;
            class11EndTimer = 120;
            SoundEngine.PlaySound(SoundID.Item66, Player.Center);
        }


        private void ClownOnUse() //not finished
        {
            Player.AddBuff(BuffID.Electrified, 60);
            Player.AddBuff(BuffID.WitheredWeapon, 60);

            var mod = ModContent.GetInstance<CTG2>();
            ModPacket packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestAddBuff);
            packet.Write(Player.whoAmI);
            packet.Write(BuffID.Electrified);
            packet.Write(60);
            packet.Send();

            packet = mod.GetPacket();
            packet.Write((byte)MessageType.RequestAddBuff);
            packet.Write(Player.whoAmI);
            packet.Write(BuffID.WitheredWeapon);
            packet.Write(60);

            foreach (Player other in Main.player)
            {
                if (IsPlayerWithinClownSwapRadius(other))
                {
                    ModPacket audioPacket = mod.GetPacket();
                    audioPacket.Write((byte)MessageType.RequestAudioToClient);
                    audioPacket.Write("CTG2/Content/Classes/ClownSwap");
                    audioPacket.Write(other.whoAmI);
                    audioPacket.Send();
                }
            }

            ModPacket audioPacketSelf = mod.GetPacket();
            audioPacketSelf.Write((byte)MessageType.RequestAudioToClient);
            audioPacketSelf.Write("CTG2/Content/Classes/ClownSwap");
            audioPacketSelf.Write(Player.whoAmI);
            audioPacketSelf.Send();

            Player.GetModPlayer<ClassSystem>().clownSwapCaller = Player.whoAmI; //Gives this reference to clownpoststatus

            class12SwapTimer = 60;

            playedSound = false;
        }


        private void ClownPostStatus()
        {
            if (Player.GetModPlayer<ClassSystem>().clownSwapCaller != Player.whoAmI) //Run this only for the person who called it 
                return; 
                
            if (class12SwapTimer != -1){ class12SwapTimer--; }

            if (class12SwapTimer == 0)
            {
                foreach (Player other in Main.player)
                {
                    if (!IsValidClownSwapTarget(other))
                        continue;

                    float distance = Vector2.Distance(Player.Center, other.Center);
                    if (distance < class12ClosestDist)
                    {
                        class12ClosestDist = (int)distance;
                        class12ClosestPlayer = other;
                    }
                }

                if (class12ClosestPlayer != null)
                {
                    Vector2 tempPosition = Player.position;
                    Vector2 tempPosition2 = class12ClosestPlayer.position;

                    var mod = ModContent.GetInstance<CTG2>();

                    //class12ClosestPlayer.Teleport(tempPosition);
                    ModPacket packet1 = mod.GetPacket();
                    packet1.Write((byte)MessageType.RequestTeleport);
                    packet1.Write(Player.whoAmI);
                    packet1.Write((int)tempPosition2.X);
                    packet1.Write((int)tempPosition2.Y);
                    packet1.Send();

                    ModPacket packet2 = mod.GetPacket();
                    packet2.Write((byte)MessageType.RequestTeleport);
                    packet2.Write(class12ClosestPlayer.whoAmI);
                    packet2.Write((int)tempPosition.X);
                    packet2.Write((int)tempPosition.Y);
                    packet2.Send();

                    ModPacket packet3 = mod.GetPacket();
                    packet3.Write((byte)MessageType.RequestAddBuff);
                    packet3.Write(class12ClosestPlayer.whoAmI);
                    packet3.Write(BuffID.WaterWalking);
                    packet3.Write(180);
                    packet3.Send();

                    ModPacket packet4 = mod.GetPacket();
                    packet4.Write((byte)MessageType.RequestAddBuff);
                    packet4.Write(class12ClosestPlayer.whoAmI);
                    packet4.Write(BuffID.ObsidianSkin);
                    packet4.Write(180);
                    packet4.Send();

                    SoundEngine.PlaySound(SoundID.Item6, class12ClosestPlayer.Center);
                    SoundEngine.PlaySound(SoundID.Item6, Player.Center);

                    Main.NewText("Successfully swapped!");
                    Player.GetModPlayer<ClassSystem>().clownSwapCaller = -1; //reset the caller after the logic is done
                }
                else
                {
                    Main.NewText("Swap was unsuccessful!");
                }

                class12ClosestDist = 99999;
                class12ClosestPlayer = null;
            }

            playedSound = false;
        }



        private void PhoenixOnUse()
        {
            Player.AddBuff(BuffID.NebulaUpMana1, 2 * 60);
            Player.AddBuff(BuffID.StarInBottle, 2 * 60);
            Player.AddBuff(ModContent.BuffType<RisingSun>(), 4 * 60);

            playedSound = false;
            class13EndTimer = 120;

            Player.statLife -= 40;

            if (Player.statLife <= 0)
            {
                Player.KillMe(PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral($"{Player.name} finished ")), 9999, 0);
            }

            NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, Player.whoAmI); // Sync HP

            SoundEngine.PlaySound(SoundID.Item100.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }


        private void TreeOnUse() //not done
        {
            for (int i = 0; i < 3; i++)
            {
                Projectile.NewProjectile(
                    Player.GetSource_Misc("Class15Ability"),
                    Player.Center,
                    Vector2.Zero,
                    ProjectileID.ToxicCloud,
                    0,
                    0f,
                    Player.whoAmI
                );
            }

            playedSound = false;

            SoundEngine.PlaySound(SoundID.NPCHit5.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }


        private void TreeOnUse2()
        {
            foreach (Projectile proj in Main.projectile)
            {
                bool isCorrectType = proj.type == ProjectileID.Bananarang || proj.type == ProjectileID.EmeraldBolt || proj.type == ProjectileID.ToxicCloud;
                if (proj.active && proj.owner == Player.whoAmI && isCorrectType)
                {
                    Projectile.NewProjectile(
                        Player.GetSource_Misc("Class15Ability2"),
                        proj.Center,
                        Vector2.Zero,
                        ProjectileID.SporeCloud,
                        22,
                        0f,
                        Player.whoAmI
                    );

                    proj.Kill();
                }
            }

            SoundEngine.PlaySound(SoundID.Item101.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }


        private void TreePostStatus()
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile proj = Main.projectile[i];

                if (proj.active && proj.type == ProjectileID.ToxicCloud && proj.owner == Player.whoAmI)
                {
                    foreach (Player other in Main.player)
                    {
                        if (!other.active || other.dead || other.whoAmI == Player.whoAmI || other.ghost || other.team == 0)
                            continue;

                        if (Player.whoAmI == other.whoAmI || Player.team == other.team) continue;
                        if (proj.Hitbox.Intersects(other.Hitbox))
                        {
                            other.AddBuff(BuffID.Dazed, 30);
                            other.AddBuff(BuffID.OgreSpit, 30);

                            NetMessage.SendData(MessageID.AddPlayerBuff, other.whoAmI, -1, null, other.whoAmI, 160, 30);
                            NetMessage.SendData(MessageID.AddPlayerBuff, other.whoAmI, -1, null, other.whoAmI, 197, 30);
                        }
                    }
                }
            }

            playedSound = false;
        }


        private void MutantInitialize()
        {
            using (var stream = Mod.GetFileStream($"Content/Classes/rushmutant.json"))
            using (var fileReader = new StreamReader(stream))
            {
                var jsonData = fileReader.ReadToEnd();
                try
                {
                    class16RushData = JsonSerializer.Deserialize<CtgClass>(jsonData);
                }
                catch
                {
                    Main.NewText("Failed to load or parse inventory file.", Microsoft.Xna.Framework.Color.Red);
                    return;
                }
            }
            using (var stream = Mod.GetFileStream($"Content/Classes/regenmutant.json"))
            using (var fileReader = new StreamReader(stream))
            {
                var jsonData = fileReader.ReadToEnd();
                try
                {
                    class16RegenData = JsonSerializer.Deserialize<CtgClass>(jsonData);
                }
                catch
                {
                    Main.NewText("Failed to load or parse inventory file.", Microsoft.Xna.Framework.Color.Red);
                    return;
                }
            }

        }


        private void MutantOnUse()
        {
            if (!Player.GetModPlayer<MutantAbilityPlayer>().TryStartSwap(ApplyMutantSwap))
                return;

            playedSound = false;
        }

        private void ApplyMutantSwap()
        {
            switch (mutantState)
            {
                case 1:
                    SetInventory(class16RegenData, false);
                    Player.GetModPlayer<ClassSystem>().ApplyClassStats(class16RegenData);
                    mutantState = 2;

                    break;

                case 2:
                    SetInventory(class16RushData, true);
                    Player.GetModPlayer<ClassSystem>().ApplyClassStats(class16RushData);
                    mutantState = 1;
                    Player.ClearBuff(BuffID.Swiftness); // or the regeneration form's would linger

                    break;
            }
        }


        private void LeechOnUse()
        {
            Player.AddBuff(320, 5 * 60);

            playedSound = false;
            class17EndTimer = 300;
            SoundEngine.PlaySound(SoundID.Item60.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
        }

        private void FishermanOnUse()
        {
            Vector2 direction = Main.MouseWorld - Player.Center;

            if (direction != Vector2.Zero)
                direction.Normalize();

            float speed = 13f * 0.85f; // 15% slower than before
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.FishHook,
                0,
                0,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item66, Player.Center);
        }

        private void AstronautOnUse()
        {
            Player.AddBuff(BuffID.Cursed, 26);

            Vector2 direction = Main.MouseWorld - Player.Center;

            if (direction != Vector2.Zero)
                direction.Normalize();

            float speed = 12f;
            Vector2 velocity = direction * speed;

            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Center,
                velocity,
                ProjectileID.ElectrosphereMissile,
                18,
                0,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item71, Player.Center);
        }

        private void AstronautOnUse2()
        {
            class18EndTimer = 7 * 60;

            Player.AddBuff(BuffID.MagicPower, 7 * 60);
            Player.AddBuff(BuffID.Electrified, 7 * 60);

            playedSound = false;

            SoundEngine.PlaySound(SoundID.Item61, Player.Center);
            SoundEngine.PlaySound(SoundID.Item68, Player.Center);
        }

        private void RngManOnUse()
        {
            int itemType = BannedItemGlobal.GetNonBannedRandomItemType();
            int amount = ContentSamples.ItemsByType[itemType].maxStack;

            int remaining = TryAddItemToInventory(Player, itemType, amount);

            if (remaining > 0)
            {
                // fallback to quickspawn for any remainder (keeps previous behavior when inventory is full)
                Player.QuickSpawnItem(null, itemType, remaining);
            }
        }


        public override void PostItemCheck() 
        {
            if (Player.whoAmI != Main.myPlayer) return;

            if (Main.netMode == NetmodeID.Server) return;

            if (!initializedMutant)
            {
                MutantInitialize();
                initializedMutant = true;
            }

            var playerManager = Player.GetModPlayer<PlayerManager>();
            int selectedClass = playerManager.currentClass.AbilityID;
            bool ability1Pressed = CTG2.Ability1Keybind.JustPressed;

            // Paladin: pressing the ability key again during the shield bash stops the dash and all its momentum.
            if (ability1Pressed && selectedClass == 5)
                Player.GetModPlayer<PaladinAbilityPlayer>().StopDash();
            bool ability1Consumed = false;

            bool endedEarly = Player.dead || Player.ghost;

            switch (selectedClass)
            {
                case 1:
                    if (endedEarly || (!playedSound && class1EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.Item101, Player.Center);
                        playedSound = true;
                        class1EndTimer = -1;
                    }

                    break;
                case 2:
                    if (!Player.dead && !Player.ghost && playerManager.playerState == PlayerManager.PlayerState.Active)
                    {
                        NinjaPassive();
                    }
                    if (endedEarly || (!playedSound && class2AbilityTimer == 0))
                    {
                        playedSound = true;
                        class2AbilityTimer = -1;

                        NinjaAbilityDeequip();
                    }

                    break;

                case 4:
                    if (endedEarly || (!playedSound && class4BuffTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.DD2_BookStaffCast, Player.Center);
                        playedSound = true;
                        class4BuffTimer = -1;
                    }

                    break;
                
                case 5:
                    if (endedEarly || (!playedSound && class5EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.DD2_DarkMageSummonSkeleton.WithVolumeScale(Main.soundVolume * 2f), Player.Center);
                        playedSound = true;
                        class5EndTimer = -1;

                        PaladinClear();
                    }

                    break;

                case 7:
                    if (endedEarly || (!playedSound && class7EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.DD2_DarkMageSummonSkeleton, Player.Center);
                        playedSound = true;
                        class7EndTimer = -1;
                    }

                    break;

                case 11:
                    if (endedEarly || (!playedSound && class11EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.Item77, Player.Center);
                        playedSound = true;
                        class11EndTimer = -1;
                    }

                    break;

                case 13:
                    if (endedEarly || (!playedSound && class13EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.Item88, Player.Center);
                        playedSound = true;
                        class13EndTimer = -1;
                    }

                    break;

                case 17:
                    if (endedEarly || (!playedSound && class17EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.Item90, Player.Center);
                        playedSound = true;
                        class17EndTimer = -1;
                    }

                    break;
                case 18:
                    if (endedEarly || (!playedSound && class18EndTimer == 0))
                    {
                        SoundEngine.PlaySound(SoundID.Item61, Player.Center);
                        SoundEngine.PlaySound(SoundID.Item68, Player.Center);
                        playedSound = true;
                        class18EndTimer = -1;
                    }

                    break;
            }

            if (cooldown == 1)
                SoundEngine.PlaySound(abilityReady.WithVolumeScale(Main.soundVolume * 2f), Player.Center);

            if (cooldown2 == 1)
                SoundEngine.PlaySound(ability2Ready.WithVolumeScale(Main.soundVolume * 2f), Player.Center);

            if (cooldown3 == 1)
                SoundEngine.PlaySound(ability3Ready.WithVolumeScale(Main.soundVolume * 2f), Player.Center);

            if (selectedClass == 2 && !Player.dead && !Player.ghost && playerManager.playerState == PlayerManager.PlayerState.Active && Player.HasBuff(BuffID.Silenced) && ability1Pressed)
            {
                Player.ClearBuff(BuffID.Swiftness);
                Player.ClearBuff(BuffID.Weak);
                Player.ClearBuff(BuffID.Silenced);

                NinjaAbilityDeequip();
            }
            
            if (selectedClass == 8 && !Player.dead && !Player.ghost && playerManager.playerState == PlayerManager.PlayerState.Active && psychicActive && ability1Pressed)
            {
                ability1Consumed = true;

                if (!Player.HasBuff(BuffID.ChaosState))
                {
                    foreach (int buffId in PsychicBuffs)
                        Player.ClearBuff(buffId);

                    psychicActive = false;
                    class8HP = 0;
                }
            }

            if (!ability1Consumed && ((Player.HeldItem.type == ItemID.WhoopieCushion && Player.controlUseItem && Player.itemTime == 0) || ability1Pressed) && cooldown == 0 && playerManager.playerState == PlayerManager.PlayerState.Active && !Player.HasBuff(BuffID.Webbed) && (selectedClass != 8 || !psychicActive)) // Only activate if not on cooldown
            {
                switch (selectedClass)
                {
                    case 1:
                        SetCooldown(23);
                        ArcherOnUse();

                        break;

                    case 2:
                        SetCooldown(45);
                        NinjaOnUse();

                        break;

                    case 3:
                        SetCooldown(25);
                        SetCooldown2(25);
                        AlchemistOnUse();

                        break;

                    case 4:
                        SetCooldown(35);
                        GladiatorOnUse();

                        break;

                    case 5:
                        SetCooldown(15);
                        PaladinOnUse();

                        break;

                    case 6:
                        SetCooldown(12);
                        FishermanOnUse();

                        break;

                    case 7:
                        SetCooldown(42);
                        BlackMageOnUse();

                        break;

                    case 8:
                        SetCooldown(40);
                        PsychicOnUse();

                        break;

                    case 9:
                        SetCooldown(30);
                        WhiteMageOnUse();

                        break;

                    case 10:
                        SetCooldown(15);
                        MinerOnUse();

                        break;

                    case 11:
                        SetCooldown(35);
                        FishOnUse();

                        break;

                    case 12: //not finished
                        SetCooldown(30);
                        ClownOnUse();

                        break;

                    case 13: //not finished
                        if (Player.statLife > 40)
                        {
                            SetCooldown(45);
                            PhoenixOnUse();
                        }

                        break;

                    case 14:
                        // The totem has no cooldown of its own: nature energy gates it (and holding the key controls the one that is up).
                        // A fresh throw does hold the resummon back for the same time a resummon would.
                        if (Player.GetModPlayer<TikiPlayer>().TrySpawnTotem())
                            SetCooldown2(TikiPlayer.ResummonCooldownSeconds);

                        break;

                    case 15: //not finished 
                        SetCooldown(32);
                        TreeOnUse();

                        break;

                    case 16:
                        // No cooldown: swapping again soon just makes the transformation slower.
                        MutantOnUse();

                        break;

                    case 17: //not finished
                        SetCooldown(40);
                        LeechOnUse();

                        break;

                    case 18:
                        SetCooldown(32);
                        AstronautOnUse();

                        break;

                    case 19:
                        SetCooldown(5);
                        RngManOnUse();

                        break;
                }
            }

            // Miner: pressing ability 2 again while its grenade is still flying sets it off early.
            if (CTG2.Ability2Keybind.JustPressed && selectedClass == 10 && playerManager.playerState == PlayerManager.PlayerState.Active)
                DetonateMinerGrenade();

            // Mutant: pressing ability 2 again breaks out of Chrysalis (the cooldown is already running).
            if (CTG2.Ability2Keybind.JustPressed && selectedClass == 16 && Player.GetModPlayer<MutantAbilityPlayer>().InChrysalis)
                Player.GetModPlayer<MutantAbilityPlayer>().EndChrysalis();
            else if (CTG2.Ability2Keybind.JustPressed && cooldown2 == 0 && playerManager.playerState == PlayerManager.PlayerState.Active && !Player.HasBuff(BuffID.Webbed)) // Only activate if not on cooldown
            {
                switch (selectedClass)
                {
                    case 1:
                        SetCooldown2(40);
                        ArcherOnUse2();
                        break;
                    case 2:
                        SetCooldown2(22);
                        NinjaOnUse2();
                        break;
                    case 3:
                        SetCooldown(25);
                        SetCooldown2(25);
                        AlchemistOnUse2();
                        break;
                    case 4:
                        SetCooldown2(6);
                        GladiatorOnUse2();
                        break;
                    case 5:
                        SetCooldown2(18);
                        Player.GetModPlayer<PaladinAbilityPlayer>().CastAvalon();
                        break;
                    case 10:
                        SetCooldown2(12);
                        MinerOnUse2();
                        break;
                    case 14:
                        // Throws the live totem again; costs a little nature energy (and fails quietly without it).
                        if (Player.GetModPlayer<TikiPlayer>().TryResummon())
                            SetCooldown2(TikiPlayer.ResummonCooldownSeconds);
                        break;
                    case 15:
                        SetCooldown2(10);
                        TreeOnUse2();
                        break;
                    case 16:
                        if (Player.GetModPlayer<MutantAbilityPlayer>().TryStartChrysalis())
                            SetCooldown2(20);
                        break;
                    case 18:
                        SetCooldown2(45);
                        AstronautOnUse2();
                        break;
                }
            }

            if (CTG2.Ability3Keybind.JustPressed && cooldown3 == 0 && playerManager.playerState == PlayerManager.PlayerState.Active && !Player.HasBuff(BuffID.Webbed)) // Only activate if not on cooldown
            {
                switch (selectedClass)
                {
                    case 3:
                        SetCooldown3(46);
                        AlchemistOnUse3();
                        break;
                }
            }
        }
       
        public override void PostUpdate()
        {
            var playerManager = Player.GetModPlayer<PlayerManager>();
            int selectedClass = playerManager.currentClass.AbilityID;

            //BeastPostStatus();
            GladiatorPostStatus();
            PaladinPostStatus();
            ClownPostStatus();
            TreePostStatus();

            if (!GameInfo.paused)
            {
                if (cooldown > 0 && (selectedClass != 1 || class1UsedLuminite))
                    cooldown--;

                if (cooldown2 > 0 && (selectedClass != 4 || !class4PowerShot))
                    cooldown2--;

                if (cooldown3 > 0)
                    cooldown3--;

                if (class1EndTimer >= 0)
                    class1EndTimer--;

                if (class2AbilityTimer >= 0)
                    class2AbilityTimer--;

                if (class3SpawnTimer >= 0)
                    class3SpawnTimer--;

                if (class4BuffTimer >= 0)
                    class4BuffTimer--;

                if (class5EndTimer >= 0)
                    class5EndTimer--;

                if (class7EndTimer >= 0)
                    class7EndTimer--;

                if (class11EndTimer >= 0)
                    class11EndTimer--;

                if (class13EndTimer >= 0)
                    class13EndTimer--;
                
                if (class17EndTimer >= 0)
                    class17EndTimer--;

                if (class18EndTimer >= 0)
                    class18EndTimer--;
            }
        }
        
        public override void UpdateLifeRegen()
        {
            if (Player.HasBuff(BuffID.Electrified))
            {
                if (Player.lifeRegen < 0)
                {
                    Player.lifeRegen = 0;
                }
            }
        }
    }

    public class ClownSwapRangeVisualizer : ModSystem
    {
        private const int CircleSegments = 96;
        private const float CircleLineThickness = 3f;

        public override void PostDrawTiles()
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            Player player = Main.LocalPlayer;
            if (!player.active || player.dead)
                return;

            Abilities abilities = player.GetModPlayer<Abilities>();
            PlayerManager playerManager = player.GetModPlayer<PlayerManager>();
            bool isClownWithCushion = string.Equals(playerManager.currentClass?.Name, "Clown", StringComparison.Ordinal)
                && player.HeldItem.type == ItemID.WhoopieCushion;
            bool isWhiteMageWithCushion = playerManager.currentClass?.AbilityID == 9
                && player.HeldItem.type == ItemID.WhoopieCushion;
            bool shouldDrawClownRange = isClownWithCushion || abilities.class12SwapTimer > 0;
            if (!shouldDrawClownRange && !isWhiteMageWithCushion)
                return;

            float pulse = 0.65f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 8f);
            if (shouldDrawClownRange)
            {
                Color clownRingColor = abilities.HasClownSwapTargetInRange()
                    ? new Color(90, 255, 140)
                    : new Color(255, 140, 70);
                DrawCircle(Main.spriteBatch, player.Center, Abilities.ClownSwapRadiusPixels, clownRingColor * pulse);
            }

            if (isWhiteMageWithCushion)
            {
                Color whiteMageRingColor = abilities.HasWhiteMageHealTargetInRange()
                    ? new Color(120, 240, 255)
                    : new Color(255, 255, 255);
                DrawCircle(Main.spriteBatch, player.Center, Abilities.WhiteMageHealRadiusPixels, whiteMageRingColor * pulse);
            }
        }

        private static void DrawCircle(SpriteBatch spriteBatch, Vector2 worldCenter, float radius, Color color)
        {
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullCounterClockwise,
                null,
                Main.GameViewMatrix.ZoomMatrix);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle source = new Rectangle(0, 0, 1, 1);
            Vector2 screenCenter = worldCenter - Main.screenPosition;

            for (int i = 0; i < CircleSegments; i++)
            {
                float startAngle = MathHelper.TwoPi * i / CircleSegments;
                float endAngle = MathHelper.TwoPi * (i + 1) / CircleSegments;

                Vector2 start = screenCenter + startAngle.ToRotationVector2() * radius;
                Vector2 end = screenCenter + endAngle.ToRotationVector2() * radius;

                DrawLine(spriteBatch, pixel, source, start, end, color);
            }

            spriteBatch.End();
        }

        private static void DrawLine(SpriteBatch spriteBatch, Texture2D pixel, Rectangle source, Vector2 start, Vector2 end, Color color)
        {
            Vector2 edge = end - start;
            float length = edge.Length();
            if (length <= 0f)
                return;

            spriteBatch.Draw(
                pixel,
                start,
                source,
                color,
                edge.ToRotation(),
                new Vector2(0f, 0.5f),
                new Vector2(length, CircleLineThickness),
                SpriteEffects.None,
                0f);
        }
    }


/*
        public class AbilitiesGlobal : ModSystem
        {
            public override void PostUpdatePlayers()
            {
                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    Player player = Main.player[i];

                    if (player.active && player.dead)
                    {
                        if (Abilities.cooldown > 0)
                            Abilities.cooldown--;
                    }
                }
            }
        } Shouldnt be updated globally i believe*/
}
