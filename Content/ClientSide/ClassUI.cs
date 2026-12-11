using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Linq;
using ClassesNamespace;
using CTG2.Content.ClientSide;
using CTG2.Content.ServerSide;
using Terraria.GameContent;
using CTG2;

public class ClassUI : UIState
{
    private UIPanel _mainPanel;
    private UIPanel _mainPanel2;
    private UIList _classList;
    private UIList _classList2;
    private UIList _upgradeList;
    // private PlayerPreviewElement _preview;
    private UIText _classNameText;
    private UIText _classSummaryText;
    private UIProgressBar _hpBar;
    private UIProgressBar _mobilityBar;
    private ClassConfig selectedClass;
    private UpgradeConfig selectedUpgrade;
    private string _lastGamemode;
    private int _classSelectCooldown; // ticks remaining
    private int _lastBannedClassID;
    private const int ClassSelectCooldownMax = 60; // 60 ticks = 1 second
    private bool _dragging;
    private Vector2 _dragOffset;

    public override void OnInitialize()
    {
        if (Main.dedServ) return;

        // Main container
        _mainPanel = new UIPanel
        {
            Width = { Percent = 0.1f },
            Height = { Percent = 0.4f },
            HAlign = 0.3f,
            VAlign = 0.5f,
            BackgroundColor = new Color(63, 82, 151, 180)
        };

        _mainPanel2 = new UIPanel
        {
            Width = { Percent = 0.1f },
            Height = { Percent = 0.4f },
            HAlign = 0.4f,
            VAlign = 0.5f,
            BackgroundColor = new Color(63, 82, 151, 180)
        };

        _mainPanel.OnLeftMouseDown += StartDrag;
        _mainPanel.OnLeftMouseUp += StopDrag;
        _mainPanel2.OnLeftMouseDown += StartDrag;
        _mainPanel2.OnLeftMouseUp += StopDrag;

        Append(_mainPanel);
        Append(_mainPanel2);

        AddClassList();

        // initialize last-known gamemode so we can detect changes and refresh UI
        _lastGamemode = GetCurrentGamemode();

        // initial populate
        PopulateClasses();
    }

    private void StartDrag(UIMouseEvent evt, UIElement listeningElement)
    {
        _dragging = true;
        _dragOffset = evt.MousePosition - new Vector2(_mainPanel.Left.Pixels, _mainPanel.Top.Pixels);
    }

    private void StopDrag(UIMouseEvent evt, UIElement listeningElement)
    {
        _dragging = false;
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (_dragging)
        {
            Vector2 mouse = Main.MouseScreen;

            _mainPanel.Left.Set(mouse.X - _dragOffset.X, 0f);
            _mainPanel.Top.Set(mouse.Y - _dragOffset.Y, 0f);
            _mainPanel.Recalculate();

            // Keep second panel positioned relative to first
            _mainPanel2.Left.Set(_mainPanel.Left.Pixels, 0f);
            _mainPanel2.Top.Set(_mainPanel.Top.Pixels, 0f);
            _mainPanel2.Recalculate();
        }

        if (_classSelectCooldown > 0)
            _classSelectCooldown--;

        var gm = ModContent.GetInstance<GameManager>();
        string currentMode = GetCurrentGamemode();
        if (gm != null && currentMode != _lastGamemode)
        {
            _lastGamemode = currentMode;
            PopulateClasses();
        }

        // Refresh the list when the ban for our team changes (ban synced late or team changed)
        int bannedNow = BannedClassIDForLocalPlayer();
        if (bannedNow != _lastBannedClassID)
        {
            _lastBannedClassID = bannedNow;
            PopulateClasses();
        }
    }

    // Team 0 (no team, e.g. singleplayer testing) falls back to the red-team ban.
    public static int BannedClassIDForLocalPlayer()
    {
        return Main.LocalPlayer.team == 3
            ? GameInfo.blueTeamBannedClassID
            : GameInfo.redTeamBannedClassID;
    }

    private string GetCurrentGamemode()
    {
        var gm = ModContent.GetInstance<GameManager>();
        if (gm == null) return "unknown";

        if (gm.betaConfig) return "beta";
        if (gm.rngConfig) return "rng";
        if (gm.scrimsConfig) return "scrims";
        if (gm.pubsConfig) return "pubs";
        return "none";
    }

