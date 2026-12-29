using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceshipSurvival2D.Core;
using SpaceshipSurvival2D.Data;
using SpaceshipSurvival2D.World;

namespace SpaceshipSurvival2D.UI;

public partial class GameHud : CanvasLayer
{
    [Export] public NodePath SimulationPath { get; set; } = new("../SimulationManager");
    [Export] public NodePath WorldPath { get; set; } = new("../ShipWorld");
    [Export] public NodePath CameraPath { get; set; } = new("../CameraController");

    private SimulationManager _sim = null!;
    private ShipWorld _world = null!;
    private CameraController _camera = null!;
    private ModalController _modals = null!;

    private Control _root = null!;
    private HBoxContainer _resourceStrip = null!;
    private HBoxContainer _colonistStrip = null!;
    private HBoxContainer _alertStrip = null!;
    private PanelContainer _alertPanel = null!;
    private PanelContainer _pausedBanner = null!;
    private Label _pausedBannerLabel = null!;
    private PanelContainer _directivesPanel = null!;
    private VBoxContainer _directivesList = null!;
    private bool _directivesDismissed;

    private Label _clockLabel = null!;
    private ProgressBar _hourProgressBar = null!;
    private Label _statusMetaLabel = null!;
    private Label _layerCaptionLabel = null!;
    private Label _feedTitleLabel = null!;
    private Button? _zoomResetBtn;
    private readonly Dictionary<int, Button> _speedBtns = new();
    private readonly Dictionary<OverlayMode, Button> _overlayBtns = new();
    private readonly Dictionary<string, Button> _logFilterBtns = new();
    private string _logFilter = "all";

    private PanelContainer _inspectorPanel = null!;
    private VBoxContainer _inspectorBody = null!;
    private VBoxContainer _logFeedList = null!;
    private HBoxContainer _bottomDock = null!;

    private Control? _startOverlay;
    private Control? _briefingOverlay;
    private Control? _endOverlay;
    private GameMode _chosenMode = GameMode.Survival;
    private CaptainTrait _chosenTrait = CaptainTrait.None;
    private DifficultyLevel _chosenDifficulty = DifficultyLevel.Normal;

    private float _inspectorRefreshTimer;
    private int _cyclePawnIndex;

    public override void _Ready()
    {
        _sim = GetNode<SimulationManager>(SimulationPath);
        _world = GetNode<ShipWorld>(WorldPath);
        _camera = GetNode<CameraController>(CameraPath);

        _chosenMode = _sim.Mode;
        _chosenTrait = _sim.Trait;
        _chosenDifficulty = _sim.Difficulty;

        _root = new Control { Name = "HudRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        _modals = new ModalController(_sim, _root);

        BuildTopBar();
        BuildColonistStrip();
        BuildAlertStrip();
        BuildPausedBanner();
        BuildDirectivesCard();
        BuildIncidentFeed();
        BuildInspectorPanel();
        BuildBottomDock();
        BuildStartOverlay();

        _sim.StateChanged += RefreshAll;
        _sim.SelectionChanged += RefreshInspector;
        _world.BuildModalRequested += roomId => _modals.OpenBuildModal(roomId);
        _camera.ZoomChanged += OnZoomChanged;
        _camera.HotkeyTriggered += OnHotkeyTriggered;
        LocalizationService.LanguageChanged += OnLanguageChanged;

        RefreshAll();
    }

    public override void _ExitTree()
    {
        if (_sim != null)
        {
            _sim.StateChanged -= RefreshAll;
            _sim.SelectionChanged -= RefreshInspector;
        }
        if (_camera != null)
        {
            _camera.ZoomChanged -= OnZoomChanged;
            _camera.HotkeyTriggered -= OnHotkeyTriggered;
        }
        LocalizationService.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        UpdateStaticLocalizedLabels();
        if (!_sim.GameStarted) BuildStartOverlay();
        else if (_startOverlay != null) BuildPauseOverlay();
        if (_sim.BriefingPending) RefreshBriefingOverlay(forceRebuild: true);
        if (_sim.GameOver || _sim.GameWon)
        {
            _endOverlay?.QueueFree();
            _endOverlay = null;
        }
        RefreshAll();
    }

    private void UpdateStaticLocalizedLabels()
    {
        if (_layerCaptionLabel != null) _layerCaptionLabel.Text = LocalizationService.T("hud.layer");
        if (_feedTitleLabel != null) _feedTitleLabel.Text = LocalizationService.T("hud.feed");

        if (_overlayBtns.TryGetValue(OverlayMode.Normal, out var b0)) b0.Text = LocalizationService.T("hud.layer.normal");
        if (_overlayBtns.TryGetValue(OverlayMode.Oxygen, out var b1)) b1.Text = LocalizationService.T("hud.layer.o2");
        if (_overlayBtns.TryGetValue(OverlayMode.Power, out var b2)) b2.Text = LocalizationService.T("hud.layer.power");
        if (_overlayBtns.TryGetValue(OverlayMode.Durability, out var b3)) b3.Text = LocalizationService.T("hud.layer.damage");

        if (_logFilterBtns.TryGetValue("all", out var f0)) f0.Text = LocalizationService.T("hud.filter.all");
        if (_logFilterBtns.TryGetValue("warn", out var f1)) f1.Text = LocalizationService.T("hud.filter.warn");
        if (_logFilterBtns.TryGetValue("crit", out var f2)) f2.Text = LocalizationService.T("hud.filter.crit");
    }

    private void OnZoomChanged(int percent)
    {
        if (_zoomResetBtn != null) _zoomResetBtn.Text = $"{percent}%";
    }

    private void OnHotkeyTriggered(string action)
    {
        if (!_sim.GameStarted || _sim.BriefingPending || _sim.GameOver || _sim.GameWon) return;
        if (_startOverlay != null) return;

        switch (action)
        {
            case "build":
                _modals.OpenBuildModal(_sim.SelectedKind == SelectionKind.Room ? _sim.SelectedId : null);
                break;
            case "crew":
                _modals.OpenCrewModal();
                break;
            case "tech":
                if (_sim.HasInstalledModule(ModuleType.Laboratory)) _modals.OpenTechModal();
                break;
            case "radar":
                if (_sim.HasInstalledModule(ModuleType.Radar) || _sim.ActiveAnomalies.Count > 0) _modals.OpenRadarModal();
                break;
            case "expedition":
                if (_sim.HasInstalledModule(ModuleType.ShuttleBay)) _modals.OpenExpeditionModal();
                break;
            case "follow":
                if (_sim.SelectedKind == SelectionKind.Pawn && !string.IsNullOrEmpty(_sim.SelectedId))
                {
                    bool already = _sim.FollowPawnId == _sim.SelectedId;
                    _sim.SetFollowPawn(already ? null : _sim.SelectedId);
                }
                break;
            case "cycle":
                var visiblePawns = _sim.Pawns.Where(p => p.Role != CrewRole.Expedition).ToList();
                if (visiblePawns.Count > 0)
                {
                    _cyclePawnIndex = (_cyclePawnIndex + 1) % visiblePawns.Count;
                    _sim.FocusOnPawn(visiblePawns[_cyclePawnIndex].Id);
                }
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_hourProgressBar != null)
        {
            _hourProgressBar.Value = _sim.HourProgress01 * 100f;
        }

        if (_sim.SelectedKind == SelectionKind.Pawn)
        {
            _inspectorRefreshTimer += (float)delta;
            if (_inspectorRefreshTimer >= 0.4f)
            {
                _inspectorRefreshTimer = 0f;
                RefreshInspector();
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        bool cancelPressed = (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
                             || @event.IsActionPressed("ui_cancel");
        if (!cancelPressed) return;

        if (_sim.BriefingPending)
        {
            _sim.AcknowledgeBriefing();
            GetViewport().SetInputAsHandled();
        }
        else if (_modals.IsOpen)
        {
            _modals.Close();
            GetViewport().SetInputAsHandled();
        }
        else if (_startOverlay != null && _sim.GameStarted)
        {
            _startOverlay.QueueFree();
            _startOverlay = null;
            _sim.TogglePause();
            GetViewport().SetInputAsHandled();
        }
        else if (_sim.SelectedKind != SelectionKind.None)
        {
            _sim.SelectRoom(null);
            GetViewport().SetInputAsHandled();
        }
        else if (_sim.GameStarted && !_sim.GameOver && !_sim.GameWon)
        {
            _sim.SetSpeed(0, LocalizationService.T("menu.paused"));
            _sim.SaveGame();
            BuildPauseOverlay();
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildTopBar()
    {
        var bar = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        bar.AnchorLeft = 0; bar.AnchorRight = 1; bar.AnchorTop = 0; bar.AnchorBottom = 0;
        bar.OffsetLeft = 10; bar.OffsetRight = -10; bar.OffsetTop = 8; bar.OffsetBottom = 90;
        bar.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgPanel, UiTheme.BorderDefault, 8, 12, 6));
        _root.AddChild(bar);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 5);
        bar.AddChild(col);

        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 8);
        col.AddChild(row1);

        _resourceStrip = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _resourceStrip.AddThemeConstantOverride("separation", 6);
        row1.AddChild(_resourceStrip);

        row1.AddChild(new VSeparator());

        // Clock + Hour Progress Bar
        var clockBox = new VBoxContainer { CustomMinimumSize = new Vector2(104, 0) };
        clockBox.AddThemeConstantOverride("separation", 2);
        row1.AddChild(clockBox);
        _clockLabel = UiTheme.MakeLabel("0 Saat", 13, UiTheme.NeonBlue);
        clockBox.AddChild(_clockLabel);
        _hourProgressBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 0,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(96, 5)
        };
        clockBox.AddChild(_hourProgressBar);

        var spdRow = new HBoxContainer();
        spdRow.AddThemeConstantOverride("separation", 3);
        row1.AddChild(spdRow);
        foreach (var (spd, lbl) in new[] { (0, "||"), (1, "0.5x"), (2, "1x"), (3, "2x"), (4, "3x") })
        {
            var b = UiTheme.MakeButton(lbl, UiTheme.NeonGreen, spd == 2, 12);
            int sCopy = spd;
            b.Pressed += () => _sim.SetSpeed(sCopy);
            _speedBtns[spd] = b;
            spdRow.AddChild(b);
        }

        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 10);
        col.AddChild(row2);

        _statusMetaLabel = UiTheme.MakeLabel("", 13, UiTheme.TextPrimary);
        _statusMetaLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row2.AddChild(_statusMetaLabel);

        var ovRow = new HBoxContainer();
        ovRow.AddThemeConstantOverride("separation", 5);
        row2.AddChild(ovRow);
        _layerCaptionLabel = UiTheme.MakeLabel(LocalizationService.T("hud.layer"), 12, UiTheme.TextMuted);
        ovRow.AddChild(_layerCaptionLabel);

        foreach (var (mode, key) in new[]
        {
            (OverlayMode.Normal, "hud.layer.normal"),
            (OverlayMode.Oxygen, "hud.layer.o2"),
            (OverlayMode.Power, "hud.layer.power"),
            (OverlayMode.Durability, "hud.layer.damage")
        })
        {
            var b = UiTheme.MakeButton(LocalizationService.T(key), UiTheme.NeonBlue, mode == OverlayMode.Normal, 12);
            var mCopy = mode;
            b.Pressed += () => _sim.SetOverlay(mCopy);
            _overlayBtns[mode] = b;
            ovRow.AddChild(b);
        }
    }

