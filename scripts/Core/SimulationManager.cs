using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using SpaceshipSurvival2D.Data;
using SpaceshipSurvival2D.Platform;

namespace SpaceshipSurvival2D.Core;

public partial class SimulationManager : Node
{
    public const string GameVersion = "v1.1.0-2D";
    public const int CurrentSaveVersion = 4;
    public const float HourSecondsAt1X = 12.0f;
    private const string SaveFilePath = "user://spaceship_survival_2d_save.json";
    private const string BackupSavePath = "user://spaceship_survival_2d_save.json.bak";

    private Random _rng = new();
    private float _hourAccumulator;
    private int _speedBeforeOverlay = 2;
    private int _speedBeforeModal = 2;
    private int _lastNonZeroSpeed = 2;
    private bool _pausedByModal;
    private int _nextPodCounter = 101;

    // --- Platform & Settings ---
    public IPlatformService Platform { get; private set; } = null!;
    public SettingsService Settings { get; } = new();

    // --- Core Game State ---
    public int VoyageSeed { get; private set; }
    public bool GameStarted { get; private set; }
    public bool BriefingPending { get; private set; }
    /// <summary>0 = Pause, 1 = 0.5x, 2 = 1x (default), 3 = 2x, 4 = 3x</summary>
    public int Speed { get; private set; } = 2;
    public string? LastPauseReason { get; private set; }
    public OverlayMode Overlay { get; private set; } = OverlayMode.Normal;

    public int HoursPassed { get; private set; }
    public int GraceHoursRemaining { get; private set; }
    public bool TutorialSkipped { get; private set; }
    public bool HasAutoOptimized { get; private set; }
    public bool HasThawedColonist { get; private set; }

    public Dictionary<ResourceType, ResourceState> Resources { get; private set; } = CreateInitialResources();
    public Dictionary<ResourceType, ResourceRateInfo> LastHourlyRates { get; private set; } = new();
    public int Colonists { get; private set; } = 300;
    public List<CryoCandidate> CryoCandidates { get; private set; } = new();
    public InjuredState Injured { get; private set; } = new();
    public List<ShipRoom> Rooms { get; private set; } = new();
    public List<PawnData> Pawns { get; private set; } = new();
    public List<Technology> Technologies { get; private set; } = new();
    public List<GameEvent> Logs { get; private set; } = new();
    public List<Anomaly> ActiveAnomalies { get; private set; } = new();
    public List<Expedition> ActiveExpeditions { get; private set; } = new();
    public VoyageStats Stats { get; private set; } = new();
    public HashSet<int> TriggeredMilestones { get; private set; } = new();

    public bool GameOver { get; private set; }
    public bool GameWon { get; private set; }
    public float CryoPodsDurability { get; private set; } = 100f;
    public int LastEventHour { get; private set; }
    public int LastDilemmaHour { get; private set; }
    public GameMode Mode { get; private set; } = GameMode.Survival;
    public CaptainTrait Trait { get; private set; } = CaptainTrait.None;
    public DifficultyLevel Difficulty { get; private set; } = DifficultyLevel.Normal;
    public float DistanceToNewEarth { get; private set; }
    public float Morale { get; private set; } = 100f;

    public ShipTile[,] Grid { get; private set; } = new ShipTile[ShipBlueprint.MapWidth, ShipBlueprint.MapHeight];
    public AStarPathfinder Pathfinder { get; } = new();

    // --- Selection & Camera Follow ---
    public SelectionKind SelectedKind { get; private set; } = SelectionKind.None;
    public string? SelectedId { get; private set; }
    public string? FollowPawnId { get; private set; }

    public bool HasSaveFile => FileAccess.FileExists(SaveFilePath) || FileAccess.FileExists(BackupSavePath);
    public int CrewTotal => Pawns.Count;
    public int HealthyCrewCount => Pawns.Count(p => !p.IsInjured);
    public float HourProgress01 => Mathf.Clamp(_hourAccumulator / HourSecondsAt1X, 0f, 1f);
    public string ShipName => NarrativeCatalog.ShipName(LocalizationService.CurrentLanguage);

    public float CurrentSpeedMultiplier => Speed switch
    {
        0 => 0f,
        1 => 0.5f,
        2 => 1.0f,
        3 => 2.0f,
        _ => 3.5f
    };

    // --- Difficulty Scaling ---
    public float ConsumptionMult => Difficulty switch
    {
        DifficultyLevel.Easy => 0.75f,
        DifficultyLevel.Hard => 1.25f,
        _ => 1.0f
    };

    public float AccidentRiskMult => Difficulty switch
    {
        DifficultyLevel.Easy => 0.50f,
        DifficultyLevel.Hard => 1.50f,
        _ => 1.0f
    };

    private float FatalRiskShare => Difficulty switch
    {
        DifficultyLevel.Easy => 0.02f,
        DifficultyLevel.Hard => 0.11f,
        _ => 0.05f
    };

    public float CryoThawEnergyCost => IsTechUnlocked("t_cryo_thaw") ? 25f : 50f;
    public int CryoThawDazeHours => IsTechUnlocked("t_cryo_thaw") ? 4 : 12;

    // --- Events ---
    public event Action? StateChanged;
    public event Action? GridRebuilt;
    public event Action? PawnsRebuilt;
    public event Action? SelectionChanged;
    public event Action<VisualCue>? VisualCueEmitted;
    public event Action<Vector2>? FocusWorldRequested;

    private static string Bi(string tr, string en) => LocalizationService.Bi(tr, en);
    private string RoomName(ShipRoom room) => ModuleCatalog.Modules[room.Type].GetLabel(LocalizationService.CurrentLanguage);

    public override void _Ready()
    {
        Settings.LoadAndApply(GetTree().Root);

        // Validate 48-tech DAG integrity on boot
        var dagErrors = TechCatalog.ValidateGraph(TechCatalog.CreateInitialTechnologies());
        foreach (var err in dagErrors) GD.PushError($"TechCatalog DAG error: {err}");

        Platform = PlatformRegistry.CreateDefault();
        Platform.OverlayToggled += OnOverlayToggled;
        Platform.AchievementUnlocked += OnAchievementUnlocked;

        if (!TryLoadGame())
        {
            InitializeFreshState(GameMode.Survival, CaptainTrait.None, DifficultyLevel.Normal);
        }
    }

    public override void _ExitTree()
    {
        if (Platform != null)
        {
            Platform.OverlayToggled -= OnOverlayToggled;
            Platform.AchievementUnlocked -= OnAchievementUnlocked;
            Platform.Shutdown();
        }
    }

    private void OnOverlayToggled(bool active)
    {
        if (!Settings.Current.AutoPauseOnOverlay) return;
        if (active && Speed > 0)
        {
            _speedBeforeOverlay = Speed;
            SetSpeed(0, "Overlay");
        }
        else if (!active && Speed == 0 && _speedBeforeOverlay > 0)
        {
            SetSpeed(_speedBeforeOverlay);
        }
    }

    private void OnAchievementUnlocked(string achievementId)
    {
        if (AchievementIds.Catalog.TryGetValue(achievementId, out var meta))
        {
            string title = LocalizationService.CurrentLanguage == "en" ? meta.TitleEn : meta.TitleTr;
            AddLog(Bi($"🏆 Başarım Açıldı: {title}", $"🏆 Achievement Unlocked: {title}"), EventSeverity.Info, roomId: "bridge_core");
            EmitCue("bridge_core", $"🏆 {title}", Color.FromHtml("#facc15"), Color.FromHtml("#facc15"));
            StateChanged?.Invoke();
        }
    }

    public override void _Process(double delta)
    {
        Platform?.RunCallbacks();

        if (!GameStarted || BriefingPending || GameOver || GameWon || Speed == 0) return;

        _hourAccumulator += (float)delta * CurrentSpeedMultiplier;
        if (_hourAccumulator >= HourSecondsAt1X)
        {
            _hourAccumulator -= HourSecondsAt1X;
            RunHourlyTick();
        }
    }

    private static Dictionary<ResourceType, ResourceState> CreateInitialResources(DifficultyLevel diff = DifficultyLevel.Normal)
    {
        return diff switch
        {
            DifficultyLevel.Easy => new()
            {
                [ResourceType.Oxygen] = new(100, 100),
                [ResourceType.Energy] = new(1300, 2000),
                [ResourceType.Food] = new(130, 200),
                [ResourceType.Water] = new(140, 200),
                [ResourceType.Scrap] = new(80, 100),
                [ResourceType.Minerals] = new(20, 100),
                [ResourceType.Medkit] = new(25, 100)
            },
            DifficultyLevel.Hard => new()
            {
                [ResourceType.Oxygen] = new(100, 100),
                [ResourceType.Energy] = new(900, 2000),
                [ResourceType.Food] = new(95, 200),
                [ResourceType.Water] = new(95, 200),
                [ResourceType.Scrap] = new(55, 100),
                [ResourceType.Minerals] = new(0, 100),
                [ResourceType.Medkit] = new(15, 100)
            },
            _ => new()
            {
                [ResourceType.Oxygen] = new(100, 100),
                [ResourceType.Energy] = new(1150, 2000),
                [ResourceType.Food] = new(120, 200),
                [ResourceType.Water] = new(145, 200),
                [ResourceType.Scrap] = new(70, 100),
                [ResourceType.Minerals] = new(10, 100),
                [ResourceType.Medkit] = new(20, 100)
            }
        };
    }

    private static string[] GetStarterTechIds(DifficultyLevel diff) => diff switch
    {
        DifficultyLevel.Easy => new[] { "t_water_1", "t_hydro_1", "t_repair_1", "t_cryo_1", "t_medbay", "t_recreation_room" },
        DifficultyLevel.Normal => new[] { "t_water_1", "t_hydro_1" },
        _ => Array.Empty<string>()
    };

    private void InitializeFreshState(GameMode mode, CaptainTrait trait, DifficultyLevel difficulty, int? seed = null)
    {
        VoyageSeed = seed ?? System.Environment.TickCount;
        _rng = new Random(VoyageSeed);
        _nextPodCounter = 101;
        HoursPassed = 0;
        _hourAccumulator = 0f;
        Mode = mode;
        Trait = trait;
        Difficulty = difficulty;
        GraceHoursRemaining = difficulty switch
        {
            DifficultyLevel.Easy => 24,
            DifficultyLevel.Normal => 12,
            _ => 4
        };
        TutorialSkipped = difficulty != DifficultyLevel.Easy;
        HasAutoOptimized = false;
        HasThawedColonist = false;

        Resources = CreateInitialResources(difficulty);
        Colonists = 300;
        Injured = new InjuredState();
        Stats = new VoyageStats();
        TriggeredMilestones = new HashSet<int>();
        Rooms = ShipBlueprint.CreateInitialRooms(difficulty);
        Pawns = ShipBlueprint.CreateInitialPawns(30, difficulty, _rng);
        Technologies = TechCatalog.CreateInitialTechnologies();

        // Pre-unlock difficulty starter technologies
        foreach (string tid in GetStarterTechIds(difficulty))
        {
            var tech = Technologies.FirstOrDefault(t => t.Id == tid);
            if (tech != null)
            {
                tech.Unlocked = true;
                tech.Progress = tech.MaxProgress;
            }
        }

        CryoCandidates.Clear();
        RefillCryoCandidates();

        Logs = new List<GameEvent>
        {
            new()
            {
                Id = "start",
                Message = Bi(
                    $"KSG AEGIS-IV nöbetçi vardiyası çevrimiçi (Tohum #{VoyageSeed & 0xFFFF:X4}). Planlama için Space ile duraklatabilirsiniz.",
                    $"UNV AEGIS-IV watch shift online (Seed #{VoyageSeed & 0xFFFF:X4}). Press Space anytime to pause and strategize."
                ),
                TimestampHours = 0,
                Severity = EventSeverity.Info
            }
        };
        ActiveAnomalies = new();
        ActiveExpeditions = new();
        GameOver = false;
        GameWon = false;
        BriefingPending = false;
        CryoPodsDurability = 100f;
        LastEventHour = 0;
        LastDilemmaHour = 0;
        DistanceToNewEarth = 0f;
        Morale = 100f;
        Speed = 2; // 1x default
        _lastNonZeroSpeed = 2;
        _pausedByModal = false;
        LastPauseReason = null;
        Overlay = OverlayMode.Normal;
        SelectedKind = SelectionKind.None;
        SelectedId = null;
        FollowPawnId = null;

        RecalculateCapacities();
        ReevaluatePowerGrid(Resources[ResourceType.Energy].Amount);
        SyncInjuredSummary();
        CalculateHourlyRates();
        RebuildGridInternal();
        PawnsRebuilt?.Invoke();
        StateChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    public void StartNewGame(GameMode mode, CaptainTrait trait, DifficultyLevel difficulty = DifficultyLevel.Normal)
    {
        InitializeFreshState(mode, trait, difficulty);
        GameStarted = true;
        BriefingPending = true;
        UpdateRichPresence();
        SaveGame();
        StateChanged?.Invoke();
    }

    public void AcknowledgeBriefing()
    {
        BriefingPending = false;
        StateChanged?.Invoke();
    }

    public void ContinueGame()
    {
        GameStarted = true;
        BriefingPending = false;
        CalculateHourlyRates();
        UpdateRichPresence();
        StateChanged?.Invoke();
    }

    public void SetSpeed(int speed, string? pauseReason = null)
    {
        Speed = Mathf.Clamp(speed, 0, 4);
        if (Speed > 0)
        {
            _lastNonZeroSpeed = Speed;
            _pausedByModal = false;
            LastPauseReason = null;
        }
        else
        {
            LastPauseReason = pauseReason;
        }
        StateChanged?.Invoke();
    }

    public void TogglePause()
    {
        if (Speed == 0) SetSpeed(_lastNonZeroSpeed > 0 ? _lastNonZeroSpeed : 2);
        else SetSpeed(0, Bi("Manuel Duraklatma", "Manual Pause"));
    }

    public void NotifyModalOpened()
    {
        if (!Settings.Current.AutoPauseOnModal || !GameStarted || BriefingPending || GameOver || GameWon) return;
        if (Speed > 0)
        {
            _speedBeforeModal = Speed;
            _pausedByModal = true;
            SetSpeed(0, Bi("Panel Planlama", "Planning Menu"));
        }
    }

    public void NotifyModalClosed()
    {
        if (!_pausedByModal) return;
        _pausedByModal = false;
        if (Speed == 0 && _speedBeforeModal > 0)
        {
            SetSpeed(_speedBeforeModal);
        }
    }

    private void TriggerAlertAutoPause(string reasonTr, string reasonEn)
    {
        if (!Settings.Current.AutoPauseOnAlert || Speed == 0) return;
        SetSpeed(0, Bi(reasonTr, reasonEn));
    }

    public void SetOverlay(OverlayMode mode)
    {
        Overlay = mode;
        StateChanged?.Invoke();
    }

    public void SkipTutorial()
    {
        TutorialSkipped = true;
        SaveGame();
        StateChanged?.Invoke();
    }

    public bool IsTutorialStepCompleted(string stepId) => stepId switch
    {
        "tut_lab" => Rooms.Any(r => r.Type == ModuleType.Laboratory && r.Status is ModuleStatus.Active or ModuleStatus.UnderConstruction),
        "tut_optimize" => HasAutoOptimized,
        "tut_tech" => Technologies.Any(t => t.IsResearching || (t.Unlocked && !GetStarterTechIds(Difficulty).Contains(t.Id))),
        "tut_cryo" => HasThawedColonist,
        "tut_radar" => Rooms.Any(r => r.Type == ModuleType.Radar && r.Status is ModuleStatus.Active or ModuleStatus.UnderConstruction),
        _ => false
    };

    public bool IsDirectiveCompleted(string directiveId) => directiveId switch
    {
        "dir_lab" => Rooms.Any(r => r.Type == ModuleType.Laboratory && r.Status == ModuleStatus.Active),
        "dir_water" => Rooms.Any(r => r.Type == ModuleType.WaterPurifier && r.Status == ModuleStatus.Active) && GetRoleCount(CrewRole.Purification) > 0,
        "dir_tech" => Technologies.Any(t => t.Unlocked && !GetStarterTechIds(Difficulty).Contains(t.Id)),
        "dir_radar" => Rooms.Any(r => r.Type == ModuleType.Radar && r.Status == ModuleStatus.Active),
        _ => false
    };

    public void SelectRoom(string? roomId)
    {
        if (string.IsNullOrEmpty(roomId))
        {
            SelectedKind = SelectionKind.None;
            SelectedId = null;
        }
        else
        {
            SelectedKind = SelectionKind.Room;
            SelectedId = roomId;
            FollowPawnId = null;
        }
        SelectionChanged?.Invoke();
    }

    public void SelectPawn(string? pawnId, bool follow = false)
    {
        if (string.IsNullOrEmpty(pawnId))
        {
            SelectedKind = SelectionKind.None;
            SelectedId = null;
            FollowPawnId = null;
        }
        else
        {
            SelectedKind = SelectionKind.Pawn;
            SelectedId = pawnId;
            FollowPawnId = follow ? pawnId : null;
        }
        SelectionChanged?.Invoke();
    }

    public void SetFollowPawn(string? pawnId)
    {
        FollowPawnId = pawnId;
        SelectionChanged?.Invoke();
    }

    public void FocusOnRoom(string roomId)
    {
        var room = Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room == null) return;
        FollowPawnId = null;
        Vector2 center = new(
            (room.Bounds.Position.X + room.Bounds.Size.X * 0.5f) * ShipBlueprint.TileSize,
            (room.Bounds.Position.Y + room.Bounds.Size.Y * 0.5f) * ShipBlueprint.TileSize
        );
        SelectRoom(roomId);
        FocusWorldRequested?.Invoke(center);
    }

    public void FocusOnPawn(string pawnId)
    {
        var p = Pawns.FirstOrDefault(x => x.Id == pawnId);
        if (p == null) return;
        SelectPawn(pawnId, follow: false);
        FocusWorldRequested?.Invoke(p.TilePosition * ShipBlueprint.TileSize);
    }

    public int GetRoleCount(CrewRole role)
    {
        int count = 0;
        for (int i = 0; i < Pawns.Count; i++)
        {
            if (Pawns[i].Role == role && (role == CrewRole.Idle || !Pawns[i].IsInjured))
                count++;
        }
        return count;
    }

    public int GetHealthyIdleCount()
    {
        int count = 0;
        for (int i = 0; i < Pawns.Count; i++)
        {
            if (Pawns[i].Role == CrewRole.Idle && !Pawns[i].IsInjured) count++;
        }
        return count;
    }

    public int GetRoleCapacity(CrewRole role)
    {
        if (role is CrewRole.Idle or CrewRole.Expedition) return CrewTotal;
        if (role is CrewRole.Repair or CrewRole.Building) return 5;

        int cap = 0;
        for (int i = 0; i < Rooms.Count; i++)
        {
            var r = Rooms[i];
            if (r.Status != ModuleStatus.Active || !r.PowerEnabled) continue;
            var def = ModuleCatalog.Modules[r.Type];
            if (def.AssociatedRole == role && def.WorkersPerLevel > 0)
            {
                cap += Math.Max(1, r.Level) * def.WorkersPerLevel;
            }
        }
        return cap;
    }

    public bool IsTechUnlocked(string techId) => Technologies.Any(t => t.Id == techId && t.Unlocked);

    public bool HasActiveModule(ModuleType type) =>
        Rooms.Any(r => r.Type == type && r.Status == ModuleStatus.Active && r.PowerEnabled && r.IsPowered);

    public bool HasInstalledModule(ModuleType type) =>
        Rooms.Any(r => r.Type == type && r.Status == ModuleStatus.Active);

    public bool IsAnyResearching => Technologies.Any(t => t.IsResearching);

    public bool IsAnyBuilding => Rooms.Any(r =>
        r.Status is ModuleStatus.UnderConstruction or ModuleStatus.Upgrading or ModuleStatus.Dismantling);

    public void AddLog(
        string message,
        EventSeverity severity,
        string? imagePath = null,
        EventQuickAction? action = null,
        string? roomId = null)
    {
        Logs.Insert(0, new GameEvent
        {
            Id = $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{_rng.Next(1000, 9999)}",
            Message = message,
            TimestampHours = HoursPassed,
            Severity = severity,
            ImagePath = AssetPolicy.UseExternalImages ? imagePath : null,
            RoomId = roomId,
            Action = action
        });
        if (Logs.Count > 60) Logs.RemoveRange(60, Logs.Count - 60);
    }

    private void SyncInjuredSummary()
    {
        int l = 0, m = 0, s = 0;
        for (int i = 0; i < Pawns.Count; i++)
        {
            switch (Pawns[i].Health)
            {
                case CrewHealthStatus.LightInjury: l++; break;
                case CrewHealthStatus.ModerateInjury: m++; break;
                case CrewHealthStatus.SevereInjury: s++; break;
            }
        }
        Injured.Light = l;
        Injured.Moderate = m;
        Injured.Severe = s;
    }

    private void RefillCryoCandidates()
    {
        int target = Math.Min(3, Colonists);
        while (CryoCandidates.Count > target) CryoCandidates.RemoveAt(CryoCandidates.Count - 1);
        while (CryoCandidates.Count < target)
        {
            CryoCandidates.Add(CrewNames.CreateCryoCandidate(_rng, _nextPodCounter++));
        }
    }

