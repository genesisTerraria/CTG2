using System;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace CTG2.Content.Items
{
    /// <summary>
    /// Clown's movement accessory, in place of a double jump. A jump works as normal; at the top of it, holding jump carries on
    /// upward on balloons. Pressing jump again in midair catches a fall straight away. No slow fall: once the balloons are spent
    /// (or jump is let go) the Clown drops as usual. Standing on the ground refills them at once.
    /// </summary>
    // Added by hand in CTG2.Load, so it takes the last ID and shifts no other item.
    [Autoload(false)]
    public class CarnivalBalloon : ModItem
    {
        public override string Texture => "Terraria/Images/Item_" + ItemID.PartyBalloonAnimal;

        public override void SetDefaults()
        {
            Item.accessory = true;
            Item.rare = ItemRarityID.LightRed;
            Item.width = 28;
            Item.height = 28;
        }

        public override void UpdateAccessory(Player player, bool hideVisual) => player.GetModPlayer<CarnivalBalloonPlayer>().Equipped = true;
    }

    // Everything here runs for every player on every client. It only reads the jump button and the equipped item, both of which
    // the game already sends, so it needs no packets of its own.
    public class CarnivalBalloonPlayer : ModPlayer
    {
        private const int FloatTicks = 39;      // how long a full charge lifts; height is this times the rise speed
        private const float RiseSpeed = 3.2f;   // pixels a tick
        private const int TapCost = 8;          // charge lost on each midair press, so tapping cannot stretch a jump further than holding
        private const float Lift = 1.2f;        // how hard the balloons pull: a fast fall is stopped in about a quarter second

        public bool Equipped;
        public bool Floating { get; private set; }
        public float Charge => stamina / (float)FloatTicks;

        private int stamina = FloatTicks;
        private int stillTicks = 2;             // ticks in a row with no vertical movement: two or more is standing on something
        private bool jumpWasDown;
        private SlotId riseSound;
        private bool wasRising;
        private const int FadeTicks = 18;       // how long the sound takes to die away after the float ends

        private static readonly SoundStyle RiseSound = new SoundStyle("CTG2/Content/Items/CarnivalBalloonRise") { Volume = 0.5f, MaxInstances = 8 };

        public override void ResetEffects() => Equipped = false;

        public override void UpdateDead()
        {
            Floating = false;
            stamina = FloatTicks;
        }

        public override void PreUpdateMovement()
        {
            bool held = Player.controlJump;
            bool pressed = held && !jumpWasDown;
            jumpWasDown = held;

            if (!Equipped || !held || stamina <= 0 || Player.frozen || Player.CCed || Player.mount.Active || Player.grappling[0] >= 0 || Player.pulley)
            {
                Floating = false;
                return;
            }

            float rising = -Player.velocity.Y * Player.gravDir;

            if (!Floating)
            {
                bool airborne = stillTicks == 0; // as of last tick, so the press that leaves the ground does not count
                bool caught = pressed && airborne;
                bool topOfJump = airborne && Player.jump == 0 && rising <= RiseSpeed;
                if (!caught && !topOfJump)
                    return;

                Floating = true;

                // Carrying on by holding at the top of a jump is free; pressing in midair is not.
                if (caught)
                    stamina = Math.Max(1, stamina - TapCost); // the last bit of charge still gets one tick
            }

            stamina--;
            Player.jump = 0;

            // Never slows a faster rise, such as the start of a jump.
            if (rising < RiseSpeed)
                Player.velocity.Y = -Math.Min(rising + Lift, RiseSpeed) * Player.gravDir;

            Player.fallStart = (int)(Player.position.Y / 16f);
        }

        public override void PostUpdate()
        {
            // Floating flat against a ceiling also has no vertical movement, and is not standing.
            stillTicks = !Floating && Player.velocity.Y == 0f ? stillTicks + 1 : 0;

            if (stillTicks >= 2)
                stamina = FloatTicks;

            UpdateRiseSound(); // after movement, so it starts on the same tick as the float
        }

        // A faint, steady rush of air for as long as the balloons are lifting.
        private void UpdateRiseSound()
        {
            if (Main.dedServ)
                return;

            bool playing = SoundEngine.TryGetActiveSound(riseSound, out ActiveSound sound);

            if (Floating)
            {
                // A new float starts the sound afresh, even if the last one is still fading.
                if (!wasRising)
                {
                    if (playing)
                        sound.Stop();
                    riseSound = SoundEngine.PlaySound(RiseSound, Player.Center);
                }
                else if (playing)
                {
                    sound.Position = Player.Center;
                }
            }
            else if (playing)
            {
                // Dies away over a few ticks rather than cutting off.
                sound.Position = Player.Center;
                sound.Volume -= 1f / FadeTicks;
                if (sound.Volume <= 0f)
                    sound.Stop();
            }

            wasRising = Floating;
        }

        // The balloon only shows while it is lifting.
        public override void FrameEffects()
        {
            if (Floating)
                Player.balloon = ContentSamples.ItemsByType[ItemID.PartyBalloonAnimal].balloonSlot;
        }
    }
}