    private void AddClassList()
    {
        var panel = new UIPanel
        {
            Left = { Pixels = 0 },
            Top = { Pixels = 0 },
            Width = { Pixels = 200 },
            Height = { Percent = 1f }
        };
        _classList = new UIList
        {
            Top = { Pixels = 10 },
            Width = { Percent = 1f },
            Height = { Percent = 1f },
            //ListPadding = 5f
        };
        var bar = new UIScrollbar
        {
            Height = { Percent = 1f },
            HAlign = 1f,
            VAlign = 0f
        };
        _classList.SetScrollbar(bar);
        panel.Append(_classList);
        _mainPanel.Append(panel);


        var panel2 = new UIPanel
        {
            Left = { Pixels = 0 },
            Top = { Pixels = 0 },
            Width = { Pixels = 200 },
            Height = { Percent = 1f }
        };
        _classList2 = new UIList
        {
            Top = { Pixels = 10 },
            Width = { Percent = 1f },
            Height = { Percent = 1f },
            //ListPadding = 5f
        };
        var bar2 = new UIScrollbar
        {
            Height = { Percent = 1f },
            HAlign = 1f,
            VAlign = 0f
        };
        _classList2.SetScrollbar(bar2);
        panel2.Append(_classList2);
        //panel2.Append(bar2);
        _mainPanel2.Append(panel2);
    }

    private void AddClassInfo()
    {
        var infoPanel = new UIPanel
        {
            Left = { Percent = 0.25f },
            Top = { Pixels = 10 },
            Width = { Percent = 0.5f },
            Height = { Pixels = 60 },
            BackgroundColor = new Color(50, 50, 70, 200)
        };
        _classNameText = new UIText("Class Name")
        {
            Top = { Pixels = 6 },
            HAlign = 0.5f
        };
        _classSummaryText = new UIText("Class description goes here.")
        {
            Top = { Pixels = 30 },
            HAlign = 0.5f,
            OverflowHidden = true
        };
        infoPanel.Append(_classNameText);
        infoPanel.Append(_classSummaryText);
        _mainPanel.Append(infoPanel);
    }

    private void AddStatBars()
    {
        var statsPanel = new UIPanel
        {
            Width = { Pixels = 220 },
            Height = { Pixels = 50 },
            HAlign = 0.5f,
            Top = { Percent = 0.75f },
            BackgroundColor = new Color(70, 50, 100, 200)
        };
        // You can implement UIProgressBar yourself or just use UIText placeholders:
        _hpBar = new UIProgressBar()
        {
            Top = { Pixels = 6 },
            Left = { Pixels = 6 },
            Width = { Pixels = 200 },
            Height = { Pixels = 12 }
        };
        _mobilityBar = new UIProgressBar()
        {
            Top = { Pixels = 30 },
            Left = { Pixels = 6 },
            Width = { Pixels = 200 },
            Height = { Pixels = 12 }
        };
        statsPanel.Append(_hpBar);
        statsPanel.Append(_mobilityBar);
        _mainPanel.Append(statsPanel);
    }

    private void AddUpgradeList()
    {
        var panel = new UIPanel
        {
            Left = { Percent = 0.75f },
            Top = { Pixels = 0 },
            Width = { Percent = 0.2f },
            Height = { Percent = 1f },
            BackgroundColor = new Color(50, 70, 50, 200)
        };
        _upgradeList = new UIList
        {
            Top = { Pixels = 10 },
            Width = { Percent = 1f },
            Height = { Percent = 1f },
            ListPadding = 5f
        };
        var bar = new UIScrollbar
        {
            Height = { Percent = 1f },
            HAlign = 1f,
            VAlign = 0f
        };
        _upgradeList.SetScrollbar(bar);
        panel.Append(_upgradeList);
        panel.Append(bar);
        _mainPanel.Append(panel);
    }