    private void RebalanceOverallocatedRoles()
    {
        bool releasedAny = false;
        foreach (var role in ModuleCatalog.AssignableRoles)
        {
            int cap = GetRoleCapacity(role);
            var workers = Pawns.Where(p => p.Role == role && !p.IsInjured).ToList();
            if (workers.Count <= cap) continue;

            int excess = workers.Count - cap;
            var toRelease = workers
                .OrderBy(p => p.GetEffectiveRoleStat(role))
                .ThenBy(p => p.Level)
                .Take(excess)
                .ToList();

            foreach (var p in toRelease)
            {
                p.Role = CrewRole.Idle;
                p.TargetRoomId = null;
            }
            releasedAny = true;
            string roleLbl = ModuleCatalog.Roles[role].GetLabel(LocalizationService.CurrentLanguage);
            AddLog(Bi(
                $"{roleLbl} oda kapasitesi düştüğü için {excess} personel boşa alındı.",
                $"{excess} crew released to Idle after {roleLbl} room capacity dropped."
            ), EventSeverity.Warning);
        }

        if (releasedAny) CalculateHourlyRates();
    }

    public bool ToggleRoomPower(string roomId)
    {
        var room = Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room == null || room.IsCore || room.Status != ModuleStatus.Active) return false;

        room.PowerEnabled = !room.PowerEnabled;
        if (!room.PowerEnabled)
        {
            room.IsPowered = false;
            RebalanceOverallocatedRoles();
        }
        ReevaluatePowerGrid(Resources[ResourceType.Energy].Amount);
        CalculateHourlyRates();

