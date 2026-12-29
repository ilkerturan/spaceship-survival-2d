using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceshipSurvival2D.Core;
using SpaceshipSurvival2D.Data;
using SpaceshipSurvival2D.Platform;

namespace SpaceshipSurvival2D.UI;

public sealed class ModalController
{
    private readonly SimulationManager _sim;
    private readonly Control _host;
    private ColorRect? _backdrop;
    private ScrollContainer? _activeScroll;
    private Button? _closeBtn;
    private string? _activeModal;
    private string? _buildTargetRoomId;
    private TechCategory _techTab = TechCategory.LifeCryo;
    private ExpeditionType _expType = ExpeditionType.Scavenge;
    private ExpeditionDifficulty _expDiff = ExpeditionDifficulty.Low;
    private int _expCrew = 1;
    private bool _isRefreshing;

    public bool IsOpen => _backdrop != null;

    public ModalController(SimulationManager sim, Control host)
    {
        _sim = sim;
        _host = host;
    }

    private static string Bi(string tr, string en) => LocalizationService.Bi(tr, en);

    public void Close()
    {
        bool wasOpen = _backdrop != null;
        if (_backdrop != null)
        {
            _backdrop.QueueFree();
            _backdrop = null;
        }
        _activeScroll = null;
        _closeBtn = null;
        _activeModal = null;

        if (wasOpen && !_isRefreshing)
        {
            _sim.NotifyModalClosed();
        }
    }