    private void PopulateClasses()
    {
        _classList.Clear();
        _classList2.Clear();
        var gameManager = ModContent.GetInstance<GameManager>();
        int bannedID = BannedClassIDForLocalPlayer();
        for (int id = 1; id <= 9; id++)
        {
            var cls = CTG2.CTG2.config.Classes.FirstOrDefault(c => c.AbilityID == id);
            if (cls == null)
                continue;

            // RNG CTG: only RngMan (column 2) is allowed; keep first column empty like classes 10–19 loop.
            if (gameManager != null && gameManager.rngConfig)
                continue;

            if (cls.AbilityID == bannedID)
            {
                _classList.Add(MakeBannedButton(cls));
                continue;
            }

            var btn = new UITextPanel<string>(cls.Name)
            {
                Width = { Percent = 1f },
                Height = { Pixels = 30 }
            };
            Color uiColor = new Color(63, 82, 151, 180);
            Color PanelColor = uiColor;
            btn.BackgroundColor = PanelColor;
            // store original for restoring
            Color normal = PanelColor;
            Color hover = normal * 1.5f;
            Color selected = Color.Gold;

            btn.OnMouseOver += (evt, el) => {
                if (btn.BackgroundColor != selected)
                {
                    btn.BackgroundColor = hover;
                }
            };
            btn.OnMouseOut += (evt, el) =>
            {
                if (btn.BackgroundColor != selected)
                {
                    btn.BackgroundColor = normal;
                }
            };

            btn.OnLeftClick += (evt, el) =>
            {
                if (_classSelectCooldown > 0)
                    return;

                foreach (UITextPanel<string> button in _classList)
                {
                    if (button.BackgroundColor == selected)
                        button.BackgroundColor = normal;
                }

                foreach (UITextPanel<string> button in _classList2)
                {
                    if (button.BackgroundColor == selected)
                        button.BackgroundColor = normal;
                }

                btn.BackgroundColor = selected;
                SelectClass(cls);

                _classSelectCooldown = ClassSelectCooldownMax;
            };
            _classList.Add(btn);
        }

        for (int id = 10; id <= 19; id++)
        {
            var cls = CTG2.CTG2.config.Classes.FirstOrDefault(c => c.AbilityID == id);
            if (cls == null)
                continue;

            if (cls.AbilityID == 19 && !gameManager.rngConfig)
                continue;
            if (cls.AbilityID != 19 && gameManager.rngConfig)
                continue;

            if (cls.AbilityID == bannedID)
            {
                _classList2.Add(MakeBannedButton(cls));
                continue;
            }

            var btn = new UITextPanel<string>(cls.Name)
            {
                Width = { Percent = 1f },
                Height = { Pixels = 30 }
            };
            Color uiColor = new Color(63, 82, 151, 180);
            Color PanelColor = uiColor;
            btn.BackgroundColor = PanelColor;
            // store original for restoring
            Color normal = PanelColor;
            Color hover = normal * 1.5f;
            Color selected = Color.Gold;

            btn.OnMouseOver += (evt, el) => {
                if (btn.BackgroundColor != selected)
                {
                    btn.BackgroundColor = hover;
                }
            };
            btn.OnMouseOut += (evt, el) =>
            {
                if (btn.BackgroundColor != selected)
                {
                    btn.BackgroundColor = normal;
                }
            };

            btn.OnLeftClick += (evt, el) =>
            {
                if (_classSelectCooldown > 0)
                    return;

                foreach (UITextPanel<string> button in _classList)
                {
                    if (button.BackgroundColor == selected)
                        button.BackgroundColor = normal;
                }

                foreach (UITextPanel<string> button in _classList2)
                {
                    if (button.BackgroundColor == selected)
                        button.BackgroundColor = normal;
                }

                btn.BackgroundColor = selected;
                SelectClass(cls);

                _classSelectCooldown = ClassSelectCooldownMax;
            };
            _classList2.Add(btn);
        }
    }

    // Greyed-out, unclickable entry for the class banned for the local player's team
    private UITextPanel<string> MakeBannedButton(ClassConfig cls)
    {
        return new UITextPanel<string>(cls.Name)
        {
            Width = { Percent = 1f },
            Height = { Pixels = 30 },
            BackgroundColor = new Color(40, 40, 40, 180),
            TextColor = Color.Gray
        };
    }

    private void SelectClass(ClassConfig cfg)
    {
        if (cfg.AbilityID == BannedClassIDForLocalPlayer())
            return;

        var playerManager = Main.LocalPlayer.GetModPlayer<PlayerManager>();
        playerManager.currentClass = cfg;
        
        playerManager.pickedClass = true;
        var mod = ModContent.GetInstance<CTG2.CTG2>();
        ModPacket classPacket = mod.GetPacket();
        classPacket.Write((byte)MessageType.UpdatePickedClass);
        classPacket.Write(Main.LocalPlayer.whoAmI);
        classPacket.Write(true);
        classPacket.Send(toClient: Main.LocalPlayer.whoAmI);

        var classPlayer = Main.LocalPlayer.GetModPlayer<ClassSystem>();
        classPlayer.setClass();
        
        selectedClass = cfg;
    }
}