        string rName = RoomName(room);
        EmitCue(room.Id, room.PowerEnabled ? Bi("Güç AÇIK", "Power ON") : Bi("Güç KESİLDİ", "Power OFF"),
            room.PowerEnabled ? Color.FromHtml("#4ade80") : Color.FromHtml("#94a3b8"),
            room.PowerEnabled ? Color.FromHtml("#38bdf8") : Color.FromHtml("#64748b"));
        AddLog(room.PowerEnabled
            ? Bi($"{rName} ({room.SlotCode}) gücü açıldı.", $"{rName} ({room.SlotCode}) power restored.")
            : Bi($"{rName} ({room.SlotCode}) gücü kapatıldı.", $"{rName} ({room.SlotCode}) powered down."),
            EventSeverity.Info, roomId: room.Id);
        SaveGame();
        StateChanged?.Invoke();
        return true;
    }

    public bool WakeCryoColonist(string? candidateId = null)
    {
        if (Colonists <= 0)
        {
            AddLog(Bi("Kriyo salonunda uyandırılacak kolonist kalmadı.", "No sleepers left in the Cryo Vault."), EventSeverity.Warning, roomId: "cryo_core");
            StateChanged?.Invoke();
            return false;
        }
        if (CryoPodsDurability <= 0f)
        {
            AddLog(Bi("Kriyo kapsülleri hasarlı! Önce onarın.", "Cryo Vault damaged! Repair pods before thawing."), EventSeverity.Warning, roomId: "cryo_core");
            StateChanged?.Invoke();
            return false;
        }
        float cost = CryoThawEnergyCost;
        if (Resources[ResourceType.Energy].Amount < cost)
        {
            AddLog(Bi($"Kolonist uyandırmak için {cost:0} Enerji gerekli!", $"{cost:0} Energy required to thaw a colonist!"), EventSeverity.Warning, roomId: "cryo_core");
            StateChanged?.Invoke();
            return false;
        }

        RefillCryoCandidates();
        CryoCandidate? cand = !string.IsNullOrEmpty(candidateId)
            ? CryoCandidates.FirstOrDefault(c => c.Id == candidateId)
            : CryoCandidates.FirstOrDefault();

        Resources[ResourceType.Energy].Amount -= cost;
        Colonists--;
        HasThawedColonist = true;
        int daze = CryoThawDazeHours;
        var cryo = Rooms.FirstOrDefault(r => r.Id == "cryo_core");
        Vector2 pos = cryo != null
            ? new Vector2(cryo.Bounds.Position.X + cryo.Bounds.Size.X * 0.5f, cryo.Bounds.Position.Y + cryo.Bounds.Size.Y * 0.5f)
            : new Vector2(6f, 16.5f);

        PawnData spawned;
        if (cand != null)
        {
            CryoCandidates.Remove(cand);
            var (_, _, skin, hair) = CrewNames.CreateIdentity(cand.ColorSeed);
            int startLvl = IsTechUnlocked("t_cryo_2") ? 2 : 1;
            int bonusStr = (startLvl == 2 && cand.Str >= cand.Dex && cand.Str >= cand.Int) ? 1 : 0;
            int bonusDex = (startLvl == 2 && bonusStr == 0 && cand.Dex >= cand.Int) ? 1 : 0;
            int bonusInt = (startLvl == 2 && bonusStr == 0 && bonusDex == 0) ? 1 : 0;

            spawned = new PawnData
            {
                Id = $"pawn_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{Pawns.Count}_{_rng.Next(10, 99)}",
                Name = cand.Name,
                Callsign = cand.Callsign,
                Role = CrewRole.Idle,
                TilePosition = pos,
                Speed = 2.9f,
                SkinColor = skin,
                HairColor = hair,
                Mood = 88f,
                Archetype = cand.Archetype,
                Level = startLvl,
                Str = cand.Str + bonusStr,
                Dex = cand.Dex + bonusDex,
                Int = cand.Int + bonusInt,
                Trait = cand.Trait,
                Health = CrewHealthStatus.Healthy,
                IsFromCryo = true,
                CryoDazeHours = daze
            };
            Pawns.Add(spawned);
            PawnsRebuilt?.Invoke();
        }
        else
        {
            spawned = SpawnNewCrewMembers(1, cryo, CrewHealthStatus.Healthy, isFromCryo: true, cryoDazeHours: daze)[0];
        }

        RefillCryoCandidates();
        EmitCue("cryo_core", Bi($"+1 {spawned.Callsign}", $"+1 {spawned.Callsign}"), Color.FromHtml("#22d3ee"), Color.FromHtml("#38bdf8"));
        string podTag = cand != null ? $"[{cand.PodCode}] " : "";
        AddLog(Bi(
            $"{podTag}{spawned.Name} ({TimeFormatter.ArchetypeLabel(spawned.Archetype, "tr")}) uyandırıldı! STR {spawned.Str}/DEX {spawned.Dex}/INT {spawned.Int} • {daze}s sersemlik",
            $"{podTag}{spawned.Name} ({TimeFormatter.ArchetypeLabel(spawned.Archetype, "en")}) thawed! STR {spawned.Str}/DEX {spawned.Dex}/INT {spawned.Int} • {daze}h grogginess"
        ), EventSeverity.Info, roomId: "cryo_core");
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
        return true;
    }

    public bool ConvertRoom(string roomId, ModuleType newType)
    {
        var def = ModuleCatalog.Modules[newType];
        if (!def.Buildable) return false;

        var room = Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room == null || room.Type != ModuleType.Empty) return false;

        // Construction & Research now run in parallel (removes artificial strategy lock!)
        if (def.RequiredTech != null && !IsTechUnlocked(def.RequiredTech))
        {
            AddLog(Bi($"{def.Label} için gerekli teknoloji henüz açılmadı.", $"Required tech not unlocked for {def.LabelEn}."), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        int existingCount = Rooms.Count(r => r.Type == newType);
        if (existingCount >= def.MaxCount)
        {
            AddLog(Bi($"{def.Label} en fazla {def.MaxCount} adet inşa edilebilir.", $"{def.LabelEn} limit reached ({def.MaxCount} max)."), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        if (Resources[ResourceType.Energy].Amount < def.EnergyCost ||
            Resources[ResourceType.Scrap].Amount < def.ScrapCost)
        {
            AddLog(Bi(
                $"Yetersiz kaynak! (Gereken: {def.EnergyCost:0} Enerji, {def.ScrapCost:0} Hurda)",
                $"Insufficient resources! (Need: {def.EnergyCost:0} Energy, {def.ScrapCost:0} Scrap)"
            ), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        Resources[ResourceType.Energy].Amount -= def.EnergyCost;
        Resources[ResourceType.Scrap].Amount -= def.ScrapCost;

        room.Type = newType;
        room.Name = def.Label;
        room.Status = ModuleStatus.UnderConstruction;
        room.Durability = 100f;
        room.BuildProgress = 0f;
        room.Level = 1;
        room.PowerEnabled = true;
        room.IsPowered = true;

        string lbl = def.GetLabel(LocalizationService.CurrentLanguage);
        EmitCue(room.Id, def.GetShortLabel(LocalizationService.CurrentLanguage), Color.FromHtml("#facc15"), Color.FromHtml("#facc15"));
        AddLog(Bi(
            $"İnşaat başladı: {lbl} ({room.SlotCode}). İnşaat personeli sahaya yönlendirildi.",
            $"Construction started: {lbl} ({room.SlotCode}). Builders dispatched."
        ), EventSeverity.Info, roomId: room.Id);
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
        return true;
    }

    public bool CancelConstruction(string roomId)
    {
        var room = Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room == null) return false;
        float refundRate = IsTechUnlocked("t_scrap_recycle") ? 0.80f : 0.50f;
        int refundPct = Mathf.RoundToInt(refundRate * 100f);

        if (room.Status == ModuleStatus.UnderConstruction)
        {
            var def = ModuleCatalog.Modules[room.Type];
            Resources[ResourceType.Energy].Amount += def.EnergyCost * refundRate;
            Resources[ResourceType.Scrap].Amount += def.ScrapCost * refundRate;
            ClampResources();

            string cancelledName = def.GetLabel(LocalizationService.CurrentLanguage);
            room.Type = ModuleType.Empty;
            room.Name = $"Boş Alan ({room.SlotCode})";
            room.Status = ModuleStatus.Offline;
            room.BuildProgress = 0f;
            room.Durability = 0f;
            room.Level = 1;
            room.PowerEnabled = true;

            EmitCue(room.Id, Bi("İptal Edildi", "Cancelled"), Color.FromHtml("#fbbf24"), Color.FromHtml("#fbbf24"));
            AddLog(Bi($"{cancelledName} inşaatı iptal edildi (%{refundPct} iade).", $"{cancelledName} construction cancelled ({refundPct}% refunded)."), EventSeverity.Info, roomId: room.Id);
            CalculateHourlyRates();
            SaveGame();
            StateChanged?.Invoke();
            return true;
        }

        if (room.Status is ModuleStatus.Upgrading or ModuleStatus.Dismantling)
        {
            if (room.Status == ModuleStatus.Upgrading)
            {
                Resources[ResourceType.Energy].Amount += 200f * room.Level * refundRate;
                Resources[ResourceType.Scrap].Amount += 50f * room.Level * refundRate;
                ClampResources();
            }
            string rName = RoomName(room);
            room.Status = ModuleStatus.Active;
            room.BuildProgress = 100f;
            EmitCue(room.Id, Bi("İşlem İptal", "Aborted"), Color.FromHtml("#fbbf24"), Color.FromHtml("#fbbf24"));
            AddLog(Bi($"{rName} işlemi iptal edildi.", $"{rName} operation aborted."), EventSeverity.Info, roomId: room.Id);
            CalculateHourlyRates();
            SaveGame();
            StateChanged?.Invoke();
            return true;
        }

        return false;
    }

    public void PauseResearch()
    {
        var active = Technologies.FirstOrDefault(t => t.IsResearching);
        if (active == null) return;
        active.IsResearching = false;
        string tName = active.GetLocalizedName(LocalizationService.CurrentLanguage);
        AddLog(Bi(
            $"{tName} araştırması duraklatıldı (ilerleme korundu: {active.Progress:0}/{active.MaxProgress:0}).",
            $"{tName} research paused (progress saved: {active.Progress:0}/{active.MaxProgress:0})."
        ), EventSeverity.Info);
        SaveGame();
        StateChanged?.Invoke();
    }

    public bool UpgradeRoom(string roomId)
    {
        var room = Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room == null || room.Status != ModuleStatus.Active || room.IsCore) return false;

        var def = ModuleCatalog.Modules[room.Type];
        if (room.Level >= def.MaxLevel) return false;

        float costEnergy = 200f * room.Level;
        float costScrap = 50f * room.Level;
        if (Resources[ResourceType.Energy].Amount < costEnergy || Resources[ResourceType.Scrap].Amount < costScrap)
        {
            AddLog(Bi(
                $"Yükseltme için yetersiz kaynak ({costEnergy:0} Enerji, {costScrap:0} Hurda).",
                $"Insufficient resources for upgrade ({costEnergy:0} Energy, {costScrap:0} Scrap)."
            ), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        Resources[ResourceType.Energy].Amount -= costEnergy;
        Resources[ResourceType.Scrap].Amount -= costScrap;
        room.Status = ModuleStatus.Upgrading;
        room.BuildProgress = 0f;

        RebalanceOverallocatedRoles();
        EmitCue(room.Id, Bi($"Sv.{room.Level + 1} Başladı", $"Lv.{room.Level + 1} Started"), Color.FromHtml("#38bdf8"), Color.FromHtml("#38bdf8"));
        AddLog(Bi(
            $"{def.Label} Seviye {room.Level + 1} yükseltmesi başladı.",
            $"{def.LabelEn} Level {room.Level + 1} upgrade started."
        ), EventSeverity.Info, roomId: room.Id);
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
        return true;
    }

    public void DismantleRoom(string roomId)
    {
        var room = Rooms.FirstOrDefault(r => r.Id == roomId);
        if (room == null || room.IsCore || room.Type is ModuleType.Empty or ModuleType.Locked) return;

        room.Status = ModuleStatus.Dismantling;
        room.BuildProgress = 0f;
        RebalanceOverallocatedRoles();
        string rName = RoomName(room);
        EmitCue(room.Id, Bi("Sökülüyor...", "Dismantling..."), Color.FromHtml("#f87171"), Color.FromHtml("#f87171"));
        AddLog(Bi(
            $"{rName} sökümü başladı. İnşaat personeli gerektirir.",
            $"{rName} dismantling started. Requires Construction crew."
        ), EventSeverity.Info, roomId: room.Id);
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
    }

    public void SetRoleAllocation(CrewRole role, int desiredCount)
    {
        if (role is CrewRole.Idle or CrewRole.Expedition) return;

        int cap = GetRoleCapacity(role);
        int clamped = Math.Clamp(desiredCount, 0, cap);
        int current = GetRoleCount(role);
        int diff = clamped - current;
        if (diff == 0) return;

        if (diff > 0)
        {
            var idles = Pawns
                .Where(p => p.Role == CrewRole.Idle && !p.IsInjured)
                .OrderByDescending(p => p.GetEffectiveRoleStat(role))
                .ThenByDescending(p => p.GetWorkEfficiency(role))
                .ThenByDescending(p => p.Level)
                .ToList();

            if (idles.Count < diff)
            {
                AddLog(Bi("Atamak için boşta yeterli sağlıklı personel yok!", "Not enough healthy Idle crew available!"), EventSeverity.Warning);
                StateChanged?.Invoke();
                return;
            }
            for (int i = 0; i < diff; i++)
            {
                idles[i].Role = role;
                idles[i].TargetRoomId = null;
            }
        }
        else
        {
            var workers = Pawns
                .Where(p => p.Role == role && !p.IsInjured)
                .OrderBy(p => p.GetEffectiveRoleStat(role))
                .ThenBy(p => p.Level)
                .ToList();
            for (int i = 0; i < Math.Min(Math.Abs(diff), workers.Count); i++)
            {
                workers[i].Role = CrewRole.Idle;
                workers[i].TargetRoomId = null;
            }
        }

        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
    }

    public bool SetPawnRole(string pawnId, CrewRole newRole)
    {
        if (newRole == CrewRole.Expedition) return false;
        var pawn = Pawns.FirstOrDefault(p => p.Id == pawnId);
        if (pawn == null || pawn.Role == CrewRole.Expedition || pawn.Role == newRole) return false;

        if (newRole != CrewRole.Idle && pawn.IsInjured)
        {
            AddLog(Bi($"{pawn.Name} yaralı durumda — çalışmadan önce tedavi edilmeli!", $"{pawn.Name} is injured and must recover before working!"), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        if (newRole != CrewRole.Idle && GetRoleCount(newRole) >= GetRoleCapacity(newRole))
        {
            string lbl = ModuleCatalog.Roles[newRole].GetLabel(LocalizationService.CurrentLanguage);
            AddLog(Bi($"{lbl} kapasitesi dolu (Maks. {GetRoleCapacity(newRole)}).", $"{lbl} capacity full (Max {GetRoleCapacity(newRole)})."), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        pawn.Role = newRole;
        pawn.TargetRoomId = null;
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
        SelectionChanged?.Invoke();
        return true;
    }

    public void AutoOptimizeCrew()
    {
        HasAutoOptimized = true;
        var desiredCounts = new Dictionary<CrewRole, int>();
        foreach (var role in ModuleCatalog.AssignableRoles)
        {
            int cur = Math.Min(GetRoleCount(role), GetRoleCapacity(role));
            if (cur > 0) desiredCounts[role] = cur;
        }

        var pool = Pawns.Where(p => !p.IsInjured && p.Role != CrewRole.Expedition).ToList();
        foreach (var p in pool)
        {
            p.Role = CrewRole.Idle;
            p.TargetRoomId = null;
        }

        CrewRole[] priorityOrder =
        {
            CrewRole.Research, CrewRole.Medic, CrewRole.Security,
            CrewRole.Building, CrewRole.Repair, CrewRole.Purification,
            CrewRole.Farming, CrewRole.Scavenging, CrewRole.Entertainment
        };

        var remaining = new List<PawnData>(pool);
        foreach (var role in priorityOrder)
        {
            if (!desiredCounts.TryGetValue(role, out int need) || need <= 0) continue;
            var picks = remaining
                .OrderByDescending(p => p.GetEffectiveRoleStat(role))
                .ThenByDescending(p => p.GetWorkEfficiency(role))
                .Take(need)
                .ToList();

            foreach (var p in picks)
            {
                p.Role = role;
                remaining.Remove(p);
            }
        }

        CalculateHourlyRates();
        AddLog(Bi(
            "Mürettebat arketip ve STR/DEX/INT profillerine göre en verimli odalara yerleştirildi.",
            "Crew re-optimized across active stations by archetype and STR/DEX/INT profiles."
        ), EventSeverity.Info, roomId: "bridge_core");
        EmitCue("bridge_core", Bi("★ Uzmanlar Optimize", "★ Specialists Optimized"), Color.FromHtml("#38bdf8"), Color.FromHtml("#4ade80"));
        SaveGame();
        StateChanged?.Invoke();
    }

    public bool TriggerEmergencyRepair()
    {
        var damaged = Rooms
            .Where(r => (r.Status is ModuleStatus.Active or ModuleStatus.Damaged) && r.Durability < 95f)
            .OrderBy(r => r.Durability)
            .FirstOrDefault();

        if (damaged == null && CryoPodsDurability >= 95f)
        {
            AddLog(Bi("Acil onarım gereken hasarlı oda bulunmuyor.", "All ship modules are currently above 95% integrity."), EventSeverity.Info);
            StateChanged?.Invoke();
            return false;
        }

        int cap = GetRoleCapacity(CrewRole.Repair);
        int cur = GetRoleCount(CrewRole.Repair);
        int availIdle = GetHealthyIdleCount();
        int target = Math.Min(cap, cur + availIdle);

        if (target > cur)
        {
            SetRoleAllocation(CrewRole.Repair, target);
            AddLog(Bi(
                $"ACİL ONARIM: {target} teknisyen hasarlı bölmelere yönlendirildi!",
                $"EMERGENCY REPAIR: {target} technicians dispatched to damaged bays!"
            ), EventSeverity.Warning, roomId: damaged?.Id ?? "cryo_core");
        }

        FocusOnRoom(damaged?.Id ?? "cryo_core");
        return true;
    }

    public bool StartResearch(string techId)
    {
        var tech = Technologies.FirstOrDefault(t => t.Id == techId);
        if (tech == null || tech.Unlocked || tech.IsResearching) return false;

        string tName = tech.GetLocalizedName(LocalizationService.CurrentLanguage);
        if (tech.Requires.Any(req => !IsTechUnlocked(req)))
        {
            AddLog(Bi($"{tName} için ön koşul araştırmalar tamamlanmamış.", $"Prerequisites missing for {tName}."), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        if (tech.Progress <= 0f)
        {
            foreach (var (res, cost) in tech.Cost)
            {
                if (Resources[res].Amount < cost)
                {
                    AddLog(Bi($"{tName} için yeterli kaynak yok!", $"Insufficient resources for {tName}!"), EventSeverity.Warning);
                    StateChanged?.Invoke();
                    return false;
                }
            }
            foreach (var (res, cost) in tech.Cost)
            {
                Resources[res].Amount -= cost;
            }
        }

        foreach (var t in Technologies)
        {
            t.IsResearching = t.Id == techId;
        }

        var lab = Rooms.FirstOrDefault(r => r.Type == ModuleType.Laboratory);
        if (lab != null) EmitCue(lab.Id, Bi("Ar-Ge Başladı", "R&D Active"), Color.FromHtml("#c084fc"), Color.FromHtml("#c084fc"));
        AddLog(Bi($"{tName} araştırması başlatıldı.", $"{tName} research initiated."), EventSeverity.Info, roomId: lab?.Id);
        SaveGame();
        StateChanged?.Invoke();
        return true;
    }

    public void ExecuteLogAction(string logId)
    {
        var log = Logs.FirstOrDefault(l => l.Id == logId);
        if (log?.Action == null) return;

        foreach (var (res, cost) in log.Action.Cost)
        {
            if (Resources[res].Amount < cost)
            {
                AddLog(Bi("Hızlı müdahale için yetersiz kaynak!", "Insufficient resources for quick intervention!"), EventSeverity.Warning);
                StateChanged?.Invoke();
                return;
            }
        }

        foreach (var (res, cost) in log.Action.Cost)
        {
            Resources[res].Amount -= cost;
        }

        if (log.Action.ActionType == "repair_cryo")
        {
            CryoPodsDurability = Mathf.Min(100f, CryoPodsDurability + 20f);
            var cryo = Rooms.FirstOrDefault(r => r.Id == "cryo_core");
            if (cryo != null) cryo.Durability = CryoPodsDurability;
            EmitCue("cryo_core", Bi("+%20 Kriyo Tamiri", "+20% Cryo Patch"), Color.FromHtml("#38bdf8"), Color.FromHtml("#38bdf8"));
            AddLog(Bi("Kriyojenik kapsüllere acil müdahale yapıldı.", "Emergency patch applied to Cryo Vault pods."), EventSeverity.Info, roomId: "cryo_core");
        }
        else if (log.Action.ActionType == "quick_heal")
        {
            var patient = Pawns
                .Where(p => p.IsInjured)
                .OrderByDescending(p => (int)p.Health)
                .FirstOrDefault();
            if (patient != null)
            {
                patient.Health = CrewHealthStatus.Healthy;
                Stats.ColonistsHealed++;
                SyncInjuredSummary();
                Platform?.UnlockAchievement(AchievementIds.HealColonist);
                AddLog(Bi(
                    $"{patient.Name} acil ilk yardım müdahalesiyle iyileştirildi.",
                    $"{patient.Name} stabilized via emergency first aid."
                ), EventSeverity.Info);
            }
        }

        log.Action = null;
        SaveGame();
        StateChanged?.Invoke();
    }

    public void ResolveAnomaly(string anomalyId, string optionId)
    {
        var anomaly = ActiveAnomalies.FirstOrDefault(a => a.Id == anomalyId);
        var option = anomaly?.Options.FirstOrDefault(o => o.Id == optionId);
        if (anomaly == null || option == null) return;

        foreach (var (res, cost) in option.Cost)
        {
            if (Resources[res].Amount < cost)
            {
                AddLog(Bi("Anomali aksiyonu için yetersiz kaynak!", "Insufficient resources for anomaly action!"), EventSeverity.Warning);
                StateChanged?.Invoke();
                return;
            }
        }

        foreach (var (res, cost) in option.Cost)
        {
            Resources[res].Amount -= cost;
        }

        float anomalyMult = IsTechUnlocked("t_scavenge_anomaly") ? 2.5f : 1.0f;

        switch (optionId)
        {
            case "derelict_scrap":
                int dScrap = Mathf.RoundToInt(150 * anomalyMult);
                Resources[ResourceType.Scrap].Amount += dScrap;
                AddLog(Bi($"Terk edilmiş gemi parçalandı. +{dScrap} Hurda.", $"Derelict hull stripped. +{dScrap} Scrap."), EventSeverity.Info);
                break;

            case "engineer_salvage":
                int eScrap = Mathf.RoundToInt(240 * anomalyMult);
                int eMin = Mathf.RoundToInt(40 * anomalyMult);
                Resources[ResourceType.Scrap].Amount += eScrap;
                Resources[ResourceType.Minerals].Amount += eMin;
                AddLog(Bi(
                    $"[BAŞ MÜHENDİS]: Çekirdek kasa sağlam söküldü! +{eScrap} Hurda, +{eMin} Maden.",
                    $"[CHIEF ENGINEER]: Reactor core salvaged cleanly! +{eScrap} Scrap, +{eMin} Minerals."
                ), EventSeverity.Info);
                break;

            case "derelict_data":
                var activeTech = Technologies.FirstOrDefault(t => t.IsResearching);
                if (activeTech != null)
                {
                    activeTech.Progress = Mathf.Min(activeTech.Progress + 5f, activeTech.MaxProgress);
                    if (activeTech.Progress >= activeTech.MaxProgress)
                    {
                        if (CompleteResearch(activeTech)) RebuildGridInternal();
                    }
                    else
                    {
                        AddLog(Bi("Veri bankası incelendi. Aktif araştırmaya +5 saat eklendi.", "Black-box decoded. +5h to active research."), EventSeverity.Info);
                    }
                }
                else
                {
                    AddLog(Bi("Veri bankası incelendi fakat aktif araştırma yoktu.", "Black-box decoded, but no active research was running."), EventSeverity.Warning);
                }
                break;

            case "asteroid_mine":
                Resources[ResourceType.Minerals].Amount += Mathf.RoundToInt(180 * anomalyMult);
                Resources[ResourceType.Water].Amount += Mathf.RoundToInt(55 * anomalyMult);
                AddLog(Bi("Asteroid kümesinde başarılı madencilik tamamlandı.", "Asteroid mining operation succeeded."), EventSeverity.Info);
                break;

            case "botanist_harvest":
                Resources[ResourceType.Water].Amount += 120;
                Resources[ResourceType.Food].Amount += 100;
                Resources[ResourceType.Minerals].Amount += 80;
                AddLog(Bi(
                    "[BOTANİK UZMANI]: Kuyruklu yıldız buzundan biyolojik kültürler çıkarıldı: +120 Su, +100 Gıda, +80 Maden.",
                    "[MASTER BOTANIST]: Extracted ice & organics from cluster: +120 Water, +100 Food, +80 Minerals."
                ), EventSeverity.Info);
                break;

            case "alien_comms":
                if (_rng.NextDouble() > 0.42)
                {
                    Resources[ResourceType.Energy].Amount += 1000;
                    AddLog(Bi("Yabancı sinyalle iletişim kuruldu! +1000 Enerji aktarıldı.", "Unknown signal answered! +1000 Energy beamed to capacitors."), EventSeverity.Info);
                }
                else
                {
                    AddLog(Bi("Yabancı sinyal yalnızca statik gürültü verdi.", "Signal resolved into dead static."), EventSeverity.Warning);
                }
                break;

            case "distress_rescue":
                if (CrewTotal < 300)
                {
                    var added = SpawnNewCrewMembers(1, null, CrewHealthStatus.Healthy);
                    var p = added.FirstOrDefault();
                    AddLog(Bi(
                        $"Kurtarma başarılı! {p?.Name ?? "Yeni personel"} (STR {p?.Str}/DEX {p?.Dex}/INT {p?.Int}) gemiye katıldı.",
                        $"Pod recovered! {p?.Name ?? "New colonist"} (STR {p?.Str}/DEX {p?.Dex}/INT {p?.Int}) joined the crew."
                    ), EventSeverity.Info);
                }
                break;

            case "help_stranded":
                int minR = Mathf.RoundToInt(option.MetaMineralReward * anomalyMult);
                int scrR = Mathf.RoundToInt(option.MetaScrapReward * anomalyMult);
                Resources[ResourceType.Minerals].Amount += minR;
                Resources[ResourceType.Scrap].Amount += scrR;
                AddLog(Bi($"Yardımınız için minnettarlar: +{minR} Maden, +{scrR} Hurda.", $"Civilian hull transferred gratitude cargo: +{minR} Minerals, +{scrR} Scrap."), EventSeverity.Info);
                break;

            case "pirate_parley":
                int pScr = Mathf.RoundToInt(60 * anomalyMult);
                Resources[ResourceType.Scrap].Amount += pScr;
                Stats.PiratesRepelled++;
                Platform?.UnlockAchievement(AchievementIds.RepelPirates);
                AddLog(Bi(
                    $"[ESKİ KORSAN LİDERİ]: Eski sancak kodu tanındı! Korsanlar çatışmadan çekildi (+{pScr} Hurda).",
                    $"[FORMER RAIDER]: Old syndicate transponder recognized! Raiders stood down (+{pScr} Scrap)."
                ), EventSeverity.Info);
                break;

            case "fight_pirates":
                double winChance = Trait == CaptainTrait.PirateVeteran ? 0.72 : 0.54;
                float secPower = ComputeRoleWorkPower(CrewRole.Security);
                if (IsTechUnlocked("t_internal_turrets")) winChance += 0.12;
                winChance = Math.Min(0.90, winChance + secPower * 0.045);

                // Award combat STR/DEX XP to active security guards!
                foreach (var g in Pawns.Where(p => p.Role == CrewRole.Security && !p.IsInjured).ToList())
                    AwardWorkXp(g, CrewRole.Security, 22f, isCombat: true, cueRoomId: "bridge_core");

                if (_rng.NextDouble() < winChance)
                {
                    int loot = Mathf.RoundToInt(200 * (anomalyMult + (Trait == CaptainTrait.PirateVeteran ? 0.8f : 0f)));
                    Resources[ResourceType.Scrap].Amount += loot;
                    Stats.PiratesRepelled++;
                    Platform?.UnlockAchievement(AchievementIds.RepelPirates);
                    AddLog(Bi($"Korsanlar püskürtüldü! +{loot} Hurda ganimet.", $"Raiders repelled! +{loot} Scrap salvaged."), EventSeverity.Info);
                }
                else
                {
                    ResolvePirateRaid(autoAmbush: false);
                }
                break;

            case "pay_pirates":
                AddLog(Bi("Korsanlara fidye ödendi, sorun çıkarmadan uzaklaştılar.", "Ransom transferred; raiders broke orbit."), EventSeverity.Warning);
                break;

            case "trade_food":
                Resources[ResourceType.Food].Amount += 200;
                AddLog(Bi("Takas başarılı: +200 Yiyecek.", "Barter complete: +200 Food."), EventSeverity.Info);
                break;

            case "trade_medkit":
                Resources[ResourceType.Medkit].Amount += 5;
                AddLog(Bi("Takas başarılı: +5 İlk Yardım Seti.", "Barter complete: +5 Medkits."), EventSeverity.Info);
                break;

            case "trade_scrap":
                Resources[ResourceType.Scrap].Amount += 150;
                AddLog(Bi("Takas başarılı: +150 Hurda.", "Barter complete: +150 Scrap."), EventSeverity.Info);
                break;

            case "cryo_dilemma_thaw":
                if (Colonists > 0)
                {
                    Colonists--;
                    var cryo = Rooms.FirstOrDefault(r => r.Id == "cryo_core");
                    var added = SpawnNewCrewMembers(1, cryo, CrewHealthStatus.LightInjury, isFromCryo: true, cryoDazeHours: CryoThawDazeHours);
                    SyncInjuredSummary();
                    RefillCryoCandidates();
                    Morale = Mathf.Min(100f, Morale + 6f);
                    AddLog(Bi(
                        $"Acil uyandırma tamamlandı: {added[0].Name} hafif yaralı çıkarıldı; ekip merhametinizden moral kazandı (+6 Moral).",
                        $"Emergency thaw succeeded: {added[0].Name} pulled out with light injury; crew morale rose (+6 Morale)."
                    ), EventSeverity.Info, roomId: "cryo_core");
                }
                break;

            case "cryo_dilemma_seal":
                if (Colonists > 0)
                {
                    Colonists--;
                    Stats.CryoDeaths++;
                    RefillCryoCandidates();
                }
                Morale = Mathf.Max(0f, Morale - 10f);
                AddLog(Bi(
                    "Sızdıran kriyo kapsülü mühürlendi. 1 kolonist kaybedildi (-10 Moral), ancak şebeke korundu.",
                    "Leaking cryo pod sealed. 1 sleeper lost (-10 Morale), but main power grid stabilized."
                ), EventSeverity.Warning, roomId: "cryo_core");
                break;

            case "cryo_dilemma_share":
                Morale = Mathf.Min(100f, Morale + 14f);
                AddLog(Bi("Ek rasyon dağıtıldı: nöbetçi ekip morali yükseldi (+14 Moral).", "Extra rations distributed: crew morale rose (+14 Morale)."), EventSeverity.Info);
                break;

            case "cryo_dilemma_strict":
                Morale = Mathf.Max(0f, Morale - 6f);
                AddLog(Bi("Sıkı rasyon protokolü korundu (-6 Moral).", "Strict ration discipline enforced (-6 Morale)."), EventSeverity.Warning);
                break;
        }

        ClampResources();
        ActiveAnomalies.RemoveAll(a => a.Id == anomalyId);
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
    }

    private void ResolvePirateRaid(bool autoAmbush)
    {
        var guards = Pawns.Where(p => p.Role == CrewRole.Security && !p.IsInjured).ToList();
        float defensePower = guards.Sum(g => g.GetWorkEfficiency(CrewRole.Security) * 1.7f);
        float rawPirates = _rng.Next(6, 15) + (Difficulty == DifficultyLevel.Hard ? 4 : Difficulty == DifficultyLevel.Easy ? -2 : 0);
        if (IsTechUnlocked("t_internal_turrets")) rawPirates *= 0.65f;
        int pirateStrength = Math.Max(3, Mathf.RoundToInt(rawPirates));

        if (guards.Count > 0)
        {
            foreach (var g in guards) AwardWorkXp(g, CrewRole.Security, 24f, isCombat: true, cueRoomId: "bridge_core");
            RollActionHazards(guards, Rooms.FirstOrDefault(r => r.Type == ModuleType.Armory), CrewRole.Security, 0.20f, "korsan çatışmasında", "fighting pirate boarders");
        }

        if (defensePower >= pirateStrength)
        {
            Stats.PiratesRepelled++;
            Platform?.UnlockAchievement(AchievementIds.RepelPirates);
            AddLog(Bi(
                $"Korsanlar gemiye sızdı ancak Güvenlik Görevlilerimiz ({guards.Count}) baskını püskürttü!",
                $"Pirates breached the airlock, but Security ({guards.Count}) repelled the boarding party!"
            ), EventSeverity.Info);
            return;
        }

        float net = Math.Max(2f, pirateStrength - defensePower);
        float stolenE = Mathf.Min(Resources[ResourceType.Energy].Amount, net * 42f);
        float stolenS = Mathf.Min(Resources[ResourceType.Scrap].Amount, net * 16f);
        Resources[ResourceType.Energy].Amount -= stolenE;
        Resources[ResourceType.Scrap].Amount -= stolenS;

        var targets = Rooms.Where(r => !r.IsCore && r.Status == ModuleStatus.Active).ToList();
        ShipRoom? hit = targets.Count > 0 ? targets[_rng.Next(targets.Count)] : null;
        float dmg = net * 4.2f;
        if (Trait == CaptainTrait.PirateVeteran) dmg *= 0.5f;
        if (hit != null)
        {
            hit.Durability = Mathf.Max(0f, hit.Durability - dmg);
            if (hit.Durability <= 0f)
            {
                hit.Status = ModuleStatus.Damaged;
                RebalanceOverallocatedRoles();
            }
            EmitCue(hit.Id, Bi($"Baskın -%{dmg:0}", $"Raid -{dmg:0}%"), Color.FromHtml("#f87171"), Color.FromHtml("#f87171"));
        }

        var bystanders = Pawns.Where(p => !p.IsInjured && p.Role != CrewRole.Expedition).OrderBy(_ => _rng.Next()).Take(2).ToList();
        if (bystanders.Count > 0)
        {
            RollActionHazards(bystanders, hit, CrewRole.Security, 0.22f, "korsan baskınında", "during pirate boarding");
        }

        string prefix = autoAmbush
            ? Bi("CEVAPSIZ PUSU! Korsanlar saldırdı: ", "UNANSWERED AMBUSH! Pirates raided: ")
            : Bi("Korsanlar sızdı! ", "Pirates breached the hull! ");
        AddLog(Bi(
            $"{prefix}{stolenE:0} Enerji, {stolenS:0} Hurda yağmalandı" + (hit != null ? $" ve {RoomName(hit)} %{dmg:0} hasar aldı!" : "!"),
            $"{prefix}{stolenE:0} Energy, {stolenS:0} Scrap looted" + (hit != null ? $" and {RoomName(hit)} took {dmg:0}% damage!" : "!")
        ), EventSeverity.Danger, roomId: hit?.Id);
        TriggerAlertAutoPause("Korsan Baskını", "Pirate Raid");
    }

    public bool StartExpedition(ExpeditionType type, int crewCount, ExpeditionDifficulty difficulty)
    {
        var idles = Pawns
            .Where(p => p.Role == CrewRole.Idle && !p.IsInjured)
            .OrderByDescending(p => type == ExpeditionType.Rescue ? p.Dex : p.GetEffectiveRoleStat(CrewRole.Expedition))
            .ThenByDescending(p => p.Level)
            .ToList();

        if (crewCount <= 0 || idles.Count < crewCount)
        {
            AddLog(Bi($"Keşif için yeterli boşta sağlıklı personel yok! (Mevcut: {idles.Count})", $"Not enough healthy Idle crew for shuttle! (Available: {idles.Count})"), EventSeverity.Warning);
            StateChanged?.Invoke();
            return false;
        }

        var dispatchedIds = new List<string>(crewCount);
        for (int i = 0; i < crewCount; i++)
        {
            idles[i].Role = CrewRole.Expedition;
            idles[i].TargetRoomId = null;
            dispatchedIds.Add(idles[i].Id);
        }

        int baseDuration = difficulty switch
        {
            ExpeditionDifficulty.Low => 4,
            ExpeditionDifficulty.Medium => 8,
            _ => 12
        };
        int duration = IsTechUnlocked("t_shuttle_armor")
            ? Math.Max(2, Mathf.RoundToInt(baseDuration * 0.75f))
            : baseDuration;

        string typeName = type switch
        {
            ExpeditionType.Scavenge => Bi("Arama Kurtarma", "Salvage Op"),
            ExpeditionType.Rescue => Bi("Sinyal İzi Sürümü", "Rescue Op"),
            _ => Bi("Sızma Operasyonu", "Combat Raid")
        };
        string diffName = difficulty switch
        {
            ExpeditionDifficulty.Low => Bi("Kolay", "Low"),
            ExpeditionDifficulty.Medium => Bi("Orta", "Med"),
            _ => Bi("Zor", "High")
        };

        var exp = new Expedition
        {
            Id = $"exp_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
            Name = $"{typeName} — {diffName}",
            CrewCount = crewCount,
            PawnIds = dispatchedIds,
            Duration = duration,
            RemainingTime = duration,
            Difficulty = difficulty,
            Type = type
        };
        ActiveExpeditions.Add(exp);

        var shuttle = Rooms.FirstOrDefault(r => r.Type == ModuleType.ShuttleBay);
        if (shuttle != null) EmitCue(shuttle.Id, Bi("Mekik Kalktı!", "Shuttle Launched!"), Color.FromHtml("#38bdf8"), Color.FromHtml("#38bdf8"));
        AddLog(Bi($"Keşif görevi başladı: {exp.Name} ({crewCount} personel, {duration} saat).", $"Expedition launched: {exp.Name} ({crewCount} crew, {duration}h)."), EventSeverity.Info, roomId: shuttle?.Id);
        CalculateHourlyRates();
        SaveGame();
        StateChanged?.Invoke();
        return true;
    }

    private float ComputeWeightedRoomOutput(CrewRole role, ModuleType roomType, out int assignedWorkers)
    {
        var rooms = Rooms
            .Where(r => r.Type == roomType && r.Status == ModuleStatus.Active && r.PowerEnabled && r.IsPowered)
            .OrderByDescending(r => r.Level)
            .ToList();

        var workers = Pawns
            .Where(p => p.Role == role && !p.IsInjured)
            .OrderByDescending(p => p.GetWorkEfficiency(role))
            .ToList();

        assignedWorkers = 0;
        if (rooms.Count == 0 || workers.Count == 0) return 0f;

        int perLvl = Math.Max(1, ModuleCatalog.Modules[roomType].WorkersPerLevel);
        float totalPower = 0f;
        int wIdx = 0;
        foreach (var room in rooms)
        {
            int slots = Math.Max(1, room.Level) * perLvl;
            for (int s = 0; s < slots && wIdx < workers.Count; s++, wIdx++)
            {
                totalPower += workers[wIdx].GetWorkEfficiency(role) * Math.Max(1, room.Level);
                assignedWorkers++;
            }
        }
        return totalPower;
    }

    private float ComputeRoleWorkPower(CrewRole role)
    {
        float sum = 0f;
        for (int i = 0; i < Pawns.Count; i++)
        {
            if (Pawns[i].Role == role && !Pawns[i].IsInjured)
                sum += Pawns[i].GetWorkEfficiency(role);
        }
        return sum;
    }

    private float GetModulePowerDraw(ShipRoom room)
    {
        var def = ModuleCatalog.Modules[room.Type];
        float draw = def.HourlyPowerDraw * (room.Type == ModuleType.Refinery ? Math.Max(1, room.Level) : 1f);
        if (IsTechUnlocked("t_power_grid_smart")) draw *= 0.80f;
        return draw;
    }

    private float ReevaluatePowerGrid(float availableEnergy)
    {
        float remaining = availableEnergy;
        float totalModuleDraw = 0f;
        bool hasActiveGen = Rooms.Any(r => r.Type == ModuleType.Generator && r.Status == ModuleStatus.Active && r.PowerEnabled);

        var activeRooms = Rooms
            .Where(r => r.Status == ModuleStatus.Active)
            .OrderBy(r => ModuleCatalog.Modules[r.Type].PowerPriority)
            .ToList();

        foreach (var room in Rooms)
        {
            if (room.Status != ModuleStatus.Active) room.IsPowered = false;
        }

        foreach (var room in activeRooms)
        {
            if (!room.PowerEnabled)
            {
                room.IsPowered = false;
                continue;
            }

            if (room.Type == ModuleType.Generator || room.IsCore)
            {
                room.IsPowered = true;
                continue;
            }

            float draw = GetModulePowerDraw(room);
            if (draw > 0f)
            {
                if (remaining >= draw)
                {
                    remaining -= draw;
                    totalModuleDraw += draw;
                    room.IsPowered = true;
                }
                else
                {
                    room.IsPowered = false;
                }
            }
            else
            {
                // Fix L-01: passive working bays stay online as long as Energy > 0 or a Reactor is running
                room.IsPowered = remaining > 0f || hasActiveGen;
            }
        }

        return totalModuleDraw;
    }

    public void CalculateHourlyRates()
    {
        var rates = new Dictionary<ResourceType, ResourceRateInfo>();
        foreach (ResourceType rt in Enum.GetValues<ResourceType>())
            rates[rt] = new ResourceRateInfo();

        var active = Rooms.Where(r => r.Status == ModuleStatus.Active && r.PowerEnabled).ToList();
        int mGen = active.Count(r => r.Type == ModuleType.Generator);
        float energyProd = active.Where(r => r.Type == ModuleType.Generator).Sum(r => 120f * Math.Max(1, r.Level));
        if (IsTechUnlocked("t_generator_1")) energyProd += mGen * 75f;
        if (IsTechUnlocked("t_generator_mid")) energyProd += mGen * 200f;
        if (IsTechUnlocked("t_generator_2")) energyProd += mGen * 450f;

        float moduleDraw = active
            .Where(r => r.IsPowered && !r.IsCore && r.Type != ModuleType.Generator)
            .Sum(r => GetModulePowerDraw(r));

        float cryoDraw = (Colonists / 15f) * ConsumptionMult; // 300 cryo = 20 E/s baseline (gives strategy room!)
        if (IsTechUnlocked("t_cryo_efficiency")) cryoDraw *= 0.65f;

        float roleDraw =
            GetRoleCount(CrewRole.Farming) * 5f +
            GetRoleCount(CrewRole.Research) * 18f +
            GetRoleCount(CrewRole.Building) * 10f +
            GetRoleCount(CrewRole.Scavenging) * 10f +
            GetRoleCount(CrewRole.Repair) * 5f +
            GetRoleCount(CrewRole.Purification) * 10f +
            GetRoleCount(CrewRole.Medic) * 5f +
            GetRoleCount(CrewRole.Security) * 5f;

        rates[ResourceType.Energy].Production = energyProd;
        rates[ResourceType.Energy].Consumption = cryoDraw + roleDraw + moduleDraw;

        float o2Prod = active.Where(r => r.Type == ModuleType.LifeSupport && r.IsPowered).Sum(r => 2f * Math.Max(1, r.Level));
        if (IsTechUnlocked("t_algae_bioreactor"))
            o2Prod += active.Count(r => r.Type == ModuleType.Hydroponics && r.IsPowered) * 0.6f;

        float o2Cons = Math.Max(1f, (Pawns.Count / 30f)) * ConsumptionMult;
        if (IsTechUnlocked("t_o2_scrubber")) o2Cons *= 0.65f;
        rates[ResourceType.Oxygen].Production = o2Prod;
        rates[ResourceType.Oxygen].Consumption = o2Cons;

        float farmPower = ComputeWeightedRoomOutput(CrewRole.Farming, ModuleType.Hydroponics, out int effFarmers);
        float purPower = ComputeWeightedRoomOutput(CrewRole.Purification, ModuleType.WaterPurifier, out int effPurifiers);

        float farmingWater = effFarmers * 1.6f;
        if (IsTechUnlocked("t_hydro_1")) farmingWater *= 0.5f;
        if (Trait == CaptainTrait.Botanist) farmingWater = Mathf.Max(0f, farmingWater - effFarmers * 0.5f);

        float crewWater = Math.Max(1f, Pawns.Count * 0.045f) * ConsumptionMult;
        if (IsTechUnlocked("t_greywater_loop")) crewWater *= 0.70f;
        float waterCons = crewWater + farmingWater;

        float waterProd = purPower * (IsTechUnlocked("t_purifier_1") ? 8f : 5f);
        if (IsTechUnlocked("t_biosphere_closed")) waterProd *= 1.35f;
        rates[ResourceType.Water].Production = waterProd;
        rates[ResourceType.Water].Consumption = waterCons;

        float foodBase = 3f;
        if (IsTechUnlocked("t_hydro_2")) foodBase += 1.5f;
        if (IsTechUnlocked("t_hydro_3")) foodBase *= 2f;
        if (IsTechUnlocked("t_biosphere_closed")) foodBase *= 1.35f;
        if (Trait == CaptainTrait.Botanist) foodBase += 1.8f;

        float foodProd = (Resources[ResourceType.Water].Amount > 0f || waterProd >= waterCons) ? farmPower * foodBase : 0f;
        float foodCons = Math.Max(2f, Pawns.Count * 0.075f) * ConsumptionMult;
        if (IsTechUnlocked("t_nutri_ration")) foodCons *= 0.75f;
        rates[ResourceType.Food].Production = foodProd;
        rates[ResourceType.Food].Consumption = foodCons;

        float scavPower = ComputeWeightedRoomOutput(CrewRole.Scavenging, ModuleType.Catcher, out _);
        float scrapBase = 3f + (IsTechUnlocked("t_scavenge_2") ? 2f : 0f) + (IsTechUnlocked("t_scavenge_3") ? 2f : 0f);
        if (IsTechUnlocked("t_scavenge_4")) scrapBase *= 2f;
        float minBase = 1f + (IsTechUnlocked("t_scavenge_1") ? 1f : 0f) + (IsTechUnlocked("t_scavenge_3") ? 2f : 0f);

        float refCycles = active.Where(r => r.Type == ModuleType.Refinery && r.IsPowered).Sum(r => Math.Max(1, r.Level));
        rates[ResourceType.Scrap].Production = scavPower * scrapBase;
        rates[ResourceType.Scrap].Consumption = refCycles * 2f;
        rates[ResourceType.Minerals].Production = scavPower * minBase + refCycles * (IsTechUnlocked("t_refinery_2") ? 2f : 1f);

        int medInterval = IsTechUnlocked("t_medbay_2") ? 5 : 10;
        if (HasActiveModule(ModuleType.Laboratory))
            rates[ResourceType.Medkit].Production = 1f / medInterval;

        LastHourlyRates = rates;
    }

    private void RollActionHazards(List<PawnData> workers, ShipRoom? room, CrewRole role, float baseRisk, string actionTr, string actionEn, bool isExpedition = false)
    {
        if (workers.Count == 0 || GameOver || GameWon) return;

        // Easy Grace Period protects completely from early work accidents; Normal/Hard reduce risk & block fatalities during Grace
        if (GraceHoursRemaining > 0 && Difficulty == DifficultyLevel.Easy) return;

        float techRiskMult = 1.0f;
        if (IsTechUnlocked("t_crew_morale")) techRiskMult *= 0.88f;
        if (IsTechUnlocked("t_safety_harness") && role is CrewRole.Building or CrewRole.Repair or CrewRole.Scavenging) techRiskMult *= 0.70f;
        if (IsTechUnlocked("t_eva_suits") && (isExpedition || role is CrewRole.Scavenging or CrewRole.Building or CrewRole.Security)) techRiskMult *= 0.75f;
        if (IsTechUnlocked("t_shuttle_armor") && isExpedition) techRiskMult *= 0.60f;
        if (GraceHoursRemaining > 0) techRiskMult *= 0.50f;

        float wearFactor = (room != null && room.Durability < 60f)
            ? 1.0f + (60f - room.Durability) * 0.025f
            : 1.0f;

        bool pawnsRemoved = false;
        var snapshot = workers.ToList();
        foreach (var pawn in snapshot)
        {
            if (pawn.IsInjured || !Pawns.Contains(pawn)) continue;

            float chance = Mathf.Min(0.35f, baseRisk * AccidentRiskMult * techRiskMult * wearFactor * pawn.GetSafetyFactor(role));
            if (_rng.NextDouble() >= chance) continue;

            Stats.WorkAccidents++;
            string roomId = room?.Id ?? "bridge_core";
            string statTag = role is CrewRole.Security or CrewRole.Expedition
                ? $" [STR:{pawn.Str}/DEX:{pawn.Dex}]"
                : ModuleCatalog.Roles[role].PrimaryStat == StatKind.None
                    ? ""
                    : $" [{TimeFormatter.StatLabel(ModuleCatalog.Roles[role].PrimaryStat)}:{pawn.GetStat(ModuleCatalog.Roles[role].PrimaryStat)}]";

            float fatalChance = GraceHoursRemaining > 0
                ? 0f
                : FatalRiskShare
                  * techRiskMult
                  * (room != null && room.Durability < 30f ? 1.75f : 1.0f)
                  * (pawn.Trait == PawnTrait.Fragile ? 1.35f : 1.0f);

            if (_rng.NextDouble() < fatalChance)
            {
                KillPawn(pawn, Bi(
                    $"☠ ÖLÜMCÜL KAZA: {pawn.Name}{statTag} {actionTr} hayatını kaybetti!",
                    $"☠ FATAL ACCIDENT: {pawn.Name}{statTag} perished while {actionEn}!"
                ), roomId);
                pawnsRemoved = true;
                TriggerAlertAutoPause("Mürettebat Kaybı", "Crew Fatality");
            }
            else
            {
                double sevRoll = _rng.NextDouble();
                CrewHealthStatus newHealth = sevRoll < 0.62
                    ? CrewHealthStatus.LightInjury
                    : sevRoll < 0.90
                        ? CrewHealthStatus.ModerateInjury
                        : CrewHealthStatus.SevereInjury;

                pawn.Health = newHealth;
                if (pawn.Role != CrewRole.Expedition)
                {
                    pawn.Role = CrewRole.Idle;
                    pawn.TargetRoomId = null;
                }

                string sevTr = newHealth switch
                {
                    CrewHealthStatus.SevereInjury => "AĞIR YARALANDI",
                    CrewHealthStatus.ModerateInjury => "orta derecede yaralandı",
                    _ => "hafif yaralandı"
                };
                string sevEn = newHealth switch
                {
                    CrewHealthStatus.SevereInjury => "SEVERELY INJURED",
                    CrewHealthStatus.ModerateInjury => "moderately injured",
                    _ => "lightly injured"
                };

                EventQuickAction? quickHeal = newHealth == CrewHealthStatus.SevereInjury
                    ? new EventQuickAction
                    {
                        Id = $"heal_{pawn.Id}_{HoursPassed}",
                        Label = Bi("Acil İlk Yardım (1 Medkit)", "Emergency Aid (1 Medkit)"),
                        ActionType = "quick_heal",
                        Cost = new() { [ResourceType.Medkit] = 1 }
                    }
                    : null;

                AddLog(Bi(
                    $"İŞ KAZASI: {pawn.Name}{statTag} {actionTr} {sevTr}!",
                    $"WORK ACCIDENT: {pawn.Name}{statTag} {sevEn} while {actionEn}!"
                ), newHealth == CrewHealthStatus.SevereInjury ? EventSeverity.Danger : EventSeverity.Warning, action: quickHeal, roomId: roomId);

                EmitCue(roomId, Bi($"✚ {pawn.Callsign} Yaralı", $"✚ {pawn.Callsign} Injured"),
                    newHealth == CrewHealthStatus.SevereInjury ? Color.FromHtml("#f87171") : Color.FromHtml("#fbbf24"),
                    Color.FromHtml("#f87171"));

                if (newHealth == CrewHealthStatus.SevereInjury)
                {
                    TriggerAlertAutoPause("Ağır Yaralanma", "Severe Injury");
                }
            }
        }

        SyncInjuredSummary();
        if (pawnsRemoved) PawnsRebuilt?.Invoke();
    }

    private void KillPawn(PawnData pawn, string message, string? roomId, bool fromCryoUntreated = false)
    {
        Pawns.Remove(pawn);
        if (fromCryoUntreated && pawn.IsFromCryo) Stats.CryoDeaths++;
        else Stats.CrewDeaths++;

        if (SelectedKind == SelectionKind.Pawn && SelectedId == pawn.Id)
        {
            SelectedKind = SelectionKind.None;
            SelectedId = null;
            FollowPawnId = null;
            SelectionChanged?.Invoke();
        }
        else if (FollowPawnId == pawn.Id)
        {
            FollowPawnId = null;
        }

        Morale = Mathf.Max(0f, Morale - 7f);
        AddLog(message, EventSeverity.Critical, roomId: roomId);
        if (!string.IsNullOrEmpty(roomId))
        {
            EmitCue(roomId, $"☠ {pawn.Callsign}", Color.FromHtml("#f87171"), Color.FromHtml("#ef4444"));
        }
    }

    /// <summary>
    /// Walking/moving across deck gently trains DEX agility XP (called by ColonistPawn).
    /// </summary>
    public void RegisterMovementDexXp(PawnData pawn, float tilesMoved)
    {
        if (pawn.IsInjured || pawn.Level >= PawnData.MaxLevel || tilesMoved <= 0f) return;
        float xp = tilesMoved * 0.14f;
        pawn.Xp += xp;
        pawn.DexWorkXp += tilesMoved * 0.35f;
        TryProcessLevelUps(pawn, StatKind.Dex, pawn.TargetRoomId);
    }

    /// <summary>
    /// Awards RPG XP and tracks STR/DEX/INT work domains.
    /// Combat trains STR + DEX; Brain work (Research/Medic) trains INT; Heavy work trains STR; Agility/Precision/Movement trains DEX.
    /// Each level-up (1→20 = 19 gains) adds +1 to the single highest-worked stat below its archetype cap → 6 start + 19 = 25 total stats!
    /// </summary>
    private void AwardWorkXp(PawnData pawn, CrewRole role, float xpGain, StatKind? overrideStat = null, bool isCombat = false, string? cueRoomId = null)
    {
        if (pawn.IsInjured || pawn.Level >= PawnData.MaxLevel) return;

        StatKind fallback = overrideStat ?? ModuleCatalog.Roles[role].PrimaryStat;
        if (fallback == StatKind.None && !isCombat) return;

        pawn.Xp += xpGain;
        if (isCombat)
        {
            // Combat increases STR or DEX depending on effort & agility
            float strShare = _rng.NextDouble() < 0.55 ? 0.65f : 0.35f;
            pawn.StrWorkXp += xpGain * strShare;
            pawn.DexWorkXp += xpGain * (1f - strShare);
            fallback = strShare >= 0.5f ? StatKind.Str : StatKind.Dex;
        }
        else
        {
            switch (fallback)
            {
                case StatKind.Str:
                    pawn.StrWorkXp += xpGain * 0.85f;
                    pawn.DexWorkXp += xpGain * 0.15f; // Physical hauling also engages agility slightly
                    break;
                case StatKind.Dex:
                    pawn.DexWorkXp += xpGain;
                    break;
                case StatKind.Int:
                    pawn.IntWorkXp += xpGain;
                    break;
            }
        }

        TryProcessLevelUps(pawn, fallback, cueRoomId);
    }

    private void TryProcessLevelUps(PawnData pawn, StatKind fallback, string? cueRoomId)
    {
        while (pawn.Level < PawnData.MaxLevel && pawn.Xp >= pawn.XpToNextLevel)
        {
            pawn.Xp -= pawn.XpToNextLevel;
            pawn.Level++;

            string boostedLabel = "";
            if (pawn.TotalStats < PawnData.MaxTotalStats)
            {
                StatKind chosen = pawn.GetDominantUpcomingStat(fallback);
                switch (chosen)
                {
                    case StatKind.Str: pawn.Str++; boostedLabel = $"STR→{pawn.Str}"; break;
                    case StatKind.Dex: pawn.Dex++; boostedLabel = $"DEX→{pawn.Dex}"; break;
                    case StatKind.Int: pawn.Int++; boostedLabel = $"INT→{pawn.Int}"; break;
                }
            }

            pawn.StrWorkXp = 0f;
            pawn.DexWorkXp = 0f;
            pawn.IntWorkXp = 0f;
            Stats.TotalLevelUps++;

            string milestoneNote = pawn.Level % 5 == 0 ? Bi(" ★ Kıdem +1", " ★ Veteran +1") : "";
            string roomId = cueRoomId ?? pawn.TargetRoomId ?? "bridge_core";
            EmitCue(roomId, $"{pawn.Callsign} Lv.{pawn.Level} ({boostedLabel})", Color.FromHtml("#facc15"), Color.FromHtml("#38bdf8"));
            AddLog(Bi(
                $"SEVİYE ATLADI: {pawn.Name} Sv.{pawn.Level} oldu! (+1 {boostedLabel} • Toplam {pawn.TotalStats}/25){milestoneNote}",
                $"LEVEL UP: {pawn.Name} reached Lv.{pawn.Level}! (+1 {boostedLabel} • Total {pawn.TotalStats}/25){milestoneNote}"
            ), EventSeverity.Info, roomId: roomId);
        }
    }

    public void RunHourlyTick()
    {
        if (GameOver || GameWon) return;

        HoursPassed++;
        if (GraceHoursRemaining > 0) GraceHoursRemaining--;
        bool gridChanged = false;
        bool pawnsChanged = false;

        for (int i = 0; i < Pawns.Count; i++)
        {
            if (Pawns[i].CryoDazeHours > 0) Pawns[i].CryoDazeHours--;
        }

        // 0. Energy Production & Power Priority Grid
        RecalculateCapacities();
        var enabledActive = Rooms.Where(r => r.Status == ModuleStatus.Active && r.PowerEnabled).ToList();
        int mGen = enabledActive.Count(r => r.Type == ModuleType.Generator);
        float energyProd = enabledActive.Where(r => r.Type == ModuleType.Generator).Sum(r => 120f * Math.Max(1, r.Level));
        if (IsTechUnlocked("t_generator_1")) energyProd += mGen * 75f;
        if (IsTechUnlocked("t_generator_mid")) energyProd += mGen * 200f;
        if (IsTechUnlocked("t_generator_2")) energyProd += mGen * 450f;

        float availableBeforeModules = Resources[ResourceType.Energy].Amount + energyProd;
        float modulePowerDraw = ReevaluatePowerGrid(availableBeforeModules);

        // 1. Laboratory Medkit Synthesis
        int medkitInterval = IsTechUnlocked("t_medbay_2") ? 5 : 10;
        var lab = Rooms.FirstOrDefault(r => r.Type == ModuleType.Laboratory && r.Status == ModuleStatus.Active && r.IsPowered);
        if (lab != null && HoursPassed % medkitInterval == 0)
        {
            if (Resources[ResourceType.Medkit].Amount < Resources[ResourceType.Medkit].MaxCapacity)
            {
                Resources[ResourceType.Medkit].Amount += 1;
                AddLog(Bi("Laboratuvar 1 adet İlk Yardım Seti sentezledi.", "Research Lab synthesized +1 Medkit."), EventSeverity.Info, roomId: lab.Id);
                EmitCue(lab.Id, "+1 Medkit", Color.FromHtml("#4ade80"), Color.FromHtml("#c084fc"));
            }
        }

        // 2. Medbay Healing
        var medbay = Rooms.FirstOrDefault(r => r.Type == ModuleType.Medbay && r.Status == ModuleStatus.Active && r.IsPowered);
        var activeMedics = Pawns.Where(p => p.Role == CrewRole.Medic && !p.IsInjured).ToList();
        int medicsCount = activeMedics.Count;
        if (medbay != null)
        {
            if (medicsCount > 0)
            {
                float healPower = activeMedics.Sum(m => m.GetWorkEfficiency(CrewRole.Medic));
                int healSlots = Math.Max(1, Mathf.FloorToInt(healPower));
                int healed = 0;
                bool autoSurgery = IsTechUnlocked("t_medbay_auto_surgery");

                var patients = Pawns
                    .Where(p => p.IsInjured)
                    .OrderByDescending(p => (int)p.Health)
                    .ToList();

                foreach (var patient in patients)
                {
                    if (healSlots <= 0) break;
                    float cost = patient.Health switch
                    {
                        CrewHealthStatus.SevereInjury => 1f,
                        CrewHealthStatus.ModerateInjury => 0.5f,
                        _ => autoSurgery ? 0f : 0.25f
                    };
                    if (Resources[ResourceType.Medkit].Amount >= cost)
                    {
                        Resources[ResourceType.Medkit].Amount -= cost;
                        patient.Health = CrewHealthStatus.Healthy;
                        Stats.ColonistsHealed++;
                        healed++;
                        healSlots--;
                    }
                }

                if (healed > 0)
                {
                    SyncInjuredSummary();
                    Platform?.UnlockAchievement(AchievementIds.HealColonist);
                    AddLog(Bi($"Revirde {healed} personel tamamen iyileştirildi.", $"Medbay fully treated {healed} crew member(s)."), EventSeverity.Info, roomId: medbay.Id);
                    EmitCue(medbay.Id, Bi($"+{healed} İyileşti", $"+{healed} Healed"), Color.FromHtml("#4ade80"), Color.FromHtml("#4ade80"));
                    foreach (var m in activeMedics) AwardWorkXp(m, CrewRole.Medic, 16f, cueRoomId: medbay.Id);
                    RollActionHazards(activeMedics, medbay, CrewRole.Medic, 0.011f, "revirde acil müdahale yaparken", "treating casualties in Medbay");
                }
                else
                {
                    foreach (var m in activeMedics) AwardWorkXp(m, CrewRole.Medic, 6f, cueRoomId: medbay.Id);
                }
            }
            else if (Injured.Total > 0 && _rng.NextDouble() < 0.16)
            {
                AddLog(Bi("Revir aktif fakat sıhhiyeci atanmamış! Yaralılar bekliyor.", "Medbay online but unstaffed! Injured crew waiting."), EventSeverity.Warning, roomId: medbay.Id);
            }
        }

        // 3. Slow Heal & Injury Worsening
        int slowInterval = IsTechUnlocked("t_medbay_auto_surgery") ? 3 : 5;
        if (HoursPassed % slowInterval == 0 && Pawns.Any(p => p.IsInjured))
        {
            int slowMedics = medbay != null ? Math.Max(medicsCount, Mathf.FloorToInt(activeMedics.Sum(m => m.GetWorkEfficiency(CrewRole.Medic)))) : 0;
            var injuredPawns = Pawns.Where(p => p.IsInjured).OrderByDescending(p => (int)p.Health).ToList();

            int improved = 0, worsened = 0;
            foreach (var p in injuredPawns)
            {
                if (slowMedics > 0)
                {
                    slowMedics--;
                    p.Health = (CrewHealthStatus)((int)p.Health - 1);
                    improved++;
                    if (!p.IsInjured)
                    {
                        Stats.ColonistsHealed++;
                        Platform?.UnlockAchievement(AchievementIds.HealColonist);
                    }
                }
                else
                {
                    if (p.Health == CrewHealthStatus.SevereInjury && GraceHoursRemaining <= 0)
                    {
                        KillPawn(p, Bi(
                            $"☠ TEDAVİ EDİLEMEDİ: {p.Name} ağır yaralarından dolayı hayatını kaybetti!",
                            $"☠ UNTREATED CASUALTY: {p.Name} succumbed to severe injuries!"
                        ), medbay?.Id ?? "cryo_core", fromCryoUntreated: true);
                        pawnsChanged = true;
                        TriggerAlertAutoPause("Yaralı Kaybı", "Casualty Lost");
                    }
                    else if (p.Health < CrewHealthStatus.SevereInjury)
                    {
                        p.Health = (CrewHealthStatus)((int)p.Health + 1);
                        worsened++;
                    }
                }
            }

            SyncInjuredSummary();
            if (improved > 0) AddLog(Bi($"Medkitsiz bakımla {improved} yaralının durumu 1 kademe iyileşti.", $"Field care improved {improved} injured crew by 1 tier."), EventSeverity.Info, roomId: medbay?.Id);
            if (worsened > 0) AddLog(Bi($"Tedavi bekleyen {worsened} yaralının durumu ağırlaştı!", $"{worsened} untreated injured crew worsened!"), EventSeverity.Warning, roomId: medbay?.Id);
        }

        // 4. Random Accidents & Cryo Surges (respects Grace Period!)
        if (GraceHoursRemaining <= 0 && HoursPassed - LastEventHour >= 6 && _rng.NextDouble() < 0.095 * AccidentRiskMult)
        {
            LastEventHour = HoursPassed;
            if (_rng.NextDouble() < 0.22)
            {
                int dmg = _rng.Next(10, 28);
                CryoPodsDurability = Mathf.Max(0f, CryoPodsDurability - dmg);
                EmitCue("cryo_core", Bi($"-%{dmg} Kriyo Hasarı!", $"-{dmg}% Cryo Hit!"), Color.FromHtml("#f87171"), Color.FromHtml("#f87171"));

                if (dmg <= 19)
                {
                    AddLog(Bi($"Kriyo Uyku Salonunda güç dalgalanması (%{dmg} hasar).", $"Cryo Vault thermal surge (-{dmg}% integrity)."), EventSeverity.Warning, roomId: "cryo_core");
                }
                else
                {
                    int dead = (!IsTechUnlocked("t_cryo_2") && _rng.NextDouble() < (Difficulty == DifficultyLevel.Hard ? 0.22 : 0.10)) ? 1 : 0;
                    int inj = Math.Min(Colonists - dead, _rng.Next(1, 3));
                    inj = Math.Max(0, inj);
                    Colonists = Math.Max(0, Colonists - dead - inj);
                    Stats.CryoDeaths += dead;
                    RefillCryoCandidates();

                    if (inj > 0)
                    {
                        var cryoRoomRef = Rooms.FirstOrDefault(r => r.Id == "cryo_core");
                        SpawnNewCrewMembers(inj, cryoRoomRef, CrewHealthStatus.SevereInjury, isFromCryo: true, cryoDazeHours: CryoThawDazeHours);
                        SyncInjuredSummary();
                        pawnsChanged = true;
                    }

                    var action = new EventQuickAction
                    {
                        Id = $"cryo_{HoursPassed}",
                        Label = Bi("Hızlı Tamir (20 Hurda)", "Quick Patch (20 Scrap)"),
                        ActionType = "repair_cryo",
                        Cost = new() { [ResourceType.Scrap] = 20 }
                    };
                    string msgTr = $"KRİYO KAZASI! {inj} kolonist kapsülden ağır yaralı çıkarıldı." + (dead > 0 ? $" {dead} kişi kaybedildi." : "");
                    string msgEn = $"CRYO SURGE! {inj} sleeper(s) pulled out severely injured." + (dead > 0 ? $" {dead} lost." : "");
                    AddLog(Bi(msgTr, msgEn), EventSeverity.Danger, action: action, roomId: "cryo_core");
                    TriggerAlertAutoPause("Kriyo Kazası", "Cryo Vault Surge");
                }
            }
            else
            {
                var targets = Rooms.Where(r => !r.IsCore && r.Status == ModuleStatus.Active && r.Durability > 0 && r.Type != ModuleType.Empty).ToList();
                if (targets.Count > 0)
                {
                    var target = targets[_rng.Next(targets.Count)];
                    bool hasShield = HasActiveModule(ModuleType.Shield);
                    bool quantumShield = hasShield && IsTechUnlocked("t_shields_2");
                    int rawDmg = _rng.Next(12, 28);
                    int dmg = quantumShield ? 0 : (hasShield ? Mathf.RoundToInt(rawDmg * 0.5f) : rawDmg);

                    if (dmg > 0)
                    {
                        target.Durability = Mathf.Max(0f, target.Durability - dmg);
                        string rName = RoomName(target);
                        string shieldNote = hasShield ? Bi(" (Kalkan %50 azalttı)", " (Shield absorbed 50%)") : "";
                        AddLog(Bi(
                            $"SİSTEM UYARISI: {rName} ({target.SlotCode}) arıza/darbe aldı! (-%{dmg}){shieldNote}",
                            $"HULL ALERT: {rName} ({target.SlotCode}) struck! (-{dmg}%){shieldNote}"
                        ), EventSeverity.Danger, roomId: target.Id);
                        EmitCue(target.Id, Bi($"-%{dmg} Hasar!", $"-{dmg}% Hit!"), Color.FromHtml("#f87171"), Color.FromHtml("#fb923c"));
                    }
                    else
                    {
                        var shield = Rooms.FirstOrDefault(r => r.Type == ModuleType.Shield);
                        AddLog(Bi("Meteor darbesi Kuantum Kalkanı tarafından tamamen engellendi!", "Micro-meteor impact 100% absorbed by Quantum Shield!"), EventSeverity.Info, roomId: shield?.Id);
                        if (shield != null) EmitCue(shield.Id, Bi("Kalkan Soğurdu!", "Shield Blocked!"), Color.FromHtml("#818cf8"), Color.FromHtml("#818cf8"));
                    }
                }
            }
        }

        // 4b. Sleeping vs Awake Colonist Moral Dilemma Events
        if (GraceHoursRemaining <= 0 && HoursPassed >= 16 && HoursPassed - LastDilemmaHour >= 26 &&
            Colonists > 15 && !ActiveAnomalies.Any(a => a.Type == AnomalyType.CryoDilemma) && _rng.NextDouble() < 0.08)
        {
            LastDilemmaHour = HoursPassed;
            SpawnCryoDilemma();
        }

        // 5. Space Anomalies
        for (int i = ActiveAnomalies.Count - 1; i >= 0; i--)
        {
            var ano = ActiveAnomalies[i];
            ano.ExpiresIn--;
            if (ano.ExpiresIn <= 0)
            {
                ActiveAnomalies.RemoveAt(i);
                if (ano.Type == AnomalyType.PirateAmbush)
                {
                    ResolvePirateRaid(autoAmbush: true);
                }
                else
                {
                    AddLog(Bi($"Sinyal/Olay süresi doldu: {ano.Name}", $"Signal/Event expired: {ano.Name}"), EventSeverity.Warning);
                }
            }
        }
        double scanChance = IsTechUnlocked("t_long_range_beacon") ? 0.09 : 0.055;
        if (HasActiveModule(ModuleType.Radar) && _rng.NextDouble() < scanChance)
        {
            SpawnRandomAnomaly();
        }

        // 6. Module Degradation & Repair
        var repairWorkers = Pawns.Where(p => p.Role == CrewRole.Repair && !p.IsInjured).ToList();
        float repairBase = (IsTechUnlocked("t_repair_1") ? 8f : 5f) * (Trait == CaptainTrait.ChiefEngineer ? 2f : 1f);
        float availRepair = repairWorkers.Sum(w => w.GetWorkEfficiency(CrewRole.Repair)) * repairBase;
        float scrapMult = IsTechUnlocked("t_repair_1") ? 0.5f : 1f;
        bool performedRepair = false;
        ShipRoom? mostDamagedRepaired = null;

        int farmers = GetRoleCount(CrewRole.Farming);
        int scavengers = GetRoleCount(CrewRole.Scavenging);
        int purifiers = GetRoleCount(CrewRole.Purification);

        foreach (var room in Rooms)
        {
            if (room.IsCore) continue;
            if (room.Status == ModuleStatus.Active)
            {
                bool activelyUsed =
                    (room.Type == ModuleType.Hydroponics && farmers > 0) ||
                    (room.Type == ModuleType.Catcher && scavengers > 0) ||
                    (room.Type == ModuleType.WaterPurifier && purifiers > 0);
                if (activelyUsed || _rng.NextDouble() < 0.08) room.Durability -= 1f;
            }

            if ((room.Status is ModuleStatus.Active or ModuleStatus.Damaged) &&
                room.Durability < 100f && availRepair > 0f && Resources[ResourceType.Scrap].Amount > 0f)
            {
                float missing = 100f - room.Durability;
                float maxScrapRepair = Resources[ResourceType.Scrap].Amount / scrapMult;
                float amt = Mathf.Min(missing, Mathf.Min(availRepair, maxScrapRepair));
                room.Durability += amt;
                availRepair -= amt;
                Resources[ResourceType.Scrap].Amount -= amt * scrapMult;
                performedRepair = true;
                mostDamagedRepaired ??= room;
            }

            room.Durability = Mathf.Clamp(room.Durability, 0f, 100f);
            if (room.Durability <= 0f && room.Status == ModuleStatus.Active)
            {
                room.Status = ModuleStatus.Damaged;
                room.IsPowered = false;
                RebalanceOverallocatedRoles();
                AddLog(Bi($"{RoomName(room)} ({room.SlotCode}) tamamen bozuldu!", $"{RoomName(room)} ({room.SlotCode}) failed completely!"), EventSeverity.Critical, roomId: room.Id);
                EmitCue(room.Id, Bi("BOZULDU!", "FAILED!"), Color.FromHtml("#f87171"), Color.FromHtml("#f87171"));
                TriggerAlertAutoPause("Modül Çöktü", "Module Failed");
            }
            else if (room.Durability > 0f && room.Status == ModuleStatus.Damaged)
            {
                room.Status = ModuleStatus.Active;
                AddLog(Bi($"{RoomName(room)} onarıldı ve tekrar aktif.", $"{RoomName(room)} repaired and back online."), EventSeverity.Info, roomId: room.Id);
                EmitCue(room.Id, Bi("Aktif!", "Online!"), Color.FromHtml("#4ade80"), Color.FromHtml("#4ade80"));
            }
        }

        // Cryo wear & repair
        if (_rng.NextDouble() < (IsTechUnlocked("t_cryo_1") ? 0.03 : 0.09)) CryoPodsDurability -= 1f;
        if (CryoPodsDurability < 100f && availRepair > 0f && Resources[ResourceType.Scrap].Amount > 0f)
        {
            float amt = Mathf.Min(100f - CryoPodsDurability, Mathf.Min(availRepair, Resources[ResourceType.Scrap].Amount / scrapMult));
            CryoPodsDurability += amt;
            Resources[ResourceType.Scrap].Amount -= amt * scrapMult;
            performedRepair = true;
        }
        CryoPodsDurability = Mathf.Clamp(CryoPodsDurability, 0f, 100f);
        var cryoRoom = Rooms.FirstOrDefault(r => r.Id == "cryo_core");
        if (cryoRoom != null) cryoRoom.Durability = CryoPodsDurability;

        if (performedRepair && repairWorkers.Count > 0)
        {
            foreach (var rw in repairWorkers) AwardWorkXp(rw, CrewRole.Repair, 15f, cueRoomId: mostDamagedRepaired?.Id);
            RollActionHazards(repairWorkers, mostDamagedRepaired, CrewRole.Repair, 0.022f, "hasar onarımı yaparken", "repairing damaged systems");
        }

        // 7. Construction / Upgrading / Dismantling
        var builderWorkers = Pawns.Where(p => p.Role == CrewRole.Building && !p.IsInjured).ToList();
        if (builderWorkers.Count > 0)
        {
            var buildTargets = Rooms.Where(r => r.Status is ModuleStatus.UnderConstruction or ModuleStatus.Upgrading or ModuleStatus.Dismantling).ToList();
            if (buildTargets.Count > 0)
            {
                float buildSum = builderWorkers.Sum(w => w.GetWorkEfficiency(CrewRole.Building));
                float powerPerTarget = (buildSum * (Trait == CaptainTrait.ChiefEngineer ? 10f : 6f)) / buildTargets.Count;
                foreach (var room in buildTargets)
                {
                    if (room.Status == ModuleStatus.UnderConstruction)
                    {
                        room.BuildProgress += powerPerTarget;
                        if (room.BuildProgress >= 100f)
                        {
                            room.Status = ModuleStatus.Active;
                            room.BuildProgress = 100f;
                            room.Durability = 100f;
                            room.PowerEnabled = true;
                            Stats.ModulesBuilt++;
                            Platform?.UnlockAchievement(AchievementIds.FirstModule);
                            AddLog(Bi($"{RoomName(room)} inşaatı tamamlandı!", $"{RoomName(room)} construction complete!"), EventSeverity.Info, roomId: room.Id);
                            EmitCue(room.Id, Bi("Tamamlandı!", "Complete!"), Color.FromHtml("#4ade80"), Color.FromHtml("#38bdf8"));
                        }
                    }
                    else if (room.Status == ModuleStatus.Upgrading)
                    {
                        room.BuildProgress += powerPerTarget;
                        if (room.BuildProgress >= 100f)
                        {
                            room.Level++;
                            room.Status = ModuleStatus.Active;
                            room.BuildProgress = 100f;
                            room.Durability = 100f;
                            Stats.ModulesUpgraded++;
                            Platform?.UnlockAchievement(AchievementIds.FirstUpgrade);
                            AddLog(Bi($"{RoomName(room)} Seviye {room.Level}'e yükseltildi!", $"{RoomName(room)} upgraded to Lv.{room.Level}!"), EventSeverity.Info, roomId: room.Id);
                            EmitCue(room.Id, $"Lv.{room.Level}!", Color.FromHtml("#38bdf8"), Color.FromHtml("#38bdf8"));
                        }
                    }
                    else if (room.Status == ModuleStatus.Dismantling)
                    {
                        room.BuildProgress += powerPerTarget * 2f;
                        if (room.BuildProgress >= 100f)
                        {
                            string oldName = RoomName(room);
                            float scrapGain = IsTechUnlocked("t_scrap_recycle") ? 75f : 40f;
                            Resources[ResourceType.Scrap].Amount += scrapGain;
                            room.Type = ModuleType.Empty;
                            room.Name = $"Boş Alan ({room.SlotCode})";
                            room.Status = ModuleStatus.Offline;
                            room.BuildProgress = 0f;
                            room.Durability = 0f;
                            room.Level = 1;
                            room.PowerEnabled = true;
                            AddLog(Bi($"{oldName} söküldü. +{scrapGain:0} Hurda geri kazanıldı.", $"{oldName} dismantled. +{scrapGain:0} Scrap reclaimed."), EventSeverity.Info, roomId: room.Id);
                            EmitCue(room.Id, Bi($"+{scrapGain:0} Hurda", $"+{scrapGain:0} Scrap"), Color.FromHtml("#cbd5e1"), Color.FromHtml("#fb923c"));
                        }
                    }
                }

                foreach (var bw in builderWorkers) AwardWorkXp(bw, CrewRole.Building, 16f, cueRoomId: buildTargets[0].Id);
                RollActionHazards(builderWorkers, buildTargets[0], CrewRole.Building, 0.025f, "ağır inşaat/söküm çalışmasında", "performing heavy construction");
            }
        }

        // 8. Economy (Aligned cleanly with CalculateHourlyRates + 48 Tech effects)
        RecalculateCapacities();
        float cryoEnergyCons = (Colonists / 15f) * ConsumptionMult;
        if (IsTechUnlocked("t_cryo_efficiency")) cryoEnergyCons *= 0.65f;

        float roleEnergyCons =
            GetRoleCount(CrewRole.Farming) * 5f +
            GetRoleCount(CrewRole.Research) * 18f +
            GetRoleCount(CrewRole.Building) * 10f +
            GetRoleCount(CrewRole.Scavenging) * 10f +
            GetRoleCount(CrewRole.Repair) * 5f +
            GetRoleCount(CrewRole.Purification) * 10f +
            GetRoleCount(CrewRole.Medic) * 5f +
            GetRoleCount(CrewRole.Security) * 5f;

        Resources[ResourceType.Energy].Amount += energyProd - (cryoEnergyCons + roleEnergyCons + modulePowerDraw);

        // Oxygen
        float o2Prod = Rooms.Where(r => r.Type == ModuleType.LifeSupport && r.Status == ModuleStatus.Active && r.IsPowered).Sum(r => 2f * Math.Max(1, r.Level));
        if (IsTechUnlocked("t_algae_bioreactor"))
            o2Prod += Rooms.Count(r => r.Type == ModuleType.Hydroponics && r.Status == ModuleStatus.Active && r.IsPowered) * 0.6f;

        float o2Cons = Math.Max(1f, (Pawns.Count / 30f)) * ConsumptionMult;
        if (IsTechUnlocked("t_o2_scrubber")) o2Cons *= 0.65f;
        Resources[ResourceType.Oxygen].Amount += o2Prod - o2Cons;

        // Water & Food
        float farmPower = ComputeWeightedRoomOutput(CrewRole.Farming, ModuleType.Hydroponics, out int effFarmers);
        float purPower = ComputeWeightedRoomOutput(CrewRole.Purification, ModuleType.WaterPurifier, out int effPurifiers);

        float farmingWater = effFarmers * 1.6f;
        if (IsTechUnlocked("t_hydro_1")) farmingWater *= 0.5f;
        if (Trait == CaptainTrait.Botanist) farmingWater = Mathf.Max(0f, farmingWater - effFarmers * 0.5f);

        float crewWater = Math.Max(1f, Pawns.Count * 0.045f) * ConsumptionMult;
        if (IsTechUnlocked("t_greywater_loop")) crewWater *= 0.70f;
        float waterCons = crewWater + farmingWater;

        float waterProd = purPower * (IsTechUnlocked("t_purifier_1") ? 8f : 5f);
        if (IsTechUnlocked("t_biosphere_closed")) waterProd *= 1.35f;
        Resources[ResourceType.Water].Amount += waterProd - waterCons;

        if (effPurifiers > 0)
        {
            var purRoom = Rooms.FirstOrDefault(r => r.Type == ModuleType.WaterPurifier && r.IsPowered);
            var purList = Pawns.Where(p => p.Role == CrewRole.Purification && !p.IsInjured).Take(effPurifiers).ToList();
            foreach (var w in purList) AwardWorkXp(w, CrewRole.Purification, 14f, cueRoomId: purRoom?.Id);
            RollActionHazards(purList, purRoom, CrewRole.Purification, 0.012f, "su arıtma türbinlerinde", "operating water purifiers");
        }

        float foodProd = 0f;
        if (Resources[ResourceType.Water].Amount > 0f && farmPower > 0f)
        {
            float foodBase = 3f;
            if (IsTechUnlocked("t_hydro_2")) foodBase += 1.5f;
            if (IsTechUnlocked("t_hydro_3")) foodBase *= 2f;
            if (IsTechUnlocked("t_biosphere_closed")) foodBase *= 1.35f;
            if (Trait == CaptainTrait.Botanist) foodBase += 1.8f;
            foodProd = farmPower * foodBase;

            var hydroRoom = Rooms.FirstOrDefault(r => r.Type == ModuleType.Hydroponics && r.IsPowered);
            var farmList = Pawns.Where(p => p.Role == CrewRole.Farming && !p.IsInjured).Take(effFarmers).ToList();
            foreach (var w in farmList) AwardWorkXp(w, CrewRole.Farming, 14f, cueRoomId: hydroRoom?.Id);
            RollActionHazards(farmList, hydroRoom, CrewRole.Farming, 0.010f, "sera bakımında", "tending hydroponics");
        }
        float foodCons = Math.Max(2f, Pawns.Count * 0.075f) * ConsumptionMult;
        if (IsTechUnlocked("t_nutri_ration")) foodCons *= 0.75f;
        Resources[ResourceType.Food].Amount += foodProd - foodCons;

        // Scavenging
        float scavPower = ComputeWeightedRoomOutput(CrewRole.Scavenging, ModuleType.Catcher, out int effScav);
        float scrapBase = 3f + (IsTechUnlocked("t_scavenge_2") ? 2f : 0f) + (IsTechUnlocked("t_scavenge_3") ? 2f : 0f);
        if (IsTechUnlocked("t_scavenge_4")) scrapBase *= 2f;
        float minBase = 1f + (IsTechUnlocked("t_scavenge_1") ? 1f : 0f) + (IsTechUnlocked("t_scavenge_3") ? 2f : 0f);

        Resources[ResourceType.Scrap].Amount += scavPower * scrapBase;
        float minProd = scavPower * minBase;

        if (effScav > 0)
        {
            var catchRoom = Rooms.FirstOrDefault(r => r.Type == ModuleType.Catcher && r.IsPowered);
            var scavList = Pawns.Where(p => p.Role == CrewRole.Scavenging && !p.IsInjured).Take(effScav).ToList();
            foreach (var w in scavList) AwardWorkXp(w, CrewRole.Scavenging, 15f, cueRoomId: catchRoom?.Id);
            RollActionHazards(scavList, catchRoom, CrewRole.Scavenging, 0.020f, "enkaz yakalayıcıda çalışırken", "operating the debris catcher");
        }

        // Refinery
        var refineries = Rooms.Where(r => r.Type == ModuleType.Refinery && r.Status == ModuleStatus.Active && r.IsPowered).ToList();
        if (refineries.Count > 0 && Resources[ResourceType.Scrap].Amount >= 2f)
        {
            int maxRef = refineries.Sum(r => Math.Max(1, r.Level));
            int actual = Math.Min(maxRef, (int)(Resources[ResourceType.Scrap].Amount / 2f));
            if (actual > 0)
            {
                Resources[ResourceType.Scrap].Amount -= actual * 2f;
                minProd += actual * (IsTechUnlocked("t_refinery_2") ? 2f : 1f);
            }
        }
        Resources[ResourceType.Minerals].Amount += minProd;

        // Security patrol XP (STR + DEX!) & minor drill hazard
        var secWorkers = Pawns.Where(p => p.Role == CrewRole.Security && !p.IsInjured).ToList();
        if (secWorkers.Count > 0 && HasActiveModule(ModuleType.Armory))
        {
            var armory = Rooms.FirstOrDefault(r => r.Type == ModuleType.Armory && r.IsPowered);
            foreach (var w in secWorkers) AwardWorkXp(w, CrewRole.Security, 9f, isCombat: true, cueRoomId: armory?.Id);
            RollActionHazards(secWorkers, armory, CrewRole.Security, 0.007f, "güvenlik tatbikatında", "on security patrol");
        }

        // 9. Expeditions (combat trains STR/DEX, rescue trains DEX, scavenge trains STR)
        for (int i = ActiveExpeditions.Count - 1; i >= 0; i--)
        {
            var exp = ActiveExpeditions[i];
            exp.RemainingTime--;
            if (exp.RemainingTime <= 0)
            {
                var team = ResolveExpeditionTeam(exp);
                bool combatExp = exp.Type == ExpeditionType.Combat;
                StatKind expStat = exp.Type == ExpeditionType.Rescue ? StatKind.Dex : StatKind.Str;
                float avgEff = team.Count > 0 ? team.Average(p => p.GetWorkEfficiency(CrewRole.Expedition)) : 1f;

                int diffMult = exp.Difficulty switch
                {
                    ExpeditionDifficulty.Low => 1,
                    ExpeditionDifficulty.Medium => 2,
                    _ => 4
                };
                float crewMult = Mathf.Max(1f, team.Count / 2f) * Mathf.Clamp(avgEff, 0.85f, 2.0f);

                foreach (var p in team) AwardWorkXp(p, CrewRole.Expedition, 20f * diffMult, overrideStat: expStat, isCombat: combatExp);

                float expHazard = exp.Type switch
                {
                    ExpeditionType.Combat => 0.13f * diffMult,
                    ExpeditionType.Scavenge => 0.065f * diffMult,
                    _ => 0.045f * diffMult
                };
                RollActionHazards(team, Rooms.FirstOrDefault(r => r.Type == ModuleType.ShuttleBay), CrewRole.Expedition, expHazard,
                    $"dış keşif görevinde ({exp.Name})", $"on expedition ({exp.Name})", isExpedition: true);

                foreach (var p in team)
                {
                    if (Pawns.Contains(p))
                    {
                        p.Role = CrewRole.Idle;
                        p.TargetRoomId = null;
                    }
                }

                Stats.ExpeditionsCompleted++;
                Platform?.UnlockAchievement(AchievementIds.FirstExpedition);

                if (exp.Type == ExpeditionType.Scavenge)
                {
                    int reward = Mathf.RoundToInt(55 * diffMult * crewMult);
                    Resources[ResourceType.Scrap].Amount += reward;
                    AddLog(Bi($"Keşif Ekibi Döndü ({exp.Name}): +{reward} Hurda toplandı.", $"Away Team Returned ({exp.Name}): +{reward} Scrap."), EventSeverity.Info);
                }
                else if (exp.Type == ExpeditionType.Rescue)
                {
                    int rescued = Math.Min(300 - CrewTotal, 2 * diffMult);
                    if (rescued > 0)
                    {
                        SpawnNewCrewMembers(rescued, Rooms.FirstOrDefault(r => r.Type == ModuleType.ShuttleBay), CrewHealthStatus.Healthy);
                        pawnsChanged = true;
                    }
                    AddLog(Bi($"Keşif Ekibi Döndü ({exp.Name}): {rescued} kişi kurtarılarak mürettebata katıldı!", $"Away Team Returned ({exp.Name}): {rescued} survivors joined the crew!"), EventSeverity.Info);
                }
                else
                {
                    int rScrap = Mathf.RoundToInt(35 * diffMult * crewMult);
                    int rEnergy = Mathf.RoundToInt(110 * diffMult * crewMult);
                    Resources[ResourceType.Scrap].Amount += rScrap;
                    Resources[ResourceType.Energy].Amount += rEnergy;
                    AddLog(Bi($"Keşif Ekibi Döndü ({exp.Name}): +{rScrap} Hurda, +{rEnergy} Enerji.", $"Combat Team Returned ({exp.Name}): +{rScrap} Scrap, +{rEnergy} Energy."), EventSeverity.Info);
                }
                ActiveExpeditions.RemoveAt(i);
            }
        }

        // 10. Research Progress (INT-scaled)
        var researchers = Pawns.Where(p => p.Role == CrewRole.Research && !p.IsInjured).ToList();
        if (lab != null && researchers.Count > 0 && Resources[ResourceType.Energy].Amount > 0f)
        {
            var activeTech = Technologies.FirstOrDefault(t => t.IsResearching && !t.Unlocked);
            if (activeTech != null)
            {
                float researchPower = researchers.Sum(r => r.GetWorkEfficiency(CrewRole.Research));
                activeTech.Progress += researchPower;
                foreach (var w in researchers) AwardWorkXp(w, CrewRole.Research, 16f, cueRoomId: lab.Id);
                RollActionHazards(researchers, lab, CrewRole.Research, 0.011f, "laboratuvar deneyinde", "conducting Lab experiments");

                if (activeTech.Progress >= activeTech.MaxProgress)
                {
                    if (CompleteResearch(activeTech)) gridChanged = true;
                }
            }
        }

        // 11. Warp Drive (New Earth Mode + t_long_range_beacon +35% speed)
        if (Mode == GameMode.NewEarth && !GameOver && !GameWon)
        {
            var warps = Rooms.Where(r => r.Type == ModuleType.WarpDrive && r.Status == ModuleStatus.Active && r.PowerEnabled).ToList();
            if (warps.Count > 0)
            {
                const float warpCost = 1500f;
                if (Resources[ResourceType.Energy].Amount >= warpCost)
                {
                    Resources[ResourceType.Energy].Amount -= warpCost;
                    float beaconMult = IsTechUnlocked("t_long_range_beacon") ? 1.35f : 1.0f;
                    DistanceToNewEarth = Mathf.Min(100f, DistanceToNewEarth + 1.0f * warps.Count * beaconMult);
                    EmitCue(warps[0].Id, $"Warp %{DistanceToNewEarth:0.0}", Color.FromHtml("#c084fc"), Color.FromHtml("#c084fc"));

                    foreach (int mark in new[] { 25, 50, 75, 90 })
                    {
                        if (DistanceToNewEarth >= mark && !TriggeredMilestones.Contains(mark))
                        {
                            TriggeredMilestones.Add(mark);
                            var (mTitle, mBody) = NarrativeCatalog.GetNewEarthMilestone(mark, LocalizationService.CurrentLanguage);
                            AddLog($"{mTitle} — {mBody}", EventSeverity.Info, roomId: "bridge_core");
                            EmitCue("bridge_core", $"{mark}% New Earth!", Color.FromHtml("#38bdf8"), Color.FromHtml("#a855f7"));
                            TriggerAlertAutoPause($"Yeni Dünya %{mark}", $"New Earth {mark}%");
                        }
                    }

                    if (DistanceToNewEarth >= 100f)
                    {
                        DistanceToNewEarth = 100f;
                        GameWon = true;
                        Platform?.UnlockAchievement(AchievementIds.ReachNewEarth);
                        AddLog(Bi(
                            "YENİ DÜNYA'YA ULAŞILDI! KSG AEGIS-IV yörüngeye oturdu. İNSANLIK KURTULDU!",
                            "NEW EARTH REACHED! UNV AEGIS-IV achieved stable orbit. HUMANITY ENDURES!"
                        ), EventSeverity.Info, roomId: "bridge_core");
                    }
                }
                else
                {
                    AddLog(Bi("Işık Hızı Motoru için yeterli enerji yok! (Gereken: 1500)", "Insufficient Energy for Warp Drive! (Need 1500)"), EventSeverity.Warning, roomId: warps[0].Id);
                }
            }
        }

        ClampResources();

        // 12. Failure & Soft-Lock Conditions
        int prevColonists = Colonists;
        if (Resources[ResourceType.Oxygen].Amount <= 0f)
        {
            int lost = Math.Min(Colonists, _rng.Next(1, 8));
            Colonists = Math.Max(0, Colonists - lost);
            Stats.CryoDeaths += lost;
            RefillCryoCandidates();
            if (Colonists > 0)
                AddLog(Bi($"KRİTİK OKSİJEN! {lost} kriyo kolonisti boğularak öldü (Kalan: {Colonists})", $"CRITICAL OXYGEN! {lost} cryo sleeper(s) lost (Left: {Colonists})"), EventSeverity.Danger);
            if (Colonists <= 0)
            {
                GameOver = true;
                Stats.FailureReasonKey = "oxygen";
            }
        }
        if (!GameOver && Resources[ResourceType.Food].Amount <= 0f)
        {
            GameOver = true;
            Stats.FailureReasonKey = "starvation";
            AddLog(Bi("Gıda stokları tükendi. Mürettebat açlıktan hayatını kaybetti.", "Food reserves hit zero. Starvation claimed the watch."), EventSeverity.Critical);
        }
        if (!GameOver && CryoPodsDurability <= 0f && _rng.NextDouble() < 0.22)
        {
            if (Colonists > 0)
            {
                Colonists--;
                Stats.CryoDeaths++;
                RefillCryoCandidates();
                AddLog(Bi($"Kriyo kapsülleri çöktü! Bir kolonist hayatını kaybetti. (Kalan: {Colonists})", $"Cryo pods failing! One sleeper lost. (Left: {Colonists})"), EventSeverity.Danger, roomId: "cryo_core");
            }
            if (Colonists <= 0)
            {
                GameOver = true;
                Stats.FailureReasonKey = "cryo_collapse";
            }
        }
        var builtRooms = Rooms.Where(r => !r.IsCore && r.Type is not (ModuleType.Empty or ModuleType.Locked)).ToList();
        if (!GameOver && builtRooms.Count > 0 && builtRooms.All(r => r.Status == ModuleStatus.Damaged))
        {
            GameOver = true;
            Stats.FailureReasonKey = "hull_failure";
            AddLog(Bi("Gemideki tüm modüller işlevsiz hale geldi.", "All ship modules suffered total failure."), EventSeverity.Critical);
        }
        bool hasWorkingCatcher = Rooms.Any(r => r.Type == ModuleType.Catcher && r.Status == ModuleStatus.Active);
        bool hasDamagedCatcher = Rooms.Any(r => r.Type == ModuleType.Catcher && r.Status == ModuleStatus.Damaged);
        if (!GameOver && Resources[ResourceType.Scrap].Amount <= 0f && !hasWorkingCatcher && hasDamagedCatcher && ActiveExpeditions.Count == 0)
        {
            GameOver = true;
            Stats.FailureReasonKey = "scrap_lock";
            AddLog(Bi("Hurda tükendi ve tüm yakalayıcılar bozuk — onarım imkansızlaştı.", "Zero Scrap and broken Catchers — hull repair impossible."), EventSeverity.Critical);
        }
        if (!GameOver && Pawns.Count == 0)
        {
            GameOver = true;
            Stats.FailureReasonKey = "crew_wiped";
            AddLog(Bi("Hayatta kalan hiçbir uyanık mürettebat kalmadı!", "All awake watch crew perished on duty!"), EventSeverity.Critical);
        }
        if (!GameOver && Colonists <= 0)
        {
            Colonists = 0;
            GameOver = true;
            if (string.IsNullOrEmpty(Stats.FailureReasonKey)) Stats.FailureReasonKey = "cryo_collapse";
            AddLog(Bi("Kriyo salonunda hayatta kalan kolonist kalmadı.", "No surviving colonists remain in cryo stasis."), EventSeverity.Critical);
        }

        // 13. Morale & Mutiny (65% baseline stability when basic needs are met!)
        float moraleDelta = 0f;
        bool crisisNeeds = Resources[ResourceType.Oxygen].Amount < 50f ||
                           Resources[ResourceType.Food].Amount < 30f ||
                           Resources[ResourceType.Water].Amount < 30f ||
                           Injured.Total > 0;
        if (Colonists < prevColonists) moraleDelta -= (prevColonists - Colonists) * 4f;
        if (foodProd < foodCons && Resources[ResourceType.Food].Amount < foodCons * 10f) moraleDelta -= 2f;
        if (waterProd < waterCons && Resources[ResourceType.Water].Amount < waterCons * 10f) moraleDelta -= 2f;
        if (IsTechUnlocked("t_nutri_ration")) moraleDelta += 0.4f;

        float entPower = ComputeWeightedRoomOutput(CrewRole.Entertainment, ModuleType.RecreationRoom, out int effEnt);
        if (effEnt > 0)
        {
            float entMult = IsTechUnlocked("t_crew_morale") ? 1.35f : 1.0f;
            moraleDelta += entPower * 2.2f * entMult;
            var recRoom = Rooms.FirstOrDefault(r => r.Type == ModuleType.RecreationRoom && r.IsPowered);
            var entList = Pawns.Where(p => p.Role == CrewRole.Entertainment && !p.IsInjured).Take(effEnt).ToList();
            foreach (var w in entList) AwardWorkXp(w, CrewRole.Entertainment, 12f, cueRoomId: recRoom?.Id);
            RollActionHazards(entList, recRoom, CrewRole.Entertainment, 0.005f, "dinlenme salonu etkinliğinde", "running lounge recreation");
        }
        else if (Math.Abs(moraleDelta) < 0.01f)
        {
            // Passive decay stops at 65% when basic ship needs are met!
            if (crisisNeeds || Morale > 65f)
            {
                float decay = Difficulty == DifficultyLevel.Hard ? 0.65f : 0.35f;
                moraleDelta -= decay;
                if (!crisisNeeds && Morale + moraleDelta < 65f) moraleDelta = 65f - Morale;
            }
        }

        Morale = Mathf.Clamp(Morale + moraleDelta, 0f, 100f);
        foreach (var p in Pawns)
        {
            float traitMoodBonus = p.Trait == PawnTrait.Optimist ? 10f : p.Trait == PawnTrait.Claustrophobic ? -8f : 0f;
            p.Mood = Mathf.Clamp(Mathf.Lerp(p.Mood, Morale + traitMoodBonus, 0.25f), 0f, 100f);
        }

        if (Morale <= 30f && !GameOver && !GameWon && _rng.NextDouble() < 0.10 * AccidentRiskMult)
        {
            var sabTargets = Rooms.Where(r => !r.IsCore && r.Status == ModuleStatus.Active && r.Type != ModuleType.Empty).ToList();
            if (sabTargets.Count > 0)
            {
                var target = sabTargets[_rng.Next(sabTargets.Count)];
                target.Durability = Mathf.Max(0f, target.Durability - 45f);
                if (target.Durability <= 0f)
                {
                    target.Status = ModuleStatus.Damaged;
                    RebalanceOverallocatedRoles();
                }
                EmitCue(target.Id, Bi("SABOTAJ!", "SABOTAGE!"), Color.FromHtml("#f87171"), Color.FromHtml("#f87171"));
                AddLog(Bi(
                    $"İSYAN! Düşük moral sebebiyle {RoomName(target)} sabote edildi!",
                    $"MUTINY! Low morale led to sabotage in {RoomName(target)}!"
                ), EventSeverity.Danger, roomId: target.Id);
                TriggerAlertAutoPause("İsyan Sabotajı", "Mutiny Sabotage");
            }
        }

        // 14. Time-based Achievements, Power Re-sync, Rates & Persistence
        if (!GameOver)
        {
            if (HoursPassed >= 24) Platform?.UnlockAchievement(AchievementIds.Survive24H);
            if (HoursPassed >= 72 && Colonists >= 300 && Stats.CrewDeaths == 0) Platform?.UnlockAchievement(AchievementIds.ZeroDeaths72H);
            if (HoursPassed >= 168) Platform?.UnlockAchievement(AchievementIds.Survive168H);
        }

        ReevaluatePowerGrid(Resources[ResourceType.Energy].Amount);
        SyncInjuredSummary();
        CalculateHourlyRates();
        UpdateRichPresence();

        if (gridChanged) RebuildGridInternal();
        if (pawnsChanged) PawnsRebuilt?.Invoke();
        SaveGame();
        StateChanged?.Invoke();
    }

    public List<AlertPill> GetAlerts()
    {
        var list = new List<AlertPill>();

        if (GraceHoursRemaining > 0)
            list.Add(new() { Id = "grace", Text = Bi($"🛡 Güvenli Hazırlık: {GraceHoursRemaining}s", $"🛡 Safe Prep: {GraceHoursRemaining}h"), Severity = EventSeverity.Info });

        if (Resources[ResourceType.Oxygen].Amount < 30f)
            list.Add(new() { Id = "low_o2", Text = Bi($"O₂ KRİTİK (%{Resources[ResourceType.Oxygen].Amount:0})", $"O₂ CRITICAL ({Resources[ResourceType.Oxygen].Amount:0}%)"), Severity = EventSeverity.Critical, FocusRoomId = Rooms.FirstOrDefault(r => r.Type == ModuleType.LifeSupport)?.Id });

        if (Resources[ResourceType.Food].Amount < 30f)
            list.Add(new() { Id = "low_food", Text = Bi($"Gıda Düşük ({Resources[ResourceType.Food].Amount:0})", $"Food Low ({Resources[ResourceType.Food].Amount:0})"), Severity = EventSeverity.Danger, FocusRoomId = Rooms.FirstOrDefault(r => r.Type == ModuleType.Hydroponics)?.Id });

        if (Resources[ResourceType.Water].Amount < 30f)
            list.Add(new() { Id = "low_water", Text = Bi($"Su Düşük ({Resources[ResourceType.Water].Amount:0})", $"Water Low ({Resources[ResourceType.Water].Amount:0})"), Severity = EventSeverity.Danger, FocusRoomId = Rooms.FirstOrDefault(r => r.Type == ModuleType.WaterPurifier)?.Id });

        if (Resources[ResourceType.Energy].Amount < 120f)
            list.Add(new() { Id = "low_energy", Text = Bi($"Enerji Düşük ({Resources[ResourceType.Energy].Amount:0})", $"Energy Low ({Resources[ResourceType.Energy].Amount:0})"), Severity = EventSeverity.Danger, FocusRoomId = Rooms.FirstOrDefault(r => r.Type == ModuleType.Generator)?.Id });

        if (Injured.Total > 0)
        {
            var med = Rooms.FirstOrDefault(r => r.Type == ModuleType.Medbay && r.Status == ModuleStatus.Active);
            list.Add(new()
            {
                Id = "injured_crew",
                Text = Bi($"✚ {Injured.Total} Yaralı" + (med == null ? " (Revir Yok!)" : GetRoleCount(CrewRole.Medic) == 0 ? " (Sıhhiye Yok!)" : ""),
                          $"✚ {Injured.Total} Injured" + (med == null ? " (No Medbay!)" : GetRoleCount(CrewRole.Medic) == 0 ? " (No Medic!)" : "")),
                Severity = Injured.Severe > 0 ? EventSeverity.Critical : EventSeverity.Warning,
                FocusRoomId = med?.Id,
                OpenModal = med == null ? "build" : "crew"
            });
        }

        if (IsAnyBuilding && GetRoleCount(CrewRole.Building) == 0)
            list.Add(new() { Id = "no_builders", Text = Bi("İnşaat Bekliyor (0 İnşaatçı)", "Build Stalled (0 Builders)"), Severity = EventSeverity.Warning, OpenModal = "crew" });

        if (IsAnyResearching && GetRoleCount(CrewRole.Research) == 0)
            list.Add(new() { Id = "no_researchers", Text = Bi("Ar-Ge Bekliyor (0 Bilim İnsanı)", "R&D Stalled (0 Scientists)"), Severity = EventSeverity.Warning, OpenModal = "crew" });

        var unpoweredCrit = Rooms.FirstOrDefault(r => r.Status == ModuleStatus.Active && !r.IsPowered && r.Type is ModuleType.LifeSupport or ModuleType.Medbay or ModuleType.Radar);
        if (unpoweredCrit != null)
            list.Add(new() { Id = "unpowered", Text = Bi($"⚡ Güçsüz: {RoomName(unpoweredCrit)}", $"⚡ No Power: {RoomName(unpoweredCrit)}"), Severity = EventSeverity.Warning, FocusRoomId = unpoweredCrit.Id });

        if (ActiveAnomalies.Any(a => a.Type == AnomalyType.PirateAmbush))
            list.Add(new() { Id = "pirates", Text = Bi("☠ KORSAN PUSUSU!", "☠ PIRATE AMBUSH!"), Severity = EventSeverity.Critical, OpenModal = "radar" });
        else if (ActiveAnomalies.Any(a => a.Type == AnomalyType.CryoDilemma))
            list.Add(new() { Id = "cryo_dilemma", Text = Bi("❄ KRİYO KARARI BEKLİYOR", "❄ CRYO DECISION PENDING"), Severity = EventSeverity.Warning, OpenModal = "radar" });
        else if (ActiveAnomalies.Count > 0)
            list.Add(new() { Id = "anomalies", Text = Bi($"📡 {ActiveAnomalies.Count} Radar Sinyali", $"📡 {ActiveAnomalies.Count} Radar Signal(s)"), Severity = EventSeverity.Info, OpenModal = "radar" });

        if (Morale <= 40f)
            list.Add(new() { Id = "low_morale", Text = Bi($"Moral Düşük (%{Morale:0})", $"Low Morale ({Morale:0}%)"), Severity = EventSeverity.Danger, OpenModal = "crew" });

        return list;
    }

    private List<PawnData> ResolveExpeditionTeam(Expedition exp)
    {
        var team = new List<PawnData>();
        if (exp.PawnIds.Count > 0)
        {
            foreach (var id in exp.PawnIds)
            {
                var p = Pawns.FirstOrDefault(x => x.Id == id);
                if (p != null) team.Add(p);
            }
        }
        if (team.Count == 0)
        {
            team.AddRange(Pawns.Where(p => p.Role == CrewRole.Expedition).Take(exp.CrewCount));
        }
        return team;
    }

    private void UpdateRichPresence()
    {
        if (Platform == null) return;
        string lang = LocalizationService.CurrentLanguage;
        string status = Mode == GameMode.NewEarth
            ? $"{TimeFormatter.FormatHours(HoursPassed, lang)} | {Colonists} Cryo | New Earth {DistanceToNewEarth:0.0}%"
            : $"{TimeFormatter.FormatHours(HoursPassed, lang)} | {Colonists} Cryo | Morale {Morale:0}%";
        Platform.SetRichPresence("status", status);
    }

    private bool CompleteResearch(Technology tech)
    {
        tech.Progress = tech.MaxProgress;
        tech.Unlocked = true;
        tech.IsResearching = false;
        Stats.TechsUnlocked++;
        Platform?.UnlockAchievement(AchievementIds.FirstTech);
        if (tech.Tier >= 5) Platform?.UnlockAchievement(AchievementIds.Tier5Tech);

        string lang = LocalizationService.CurrentLanguage;
        string tName = tech.GetLocalizedName(lang);
        AddLog(Bi($"Araştırma Tamamlandı: {tName}!", $"Research Complete: {tName}!"), EventSeverity.Info);

        var milestone = NarrativeCatalog.GetTechMilestoneLog(tech.Id, lang);
        if (milestone.HasValue)
        {
            AddLog($"{milestone.Value.Title} — {milestone.Value.Body}", EventSeverity.Info, roomId: "bridge_core");
        }

        bool unlockedBay = false;
        if (tech.Id == "t_extra_room_1")
        {
            var slot = Rooms.FirstOrDefault(r => r.Id == "m11_bonus");
            if (slot != null && slot.Status == ModuleStatus.Locked)
            {
                slot.Type = ModuleType.Empty;
                slot.Name = "Boş Alan (G1)";
                slot.Status = ModuleStatus.Offline;
                unlockedBay = true;
                Platform?.UnlockAchievement(AchievementIds.ExpandHull);
                EmitCue(slot.Id, Bi("Bölme Açıldı!", "Bay Unlocked!"), Color.FromHtml("#38bdf8"), Color.FromHtml("#38bdf8"));
                AddLog(Bi("Üst gövde genişletme bölmesi (G1) basınçlandırıldı!", "Dorsal hull bay (G1) pressurized and ready!"), EventSeverity.Info, roomId: slot.Id);
            }
        }
        else if (tech.Id == "t_extra_room_2")
        {
            var slot = Rooms.FirstOrDefault(r => r.Id == "m12_bonus");
            if (slot != null && slot.Status == ModuleStatus.Locked)
            {
                slot.Type = ModuleType.Empty;
                slot.Name = "Boş Alan (G2)";
                slot.Status = ModuleStatus.Offline;
                unlockedBay = true;
                Platform?.UnlockAchievement(AchievementIds.ExpandHull);
                EmitCue(slot.Id, Bi("Bölme Açıldı!", "Bay Unlocked!"), Color.FromHtml("#38bdf8"), Color.FromHtml("#38bdf8"));
                AddLog(Bi("Alt gövde genişletme bölmesi (G2) basınçlandırıldı!", "Ventral hull bay (G2) pressurized and ready!"), EventSeverity.Info, roomId: slot.Id);
            }
        }

        RecalculateCapacities();
        TriggerAlertAutoPause($"Ar-Ge Bitti: {tName}", $"Tech Ready: {tName}");
        return unlockedBay;
    }

    private void SpawnCryoDilemma()
    {
        string id = $"dilemma_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
        bool podLeak = _rng.NextDouble() < 0.55;
        Anomaly a = podLeak
            ? new Anomaly
            {
                Id = id, Type = AnomalyType.CryoDilemma,
                Name = Bi("Kriyo Kapsül Sızıntısı", "Cryo Pod Seal Failure"),
                Description = Bi("Kriyo salonundaki bir kapsülde soğutucu kaçağı tespit edildi. Uyandırmak hafif yaralanmaya yol açabilir; mühürlemek kolonicinin ölümüne mal olur.",
                                 "A coolant leak destabilized one stasis pod. Emergency thaw risks light injury; sealing saves grid power at the cost of the sleeper."),
                ExpiresIn = 8,
                Options = new()
                {
                    new() { Id = "cryo_dilemma_thaw", Label = Bi("Acil Uyandır (Hafif Yaralı)", "Emergency Thaw (Light Injury)"), Cost = new() { [ResourceType.Energy] = 40 }, RewardDesc = Bi("+1 Mürettebat, +6 Moral", "+1 Crew, +6 Morale") },
                    new() { Id = "cryo_dilemma_seal", Label = Bi("Kapsülü Mühürle", "Seal Pod"), RewardDesc = Bi("-1 Kriyo, -10 Moral", "-1 Cryo, -10 Morale") }
                }
            }
            : new Anomaly
            {
                Id = id, Type = AnomalyType.CryoDilemma,
                Name = Bi("Vardiya Rasyon Talebi", "Watch Shift Ration Appeal"),
                Description = Bi("Uzun nöbetler sonrası mürettebat sıcak ek yemek rasyonu talep ediyor.", "Exhausted watch personnel appeal for an extra warm ration issue."),
                ExpiresIn = 8,
                Options = new()
                {
                    new() { Id = "cryo_dilemma_share", Label = Bi("Ek Rasyon Dağıt", "Issue Extra Rations"), Cost = new() { [ResourceType.Food] = 25, [ResourceType.Water] = 15 }, RewardDesc = Bi("+14 Moral", "+14 Morale") },
                    new() { Id = "cryo_dilemma_strict", Label = Bi("Sıkı Disiplini Koru", "Enforce Strict Rations"), RewardDesc = Bi("-6 Moral", "-6 Morale") }
                }
            };

        ActiveAnomalies.Add(a);
        AddLog(Bi($"KOMUTA KARARI: {a.Name} — Radar/Karar ekranından yanıtlayın.", $"COMMAND DILEMMA: {a.Name} — Respond via Radar/Decisions panel."), EventSeverity.Warning, roomId: "cryo_core");
        EmitCue("cryo_core", Bi("❄ Karar Bekliyor", "❄ Decision"), Color.FromHtml("#38bdf8"), Color.FromHtml("#fbbf24"));
        TriggerAlertAutoPause(a.Name, a.Name);
    }

    private void SpawnRandomAnomaly()
    {
        var pool = new List<AnomalyType>
        {
            AnomalyType.DerelictShip,
            AnomalyType.AsteroidCluster,
            AnomalyType.AlienSignal,
            AnomalyType.DistressBeacon,
            AnomalyType.StrandedShip,
            AnomalyType.PirateAmbush
        };
        if (HasActiveModule(ModuleType.CommsArray)) pool.Add(AnomalyType.TradeShip);

        var chosen = pool[_rng.Next(pool.Count)];
        string id = $"ano_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{_rng.Next(100, 999)}";
        Anomaly a;

        switch (chosen)
        {
            case AnomalyType.DerelictShip:
                a = new()
                {
                    Id = id, Type = chosen,
                    Name = Bi("Terk Edilmiş Gemi", "Drifting Derelict"),
                    Description = Bi("Sürüklenen sessiz bir kargo gemisi tespit edildi.", "A silent drifting freighter detected off port bow."),
                    ExpiresIn = 24,
                    Options = new()
                    {
                        new() { Id = "derelict_scrap", Label = Bi("Gemiyi Parçala", "Strip Hull"), Cost = new() { [ResourceType.Energy] = 100 }, RewardDesc = Bi("+150 Hurda", "+150 Scrap") },
                        new() { Id = "derelict_data", Label = Bi("Veri Bankasını İncele", "Decode Black-Box"), Cost = new() { [ResourceType.Energy] = 200 }, RewardDesc = Bi("Aktif Ar-Ge +5s", "+5h Active R&D") },
                        new() { Id = "ignore", Label = Bi("Yoksay", "Ignore"), RewardDesc = "—" }
                    }
                };
                if (Trait == CaptainTrait.ChiefEngineer)
                {
                    a.Options.Insert(0, new()
                    {
                        Id = "engineer_salvage",
                        Label = Bi("★ [Mühendis] Çekirdeği Sök", "★ [Engineer] Core Salvage"),
                        Cost = new() { [ResourceType.Energy] = 80 },
                        RewardDesc = Bi("+240 Hurda, +40 Maden", "+240 Scrap, +40 Minerals")
                    });
                }
                break;

            case AnomalyType.AsteroidCluster:
                a = new()
                {
                    Id = id, Type = chosen,
                    Name = Bi("Zengin Asteroid Kümesi", "Rich Asteroid Cluster"),
                    Description = Bi("Yüksek mineral ve buz barındıran asteroid kuşağı.", "Dense metallic and water-ice asteroid pocket."),
                    ExpiresIn = 12,
                    Options = new()
                    {
                        new() { Id = "asteroid_mine", Label = Bi("Madeni Çıkar", "Mine Asteroids"), Cost = new() { [ResourceType.Energy] = 280 }, RewardDesc = Bi("+180 Maden, +55 Su", "+180 Min, +55 Water") },
                        new() { Id = "ignore", Label = Bi("Yoksay", "Ignore"), RewardDesc = "—" }
                    }
                };
                if (Trait == CaptainTrait.Botanist)
                {
                    a.Options.Insert(0, new()
                    {
                        Id = "botanist_harvest",
                        Label = Bi("★ [Botanikçi] Biyo-Buz Hasadı", "★ [Botanist] Bio-Ice Harvest"),
                        Cost = new() { [ResourceType.Energy] = 150 },
                        RewardDesc = Bi("+120 Su, +100 Gıda, +80 Maden", "+120 H₂O, +100 Food, +80 Min")
                    });
                }
                break;

            case AnomalyType.AlienSignal:
                a = new()
                {
                    Id = id, Type = chosen,
                    Name = Bi("Kaynağı Belirsiz Sinyal", "Unidentified Signal"),
                    Description = Bi("Şifreli bir derin uzay yayını alındı.", "Encrypted deep-space carrier wave intercepted."),
                    ExpiresIn = 6,
                    Options = new()
                    {
                        new() { Id = "alien_comms", Label = Bi("İletişim Kurmayı Dene", "Attempt Handshake"), Cost = new() { [ResourceType.Energy] = 50 }, RewardDesc = Bi("? Bilinmiyor", "? Unknown") },
                        new() { Id = "ignore", Label = Bi("Sinyali Engelle", "Block Signal"), RewardDesc = Bi("Güvenli", "Safe") }
                    }
                };
                break;

            case AnomalyType.DistressBeacon:
                a = new()
                {
                    Id = id, Type = chosen,
                    Name = Bi("Acil Yardım Çağrısı", "Distress Escape Pod"),
                    Description = Bi("Yakınlardan zayıf bir kaçış kapsülü sinyali geliyor!", "Faint beacon from a drifting escape pod!"),
                    ExpiresIn = 8,
                    Options = new()
                    {
                        new() { Id = "distress_rescue", Label = Bi("Kurtarma Ekibi Gönder", "Recover Pod"), Cost = new() { [ResourceType.Energy] = 450, [ResourceType.Food] = 80 }, RewardDesc = Bi("+1 Mürettebat", "+1 Crew") },
                        new() { Id = "ignore", Label = Bi("Yoksay", "Ignore"), RewardDesc = Bi("Kapsülü bırak", "Abandon") }
                    }
                };
                break;

            case AnomalyType.StrandedShip:
                int r = _rng.Next(1, 5);
                a = new()
                {
                    Id = id, Type = chosen,
                    Name = Bi("Yardım İsteyen Gemi", "Stranded Civilian Hull"),
                    Description = Bi("Motoru durmuş sivil gemi enerji desteği istiyor.", "Disabled civilian vessel requesting emergency power."),
                    ExpiresIn = 12,
                    Options = new()
                    {
                        new() { Id = "help_stranded", Label = Bi("Enerji Aktar", "Transfer Power"), Cost = new() { [ResourceType.Energy] = r * 50 }, RewardDesc = $"+{r * 25} Min, +{r * 10} Scrap", MetaMineralReward = r * 25, MetaScrapReward = r * 10 },
                        new() { Id = "ignore", Label = Bi("Yoksay", "Ignore"), RewardDesc = "—" }
                    }
                };
                break;

            case AnomalyType.PirateAmbush:
                a = new()
                {
                    Id = id, Type = chosen,
                    Name = Bi("Korsan Pususu", "Pirate Raider Ambush"),
                    Description = Bi("Silahlı korsan korvetleri kilitlendi! Süre dolarsa gemiye sızacaklar!", "Armed raiders closing fast! Ignoring triggers a hull raid!"),
                    ExpiresIn = 5,
                    Options = new()
                    {
                        new() { Id = "fight_pirates", Label = Bi("Karşı Saldırı Yap", "Engage Raiders"), Cost = new() { [ResourceType.Energy] = 260 }, RewardDesc = Bi("Ganimet / Çatışma (STR+DEX)", "Loot / Combat (STR+DEX)") },
                        new() { Id = "pay_pirates", Label = Bi("Fidye Öde", "Pay Ransom"), Cost = new() { [ResourceType.Scrap] = 90 }, RewardDesc = Bi("Güvenli Ayrılış", "Safe Exit") }
                    }
                };
                if (Trait == CaptainTrait.PirateVeteran)
                {
                    a.Options.Insert(0, new()
                    {
                        Id = "pirate_parley",
                        Label = Bi("★ [Eski Korsan] Sancak Pazarlığı", "★ [Raider] Syndicate Parley"),
                        Cost = new() { [ResourceType.Energy] = 50 },
                        RewardDesc = Bi("Güvenli +60 Hurda", "Safe +60 Scrap")
                    });
                }
                break;

            default:
                a = new()
                {
                    Id = id, Type = AnomalyType.TradeShip,
                    Name = Bi("Gezici Tüccar", "Roaming Merchant"),
                    Description = Bi("Bağımsız bir ikmal gemisiyle takas kanalı açıldı.", "Independent supply vessel open for barter."),
                    ExpiresIn = 12,
                    Options = new()
                    {
                        new() { Id = "trade_food", Label = Bi("100 Hurda → 200 Yiyecek", "100 Scrap → 200 Food"), Cost = new() { [ResourceType.Scrap] = 100 }, RewardDesc = Bi("+200 Yiyecek", "+200 Food") },
                        new() { Id = "trade_medkit", Label = Bi("200 Maden → 5 Medkit", "200 Min → 5 Medkit"), Cost = new() { [ResourceType.Minerals] = 200 }, RewardDesc = "+5 Medkit" },
                        new() { Id = "trade_scrap", Label = Bi("500 Enerji → 150 Hurda", "500 Energy → 150 Scrap"), Cost = new() { [ResourceType.Energy] = 500 }, RewardDesc = Bi("+150 Hurda", "+150 Scrap") },
                        new() { Id = "ignore", Label = Bi("İletişimi Kopar", "Close Channel"), RewardDesc = "—" }
                    }
                };
                break;
        }

        ActiveAnomalies.Add(a);
        var radar = Rooms.FirstOrDefault(rm => rm.Type == ModuleType.Radar);
        AddLog(Bi($"RADAR UYARISI: Yeni anomali tespit edildi! ({a.Name})", $"RADAR ALERT: New anomaly detected! ({a.Name})"), EventSeverity.Warning, roomId: radar?.Id);
        if (radar != null) EmitCue(radar.Id, Bi("Sinyal Tespit!", "Signal Lock!"), Color.FromHtml("#fbbf24"), Color.FromHtml("#34d399"));
        if (chosen == AnomalyType.PirateAmbush) TriggerAlertAutoPause("Korsan Pususu!", "Pirate Ambush!");
    }

    private List<PawnData> SpawnNewCrewMembers(
        int count,
        ShipRoom? spawnRoom = null,
        CrewHealthStatus health = CrewHealthStatus.Healthy,
        bool isFromCryo = false,
        int cryoDazeHours = 0)
    {
        var created = new List<PawnData>(count);
        Vector2 pos = spawnRoom != null
            ? new Vector2(spawnRoom.Bounds.Position.X + spawnRoom.Bounds.Size.X * 0.5f, spawnRoom.Bounds.Position.Y + spawnRoom.Bounds.Size.Y * 0.5f)
            : new Vector2(23.5f, ShipBlueprint.CorridorYTop + 0.5f);

        for (int i = 0; i < count; i++)
        {
            int idx = Pawns.Count + _rng.Next(0, 17);
            var (name, callsign, skin, hair) = CrewNames.CreateIdentity(idx);
            var (str, dex, intel, arch, trait) = CrewNames.RollInitialStats(_rng, isCryoCivilian: isFromCryo);
            var pawn = new PawnData
            {
                Id = $"pawn_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{Pawns.Count}_{_rng.Next(10, 99)}",
                Name = name,
                Callsign = callsign,
                Role = CrewRole.Idle,
                TilePosition = pos,
                Speed = 2.85f + (idx % 3) * 0.15f,
                SkinColor = skin,
                HairColor = hair,
                Mood = 90f,
                Archetype = arch,
                Level = 1,
                Str = str,
                Dex = dex,
                Int = intel,
                Trait = trait,
                Health = health,
                IsFromCryo = isFromCryo,
                CryoDazeHours = cryoDazeHours
            };
            Pawns.Add(pawn);
            created.Add(pawn);
        }
        PawnsRebuilt?.Invoke();
        return created;
    }

    private void ReturnExpeditionCrew(int count)
    {
        int remaining = count;
        foreach (var p in Pawns)
        {
            if (p.Role == CrewRole.Expedition && remaining > 0)
            {
                p.Role = CrewRole.Idle;
                p.TargetRoomId = null;
                remaining--;
            }
        }
    }

    private void RecalculateCapacities()
    {
        float batteryBase = IsTechUnlocked("t_battery_1") ? 2000f : 1000f;
        float cargoBase = IsTechUnlocked("t_cargo_1") ? 1000f : 500f;

        Resources[ResourceType.Oxygen].MaxCapacity = 100f;
        Resources[ResourceType.Energy].MaxCapacity = 1000f;
        Resources[ResourceType.Food].MaxCapacity = 200f;
        Resources[ResourceType.Water].MaxCapacity = 200f;
        Resources[ResourceType.Scrap].MaxCapacity = 100f;
        Resources[ResourceType.Minerals].MaxCapacity = 100f;
        Resources[ResourceType.Medkit].MaxCapacity = 100f;

        foreach (var r in Rooms)
        {
            if (r.Status != ModuleStatus.Active) continue;
            int lvl = Math.Max(1, r.Level);
            switch (r.Type)
            {
                case ModuleType.Battery: Resources[ResourceType.Energy].MaxCapacity += batteryBase * lvl; break;
                case ModuleType.WaterTank: Resources[ResourceType.Water].MaxCapacity += 500f * lvl; break;
                case ModuleType.FoodStorage: Resources[ResourceType.Food].MaxCapacity += 300f * lvl; break;
                case ModuleType.CargoHold:
                    Resources[ResourceType.Scrap].MaxCapacity += cargoBase * lvl;
                    Resources[ResourceType.Minerals].MaxCapacity += cargoBase * lvl;
                    break;
            }
        }
    }

    private void ClampResources()
    {
        foreach (var r in Resources.Values)
        {
            r.Amount = Mathf.Clamp(r.Amount, 0f, r.MaxCapacity);
        }
    }

    private void RebuildGridInternal()
    {
        Grid = ShipBlueprint.BuildGrid(Rooms);
        Pathfinder.RebuildFromGrid(Grid);
        GridRebuilt?.Invoke();
    }

    public void EmitCue(string roomId, string text, Color textColor, Color sparkColor)
    {
        VisualCueEmitted?.Invoke(new VisualCue
        {
            RoomId = roomId,
            Text = text,
            TextColor = textColor,
            SparkColor = sparkColor
        });
    }

    // --- Atomic JSON Persistence (v4: VoyageSeed, GraceHours, Tutorial, CryoCandidates, PawnArchetype, 48 Techs; v1/v2/v3 compatible) ---
    private sealed class SaveBlob
    {
        public int SaveVersion { get; set; } = CurrentSaveVersion;
        public int VoyageSeed { get; set; }
        public int HoursPassed { get; set; }
        public int GraceHoursRemaining { get; set; }
        public bool TutorialSkipped { get; set; }
        public bool HasAutoOptimized { get; set; }
        public bool HasThawedColonist { get; set; }
        public Dictionary<string, float[]> Resources { get; set; } = new();
        public int Colonists { get; set; }
        public int[] Injured { get; set; } = new int[3];
        public float CryoPodsDurability { get; set; }
        public int LastEventHour { get; set; }
        public int LastDilemmaHour { get; set; }
        public int Mode { get; set; }
        public int Trait { get; set; }
        public int Difficulty { get; set; } = (int)DifficultyLevel.Normal;
        public float DistanceToNewEarth { get; set; }
        public float Morale { get; set; }
        public bool GameOver { get; set; }
        public bool GameWon { get; set; }
        public VoyageStats? Stats { get; set; }
        public List<int> Milestones { get; set; } = new();
        public List<CryoCandidate> CryoCandidates { get; set; } = new();
        public List<SavedRoom> Rooms { get; set; } = new();
        public List<SavedPawn> Pawns { get; set; } = new();
        public List<SavedTech> Techs { get; set; } = new();
        public List<SavedExpedition> Expeditions { get; set; } = new();
        public List<SavedAnomaly> Anomalies { get; set; } = new();
        public List<SavedLog> Logs { get; set; } = new();
    }

    private sealed class SavedRoom
    {
        public string Id { get; set; } = string.Empty;
        public int Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Status { get; set; }
        public float Durability { get; set; }
        public float BuildProgress { get; set; }
        public int Level { get; set; }
        public bool? PowerEnabled { get; set; }
    }

    private sealed class SavedPawn
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Callsign { get; set; } = string.Empty;
        public int Role { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Mood { get; set; }
        public int Archetype { get; set; }
        public int Level { get; set; }
        public float Xp { get; set; }
        public int Str { get; set; }
        public int Dex { get; set; }
        public int Int { get; set; }
        public float StrWorkXp { get; set; }
        public float DexWorkXp { get; set; }
        public float IntWorkXp { get; set; }
        public int Trait { get; set; }
        public int Health { get; set; }
        public int CryoDazeHours { get; set; }
        public bool IsFromCryo { get; set; }
    }

    private sealed class SavedTech
    {
        public string Id { get; set; } = string.Empty;
        public bool Unlocked { get; set; }
        public bool IsResearching { get; set; }
        public float Progress { get; set; }
    }

    private sealed class SavedExpedition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int CrewCount { get; set; }
        public List<string> PawnIds { get; set; } = new();
        public int Duration { get; set; }
        public int RemainingTime { get; set; }
        public int Difficulty { get; set; }
        public int Type { get; set; }
    }

    private sealed class SavedAnomalyOption
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public Dictionary<string, float> Cost { get; set; } = new();
        public string RewardDesc { get; set; } = string.Empty;
        public int MetaMineralReward { get; set; }
        public int MetaScrapReward { get; set; }
    }

    private sealed class SavedAnomaly
    {
        public string Id { get; set; } = string.Empty;
        public int Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int ExpiresIn { get; set; }
        public List<SavedAnomalyOption> Options { get; set; } = new();
    }

    private sealed class SavedLogAction
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public Dictionary<string, float> Cost { get; set; } = new();
    }

    private sealed class SavedLog
    {
        public string Id { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public int TimestampHours { get; set; }
        public int Severity { get; set; }
        public string? ImagePath { get; set; }
        public string? RoomId { get; set; }
        public SavedLogAction? Action { get; set; }
    }

    public void SaveGame()
    {
        try
        {
            var blob = new SaveBlob
            {
                SaveVersion = CurrentSaveVersion,
                VoyageSeed = VoyageSeed,
                HoursPassed = HoursPassed,
                GraceHoursRemaining = GraceHoursRemaining,
                TutorialSkipped = TutorialSkipped,
                HasAutoOptimized = HasAutoOptimized,
                HasThawedColonist = HasThawedColonist,
                Colonists = Colonists,
                Injured = new[] { Injured.Light, Injured.Moderate, Injured.Severe },
                CryoPodsDurability = CryoPodsDurability,
                LastEventHour = LastEventHour,
                LastDilemmaHour = LastDilemmaHour,
                Mode = (int)Mode,
                Trait = (int)Trait,
                Difficulty = (int)Difficulty,
                DistanceToNewEarth = DistanceToNewEarth,
                Morale = Morale,
                GameOver = GameOver,
                GameWon = GameWon,
                Stats = Stats,
                Milestones = TriggeredMilestones.ToList(),
                CryoCandidates = CryoCandidates.ToList()
            };

            foreach (var (k, v) in Resources)
                blob.Resources[k.ToString()] = new[] { v.Amount, v.MaxCapacity };

            foreach (var r in Rooms)
                blob.Rooms.Add(new SavedRoom
                {
                    Id = r.Id, Type = (int)r.Type, Name = r.Name, Status = (int)r.Status,
                    Durability = r.Durability, BuildProgress = r.BuildProgress, Level = r.Level, PowerEnabled = r.PowerEnabled
                });

            foreach (var p in Pawns)
                blob.Pawns.Add(new SavedPawn
                {
                    Id = p.Id, Name = p.Name, Callsign = p.Callsign, Role = (int)p.Role,
                    X = p.TilePosition.X, Y = p.TilePosition.Y, Mood = p.Mood,
                    Archetype = (int)p.Archetype, Level = p.Level, Xp = p.Xp, Str = p.Str, Dex = p.Dex, Int = p.Int,
                    StrWorkXp = p.StrWorkXp, DexWorkXp = p.DexWorkXp, IntWorkXp = p.IntWorkXp,
                    Trait = (int)p.Trait, Health = (int)p.Health, CryoDazeHours = p.CryoDazeHours, IsFromCryo = p.IsFromCryo
                });

            foreach (var t in Technologies)
                blob.Techs.Add(new SavedTech { Id = t.Id, Unlocked = t.Unlocked, IsResearching = t.IsResearching, Progress = t.Progress });

            foreach (var exp in ActiveExpeditions)
                blob.Expeditions.Add(new SavedExpedition
                {
                    Id = exp.Id, Name = exp.Name, CrewCount = exp.CrewCount, PawnIds = new(exp.PawnIds),
                    Duration = exp.Duration, RemainingTime = exp.RemainingTime, Difficulty = (int)exp.Difficulty, Type = (int)exp.Type
                });

            foreach (var ano in ActiveAnomalies)
            {
                var sa = new SavedAnomaly { Id = ano.Id, Type = (int)ano.Type, Name = ano.Name, Description = ano.Description, ExpiresIn = ano.ExpiresIn };
                foreach (var opt in ano.Options)
                {
                    var so = new SavedAnomalyOption { Id = opt.Id, Label = opt.Label, RewardDesc = opt.RewardDesc, MetaMineralReward = opt.MetaMineralReward, MetaScrapReward = opt.MetaScrapReward };
                    foreach (var kv in opt.Cost) so.Cost[kv.Key.ToString()] = kv.Value;
                    sa.Options.Add(so);
                }
                blob.Anomalies.Add(sa);
            }

            foreach (var l in Logs.Take(40))
            {
                SavedLogAction? act = null;
                if (l.Action != null)
                {
                    act = new SavedLogAction { Id = l.Action.Id, Label = l.Action.Label, ActionType = l.Action.ActionType };
                    foreach (var kv in l.Action.Cost) act.Cost[kv.Key.ToString()] = kv.Value;
                }
                blob.Logs.Add(new SavedLog { Id = l.Id, Message = l.Message, TimestampHours = l.TimestampHours, Severity = (int)l.Severity, ImagePath = l.ImagePath, RoomId = l.RoomId, Action = act });
            }

            string json = JsonSerializer.Serialize(blob);
            string tmpPath = SaveFilePath + ".tmp";
            using (var file = FileAccess.Open(tmpPath, FileAccess.ModeFlags.Write))
            {
                file?.StoreString(json);
            }

            string absTmp = ProjectSettings.GlobalizePath(tmpPath);
            string absMain = ProjectSettings.GlobalizePath(SaveFilePath);
            string absBak = ProjectSettings.GlobalizePath(BackupSavePath);

            if (FileAccess.FileExists(SaveFilePath))
            {
                DirAccess.CopyAbsolute(absMain, absBak);
            }
            DirAccess.RenameAbsolute(absTmp, absMain);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Kayıt yazılamadı: {ex.Message}");
        }
    }

    public bool TryLoadGame()
    {
        if (TryLoadFromPath(SaveFilePath)) return true;
        if (FileAccess.FileExists(BackupSavePath))
        {
            GD.PushWarning("Ana kayıt okunamadı, yedek (.bak) dosyadan kurtarılıyor...");
            return TryLoadFromPath(BackupSavePath);
        }
        return false;
    }

    private bool TryLoadFromPath(string path)
    {
        if (!FileAccess.FileExists(path)) return false;
        try
        {
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null) return false;
            var blob = JsonSerializer.Deserialize<SaveBlob>(file.GetAsText());
            if (blob == null) return false;

            var diff = Enum.IsDefined(typeof(DifficultyLevel), blob.Difficulty) ? (DifficultyLevel)blob.Difficulty : DifficultyLevel.Normal;
            int loadedSeed = blob.VoyageSeed != 0 ? blob.VoyageSeed : System.Environment.TickCount;
            InitializeFreshState((GameMode)blob.Mode, (CaptainTrait)blob.Trait, diff, loadedSeed);

            HoursPassed = blob.HoursPassed;
            GraceHoursRemaining = blob.SaveVersion >= 4 ? blob.GraceHoursRemaining : 0;
            TutorialSkipped = blob.SaveVersion >= 4 ? blob.TutorialSkipped : true;
            HasAutoOptimized = blob.HasAutoOptimized;
            HasThawedColonist = blob.HasThawedColonist;
            Colonists = blob.Colonists;
            CryoPodsDurability = blob.CryoPodsDurability;
            LastEventHour = blob.LastEventHour;
            LastDilemmaHour = blob.LastDilemmaHour;
            DistanceToNewEarth = blob.DistanceToNewEarth;
            Morale = blob.Morale;
            GameOver = blob.GameOver;
            GameWon = blob.GameWon;
            Stats = blob.Stats ?? new VoyageStats();
            TriggeredMilestones = new HashSet<int>(blob.Milestones);

            if (blob.CryoCandidates != null && blob.CryoCandidates.Count > 0)
            {
                CryoCandidates = blob.CryoCandidates;
            }
            RefillCryoCandidates();

            foreach (var (k, v) in blob.Resources)
            {
                if (Enum.TryParse<ResourceType>(k, out var rt) && v.Length == 2)
                {
                    Resources[rt] = new ResourceState(v[0], v[1]);
                }
            }

            foreach (var sr in blob.Rooms)
            {
                var room = Rooms.FirstOrDefault(r => r.Id == sr.Id);
                if (room != null)
                {
                    room.Type = (ModuleType)sr.Type;
                    room.Name = sr.Name;
                    room.Status = (ModuleStatus)sr.Status;
                    room.Durability = sr.Durability;
                    room.BuildProgress = sr.BuildProgress;
                    room.Level = Math.Max(1, sr.Level);
                    room.PowerEnabled = sr.PowerEnabled ?? true;
                }
            }

            if (blob.Pawns.Count > 0)
            {
                Pawns.Clear();
                for (int i = 0; i < blob.Pawns.Count; i++)
                {
                    var sp = blob.Pawns[i];
                    var (_, _, skin, hair) = CrewNames.CreateIdentity(i);
                    bool legacyStats = sp.Str <= 0 || sp.Dex <= 0 || sp.Int <= 0;
                    var (rStr, rDex, rInt, rArch, rTrait) = legacyStats
                        ? CrewNames.RollInitialStats(_rng, sp.IsFromCryo)
                        : (sp.Str, sp.Dex, sp.Int,
                           blob.SaveVersion >= 4 && Enum.IsDefined(typeof(PawnArchetype), sp.Archetype)
                               ? (PawnArchetype)sp.Archetype
                               : InferArchetype(sp.Str, sp.Dex, sp.Int, sp.IsFromCryo),
                           (PawnTrait)sp.Trait);

                    int lvl = Math.Clamp(sp.Level <= 0 ? 1 : sp.Level, 1, PawnData.MaxLevel);
                    var pawn = new PawnData
                    {
                        Id = sp.Id,
                        Name = sp.Name,
                        Callsign = sp.Callsign,
                        Role = (CrewRole)sp.Role,
                        TilePosition = new Vector2(sp.X, sp.Y),
                        Speed = 2.8f + (i % 4) * 0.2f,
                        SkinColor = skin,
                        HairColor = hair,
                        Mood = sp.Mood,
                        Archetype = rArch,
                        Level = lvl,
                        Xp = sp.Xp,
                        Str = Math.Max(1, rStr),
                        Dex = Math.Max(1, rDex),
                        Int = Math.Max(1, rInt),
                        StrWorkXp = sp.StrWorkXp,
                        DexWorkXp = sp.DexWorkXp,
                        IntWorkXp = sp.IntWorkXp,
                        Trait = rTrait,
                        Health = Enum.IsDefined(typeof(CrewHealthStatus), sp.Health) ? (CrewHealthStatus)sp.Health : CrewHealthStatus.Healthy,
                        CryoDazeHours = sp.CryoDazeHours,
                        IsFromCryo = sp.IsFromCryo
                    };

                    // Normalize any legacy v1-v3 pawns cleanly to new archetype caps and 25-stat total ceiling
                    NormalizeLoadedPawnStats(pawn);
                    Pawns.Add(pawn);
                }
            }

            if (blob.SaveVersion < 3 && blob.Injured.Length == 3 && !Pawns.Any(p => p.IsInjured))
            {
                var cryoRef = Rooms.FirstOrDefault(r => r.Id == "cryo_core");
                if (blob.Injured[0] > 0) SpawnNewCrewMembers(blob.Injured[0], cryoRef, CrewHealthStatus.LightInjury, isFromCryo: true);
                if (blob.Injured[1] > 0) SpawnNewCrewMembers(blob.Injured[1], cryoRef, CrewHealthStatus.ModerateInjury, isFromCryo: true);
                if (blob.Injured[2] > 0) SpawnNewCrewMembers(blob.Injured[2], cryoRef, CrewHealthStatus.SevereInjury, isFromCryo: true);
            }

            // Reset tech states cleanly before applying saved ones so new v4 starter techs don't overwrite loaded save state
            foreach (var t in Technologies)
            {
                t.Unlocked = false;
                t.IsResearching = false;
                t.Progress = 0f;
            }
            foreach (var st in blob.Techs)
            {
                var tech = Technologies.FirstOrDefault(t => t.Id == st.Id);
                if (tech != null)
                {
                    tech.Unlocked = st.Unlocked;
                    tech.IsResearching = st.IsResearching;
                    tech.Progress = st.Progress;
                }
            }

            ActiveExpeditions.Clear();
            foreach (var se in blob.Expeditions)
            {
                ActiveExpeditions.Add(new Expedition
                {
                    Id = se.Id,
                    Name = se.Name,
                    CrewCount = se.CrewCount,
                    PawnIds = se.PawnIds ?? new(),
                    Duration = se.Duration,
                    RemainingTime = se.RemainingTime,
                    Difficulty = (ExpeditionDifficulty)se.Difficulty,
                    Type = (ExpeditionType)se.Type
                });
            }

            int expectedExpCrew = ActiveExpeditions.Sum(e => e.CrewCount);
            int actualExpCrew = GetRoleCount(CrewRole.Expedition);
            if (actualExpCrew > expectedExpCrew)
            {
                ReturnExpeditionCrew(actualExpCrew - expectedExpCrew);
            }

            ActiveAnomalies.Clear();
            foreach (var sa in blob.Anomalies)
            {
                var ano = new Anomaly { Id = sa.Id, Type = (AnomalyType)sa.Type, Name = sa.Name, Description = sa.Description, ExpiresIn = sa.ExpiresIn };
                foreach (var so in sa.Options)
                {
                    var opt = new AnomalyOption { Id = so.Id, Label = so.Label, RewardDesc = so.RewardDesc, MetaMineralReward = so.MetaMineralReward, MetaScrapReward = so.MetaScrapReward };
                    foreach (var kv in so.Cost)
                    {
                        if (Enum.TryParse<ResourceType>(kv.Key, out var rt)) opt.Cost[rt] = kv.Value;
                    }
                    ano.Options.Add(opt);
                }
                ActiveAnomalies.Add(ano);
            }

            if (blob.Logs.Count > 0)
            {
                Logs.Clear();
                foreach (var sl in blob.Logs)
                {
                    EventQuickAction? qa = null;
                    if (sl.Action != null)
                    {
                        qa = new EventQuickAction { Id = sl.Action.Id, Label = sl.Action.Label, ActionType = sl.Action.ActionType };
                        foreach (var kv in sl.Action.Cost)
                        {
                            if (Enum.TryParse<ResourceType>(kv.Key, out var rt)) qa.Cost[rt] = kv.Value;
                        }
                    }
                    Logs.Add(new GameEvent
                    {
                        Id = sl.Id,
                        Message = sl.Message,
                        TimestampHours = sl.TimestampHours,
                        Severity = (EventSeverity)sl.Severity,
                        ImagePath = AssetPolicy.UseExternalImages ? sl.ImagePath : null,
                        RoomId = sl.RoomId,
                        Action = qa
                    });
                }
            }

            RecalculateCapacities();
            ClampResources();
            ReevaluatePowerGrid(Resources[ResourceType.Energy].Amount);
            SyncInjuredSummary();
            CalculateHourlyRates();
            RebuildGridInternal();
            PawnsRebuilt?.Invoke();
            StateChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Kayıt okunamadı ({path}): {ex.Message}");
            return false;
        }
    }

    private static PawnArchetype InferArchetype(int str, int dex, int intel, bool isFromCryo)
    {
        if (isFromCryo) return PawnArchetype.CryoCivilian;
        if (str > dex && str > intel) return PawnArchetype.HeavyRig;
        if (dex > str && dex > intel) return PawnArchetype.Technician;
        if (intel > str && intel > dex) return PawnArchetype.Specialist;
        return PawnArchetype.Generalist;
    }

    private static void NormalizeLoadedPawnStats(PawnData p)
    {
        p.Str = Math.Clamp(p.Str, 1, p.GetStatCap(StatKind.Str));
        p.Dex = Math.Clamp(p.Dex, 1, p.GetStatCap(StatKind.Dex));
        p.Int = Math.Clamp(p.Int, 1, p.GetStatCap(StatKind.Int));
        while (p.TotalStats > PawnData.MaxTotalStats)
        {
            if (p.Str >= p.Dex && p.Str >= p.Int && p.Str > 1) p.Str--;
            else if (p.Dex >= p.Int && p.Dex > 1) p.Dex--;
            else if (p.Int > 1) p.Int--;
            else break;
        }
    }
}