    public void RefreshIfOpen()
    {
        if (_activeModal == null || _isRefreshing) return;
        _isRefreshing = true;
        try
        {
            int savedScrollV = _activeScroll?.ScrollVertical ?? 0;
            string mode = _activeModal;
            string? roomId = _buildTargetRoomId;

            switch (mode)
            {
                case "build": OpenBuildModal(roomId); break;
                case "crew": OpenCrewModal(); break;
                case "tech": OpenTechModal(); break;
                case "radar": OpenRadarModal(); break;
                case "expedition": OpenExpeditionModal(); break;
                case "settings": OpenSettingsModal(); break;
            }

            if (_activeScroll != null && savedScrollV > 0)
            {
                _activeScroll.ScrollVertical = savedScrollV;
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private VBoxContainer CreateDialogFrame(string title, string subtitle, float width = 960f, float height = 650f)
    {
        bool openingFresh = !IsOpen && !_isRefreshing;
        bool prevRefresh = _isRefreshing;
        _isRefreshing = true;
        Close();
        _isRefreshing = prevRefresh;

        if (openingFresh)
        {
            _sim.NotifyModalOpened();
        }

        Vector2 vp = _host.GetViewportRect().Size;
        float clampedW = Mathf.Clamp(width, 480f, Mathf.Max(480f, vp.X - 56f));
        float clampedH = Mathf.Clamp(height, 420f, Mathf.Max(420f, vp.Y - 48f));

        _backdrop = new ColorRect
        {
            Color = new Color(0.01f, 0.02f, 0.06f, 0.80f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _backdrop.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                Close();
            }
        };
        _host.AddChild(_backdrop);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _backdrop.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(clampedW, clampedH),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(Color.FromHtml("#0b1220"), UiTheme.NeonBlue, 10, 18, 16, borderWidth: 2));
        center.AddChild(panel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        panel.AddChild(root);

        var header = new HBoxContainer();
        root.AddChild(header);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleCol.AddChild(UiTheme.MakeLabel(title, 22, UiTheme.NeonBlue));
        if (!string.IsNullOrEmpty(subtitle))
            titleCol.AddChild(UiTheme.MakeLabel(subtitle, 13, UiTheme.TextMuted));
        header.AddChild(titleCol);

        _closeBtn = UiTheme.MakeButton(LocalizationService.T("hud.close"), UiTheme.NeonRed, false, 14);
        _closeBtn.Pressed += Close;
        header.AddChild(_closeBtn);

        root.AddChild(new HSeparator());
        return root;
    }

    private void FocusDefault(Button? preferred)
    {
        var target = preferred ?? _closeBtn;
        target?.CallDeferred(Control.MethodName.GrabFocus);
    }

    public void OpenBuildModal(string? roomId)
    {
        string lang = LocalizationService.CurrentLanguage;
        var target = roomId != null
            ? _sim.Rooms.FirstOrDefault(r => r.Id == roomId && r.Type == ModuleType.Empty)
            : _sim.Rooms.FirstOrDefault(r => r.Type == ModuleType.Empty);

        _buildTargetRoomId = target?.Id;
        var root = CreateDialogFrame(
            target != null ? $"{LocalizationService.T("modal.build.title")} — {target.SlotCode}" : LocalizationService.T("modal.build.title"),
            target != null ? LocalizationService.T("modal.build.sub") : LocalizationService.T("modal.build.no_slot"),
            980f, 650f);
        _activeModal = "build";

        Button? firstFocus = null;
        if (target == null)
        {
            FocusDefault(null);
            return;
        }

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _activeScroll = scroll;
        root.AddChild(scroll);

        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        scroll.AddChild(grid);

        foreach (var def in ModuleCatalog.BuildableList)
        {
            bool locked = def.RequiredTech != null && !_sim.IsTechUnlocked(def.RequiredTech);
            int curCount = _sim.Rooms.Count(r => r.Type == def.Type);
            bool maxed = curCount >= def.MaxCount;
            if (locked || maxed) continue;

            bool afford = _sim.Resources[ResourceType.Energy].Amount >= def.EnergyCost &&
                          _sim.Resources[ResourceType.Scrap].Amount >= def.ScrapCost;

            var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, afford ? def.AccentColor : UiTheme.BorderDefault, 8, 12, 10));
            grid.AddChild(card);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 6);
            card.AddChild(box);

            string titleLine = def.GetLabel(lang);
            if (def.AssociatedRole.HasValue)
            {
                string st = def.AssociatedRole.Value == CrewRole.Security
                    ? "STR/DEX"
                    : TimeFormatter.StatLabel(ModuleCatalog.Roles[def.AssociatedRole.Value].PrimaryStat);
                titleLine += $" [{st}]";
            }
            box.AddChild(UiTheme.MakeLabel(titleLine, 15, def.AccentColor));

            var desc = UiTheme.MakeLabel(def.GetDescription(lang), 12, UiTheme.TextMuted);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.CustomMinimumSize = new Vector2(0, 48);
            box.AddChild(desc);

            string drawInfo = def.HourlyPowerDraw > 0 ? $"  •  -{def.HourlyPowerDraw:0}E/h" : "";
            box.AddChild(UiTheme.MakeLabel(
                Bi($"Maliyet: {def.EnergyCost:0} E | {def.ScrapCost:0} Hurda{drawInfo}", $"Cost: {def.EnergyCost:0} E | {def.ScrapCost:0} Scrap{drawInfo}"),
                12, afford ? UiTheme.NeonAmber : UiTheme.NeonRed));

            var buildBtn = UiTheme.MakeButton(afford ? Bi("İnşa Et", "Build") : Bi("Yetersiz Kaynak", "Insufficient Resources"), def.AccentColor, afford, 13);
            buildBtn.Disabled = !afford;
            // What-if tooltip
            float curEnergyNet = _sim.LastHourlyRates.TryGetValue(ResourceType.Energy, out var er) ? er.Net : 0f;
            float projectedNet = curEnergyNet + (def.Type == ModuleType.Generator ? 120f : -def.HourlyPowerDraw);
            buildBtn.TooltipText = Bi(
                $"Kurulum sonrası tahmini Net Enerji: {projectedNet:+0.#;-0.#;0}/saat",
                $"Projected Net Energy after build: {projectedNet:+0.#;-0.#;0}/h");

            var moduleType = def.Type;
            var roomIdCopy = target.Id;
            buildBtn.Pressed += () =>
            {
                if (_sim.ConvertRoom(roomIdCopy, moduleType)) Close();
            };
            box.AddChild(buildBtn);
            if (firstFocus == null && afford) firstFocus = buildBtn;
        }

        FocusDefault(firstFocus);
    }

    public void OpenCrewModal()
    {
        string lang = LocalizationService.CurrentLanguage;
        int healthyIdle = _sim.GetHealthyIdleCount();
        var root = CreateDialogFrame(
            LocalizationService.T("modal.crew.title"),
            Bi($"Boşta Sağlıklı: {healthyIdle} / {_sim.CrewTotal} personel (Yaralı: {_sim.Injured.Total}) • Başlangıç 6 + 19 Seviye = 25 Toplam Stat",
               $"Healthy Idle: {healthyIdle} / {_sim.CrewTotal} crew (Injured: {_sim.Injured.Total}) • 6 Start + 19 Levels = 25 Total Stats"),
            1020f, 660f);
        _activeModal = "crew";

        var topTools = new HBoxContainer();
        topTools.AddThemeConstantOverride("separation", 10);
        root.AddChild(topTools);

        var optBtn = UiTheme.MakeButton(LocalizationService.T("modal.crew.optimize"), UiTheme.NeonGreen, true, 13);
        optBtn.Pressed += () => { _sim.AutoOptimizeCrew(); RefreshIfOpen(); };
        topTools.AddChild(optBtn);

        topTools.AddChild(UiTheme.MakeLabel(
            Bi("STR: İnşaat/Toplayıcı/Çatışma • DEX: Tarım/Onarım/Arıtma/Çatışma/Hareket • INT: Ar-Ge/Sıhhiye",
               "STR: Build/Scav/Combat • DEX: Farm/Repair/Water/Combat/Movement • INT: R&D/Medic"),
            12, UiTheme.TextMuted));

        var split = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 14);
        root.AddChild(split);