    private void BuildColonistStrip()
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AnchorLeft = 0; panel.AnchorRight = 1; panel.AnchorTop = 0; panel.AnchorBottom = 0;
        panel.OffsetLeft = 10; panel.OffsetRight = -342; panel.OffsetTop = 96; panel.OffsetBottom = 138;
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(new Color(0.03f, 0.05f, 0.1f, 0.85f), UiTheme.BorderDefault, 6, 6, 4));
        _root.AddChild(panel);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);

        _colonistStrip = new HBoxContainer();
        _colonistStrip.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(_colonistStrip);
    }

    private void BuildAlertStrip()
    {
        _alertPanel = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _alertPanel.AnchorLeft = 0; _alertPanel.AnchorRight = 1; _alertPanel.AnchorTop = 0; _alertPanel.AnchorBottom = 0;
        _alertPanel.OffsetLeft = 10; _alertPanel.OffsetRight = -342; _alertPanel.OffsetTop = 142; _alertPanel.OffsetBottom = 178;
        _alertPanel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(new Color(0.12f, 0.04f, 0.06f, 0.88f), UiTheme.NeonAmber, 6, 6, 3));
        _root.AddChild(_alertPanel);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _alertPanel.AddChild(scroll);

        _alertStrip = new HBoxContainer();
        _alertStrip.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_alertStrip);
    }

    private void BuildPausedBanner()
    {
        _pausedBanner = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _pausedBanner.AnchorLeft = 0.5f; _pausedBanner.AnchorRight = 0.5f; _pausedBanner.AnchorTop = 0; _pausedBanner.AnchorBottom = 0;
        _pausedBanner.OffsetLeft = -270; _pausedBanner.OffsetRight = 150; _pausedBanner.OffsetTop = 184; _pausedBanner.OffsetBottom = 218;
        _pausedBanner.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(new Color(0.18f, 0.12f, 0.03f, 0.94f), UiTheme.NeonAmber, 6, 12, 4, borderWidth: 2));
        _root.AddChild(_pausedBanner);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _pausedBanner.AddChild(row);

        _pausedBannerLabel = UiTheme.MakeLabel(LocalizationService.T("hud.paused_banner"), 12, UiTheme.NeonAmber);
        _pausedBannerLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(_pausedBannerLabel);

        var resumeBtn = UiTheme.MakeButton("▶", UiTheme.NeonGreen, true, 12);
        resumeBtn.Pressed += () => _sim.TogglePause();
        row.AddChild(resumeBtn);
    }

    private void BuildDirectivesCard()
    {
        _directivesPanel = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _directivesPanel.AnchorLeft = 0; _directivesPanel.AnchorRight = 0; _directivesPanel.AnchorTop = 0; _directivesPanel.AnchorBottom = 0;
        _directivesPanel.OffsetLeft = 10; _directivesPanel.OffsetRight = 328; _directivesPanel.OffsetTop = 184; _directivesPanel.OffsetBottom = 336;
        _directivesPanel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(new Color(0.04f, 0.07f, 0.13f, 0.90f), UiTheme.NeonBlue, 6, 10, 8));
        _root.AddChild(_directivesPanel);

        _directivesList = new VBoxContainer();
        _directivesList.AddThemeConstantOverride("separation", 4);
        _directivesPanel.AddChild(_directivesList);
    }

    private void BuildIncidentFeed()
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AnchorLeft = 1; panel.AnchorRight = 1; panel.AnchorTop = 0; panel.AnchorBottom = 1;
        panel.OffsetLeft = -332; panel.OffsetRight = -10; panel.OffsetTop = 96; panel.OffsetBottom = -66;
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(new Color(0.04f, 0.06f, 0.12f, 0.90f), UiTheme.BorderDefault, 8, 10, 8));
        _root.AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        panel.AddChild(box);

        _feedTitleLabel = UiTheme.MakeLabel(LocalizationService.T("hud.feed"), 13, UiTheme.NeonBlue);
        box.AddChild(_feedTitleLabel);

        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(filterRow);
        foreach (var (code, key) in new[] { ("all", "hud.filter.all"), ("warn", "hud.filter.warn"), ("crit", "hud.filter.crit") })
        {
            var fb = UiTheme.MakeButton(LocalizationService.T(key), code == "crit" ? UiTheme.NeonRed : UiTheme.NeonBlue, _logFilter == code, 11);
            fb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            string cCopy = code;
            fb.Pressed += () => { _logFilter = cCopy; RefreshIncidentFeed(); };
            _logFilterBtns[code] = fb;
            filterRow.AddChild(fb);
        }

        box.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddChild(scroll);

        _logFeedList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _logFeedList.AddThemeConstantOverride("separation", 7);
        scroll.AddChild(_logFeedList);
    }

    private void BuildInspectorPanel()
    {
        _inspectorPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _inspectorPanel.AnchorLeft = 0; _inspectorPanel.AnchorRight = 0; _inspectorPanel.AnchorTop = 1; _inspectorPanel.AnchorBottom = 1;
        _inspectorPanel.OffsetLeft = 10; _inspectorPanel.OffsetRight = 418; _inspectorPanel.OffsetTop = -426; _inspectorPanel.OffsetBottom = -66;
        _inspectorPanel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgPanel, UiTheme.NeonBlue, 8, 14, 12));
        _root.AddChild(_inspectorPanel);

        var scroll = new ScrollContainer();
        _inspectorPanel.AddChild(scroll);

        _inspectorBody = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _inspectorBody.AddThemeConstantOverride("separation", 7);
        scroll.AddChild(_inspectorBody);
    }

    private void BuildBottomDock()
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AnchorLeft = 0; panel.AnchorRight = 1; panel.AnchorTop = 1; panel.AnchorBottom = 1;
        panel.OffsetLeft = 10; panel.OffsetRight = -10; panel.OffsetTop = -58; panel.OffsetBottom = -8;
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgPanel, UiTheme.BorderDefault, 8, 12, 6));
        _root.AddChild(panel);

        _bottomDock = new HBoxContainer();
        _bottomDock.AddThemeConstantOverride("separation", 8);
        panel.AddChild(_bottomDock);
    }

    private void BuildStartOverlay()
    {
        _startOverlay?.QueueFree();
        if (_sim.GameStarted) { _startOverlay = null; return; }

        var bg = new ColorRect { Color = new Color(0.02f, 0.04f, 0.08f, 0.95f), MouseFilter = Control.MouseFilterEnum.Stop };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(bg);
        _startOverlay = bg;

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bg.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(700, 0) };
        card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(Color.FromHtml("#0b1220"), UiTheme.NeonBlue, 12, 26, 20));
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 11);
        card.AddChild(box);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(topRow);
        var spacerL = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        topRow.AddChild(spacerL);
        foreach (var (code, lbl) in new[] { ("tr", "TR"), ("en", "EN") })
        {
            var lb = UiTheme.MakeButton(lbl, UiTheme.NeonBlue, LocalizationService.CurrentLanguage == code, 12);
            string cCopy = code;
            lb.Pressed += () =>
            {
                _sim.Settings.Current.Language = cCopy;
                _sim.Settings.ApplyRuntime(_sim.GetTree().Root);
                _sim.Settings.Save();
            };
            topRow.AddChild(lb);
        }

        var h1 = UiTheme.MakeLabel(LocalizationService.T("app.title"), 28, UiTheme.NeonBlue);
        h1.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(h1);

        var sub = UiTheme.MakeLabel(LocalizationService.T("app.subtitle"), 13, UiTheme.TextMuted);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(sub);

        box.AddChild(UiTheme.MakeLabel(LocalizationService.T("menu.mode"), 14, Colors.White));
        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(modeRow);
        foreach (var (m, key) in new[] { (GameMode.Survival, "menu.mode.survival"), (GameMode.NewEarth, "menu.mode.new_earth") })
        {
            var b = UiTheme.MakeButton(LocalizationService.T(key), UiTheme.NeonBlue, _chosenMode == m, 13);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var mCopy = m;
            b.Pressed += () => { _chosenMode = mCopy; BuildStartOverlay(); };
            modeRow.AddChild(b);
        }

        box.AddChild(UiTheme.MakeLabel(LocalizationService.T("menu.difficulty"), 14, Colors.White));
        var diffRow = new HBoxContainer();
        diffRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(diffRow);
        foreach (var (d, key, col) in new[]
        {
            (DifficultyLevel.Easy, "menu.diff.easy", UiTheme.NeonGreen),
            (DifficultyLevel.Normal, "menu.diff.normal", UiTheme.NeonBlue),
            (DifficultyLevel.Hard, "menu.diff.hard", UiTheme.NeonRed)
        })
        {
            var b = UiTheme.MakeButton(LocalizationService.T(key), col, _chosenDifficulty == d, 12);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var dCopy = d;
            b.Pressed += () => { _chosenDifficulty = dCopy; BuildStartOverlay(); };
            diffRow.AddChild(b);
        }

        box.AddChild(UiTheme.MakeLabel(LocalizationService.T("menu.trait"), 14, Colors.White));
        var traitGrid = new GridContainer { Columns = 2 };
        traitGrid.AddThemeConstantOverride("h_separation", 8);
        traitGrid.AddThemeConstantOverride("v_separation", 8);
        box.AddChild(traitGrid);
        foreach (var (tr, key) in new[]
        {
            (CaptainTrait.None, "menu.trait.none"),
            (CaptainTrait.PirateVeteran, "menu.trait.pirate"),
            (CaptainTrait.Botanist, "menu.trait.botanist"),
            (CaptainTrait.ChiefEngineer, "menu.trait.engineer")
        })
        {
            var b = UiTheme.MakeButton(LocalizationService.T(key), UiTheme.NeonBlue, _chosenTrait == tr, 12);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var tCopy = tr;
            b.Pressed += () => { _chosenTrait = tCopy; BuildStartOverlay(); };
            traitGrid.AddChild(b);
        }

        Button? primaryFocusBtn = null;
        if (_sim.HoursPassed > 0)
        {
            string contLbl = $"{LocalizationService.T("menu.continue")} ({TimeFormatter.FormatHours(_sim.HoursPassed, LocalizationService.CurrentLanguage)})";
            var contBtn = UiTheme.MakeButton(contLbl, UiTheme.NeonGreen, true, 15);
            contBtn.Pressed += () =>
            {
                _sim.ContinueGame();
                _startOverlay?.QueueFree();
                _startOverlay = null;
            };
            box.AddChild(contBtn);
            primaryFocusBtn = contBtn;
        }

        var startBtn = UiTheme.MakeButton(LocalizationService.T("menu.new_game"), UiTheme.NeonBlue, _sim.HoursPassed == 0, 15);
        startBtn.Pressed += () =>
        {
            _directivesDismissed = false;
            _sim.StartNewGame(_chosenMode, _chosenTrait, _chosenDifficulty);
            _camera.CenterOnShip();
            _startOverlay?.QueueFree();
            _startOverlay = null;
        };
        box.AddChild(startBtn);
        primaryFocusBtn ??= startBtn;

        var settingsBtn = UiTheme.MakeButton(LocalizationService.T("menu.settings"), UiTheme.TextMuted, false, 13);
        settingsBtn.Pressed += () => _modals.OpenSettingsModal();
        box.AddChild(settingsBtn);

        string controlsHint = LocalizationService.Bi(
            $"Sürüm: {SimulationManager.GameVersion} • Space: Duraklat • WASD: Kamera • Q/E: Zoom • B/G/T/R/M: Paneller",
            $"Version: {SimulationManager.GameVersion} • Space: Pause • WASD: Pan • Q/E: Zoom • B/G/T/R/M: Panels"
        );
        var ver = UiTheme.MakeLabel(controlsHint, 12, UiTheme.TextMuted);
        ver.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(ver);

        primaryFocusBtn.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void RefreshBriefingOverlay(bool forceRebuild = false)
    {
        if (!_sim.GameStarted || !_sim.BriefingPending)
        {
            _briefingOverlay?.QueueFree();
            _briefingOverlay = null;
            return;
        }
        if (_briefingOverlay != null && !forceRebuild) return;

        _briefingOverlay?.QueueFree();
        var bg = new ColorRect { Color = new Color(0.01f, 0.02f, 0.05f, 0.88f), MouseFilter = Control.MouseFilterEnum.Stop };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(bg);
        _briefingOverlay = bg;

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bg.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(660, 0) };
        card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(Color.FromHtml("#0b1220"), UiTheme.NeonBlue, 10, 28, 24, borderWidth: 2));
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 14);
        card.AddChild(box);

        var (title, body) = NarrativeCatalog.GetOpeningBriefing(_sim.Mode, _sim.Trait, _sim.Difficulty, LocalizationService.CurrentLanguage);
        var titleLbl = UiTheme.MakeLabel(title, 20, UiTheme.NeonBlue);
        titleLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(titleLbl);

        box.AddChild(new HSeparator());

        var bodyLbl = UiTheme.MakeLabel(body, 14, UiTheme.TextPrimary);
        bodyLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(bodyLbl);

        var ackBtn = UiTheme.MakeButton(LocalizationService.T("menu.acknowledge"), UiTheme.NeonGreen, true, 15);
        ackBtn.Pressed += () => _sim.AcknowledgeBriefing();
        box.AddChild(ackBtn);
        ackBtn.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void RefreshAll()
    {
        RefreshTopBar();
        RefreshColonistStrip();
        RefreshAlertStrip();
        RefreshPausedBanner();
        RefreshDirectivesCard();
        RefreshIncidentFeed();
        RefreshBottomDock();
        RefreshInspector();
        RefreshBriefingOverlay();
        RefreshEndOverlay();
        _modals.RefreshIfOpen();
    }

    private void RefreshPausedBanner()
    {
        bool show = _sim.GameStarted && !_sim.BriefingPending && !_sim.GameOver && !_sim.GameWon &&
                    _sim.Speed == 0 && !_modals.IsOpen && _startOverlay == null;
        _pausedBanner.Visible = show;
        if (!show) return;

        string baseTxt = LocalizationService.T("hud.paused_banner");
        if (!string.IsNullOrEmpty(_sim.LastPauseReason))
            _pausedBannerLabel.Text = $"⏸ {_sim.LastPauseReason}  •  {LocalizationService.Bi("Devam: Space", "Resume: Space")}";
        else
            _pausedBannerLabel.Text = baseTxt;
    }

    private void RefreshTopBar()
    {
        foreach (Node ch in _resourceStrip.GetChildren()) ch.QueueFree();
        string lang = LocalizationService.CurrentLanguage;
        bool en = lang == "en";

        (ResourceType Type, string Icon, Color Col)[] defs =
        {
            (ResourceType.Oxygen, "O₂", UiTheme.NeonBlue),
            (ResourceType.Energy, "⚡", UiTheme.NeonAmber),
            (ResourceType.Food, "🌾", UiTheme.NeonGreen),
            (ResourceType.Water, "💧", Color.FromHtml("#60a5fa")),
            (ResourceType.Scrap, "⚙", Color.FromHtml("#cbd5e1")),
            (ResourceType.Minerals, "◆", UiTheme.NeonPurple),
            (ResourceType.Medkit, "✚", UiTheme.NeonRed)
        };

        foreach (var (type, icon, col) in defs)
        {
            var r = _sim.Resources[type];
            _sim.LastHourlyRates.TryGetValue(type, out var rate);
            float net = rate?.Net ?? 0f;
            bool low = r.MaxCapacity > 0 && (r.Amount / r.MaxCapacity) < 0.2f;

            string netStr = MathF.Abs(net) < 0.05f ? "" : (net > 0f ? $" (+{net:0.#})" : $" ({net:0.#})");
            var pill = new PanelContainer();
            pill.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, low ? UiTheme.NeonRed : UiTheme.BorderDefault, 6, 7, 3));

            var hbox = new HBoxContainer();
            hbox.AddThemeConstantOverride("separation", 3);
            pill.AddChild(hbox);
            hbox.AddChild(UiTheme.MakeLabel($"{icon} {Mathf.FloorToInt(r.Amount)}/{Mathf.FloorToInt(r.MaxCapacity)}", 13, low ? UiTheme.NeonRed : col));
            if (!string.IsNullOrEmpty(netStr))
            {
                hbox.AddChild(UiTheme.MakeLabel(netStr, 11, net > 0f ? UiTheme.NeonGreen : UiTheme.NeonRed));
            }

            string rName = TimeFormatter.ResourceLabel(type, lang);
            string tip = $"{rName}: {r.Amount:0.#} / {r.MaxCapacity:0}\n" +
                         (en ? $"Production: +{(rate?.Production ?? 0f):0.##}/h\nConsumption: -{(rate?.Consumption ?? 0f):0.##}/h\nNet: {net:+0.##;-0.##;0}/h"
                             : $"Üretim: +{(rate?.Production ?? 0f):0.##}/saat\nTüketim: -{(rate?.Consumption ?? 0f):0.##}/saat\nNet: {net:+0.##;-0.##;0}/saat");
            if (net < -0.05f)
            {
                int hrsLeft = Math.Max(0, Mathf.FloorToInt(r.Amount / MathF.Abs(net)));
                tip += en ? $"\n⚠ Depletes in ~{hrsLeft}h" : $"\n⚠ Tahmini tükenme: ~{hrsLeft} Saat";
            }
            pill.TooltipText = tip;
            _resourceStrip.AddChild(pill);
        }

        string diffTag = _sim.Difficulty switch
        {
            DifficultyLevel.Easy => en ? "EASY" : "KOLAY",
            DifficultyLevel.Hard => en ? "IXION" : "ACIMASIZ",
            _ => "STD"
        };

        string meta = en
            ? $"{_sim.ShipName} [{diffTag}]  •  Cryo: {_sim.Colonists}/300  •  Crew: {_sim.CrewTotal}  •  Cryo HP: {_sim.CryoPodsDurability:0}%  •  Morale: {_sim.Morale:0}%"
            : $"{_sim.ShipName} [{diffTag}]  •  Kriyo: {_sim.Colonists}/300  •  Ekip: {_sim.CrewTotal}  •  Kriyo: %{_sim.CryoPodsDurability:0}  •  Moral: %{_sim.Morale:0}";
        if (_sim.Injured.Total > 0) meta += en ? $"  •  Injured: {_sim.Injured.Total}" : $"  •  Yaralı: {_sim.Injured.Total}";
        if (_sim.Mode == GameMode.NewEarth) meta += en ? $"  •  New Earth: {_sim.DistanceToNewEarth:0.0}%" : $"  •  Yeni Dünya: %{_sim.DistanceToNewEarth:0.0}";
        _statusMetaLabel.Text = meta;
        _clockLabel.Text = TimeFormatter.FormatHours(_sim.HoursPassed, lang);

        foreach (var (spd, btn) in _speedBtns)
        {
            bool active = _sim.Speed == spd;
            Color accent = spd == 0 ? UiTheme.NeonAmber : UiTheme.NeonGreen;
            btn.AddThemeStyleboxOverride("normal", UiTheme.MakePanelStyle(
                active ? new Color(accent.R, accent.G, accent.B, 0.28f) : new Color(0.08f, 0.12f, 0.21f, 0.94f),
                active ? accent : UiTheme.BorderDefault, 6, 7, 4));
        }

        foreach (var (mode, btn) in _overlayBtns)
        {
            bool active = _sim.Overlay == mode;
            btn.AddThemeStyleboxOverride("normal", UiTheme.MakePanelStyle(
                active ? new Color(0.22f, 0.74f, 0.97f, 0.28f) : new Color(0.08f, 0.12f, 0.21f, 0.94f),
                active ? UiTheme.NeonBlue : UiTheme.BorderDefault, 6, 8, 4));
        }
    }

    private void RefreshColonistStrip()
    {
        foreach (Node ch in _colonistStrip.GetChildren()) ch.QueueFree();
        string lang = LocalizationService.CurrentLanguage;

        foreach (var pawn in _sim.Pawns)
        {
            var meta = ModuleCatalog.Roles[pawn.Role];
            bool selected = _sim.SelectedKind == SelectionKind.Pawn && _sim.SelectedId == pawn.Id;
            string prefix = pawn.IsInjured ? "✚ " : "";
            string btnTxt = $"{prefix}{pawn.Callsign} ({meta.GetShortLabel(lang)})";
            Color accent = pawn.IsInjured ? UiTheme.NeonRed : meta.UniformColor;
            var btn = UiTheme.MakeButton(btnTxt, accent, selected, 12);
            btn.TooltipText = $"{pawn.Name} — {TimeFormatter.ArchetypeLabel(pawn.Archetype, lang)} • Lv.{pawn.Level} ({pawn.TotalStats}/25) | S:{pawn.Str} D:{pawn.Dex} I:{pawn.Int}";
            string pid = pawn.Id;
            btn.Pressed += () => _sim.SelectPawn(pid, follow: true);
            _colonistStrip.AddChild(btn);
        }
    }

    private void RefreshAlertStrip()
    {
        foreach (Node ch in _alertStrip.GetChildren()) ch.QueueFree();
        var alerts = _sim.GetAlerts();
        _alertPanel.Visible = _sim.GameStarted && alerts.Count > 0;
        if (!_alertPanel.Visible) return;

        foreach (var alert in alerts)
        {
            Color col = alert.Severity switch
            {
                EventSeverity.Critical => UiTheme.NeonRed,
                EventSeverity.Danger => UiTheme.NeonRed,
                EventSeverity.Warning => UiTheme.NeonAmber,
                _ => UiTheme.NeonBlue
            };
            var btn = UiTheme.MakeButton(alert.Text, col, alert.Severity == EventSeverity.Critical, 12);
            var aCopy = alert;
            btn.Pressed += () =>
            {
                if (!string.IsNullOrEmpty(aCopy.FocusRoomId)) _sim.FocusOnRoom(aCopy.FocusRoomId);
                else if (aCopy.OpenModal == "crew") _modals.OpenCrewModal();
                else if (aCopy.OpenModal == "radar") _modals.OpenRadarModal();
                else if (aCopy.OpenModal == "build") _modals.OpenBuildModal(null);
            };
            _alertStrip.AddChild(btn);
        }
    }

    private void RefreshDirectivesCard()
    {
        if (!_sim.GameStarted || _sim.Difficulty == DifficultyLevel.Hard)
        {
            _directivesPanel.Visible = false;
            return;
        }

        bool en = LocalizationService.CurrentLanguage == "en";

        // Easy Mode: 5-step Guided Tutorial!
        if (_sim.Difficulty == DifficultyLevel.Easy)
        {
            if (_sim.TutorialSkipped)
            {
                _directivesPanel.Visible = false;
                return;
            }

            var steps = NarrativeCatalog.EasyTutorialSteps;
            var currentStep = steps.FirstOrDefault(s => !_sim.IsTutorialStepCompleted(s.Id));
            if (string.IsNullOrEmpty(currentStep.Id))
            {
                _directivesPanel.Visible = false;
                return;
            }

            _directivesPanel.Visible = true;
            foreach (Node ch in _directivesList.GetChildren()) ch.QueueFree();

            var hdr = new HBoxContainer();
            var title = UiTheme.MakeLabel($"★ {LocalizationService.T("hud.tutorial")}", 12, UiTheme.NeonGreen);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            hdr.AddChild(title);
            var skipBtn = UiTheme.MakeButton(LocalizationService.T("hud.skip_tutorial"), UiTheme.TextMuted, false, 11);
            skipBtn.Pressed += () => _sim.SkipTutorial();
            hdr.AddChild(skipBtn);
            _directivesList.AddChild(hdr);

            var stepTitle = UiTheme.MakeLabel(en ? currentStep.TitleEn : currentStep.TitleTr, 13, UiTheme.NeonBlue);
            stepTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _directivesList.AddChild(stepTitle);

            var stepDesc = UiTheme.MakeLabel(en ? currentStep.DescEn : currentStep.DescTr, 12, UiTheme.TextPrimary);
            stepDesc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _directivesList.AddChild(stepDesc);

            int doneCount = steps.Count(s => _sim.IsTutorialStepCompleted(s.Id));
            _directivesList.AddChild(new ProgressBar { MinValue = 0, MaxValue = steps.Count, Value = doneCount, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) });
            return;
        }

        // Normal Mode: Compact 4-item Captain Directives
        if (_directivesDismissed)
        {
            _directivesPanel.Visible = false;
            return;
        }

        var dirs = NarrativeCatalog.OnboardingDirectives;
        if (dirs.All(d => _sim.IsDirectiveCompleted(d.Id)))
        {
            _directivesPanel.Visible = false;
            return;
        }

        _directivesPanel.Visible = true;
        foreach (Node ch in _directivesList.GetChildren()) ch.QueueFree();

        var nhdr = new HBoxContainer();
        var ntitle = UiTheme.MakeLabel(LocalizationService.T("hud.directives"), 12, UiTheme.NeonBlue);
        ntitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        nhdr.AddChild(ntitle);
        var hideBtn = UiTheme.MakeButton(LocalizationService.T("hud.hide"), UiTheme.TextMuted, false, 11);
        hideBtn.Pressed += () => { _directivesDismissed = true; _directivesPanel.Visible = false; };
        nhdr.AddChild(hideBtn);
        _directivesList.AddChild(nhdr);

        foreach (var d in dirs)
        {
            bool done = _sim.IsDirectiveCompleted(d.Id);
            string lbl = $"{(done ? "✓" : "○")} {(en ? d.En : d.Tr)}";
            var item = UiTheme.MakeLabel(lbl, 12, done ? UiTheme.NeonGreen : UiTheme.TextPrimary);
            item.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _directivesList.AddChild(item);
        }
    }

    private void RefreshIncidentFeed()
    {
        foreach (var (code, btn) in _logFilterBtns)
        {
            bool active = _logFilter == code;
            Color accent = code == "crit" ? UiTheme.NeonRed : UiTheme.NeonBlue;
            btn.AddThemeStyleboxOverride("normal", UiTheme.MakePanelStyle(
                active ? new Color(accent.R, accent.G, accent.B, 0.28f) : new Color(0.08f, 0.12f, 0.21f, 0.94f),
                active ? accent : UiTheme.BorderDefault, 6, 8, 4));
        }

        foreach (Node ch in _logFeedList.GetChildren()) ch.QueueFree();

        IEnumerable<GameEvent> filtered = _logFilter switch
        {
            "warn" => _sim.Logs.Where(l => l.Severity >= EventSeverity.Warning),
            "crit" => _sim.Logs.Where(l => l.Severity >= EventSeverity.Danger),
            _ => _sim.Logs
        };

        bool en = LocalizationService.CurrentLanguage == "en";
        foreach (var log in filtered.Take(18))
        {
            Color border = log.Severity switch
            {
                EventSeverity.Critical => UiTheme.NeonRed,
                EventSeverity.Danger => UiTheme.NeonRed,
                EventSeverity.Warning => UiTheme.NeonAmber,
                _ => UiTheme.BorderDefault
            };

            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, border, 6, 10, 8, borderWidth: log.Severity >= EventSeverity.Danger ? 2 : 1));
            _logFeedList.AddChild(card);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 5);
            card.AddChild(box);

            if (AssetPolicy.UseExternalImages && !string.IsNullOrEmpty(log.ImagePath))
            {
                var tex = UiTheme.LoadEventTexture(log.ImagePath);
                if (tex != null)
                {
                    box.AddChild(new TextureRect
                    {
                        Texture = tex,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                        CustomMinimumSize = new Vector2(0, 92)
                    });
                }
            }

            string sevBadge = log.Severity switch
            {
                EventSeverity.Critical => en ? "CRITICAL" : "KRİTİK",
                EventSeverity.Danger => en ? "ALERT" : "TEHLİKE",
                EventSeverity.Warning => en ? "WARN" : "UYARI",
                _ => en ? "LOG" : "KAYIT"
            };
            var hdr = UiTheme.MakeLabel($"[{log.TimestampHours:D4}h] // {sevBadge}", 11,
                log.Severity >= EventSeverity.Danger ? UiTheme.NeonRed
                : log.Severity == EventSeverity.Warning ? UiTheme.NeonAmber : UiTheme.NeonBlue);
            box.AddChild(hdr);

            var txt = UiTheme.MakeLabel(log.Message, 13,
                log.Severity >= EventSeverity.Danger ? Color.FromHtml("#fecaca")
                : log.Severity == EventSeverity.Warning ? Color.FromHtml("#fef08a") : UiTheme.TextPrimary);
            txt.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.AddChild(txt);

            if (log.Action != null || !string.IsNullOrEmpty(log.RoomId))
            {
                var actRow = new HBoxContainer();
                actRow.AddThemeConstantOverride("separation", 6);
                box.AddChild(actRow);

                if (!string.IsNullOrEmpty(log.RoomId))
                {
                    var goBtn = UiTheme.MakeButton(LocalizationService.T("hud.go_room"), UiTheme.NeonBlue, false, 12);
                    string rid = log.RoomId;
                    goBtn.Pressed += () => _sim.FocusOnRoom(rid);
                    actRow.AddChild(goBtn);
                }

                if (log.Action != null)
                {
                    var qBtn = UiTheme.MakeButton(log.Action.Label, UiTheme.NeonGreen, true, 12);
                    string lid = log.Id;
                    qBtn.Pressed += () => _sim.ExecuteLogAction(lid);
                    actRow.AddChild(qBtn);
                }
            }
        }
    }

    private void RefreshInspector()
    {
        foreach (Node ch in _inspectorBody.GetChildren()) ch.QueueFree();

        if (_sim.SelectedKind == SelectionKind.None || string.IsNullOrEmpty(_sim.SelectedId))
        {
            _inspectorPanel.Visible = false;
            return;
        }

        _inspectorPanel.Visible = true;
        string lang = LocalizationService.CurrentLanguage;
        bool en = lang == "en";

        if (_sim.SelectedKind == SelectionKind.Room)
        {
            var room = _sim.Rooms.FirstOrDefault(r => r.Id == _sim.SelectedId);
            if (room == null) { _inspectorPanel.Visible = false; return; }
            var def = ModuleCatalog.Modules[room.Type];

            _inspectorBody.AddChild(UiTheme.MakeLabel($"{def.GetLabel(lang)} ({room.SlotCode})", 18, def.AccentColor));
            string statusTxt = room.Status switch
            {
                ModuleStatus.Active => !room.PowerEnabled
                    ? (en ? "Powered Down" : "Güç Kapatıldı")
                    : !room.IsPowered
                        ? (en ? "NO POWER (Grid Overload)" : "GÜÇ YOK (Şebeke Yetersiz)")
                        : (en ? "Online" : "Aktif"),
                ModuleStatus.Damaged => en ? "DAMAGED" : "HASARLI",
                ModuleStatus.UnderConstruction => en ? $"Building ({room.BuildProgress:0}%)" : $"İnşa Ediliyor (%{room.BuildProgress:0})",
                ModuleStatus.Upgrading => en ? $"Upgrading ({room.BuildProgress:0}%)" : $"Yükseltiliyor (%{room.BuildProgress:0})",
                ModuleStatus.Dismantling => en ? $"Dismantling ({room.BuildProgress:0}%)" : $"Sökülüyor (%{room.BuildProgress:0})",
                ModuleStatus.Locked => en ? "Sealed (Tech Required)" : "Kilitli (Araştırma Gerekli)",
                _ => en ? "Empty" : "Boş"
            };
            Color statusCol = room.Status == ModuleStatus.Damaged || (room.Status == ModuleStatus.Active && (!room.PowerEnabled || !room.IsPowered))
                ? UiTheme.NeonRed : UiTheme.TextPrimary;
            _inspectorBody.AddChild(UiTheme.MakeLabel(
                en ? $"Status: {statusTxt}  •  Lv.{room.Level}/{def.MaxLevel}" : $"Durum: {statusTxt}  •  Sv.{room.Level}/{def.MaxLevel}",
                13, statusCol));

            if (room.Status is ModuleStatus.Active or ModuleStatus.Damaged)
            {
                _inspectorBody.AddChild(UiTheme.MakeLabel(
                    en ? $"Integrity: {Mathf.FloorToInt(room.Durability)}%" : $"Dayanıklılık: %{Mathf.FloorToInt(room.Durability)}",
                    13, UiTheme.TextMuted));
                _inspectorBody.AddChild(new ProgressBar { MinValue = 0, MaxValue = 100, Value = room.Durability, CustomMinimumSize = new Vector2(0, 15) });
            }

            var desc = UiTheme.MakeLabel(def.GetDescription(lang), 13, UiTheme.TextMuted);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _inspectorBody.AddChild(desc);

            if (room.Status == ModuleStatus.Active && room.PowerEnabled && def.AssociatedRole.HasValue)
            {
                var role = def.AssociatedRole.Value;
                var roleMeta = ModuleCatalog.Roles[role];
                int cur = _sim.GetRoleCount(role);
                int cap = _sim.GetRoleCapacity(role);
                int idle = _sim.GetHealthyIdleCount();

                var wRow = new HBoxContainer();
                wRow.AddThemeConstantOverride("separation", 5);
                _inspectorBody.AddChild(wRow);

                string statBadge = role == CrewRole.Security ? "STR/DEX" : TimeFormatter.StatLabel(roleMeta.PrimaryStat);
                var wLbl = UiTheme.MakeLabel($"{roleMeta.GetLabel(lang)} [{statBadge}]: {cur}/{cap}", 13, roleMeta.UniformColor);
                wLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                wRow.AddChild(wLbl);

                var zero = UiTheme.MakeButton("0", UiTheme.NeonRed, false, 12);
                zero.Disabled = cur <= 0;
                zero.Pressed += () => _sim.SetRoleAllocation(role, 0);
                wRow.AddChild(zero);

                var minus = UiTheme.MakeButton("-", UiTheme.NeonRed, false, 13);
                minus.Disabled = cur <= 0;
                minus.Pressed += () => _sim.SetRoleAllocation(role, cur - 1);
                wRow.AddChild(minus);

                var plus = UiTheme.MakeButton("+", UiTheme.NeonGreen, false, 13);
                plus.TooltipText = $"+1 {roleMeta.GetLabel(lang)}: {roleMeta.GetStats(lang)}";
                plus.Disabled = cur >= cap || idle <= 0;
                plus.Pressed += () => _sim.SetRoleAllocation(role, cur + 1);
                wRow.AddChild(plus);

                var maxB = UiTheme.MakeButton("Max", UiTheme.NeonGreen, false, 12);
                maxB.Disabled = cur >= cap || idle <= 0;
                maxB.Pressed += () => _sim.SetRoleAllocation(role, Math.Min(cap, cur + idle));
                wRow.AddChild(maxB);
            }

            // Cryo Bay: 3 Frozen Candidate Dossier Picker!
            if (room.Type == ModuleType.CryoBay)
            {
                float thawCost = _sim.CryoThawEnergyCost;
                bool canThaw = _sim.Colonists > 0 && _sim.Resources[ResourceType.Energy].Amount >= thawCost && _sim.CryoPodsDurability > 0f;
                _inspectorBody.AddChild(UiTheme.MakeLabel(
                    $"{LocalizationService.T("inspector.cryo_dossier")} ({thawCost:0} E • {_sim.CryoThawDazeHours}h)",
                    12, UiTheme.NeonBlue));

                foreach (var cand in _sim.CryoCandidates)
                {
                    string lbl = $"[{cand.PodCode}] {cand.Name} • {TimeFormatter.ArchetypeLabel(cand.Archetype, lang)}\n" +
                                 $"S:{cand.Str}  D:{cand.Dex}  I:{cand.Int}  •  {CrewNames.TraitLabel(cand.Trait, lang)}";
                    var cBtn = UiTheme.MakeButton(lbl, UiTheme.NeonBlue, canThaw, 12);
                    cBtn.Alignment = HorizontalAlignment.Left;
                    cBtn.Disabled = !canThaw;
                    string cid = cand.Id;
                    cBtn.Pressed += () => _sim.WakeCryoColonist(cid);
                    _inspectorBody.AddChild(cBtn);
                }
            }

            var actions = new HBoxContainer();
            actions.AddThemeConstantOverride("separation", 6);
            _inspectorBody.AddChild(actions);

            if (room.Type == ModuleType.Empty)
            {
                var buildBtn = UiTheme.MakeButton(LocalizationService.T("inspector.build_module"), UiTheme.NeonBlue, true, 14);
                string rid = room.Id;
                buildBtn.Pressed += () => _modals.OpenBuildModal(rid);
                actions.AddChild(buildBtn);
            }
            else if (!room.IsCore && room.Type != ModuleType.Locked)
            {
                if (room.Status == ModuleStatus.Active)
                {
                    var pwrBtn = UiTheme.MakeButton(
                        room.PowerEnabled ? LocalizationService.T("inspector.power_on") : LocalizationService.T("inspector.power_off"),
                        room.PowerEnabled ? UiTheme.NeonAmber : UiTheme.NeonGreen, !room.PowerEnabled, 12);
                    string prid = room.Id;
                    pwrBtn.Pressed += () => _sim.ToggleRoomPower(prid);
                    actions.AddChild(pwrBtn);
                }
                if (room.Status == ModuleStatus.Active && room.Level < def.MaxLevel)
                {
                    float eCost = 200f * room.Level;
                    float sCost = 50f * room.Level;
                    var upBtn = UiTheme.MakeButton($"{LocalizationService.T("inspector.upgrade")} ({eCost:0}E/{sCost:0}S)", UiTheme.NeonBlue, false, 12);
                    string rid = room.Id;
                    upBtn.Pressed += () => _sim.UpgradeRoom(rid);
                    actions.AddChild(upBtn);
                }
                if (room.Status is ModuleStatus.Active or ModuleStatus.Damaged)
                {
                    var remBtn = UiTheme.MakeButton(LocalizationService.T("inspector.dismantle"), UiTheme.NeonRed, false, 12);
                    string rid = room.Id;
                    remBtn.Pressed += () => _sim.DismantleRoom(rid);
                    actions.AddChild(remBtn);
                }
                if (room.Status is ModuleStatus.UnderConstruction or ModuleStatus.Upgrading or ModuleStatus.Dismantling)
                {
                    var cancelBtn = UiTheme.MakeButton(LocalizationService.T("inspector.cancel_build"), UiTheme.NeonAmber, false, 12);
                    string rid = room.Id;
                    cancelBtn.Pressed += () => _sim.CancelConstruction(rid);
                    actions.AddChild(cancelBtn);
                }
            }
        }
        else if (_sim.SelectedKind == SelectionKind.Pawn)
        {
            var pawn = _sim.Pawns.FirstOrDefault(p => p.Id == _sim.SelectedId);
            if (pawn == null) { _inspectorPanel.Visible = false; return; }
            var meta = ModuleCatalog.Roles[pawn.Role];

            // Header: Name + Level + Total Stats/25
            var nameRow = new HBoxContainer();
            var nLbl = UiTheme.MakeLabel(pawn.Name, 17, pawn.IsInjured ? UiTheme.NeonRed : meta.UniformColor);
            nLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            nameRow.AddChild(nLbl);
            string stars = pawn.VeteranTier > 0 ? new string('★', pawn.VeteranTier) + " " : "";
            nameRow.AddChild(UiTheme.MakeLabel($"{stars}Lv.{pawn.Level}/20 ({pawn.TotalStats}/25)", 13, UiTheme.NeonAmber));
            _inspectorBody.AddChild(nameRow);

            // Archetype + Next Level Stat Prediction
            StatKind nextStat = pawn.GetDominantUpcomingStat(meta.PrimaryStat == StatKind.None ? StatKind.Dex : meta.PrimaryStat);
            string nextHint = pawn.Level >= PawnData.MaxLevel
                ? (en ? "MAX LEVEL" : "MAKS SEVİYE")
                : (en ? $"Next Lv → +1 {TimeFormatter.StatLabel(nextStat)}" : $"Sonraki Sv → +1 {TimeFormatter.StatLabel(nextStat)}");
            _inspectorBody.AddChild(UiTheme.MakeLabel($"{TimeFormatter.ArchetypeLabel(pawn.Archetype, lang)}  •  {nextHint}", 12, UiTheme.NeonBlue));

            // XP Bar
            var xpProg = new ProgressBar
            {
                MinValue = 0,
                MaxValue = pawn.XpToNextLevel,
                Value = pawn.Level >= PawnData.MaxLevel ? pawn.XpToNextLevel : pawn.Xp,
                CustomMinimumSize = new Vector2(0, 12),
                ShowPercentage = false
            };
            xpProg.TooltipText = $"XP: {pawn.Xp:0}/{pawn.XpToNextLevel:0}";
            _inspectorBody.AddChild(xpProg);

            // RPG Stat Pills with Individual Archetype Caps (e.g. STR 4/14)
            var statRow = new HBoxContainer();
            statRow.AddThemeConstantOverride("separation", 6);
            _inspectorBody.AddChild(statRow);
            foreach (var (sk, val, col) in new[]
            {
                (StatKind.Str, pawn.Str, UiTheme.NeonAmber),
                (StatKind.Dex, pawn.Dex, UiTheme.NeonGreen),
                (StatKind.Int, pawn.Int, UiTheme.NeonPurple)
            })
            {
                bool match = meta.PrimaryStat == sk || (pawn.Role is CrewRole.Security or CrewRole.Expedition && sk is StatKind.Str or StatKind.Dex);
                int cap = pawn.GetStatCap(sk);
                var sp = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                sp.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, match ? col : UiTheme.BorderDefault, 5, 6, 3, borderWidth: match ? 2 : 1));
                var sLbl = UiTheme.MakeLabel($"{(match ? "★ " : "")}{TimeFormatter.StatLabel(sk)} {val}/{cap}", 12, match ? col : UiTheme.TextPrimary);
                sLbl.HorizontalAlignment = HorizontalAlignment.Center;
                sp.AddChild(sLbl);
                statRow.AddChild(sp);
            }

            string healthTxt = pawn.Health switch
            {
                CrewHealthStatus.LightInjury => LocalizationService.T("inspector.health.light"),
                CrewHealthStatus.ModerateInjury => LocalizationService.T("inspector.health.moderate"),
                CrewHealthStatus.SevereInjury => LocalizationService.T("inspector.health.severe"),
                _ => LocalizationService.T("inspector.health.healthy")
            };
            Color healthCol = pawn.IsInjured ? UiTheme.NeonRed : UiTheme.NeonGreen;
            float eff = pawn.GetWorkEfficiency(pawn.Role);
            string effTxt = pawn.IsInjured ? "0%" : $"{Mathf.RoundToInt(eff * 100f)}%";
            _inspectorBody.AddChild(UiTheme.MakeLabel(
                en ? $"Health: {healthTxt}  •  Speed: {effTxt}  •  Mood: {Mathf.FloorToInt(pawn.Mood)}%"
                   : $"Sağlık: {healthTxt}  •  Hız: {effTxt}  •  Moral: %{Mathf.FloorToInt(pawn.Mood)}",
                12, healthCol));

            string traitLine = CrewNames.TraitLabel(pawn.Trait, lang);
            if (pawn.CryoDazeHours > 0)
                traitLine += $"  •  ❄ {LocalizationService.T("inspector.cryo_daze")} ({pawn.CryoDazeHours}h)";
            _inspectorBody.AddChild(UiTheme.MakeLabel(traitLine, 12, UiTheme.TextMuted));

            _inspectorBody.AddChild(UiTheme.MakeLabel($"{meta.GetLabel(lang)} — {pawn.ActivityLabel}", 12, UiTheme.NeonBlue));

            if (pawn.Role != CrewRole.Expedition && !pawn.IsInjured)
            {
                _inspectorBody.AddChild(UiTheme.MakeLabel(LocalizationService.T("inspector.change_role"), 12, UiTheme.TextMuted));
                var opt = new OptionButton();
                opt.AddThemeFontSizeOverride("font_size", 13);
                var roleList = new List<CrewRole> { CrewRole.Idle };
                roleList.AddRange(ModuleCatalog.AssignableRoles);
                int selIdx = 0;
                for (int i = 0; i < roleList.Count; i++)
                {
                    var r = roleList[i];
                    var rm = ModuleCatalog.Roles[r];
                    int cap = _sim.GetRoleCapacity(r);
                    int cnt = _sim.GetRoleCount(r);
                    string fit = r == CrewRole.Idle ? ""
                        : r == CrewRole.Security ? $" [S:{pawn.Str}/D:{pawn.Dex}]"
                        : $" [{TimeFormatter.StatLabel(rm.PrimaryStat)}:{pawn.GetStat(rm.PrimaryStat)}]";
                    string txt = r == CrewRole.Idle ? rm.GetLabel(lang) : $"{rm.GetLabel(lang)}{fit} ({cnt}/{cap})";
                    opt.AddItem(txt, i);
                    if (r == pawn.Role) selIdx = i;
                }
                opt.Selected = selIdx;
                string pid = pawn.Id;
                opt.ItemSelected += idx => _sim.SetPawnRole(pid, roleList[(int)idx]);
                _inspectorBody.AddChild(opt);
            }

            bool following = _sim.FollowPawnId == pawn.Id;
            var followBtn = UiTheme.MakeButton(following ? LocalizationService.T("inspector.unfollow") : LocalizationService.T("inspector.follow"), UiTheme.NeonBlue, following, 13);
            string fpId = pawn.Id;
            followBtn.Pressed += () => _sim.SetFollowPawn(following ? null : fpId);
            _inspectorBody.AddChild(followBtn);

            var tip = UiTheme.MakeLabel(LocalizationService.T("inspector.move_tip"), 11, UiTheme.TextMuted);
            tip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _inspectorBody.AddChild(tip);
        }
    }

    private void RefreshBottomDock()
    {
        foreach (Node ch in _bottomDock.GetChildren()) ch.QueueFree();

        var buildBtn = UiTheme.MakeButton(LocalizationService.T("hud.build"), UiTheme.NeonBlue, false, 13);
        buildBtn.Pressed += () => _modals.OpenBuildModal(_sim.SelectedKind == SelectionKind.Room ? _sim.SelectedId : null);
        _bottomDock.AddChild(buildBtn);

        var crewBtn = UiTheme.MakeButton($"{LocalizationService.T("hud.crew")} ({_sim.GetHealthyIdleCount()}/{_sim.CrewTotal})", UiTheme.NeonGreen, false, 13);
        crewBtn.Pressed += () => _modals.OpenCrewModal();
        _bottomDock.AddChild(crewBtn);

        if (_sim.HasInstalledModule(ModuleType.Laboratory))
        {
            var activeTech = _sim.Technologies.FirstOrDefault(t => t.IsResearching);
            string techTxt = activeTech != null ? $"{LocalizationService.T("hud.tech")} ({activeTech.Progress:0}/{activeTech.MaxProgress:0})" : LocalizationService.T("hud.tech");
            var techBtn = UiTheme.MakeButton(techTxt, UiTheme.NeonPurple, activeTech != null, 13);
            techBtn.Pressed += () => _modals.OpenTechModal();
            _bottomDock.AddChild(techBtn);
        }

        if (_sim.HasInstalledModule(ModuleType.Radar) || _sim.ActiveAnomalies.Count > 0)
        {
            int count = _sim.ActiveAnomalies.Count;
            var radBtn = UiTheme.MakeButton(count > 0 ? $"{LocalizationService.T("hud.radar")} ({count})" : LocalizationService.T("hud.radar"), UiTheme.NeonAmber, count > 0, 13);
            radBtn.Pressed += () => _modals.OpenRadarModal();
            _bottomDock.AddChild(radBtn);
        }

        if (_sim.HasInstalledModule(ModuleType.ShuttleBay))
        {
            var expBtn = UiTheme.MakeButton($"{LocalizationService.T("hud.shuttle")} ({_sim.ActiveExpeditions.Count})", UiTheme.NeonBlue, _sim.ActiveExpeditions.Count > 0, 13);
            expBtn.Pressed += () => _modals.OpenExpeditionModal();
            _bottomDock.AddChild(expBtn);
        }

        bool hasDamaged = _sim.CryoPodsDurability < 90f || _sim.Rooms.Any(r => (r.Status is ModuleStatus.Active or ModuleStatus.Damaged) && r.Durability < 90f);
        if (hasDamaged)
        {
            var emergBtn = UiTheme.MakeButton($"🔧 {LocalizationService.T("hud.emergency_repair")}", UiTheme.NeonRed, true, 13);
            emergBtn.Pressed += () => _sim.TriggerEmergencyRepair();
            _bottomDock.AddChild(emergBtn);
        }

        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _bottomDock.AddChild(spacer);

        var zoomOutBtn = UiTheme.MakeButton("−", UiTheme.NeonBlue, false, 14);
        zoomOutBtn.Pressed += () => _camera.ZoomBy(0.84f, towardCursor: false);
        _bottomDock.AddChild(zoomOutBtn);

        _zoomResetBtn = UiTheme.MakeButton($"{_camera.ZoomPercent}%", UiTheme.TextMuted, false, 12);
        _zoomResetBtn.Pressed += () => _camera.ResetZoom();
        _bottomDock.AddChild(_zoomResetBtn);

        var zoomInBtn = UiTheme.MakeButton("+", UiTheme.NeonBlue, false, 14);
        zoomInBtn.Pressed += () => _camera.ZoomBy(1.18f, towardCursor: false);
        _bottomDock.AddChild(zoomInBtn);

        var centerBtn = UiTheme.MakeButton(LocalizationService.T("hud.center"), UiTheme.TextMuted, false, 12);
        centerBtn.Pressed += () => _camera.CenterOnShip();
        _bottomDock.AddChild(centerBtn);

        var settingsBtn = UiTheme.MakeButton(LocalizationService.T("hud.settings"), UiTheme.NeonBlue, false, 12);
        settingsBtn.Pressed += () => _modals.OpenSettingsModal();
        _bottomDock.AddChild(settingsBtn);

        var menuBtn = UiTheme.MakeButton(LocalizationService.T("hud.menu"), UiTheme.TextMuted, false, 12);
        menuBtn.Pressed += () =>
        {
            _sim.SetSpeed(0, LocalizationService.T("menu.paused"));
            _sim.SaveGame();
            BuildPauseOverlay();
        };
        _bottomDock.AddChild(menuBtn);
    }

    private void BuildPauseOverlay()
    {
        _startOverlay?.QueueFree();
        var bg = new ColorRect { Color = new Color(0.02f, 0.04f, 0.08f, 0.92f), MouseFilter = Control.MouseFilterEnum.Stop };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(bg);
        _startOverlay = bg;

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bg.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(460, 0) };
        card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(Color.FromHtml("#0b1220"), UiTheme.NeonBlue, 12, 24, 20));
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        box.AddChild(UiTheme.MakeLabel(LocalizationService.T("menu.paused"), 24, UiTheme.NeonBlue));

        var resumeBtn = UiTheme.MakeButton(LocalizationService.T("menu.resume"), UiTheme.NeonGreen, true, 15);
        resumeBtn.Pressed += () =>
        {
            _startOverlay?.QueueFree();
            _startOverlay = null;
            _sim.TogglePause();
        };
        box.AddChild(resumeBtn);

        var settingsBtn = UiTheme.MakeButton(LocalizationService.T("menu.settings"), UiTheme.NeonBlue, false, 14);
        settingsBtn.Pressed += () => _modals.OpenSettingsModal();
        box.AddChild(settingsBtn);

        var restartBtn = UiTheme.MakeButton(LocalizationService.T("menu.restart"), UiTheme.NeonRed, false, 14);
        restartBtn.Pressed += () =>
        {
            _directivesDismissed = false;
            _sim.StartNewGame(_sim.Mode, _sim.Trait, _sim.Difficulty);
            _camera.CenterOnShip();
            _startOverlay?.QueueFree();
            _startOverlay = null;
        };
        box.AddChild(restartBtn);
        resumeBtn.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void RefreshEndOverlay()
    {
        if (!_sim.GameOver && !_sim.GameWon)
        {
            _endOverlay?.QueueFree();
            _endOverlay = null;
            return;
        }
        if (_endOverlay != null) return;

        string lang = LocalizationService.CurrentLanguage;
        bool en = lang == "en";

        var bg = new ColorRect { Color = new Color(0.01f, 0.02f, 0.05f, 0.88f), MouseFilter = Control.MouseFilterEnum.Stop };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(bg);
        _endOverlay = bg;

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bg.AddChild(center);

        Color accent = _sim.GameWon ? UiTheme.NeonGreen : UiTheme.NeonRed;
        var card = new PanelContainer { CustomMinimumSize = new Vector2(580, 0) };
        card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(Color.FromHtml("#0b1220"), accent, 12, 28, 24, borderWidth: 2));
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        var title = UiTheme.MakeLabel(LocalizationService.T(_sim.GameWon ? "end.won" : "end.lost"), 26, accent);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(title);

        string epitaph = _sim.GameWon
            ? (en ? $"{_sim.ShipName} achieved orbit around New Earth after {TimeFormatter.FormatHours(_sim.HoursPassed, lang)} with {_sim.Colonists} cryo colonists and {_sim.CrewTotal} awake crew."
                  : $"{_sim.ShipName}, {TimeFormatter.FormatHours(_sim.HoursPassed, lang)} sonunda {_sim.Colonists} kriyo kolonisti ve {_sim.CrewTotal} mürettebatla Yeni Dünya yörüngesine ulaştı!")
            : NarrativeCatalog.GetFailureEpitaph(_sim.Stats.FailureReasonKey, lang);

        var msg = UiTheme.MakeLabel(epitaph, 14, UiTheme.TextPrimary);
        msg.HorizontalAlignment = HorizontalAlignment.Center;
        msg.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(msg);

        box.AddChild(new HSeparator());
        box.AddChild(UiTheme.MakeLabel(LocalizationService.T("end.report"), 14, UiTheme.NeonBlue));

        var st = _sim.Stats;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 6);
        box.AddChild(grid);

        (string K, string V)[] rows =
        {
            (en ? "Voyage Duration" : "Sefer Süresi", TimeFormatter.FormatHours(_sim.HoursPassed, lang)),
            (en ? "Difficulty / Seed" : "Zorluk / Tohum", $"{_sim.Difficulty} (#{_sim.VoyageSeed & 0xFFFF:X4})"),
            (en ? "Modules Built / Upgraded" : "İnşa / Yükseltme", $"{st.ModulesBuilt} / {st.ModulesUpgraded}"),
            (en ? "Technologies Unlocked" : "Açılan Teknoloji", $"{st.TechsUnlocked} / {_sim.Technologies.Count}"),
            (en ? "Expeditions / Pirates Repelled" : "Keşif / Püskürtülen Korsan", $"{st.ExpeditionsCompleted} / {st.PiratesRepelled}"),
            (en ? "Crew Healed / Level-Ups" : "İyileşen / Seviye Atlama", $"{st.ColonistsHealed} / {st.TotalLevelUps}"),
            (en ? "Work Accidents" : "İş Kazaları", $"{st.WorkAccidents}"),
            (en ? "Crew Deaths / Cryo Deaths" : "Ekip Kaybı / Kriyo Kaybı", $"{st.CrewDeaths} / {st.CryoDeaths}")
        };

        foreach (var (k, v) in rows)
        {
            grid.AddChild(UiTheme.MakeLabel($"{k}: {v}", 13, UiTheme.TextMuted));
        }

        var againBtn = UiTheme.MakeButton(LocalizationService.T("menu.new_game"), accent, true, 16);
        againBtn.Pressed += () =>
        {
            _endOverlay?.QueueFree();
            _endOverlay = null;
            _directivesDismissed = false;
            _sim.StartNewGame(_sim.Mode, _sim.Trait, _sim.Difficulty);
            _camera.CenterOnShip();
        };
        box.AddChild(againBtn);
        againBtn.CallDeferred(Control.MethodName.GrabFocus);
    }
}