        var leftScroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.08f };
        _activeScroll = leftScroll;
        split.AddChild(leftScroll);

        var rolesBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rolesBox.AddThemeConstantOverride("separation", 7);
        leftScroll.AddChild(rolesBox);
        rolesBox.AddChild(UiTheme.MakeLabel(LocalizationService.T("modal.crew.roles"), 13, UiTheme.NeonBlue));

        foreach (var role in ModuleCatalog.AssignableRoles)
        {
            var meta = ModuleCatalog.Roles[role];
            int cap = _sim.GetRoleCapacity(role);
            int cur = _sim.GetRoleCount(role);
            if (cap == 0 && meta.TargetRoomType.HasValue) continue;

            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, UiTheme.BorderDefault, 6, 10, 7));
            rolesBox.AddChild(card);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 5);
            card.AddChild(row);

            var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            string stLbl = role == CrewRole.Security ? "STR/DEX" : TimeFormatter.StatLabel(meta.PrimaryStat);
            info.AddChild(UiTheme.MakeLabel($"{meta.GetLabel(lang)} [{stLbl}]", 14, meta.UniformColor));
            info.AddChild(UiTheme.MakeLabel($"{meta.GetDescription(lang)} ({meta.GetStats(lang)})", 12, UiTheme.TextMuted));
            row.AddChild(info);

            var rCopy = role;
            var zero = UiTheme.MakeButton("0", UiTheme.NeonRed, false, 12);
            zero.Disabled = cur <= 0;
            zero.Pressed += () => { _sim.SetRoleAllocation(rCopy, 0); RefreshIfOpen(); };
            row.AddChild(zero);

            var minus = UiTheme.MakeButton("-", UiTheme.NeonRed, false, 13);
            minus.Disabled = cur <= 0;
            minus.Pressed += () => { _sim.SetRoleAllocation(rCopy, cur - 1); RefreshIfOpen(); };
            row.AddChild(minus);

            var countLbl = UiTheme.MakeLabel($"{cur}/{cap}", 13, Colors.White);
            countLbl.CustomMinimumSize = new Vector2(44, 0);
            countLbl.HorizontalAlignment = HorizontalAlignment.Center;
            row.AddChild(countLbl);

            var plus = UiTheme.MakeButton("+", UiTheme.NeonGreen, false, 13);
            plus.TooltipText = $"+1 {meta.GetLabel(lang)}: {meta.GetStats(lang)}";
            plus.Disabled = cur >= cap || healthyIdle <= 0;
            plus.Pressed += () => { _sim.SetRoleAllocation(rCopy, cur + 1); RefreshIfOpen(); };
            row.AddChild(plus);

            var maxB = UiTheme.MakeButton("Max", UiTheme.NeonGreen, false, 12);
            maxB.Disabled = cur >= cap || healthyIdle <= 0;
            maxB.Pressed += () => { _sim.SetRoleAllocation(rCopy, Math.Min(cap, cur + healthyIdle)); RefreshIfOpen(); };
            row.AddChild(maxB);
        }

        var rightScroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        split.AddChild(rightScroll);

        var rosterBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rosterBox.AddThemeConstantOverride("separation", 5);
        rightScroll.AddChild(rosterBox);
        rosterBox.AddChild(UiTheme.MakeLabel(LocalizationService.T("modal.crew.roster"), 13, UiTheme.NeonBlue));

        var sortedPawns = _sim.Pawns
            .OrderByDescending(p => p.IsInjured)
            .ThenByDescending(p => p.Level)
            .ThenBy(p => p.Name)
            .ToList();

        foreach (var pawn in sortedPawns)
        {
            var meta = ModuleCatalog.Roles[pawn.Role];
            string statusTag = pawn.IsInjured ? "✚ " : pawn.CryoDazeHours > 0 ? "❄ " : "";
            string rowTxt = $"{statusTag}{pawn.Name}  Lv.{pawn.Level} ({pawn.TotalStats}/25) [S:{pawn.Str}/{pawn.GetStatCap(StatKind.Str)} D:{pawn.Dex}/{pawn.GetStatCap(StatKind.Dex)} I:{pawn.Int}/{pawn.GetStatCap(StatKind.Int)}] ({meta.GetShortLabel(lang)})";
            Color accent = pawn.IsInjured ? UiTheme.NeonRed : meta.UniformColor;
            var pBtn = UiTheme.MakeButton(rowTxt, accent, _sim.SelectedKind == SelectionKind.Pawn && _sim.SelectedId == pawn.Id, 11);
            pBtn.Alignment = HorizontalAlignment.Left;
            pBtn.TooltipText = $"{TimeFormatter.ArchetypeLabel(pawn.Archetype, lang)} • {CrewNames.TraitLabel(pawn.Trait, lang)} • {pawn.ActivityLabel}";
            string pid = pawn.Id;
            pBtn.Pressed += () =>
            {
                _sim.SelectPawn(pid, follow: true);
                Close();
            };
            rosterBox.AddChild(pBtn);
        }

        FocusDefault(optBtn);
    }

    public void OpenTechModal()
    {
        string lang = LocalizationService.CurrentLanguage;
        int unlockedCount = _sim.Technologies.Count(t => t.Unlocked);
        var root = CreateDialogFrame(
            LocalizationService.T("modal.tech.title"),
            Bi($"Aktif Araştırmacı: {_sim.GetRoleCount(CrewRole.Research)} (INT ile hızlanır)  •  Açılan: {unlockedCount}/{_sim.Technologies.Count}  •  İnşaatla eşzamanlı çalışır!",
               $"Active Scientists: {_sim.GetRoleCount(CrewRole.Research)} (INT-scaled)  •  Unlocked: {unlockedCount}/{_sim.Technologies.Count}  •  Runs in parallel with Construction!"),
            1040f, 670f);
        _activeModal = "tech";

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 6);
        root.AddChild(tabs);

        TechCategory[] catList =
        {
            TechCategory.LifeCryo,
            TechCategory.BioAgri,
            TechCategory.EngineeringPower,
            TechCategory.ResourceLogistics,
            TechCategory.ScanDefenseEva
        };
        Button? activeTabBtn = null;
        foreach (var cat in catList)
        {
            int cUnl = _sim.Technologies.Count(t => t.Category == cat && t.Unlocked);
            int cTot = _sim.Technologies.Count(t => t.Category == cat);
            var btn = UiTheme.MakeButton($"{TechCatalog.CategoryLabel(cat, lang)} ({cUnl}/{cTot})", UiTheme.NeonBlue, _techTab == cat, 13);
            var cCopy = cat;
            btn.Pressed += () => { _techTab = cCopy; RefreshIfOpen(); };
            tabs.AddChild(btn);
            if (_techTab == cat) activeTabBtn = btn;
        }

        if (_sim.IsAnyResearching)
        {
            var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            tabs.AddChild(spacer);
            var pauseBtn = UiTheme.MakeButton(LocalizationService.T("modal.tech.pause"), UiTheme.NeonAmber, false, 12);
            pauseBtn.Pressed += () => { _sim.PauseResearch(); RefreshIfOpen(); };
            tabs.AddChild(pauseBtn);
        }

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _activeScroll = scroll;
        root.AddChild(scroll);

        var tierList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tierList.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(tierList);

        var techsInCat = _sim.Technologies.Where(t => t.Category == _techTab).ToList();
        for (int tier = 1; tier <= 5; tier++)
        {
            var tierTechs = techsInCat.Where(t => t.Tier == tier).ToList();
            if (tierTechs.Count == 0) continue;

            tierList.AddChild(UiTheme.MakeLabel(Bi($"AŞAMA {tier}", $"TIER {tier}"), 14, UiTheme.NeonBlue));
            var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 10);
            tierList.AddChild(grid);

            foreach (var tech in tierTechs)
            {
                bool reqsMet = tech.Requires.All(id => _sim.IsTechUnlocked(id));
                bool canAfford = tech.Progress > 0f || tech.Cost.All(kv => _sim.Resources[kv.Key].Amount >= kv.Value);

                // Explicit storage capacity bottleneck check (fixes L-05!)
                var capBottlenecks = tech.Progress > 0f
                    ? new List<string>()
                    : tech.Cost
                        .Where(kv => kv.Value > _sim.Resources[kv.Key].MaxCapacity)
                        .Select(kv => $"{TimeFormatter.ResourceLabel(kv.Key, lang)} ({kv.Value:0} > Max {_sim.Resources[kv.Key].MaxCapacity:0})")
                        .ToList();

                Color border = tech.Unlocked ? UiTheme.NeonGreen : tech.IsResearching ? UiTheme.NeonBlue : UiTheme.BorderDefault;

                var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, border, 8, 12, 10));
                grid.AddChild(card);

                var box = new VBoxContainer();
                box.AddThemeConstantOverride("separation", 5);
                card.AddChild(box);

                box.AddChild(UiTheme.MakeLabel(tech.GetLocalizedName(lang), 15, tech.Unlocked ? UiTheme.NeonGreen : Colors.White));
                var desc = UiTheme.MakeLabel(tech.GetLocalizedDesc(lang), 12, UiTheme.TextMuted);
                desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                box.AddChild(desc);

                if (!tech.Unlocked)
                {
                    string costStr = tech.Progress > 0f
                        ? Bi("Maliyet ödendi (Devam edilebilir)", "Cost paid (Resumable)")
                        : Bi("Maliyet: ", "Cost: ") + string.Join(" | ", tech.Cost.Select(kv => $"{kv.Value:0} {TimeFormatter.ResourceLabel(kv.Key, lang)}"));
                    box.AddChild(UiTheme.MakeLabel(costStr, 12, canAfford ? UiTheme.NeonAmber : UiTheme.NeonRed));

                    if (capBottlenecks.Count > 0)
                    {
                        var capLbl = UiTheme.MakeLabel(
                            Bi($"⚠ Depo Kapasitesi Yetersiz: {string.Join(", ", capBottlenecks)} — Önce depo kur!",
                               $"⚠ Storage Cap Too Low: {string.Join(", ", capBottlenecks)} — Build storage first!"),
                            11, UiTheme.NeonAmber);
                        capLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                        box.AddChild(capLbl);
                    }

                    var prog = new ProgressBar
                    {
                        MinValue = 0,
                        MaxValue = tech.MaxProgress,
                        Value = tech.Progress,
                        CustomMinimumSize = new Vector2(0, 14)
                    };
                    box.AddChild(prog);

                    if (!reqsMet)
                    {
                        string reqNames = string.Join(", ", tech.Requires.Select(id => _sim.Technologies.FirstOrDefault(x => x.Id == id)?.GetLocalizedName(lang) ?? id));
                        var reqLbl = UiTheme.MakeLabel(Bi($"Gerekli: {reqNames}", $"Requires: {reqNames}"), 11, UiTheme.NeonRed);
                        reqLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                        box.AddChild(reqLbl);
                    }
                    else if (tech.IsResearching)
                    {
                        box.AddChild(UiTheme.MakeLabel(Bi($"Araştırılıyor ({tech.Progress:0}/{tech.MaxProgress:0}s)", $"Researching ({tech.Progress:0}/{tech.MaxProgress:0}h)"), 13, UiTheme.NeonBlue));
                    }
                    else
                    {
                        var startBtn = UiTheme.MakeButton(
                            tech.Progress > 0f ? Bi("Devam Et", "Resume") : Bi("Araştırmayı Başlat", "Start Research"),
                            UiTheme.NeonBlue, canAfford, 13);
                        startBtn.Disabled = !canAfford;
                        string tid = tech.Id;
                        startBtn.Pressed += () => { _sim.StartResearch(tid); RefreshIfOpen(); };
                        box.AddChild(startBtn);
                    }
                }
                else
                {
                    box.AddChild(UiTheme.MakeLabel(Bi("✓ Açıldı", "✓ Unlocked"), 13, UiTheme.NeonGreen));
                }
            }
        }

        FocusDefault(activeTabBtn);
    }

    public void OpenRadarModal()
    {
        string lang = LocalizationService.CurrentLanguage;
        var root = CreateDialogFrame(
            LocalizationService.T("modal.radar.title"),
            Bi($"Aktif Anomali & Komuta Kararı: {_sim.ActiveAnomalies.Count}", $"Active Anomalies & Command Decisions: {_sim.ActiveAnomalies.Count}"),
            860f, 560f);
        _activeModal = "radar";

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _activeScroll = scroll;
        root.AddChild(scroll);

        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(list);

        Button? firstFocus = null;

        if (_sim.ActiveAnomalies.Count == 0)
        {
            list.AddChild(UiTheme.MakeLabel(LocalizationService.T("modal.radar.empty"), 15, UiTheme.TextMuted));
            FocusDefault(null);
            return;
        }

        foreach (var ano in _sim.ActiveAnomalies)
        {
            Color cardBorder = ano.Type == AnomalyType.PirateAmbush ? UiTheme.NeonRed
                : ano.Type == AnomalyType.CryoDilemma ? UiTheme.NeonBlue : UiTheme.NeonAmber;
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, cardBorder, 8, 14, 12, borderWidth: ano.Type == AnomalyType.PirateAmbush ? 2 : 1));
            list.AddChild(card);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 8);
            card.AddChild(box);

            var top = new HBoxContainer();
            top.AddChild(UiTheme.MakeLabel(ano.Name, 17, cardBorder));
            var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            top.AddChild(spacer);
            top.AddChild(UiTheme.MakeLabel(Bi($"{ano.ExpiresIn} saat kaldı", $"{ano.ExpiresIn}h remaining"), 13, UiTheme.TextMuted));
            box.AddChild(top);

            var desc = UiTheme.MakeLabel(ano.Description, 14, UiTheme.TextPrimary);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.AddChild(desc);

            foreach (var opt in ano.Options)
            {
                bool afford = opt.Cost.All(kv => _sim.Resources[kv.Key].Amount >= kv.Value);
                string costTxt = opt.Cost.Count > 0
                    ? string.Join(", ", opt.Cost.Select(kv => $"{kv.Value:0} {TimeFormatter.ResourceLabel(kv.Key, lang)}"))
                    : Bi("Maliyet Yok", "Free");
                bool isCaptainSpecial = opt.Label.StartsWith("★");
                var btn = UiTheme.MakeButton($"{opt.Label}   [{costTxt}]  →  {opt.RewardDesc}", isCaptainSpecial ? UiTheme.NeonGreen : cardBorder, isCaptainSpecial, 13);
                btn.Alignment = HorizontalAlignment.Left;
                btn.Disabled = !afford;
                string aid = ano.Id, oid = opt.Id;
                btn.Pressed += () => { _sim.ResolveAnomaly(aid, oid); RefreshIfOpen(); };
                box.AddChild(btn);
                if (firstFocus == null && afford) firstFocus = btn;
            }
        }

        FocusDefault(firstFocus);
    }

    public void OpenExpeditionModal()
    {
        int idle = _sim.GetHealthyIdleCount();
        _expCrew = Math.Clamp(_expCrew, 1, Math.Max(1, idle));
        bool armored = _sim.IsTechUnlocked("t_shuttle_armor");

        var root = CreateDialogFrame(
            LocalizationService.T("modal.exp.title"),
            Bi($"Aktif Görevler: {_sim.ActiveExpeditions.Count} | Sağlıklı Boşta: {idle}" + (armored ? " • ★ Zırhlı Mekik (-%25 süre, -%40 risk)" : ""),
               $"Active Expeditions: {_sim.ActiveExpeditions.Count} | Healthy Idle: {idle}" + (armored ? " • ★ Armored Shuttle (-25% time, -40% risk)" : "")),
            840f, 590f);
        _activeModal = "expedition";

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _activeScroll = scroll;
        root.AddChild(scroll);

        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(body);

        if (_sim.ActiveExpeditions.Count > 0)
        {
            body.AddChild(UiTheme.MakeLabel(Bi("AKTİF KEŞİF GÖREVLERİ", "ACTIVE EXPEDITIONS"), 14, UiTheme.NeonBlue));
            foreach (var exp in _sim.ActiveExpeditions)
            {
                var card = new PanelContainer();
                card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, UiTheme.NeonBlue, 6, 10, 8));
                body.AddChild(card);

                var b = new VBoxContainer();
                b.AddChild(UiTheme.MakeLabel(
                    Bi($"{exp.Name} ({exp.CrewCount} personel) — {exp.RemainingTime} saat kaldı",
                       $"{exp.Name} ({exp.CrewCount} crew) — {exp.RemainingTime}h remaining"),
                    14, Colors.White));
                b.AddChild(new ProgressBar { MinValue = 0, MaxValue = exp.Duration, Value = exp.Duration - exp.RemainingTime, CustomMinimumSize = new Vector2(0, 15) });
                card.AddChild(b);
            }
            body.AddChild(new HSeparator());
        }

        body.AddChild(UiTheme.MakeLabel(Bi("YENİ GÖREV PLANLA (Tüm dış görevlerde yaralanma/ölüm riski bulunur!)", "PLAN EXPEDITION (All away missions carry injury & fatality risk!)"), 14, UiTheme.NeonAmber));

        var typeRow = new HBoxContainer();
        typeRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(typeRow);
        foreach (var (tp, tr, en) in new[]
        {
            (ExpeditionType.Scavenge, "Arama Kurtarma [STR]", "Salvage Op [STR]"),
            (ExpeditionType.Rescue, "Sinyal İzi [DEX]", "Rescue Op [DEX]"),
            (ExpeditionType.Combat, "Sızma [STR/DEX • Yüksek Risk]", "Combat Raid [STR/DEX • High Risk]")
        })
        {
            var b = UiTheme.MakeButton(Bi(tr, en), UiTheme.NeonBlue, _expType == tp, 13);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var tCopy = tp;
            b.Pressed += () => { _expType = tCopy; RefreshIfOpen(); };
            typeRow.AddChild(b);
        }

        var diffRow = new HBoxContainer();
        diffRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(diffRow);
        int dLow = armored ? 3 : 4, dMed = armored ? 6 : 8, dHigh = armored ? 9 : 12;
        foreach (var (df, tr, en) in new[]
        {
            (ExpeditionDifficulty.Low, $"Kısa ({dLow} Saat)", $"Short ({dLow}h)"),
            (ExpeditionDifficulty.Medium, $"Orta ({dMed} Saat)", $"Medium ({dMed}h)"),
            (ExpeditionDifficulty.High, $"Uzun ({dHigh} Saat)", $"Long ({dHigh}h)")
        })
        {
            var b = UiTheme.MakeButton(Bi(tr, en), UiTheme.NeonAmber, _expDiff == df, 13);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var dCopy = df;
            b.Pressed += () => { _expDiff = dCopy; RefreshIfOpen(); };
            diffRow.AddChild(b);
        }

        var crewRow = new HBoxContainer();
        crewRow.AddThemeConstantOverride("separation", 10);
        body.AddChild(crewRow);
        crewRow.AddChild(UiTheme.MakeLabel(Bi("Gönderilecek Personel:", "Crew Size:"), 14));
        var minus = UiTheme.MakeButton("-", UiTheme.NeonRed);
        minus.Disabled = _expCrew <= 1;
        minus.Pressed += () => { _expCrew = Math.Max(1, _expCrew - 1); RefreshIfOpen(); };
        crewRow.AddChild(minus);

        crewRow.AddChild(UiTheme.MakeLabel($"{_expCrew} / {idle}", 16, UiTheme.NeonBlue));

        var plus = UiTheme.MakeButton("+", UiTheme.NeonGreen);
        plus.Disabled = _expCrew >= idle;
        plus.Pressed += () => { _expCrew = Math.Min(idle, _expCrew + 1); RefreshIfOpen(); };
        crewRow.AddChild(plus);

        var launch = UiTheme.MakeButton(LocalizationService.T("modal.exp.launch"), UiTheme.NeonBlue, true, 15);
        launch.Disabled = idle <= 0;
        launch.Pressed += () =>
        {
            if (_sim.StartExpedition(_expType, _expCrew, _expDiff)) Close();
        };
        body.AddChild(launch);

        FocusDefault(idle > 0 ? launch : null);
    }

    public void OpenSettingsModal()
    {
        var cfg = _sim.Settings.Current;
        var root = CreateDialogFrame(
            LocalizationService.T("settings.title"),
            $"{LocalizationService.T("settings.subtitle")}  •  Platform: {_sim.Platform.PlatformName}  •  {SimulationManager.GameVersion}",
            900f, 650f);
        _activeModal = "settings";

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _activeScroll = scroll;
        root.AddChild(scroll);

        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(body);

        body.AddChild(UiTheme.MakeLabel(LocalizationService.T("settings.display"), 15, UiTheme.NeonBlue));
        var dispRow = new HBoxContainer();
        dispRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(dispRow);
        Button? firstFocus = null;
        foreach (var (mode, key) in new[]
        {
            (DisplayWindowMode.Windowed, "settings.windowed"),
            (DisplayWindowMode.BorderlessFullscreen, "settings.borderless"),
            (DisplayWindowMode.ExclusiveFullscreen, "settings.fullscreen")
        })
        {
            var b = UiTheme.MakeButton(LocalizationService.T(key), UiTheme.NeonBlue, cfg.WindowMode == mode, 13);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var mCopy = mode;
            b.Pressed += () =>
            {
                cfg.WindowMode = mCopy;
                _sim.Settings.ApplyRuntime(_sim.GetTree().Root);
                _sim.Settings.Save();
                RefreshIfOpen();
            };
            dispRow.AddChild(b);
            if (cfg.WindowMode == mode) firstFocus = b;
        }

        var scaleRow = new HBoxContainer();
        scaleRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(scaleRow);
        scaleRow.AddChild(UiTheme.MakeLabel($"{LocalizationService.T("settings.uiscale")}: {cfg.UiScalePercent}%", 14));
        foreach (int pct in new[] { 85, 100, 115, 130 })
        {
            var b = UiTheme.MakeButton($"{pct}%", UiTheme.NeonBlue, cfg.UiScalePercent == pct, 13);
            int pCopy = pct;
            b.Pressed += () =>
            {
                cfg.UiScalePercent = pCopy;
                _sim.Settings.ApplyRuntime(_sim.GetTree().Root);
                _sim.Settings.Save();
                RefreshIfOpen();
            };
            scaleRow.AddChild(b);
        }

        string onTxt = Bi("AÇIK", "ON");
        string offTxt = Bi("KAPALI", "OFF");

        // Auto-Pause & VSync Toggles
        var togglesGrid = new GridContainer { Columns = 2 };
        togglesGrid.AddThemeConstantOverride("h_separation", 8);
        togglesGrid.AddThemeConstantOverride("v_separation", 8);
        body.AddChild(togglesGrid);

        var modalPauseBtn = UiTheme.MakeButton($"{LocalizationService.T("settings.modal_pause")}: {(cfg.AutoPauseOnModal ? onTxt : offTxt)}", UiTheme.NeonGreen, cfg.AutoPauseOnModal, 12);
        modalPauseBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        modalPauseBtn.Pressed += () => { cfg.AutoPauseOnModal = !cfg.AutoPauseOnModal; _sim.Settings.Save(); RefreshIfOpen(); };
        togglesGrid.AddChild(modalPauseBtn);

        var alertPauseBtn = UiTheme.MakeButton($"{LocalizationService.T("settings.alert_pause")}: {(cfg.AutoPauseOnAlert ? onTxt : offTxt)}", UiTheme.NeonAmber, cfg.AutoPauseOnAlert, 12);
        alertPauseBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        alertPauseBtn.Pressed += () => { cfg.AutoPauseOnAlert = !cfg.AutoPauseOnAlert; _sim.Settings.Save(); RefreshIfOpen(); };
        togglesGrid.AddChild(alertPauseBtn);

        var vsyncBtn = UiTheme.MakeButton($"{LocalizationService.T("settings.vsync")}: {(cfg.VsyncEnabled ? onTxt : offTxt)}", UiTheme.NeonBlue, cfg.VsyncEnabled, 12);
        vsyncBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        vsyncBtn.Pressed += () => { cfg.VsyncEnabled = !cfg.VsyncEnabled; _sim.Settings.ApplyRuntime(_sim.GetTree().Root); _sim.Settings.Save(); RefreshIfOpen(); };
        togglesGrid.AddChild(vsyncBtn);

        var ovBtn = UiTheme.MakeButton($"{LocalizationService.T("settings.overlay_pause")}: {(cfg.AutoPauseOnOverlay ? onTxt : offTxt)}", UiTheme.NeonBlue, cfg.AutoPauseOnOverlay, 12);
        ovBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        ovBtn.Pressed += () => { cfg.AutoPauseOnOverlay = !cfg.AutoPauseOnOverlay; _sim.Settings.Save(); RefreshIfOpen(); };
        togglesGrid.AddChild(ovBtn);

        var langRow = new HBoxContainer();
        langRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(langRow);
        langRow.AddChild(UiTheme.MakeLabel(LocalizationService.T("settings.language"), 14));
        foreach (var (code, lbl) in new[] { ("tr", "Türkçe"), ("en", "English") })
        {
            var b = UiTheme.MakeButton(lbl, UiTheme.NeonBlue, cfg.Language == code, 13);
            string cCopy = code;
            b.Pressed += () =>
            {
                cfg.Language = cCopy;
                _sim.Settings.ApplyRuntime(_sim.GetTree().Root);
                _sim.Settings.Save();
                RefreshIfOpen();
            };
            langRow.AddChild(b);
        }

        body.AddChild(new HSeparator());

        int unlockedCount = _sim.Platform.GetUnlockedAchievements().Count;
        body.AddChild(UiTheme.MakeLabel($"{LocalizationService.T("settings.achievements")} ({unlockedCount} / {AchievementIds.Catalog.Count})", 15, UiTheme.NeonAmber));

        var achGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        achGrid.AddThemeConstantOverride("h_separation", 8);
        achGrid.AddThemeConstantOverride("v_separation", 8);
        body.AddChild(achGrid);

        foreach (var meta in AchievementIds.Catalog.Values)
        {
            bool unlocked = _sim.Platform.IsAchievementUnlocked(meta.Id);
            var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", UiTheme.MakePanelStyle(UiTheme.BgCard, unlocked ? UiTheme.NeonAmber : UiTheme.BorderDefault, 6, 10, 8));
            achGrid.AddChild(card);

            var ab = new VBoxContainer();
            ab.AddThemeConstantOverride("separation", 3);
            card.AddChild(ab);
            string title = LocalizationService.CurrentLanguage == "en" ? meta.TitleEn : meta.TitleTr;
            string desc = LocalizationService.CurrentLanguage == "en" ? meta.DescEn : meta.DescTr;
            ab.AddChild(UiTheme.MakeLabel($"{(unlocked ? "🏆" : "🔒")} {title}", 14, unlocked ? UiTheme.NeonAmber : UiTheme.TextMuted));
            var dLbl = UiTheme.MakeLabel(desc, 12, UiTheme.TextMuted);
            dLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            ab.AddChild(dLbl);
        }

        FocusDefault(firstFocus);
    }
}
