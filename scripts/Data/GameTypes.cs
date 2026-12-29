using System;
using System.Collections.Generic;
using Godot;

namespace SpaceshipSurvival2D.Data;

/// <summary>
/// Central policy toggle holding external raster artwork and audio disabled until legal/license review completes.
/// </summary>
public static class AssetPolicy
{
    public static readonly bool UseExternalImages = false;
    public static readonly bool UseAudio = false;
}

public enum ResourceType
{
    Oxygen,
    Energy,
    Food,
    Water,
    Scrap,
    Minerals,
    Medkit
}

public enum ModuleType
{
    Empty,
    Locked,
    Bridge,
    CryoBay,
    LifeSupport,
    Generator,
    Hydroponics,
    Catcher,
    Battery,
    WaterTank,
    FoodStorage,
    CargoHold,
    WaterPurifier,
    Medbay,
    Radar,
    Shield,
    Refinery,
    Laboratory,
    WarpDrive,
    ShuttleBay,
    RecreationRoom,
    Armory,
    CommsArray
}

public enum ModuleStatus
{
    Active,
    Damaged,
    Offline,
    Locked,
    UnderConstruction,
    Dismantling,
    Upgrading
}

public enum TileKind
{
    Void,
    HullWall,
    InnerWall,
    Window,
    Engine,
    Corridor,
    RoomFloor,
    Door,
    LockedFloor
}

public enum CrewRole
{
    Idle,
    Repair,
    Research,
    Farming,
    Scavenging,
    Building,
    Purification,
    Medic,
    Expedition,
    Entertainment,
    Security
}

public enum StatKind
{
    None,
    Str,
    Dex,
    Int
}

public enum PawnArchetype
{
    Generalist = 0,     // Balanced 2/2/2, caps 10/10/10
    HeavyRig = 1,       // STR focus (3-4 start), caps 14/9/5
    Technician = 2,     // DEX focus (3-4 start), caps 9/14/5
    Specialist = 3,     // INT focus (3-4 start), caps 5/9/14
    CryoCivilian = 4    // Thawed colonist, caps 12/10/8 (flexible)
}

public enum CrewHealthStatus
{
    Healthy = 0,
    LightInjury = 1,
    ModerateInjury = 2,
    SevereInjury = 3
}

public enum PawnTrait
{
    None = 0,
    Optimist = 1,
    Claustrophobic = 2,
    VeteranMiner = 3,
    Tireless = 4,
    Meticulous = 5,
    Fragile = 6
}

public enum PawnActivity
{
    Idle,
    Moving,
    Working,
    Building,
    Repairing,
    Healing,
    Expedition,
    Resting,
    Recovering
}

public enum EventSeverity
{
    Info,
    Warning,
    Danger,
    Critical
}

public enum GameMode
{
    Survival,
    NewEarth
}

public enum DifficultyLevel
{
    Easy = 0,
    Normal = 1,
    Hard = 2
}

public enum CaptainTrait
{
    None,
    PirateVeteran,
    Botanist,
    ChiefEngineer
}

/// <summary>
/// 5 thematic, non-overlapping research branches (48 total technologies).
/// </summary>
public enum TechCategory
{
    LifeCryo = 0,
    BioAgri = 1,
    EngineeringPower = 2,
    ResourceLogistics = 3,
    ScanDefenseEva = 4
}

public enum AnomalyType
{
    DerelictShip,
    AlienSignal,
    AsteroidCluster,
    DistressBeacon,
    StrandedShip,
    PirateAmbush,
    TradeShip,
    CryoDilemma
}

public enum ExpeditionType
{
    Scavenge,
    Rescue,
    Combat
}

public enum ExpeditionDifficulty
{
    Low,
    Medium,
    High
}

public enum OverlayMode
{
    Normal,
    Oxygen,
    Power,
    Durability
}

public enum SelectionKind
{
    None,
    Room,
    Pawn
}

public sealed class ResourceState
{
    public float Amount { get; set; }
    public float MaxCapacity { get; set; }

    public ResourceState() { }

    public ResourceState(float amount, float maxCapacity)
    {
        Amount = amount;
        MaxCapacity = maxCapacity;
    }
}

public sealed class ResourceRateInfo
{
    public float Production { get; set; }
    public float Consumption { get; set; }
    public float Net => Production - Consumption;
}

public sealed class ShipTile
{
    public TileKind Kind { get; set; } = TileKind.Void;
    public string? RoomId { get; set; }
    public float DoorOpen { get; set; }
}

public sealed class ShipRoom
{
    public string Id { get; set; } = string.Empty;
    public string SlotCode { get; set; } = string.Empty;
    public ModuleType Type { get; set; } = ModuleType.Empty;
    public string Name { get; set; } = string.Empty;
    public ModuleStatus Status { get; set; } = ModuleStatus.Offline;
    public float Durability { get; set; }
    public float BuildProgress { get; set; }
    public int Level { get; set; } = 1;
    public bool PowerEnabled { get; set; } = true;
    public bool IsPowered { get; set; } = true;
    public Rect2I Bounds { get; set; }
    public Vector2I DoorTile { get; set; }
    public List<Vector2I> WorkSpots { get; set; } = new();
    public bool IsCore { get; set; }
}

/// <summary>
/// Preview dossier for a frozen colonist waiting in the Cryo Vault so the captain can choose whom to thaw.
/// </summary>
public sealed class CryoCandidate
{
    public string Id { get; set; } = string.Empty;
    public string PodCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Callsign { get; set; } = string.Empty;
    public PawnArchetype Archetype { get; set; } = PawnArchetype.CryoCivilian;
    public int Str { get; set; } = 2;
    public int Dex { get; set; } = 2;
    public int Int { get; set; } = 2;
    public PawnTrait Trait { get; set; } = PawnTrait.None;
    public int ColorSeed { get; set; }
}

public sealed class PawnData
{
    public const int MaxLevel = 20;
    public const int StartingStatBudget = 6; // Avg 2 + 2 + 2 = 6
    public const int MaxTotalStats = 25;     // 6 starting + 19 level-ups = 25 total stats

    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Callsign { get; set; } = string.Empty;
    public CrewRole Role { get; set; } = CrewRole.Idle;
    public Vector2 TilePosition { get; set; }
    public string? TargetRoomId { get; set; }
    public PawnActivity Activity { get; set; } = PawnActivity.Idle;
    public string ActivityLabel { get; set; } = "";
    public float Speed { get; set; } = 3.0f;
    public Color SkinColor { get; set; }
    public Color HairColor { get; set; }
    public float Mood { get; set; } = 95f;

    // --- RPG Level (Max 20) & Multi-Stat Progression (6 Start + 19 Level-Ups = 25 Total) ---
    public PawnArchetype Archetype { get; set; } = PawnArchetype.Generalist;
    public int Level { get; set; } = 1;
    public float Xp { get; set; }
    public int Str { get; set; } = 2;
    public int Dex { get; set; } = 2;
    public int Int { get; set; } = 2;
    public float StrWorkXp { get; set; }
    public float DexWorkXp { get; set; }
    public float IntWorkXp { get; set; }
    public PawnTrait Trait { get; set; } = PawnTrait.None;

    // --- Health & Cryo Awakening ---
    public CrewHealthStatus Health { get; set; } = CrewHealthStatus.Healthy;
    public int CryoDazeHours { get; set; }
    public bool IsFromCryo { get; set; }

    public bool IsInjured => Health != CrewHealthStatus.Healthy;
    public int TotalStats => Str + Dex + Int;
    public int VeteranTier => Level / 5; // 0..4 (milestones at Lv 5, 10, 15, 20)
    public float XpToNextLevel => 95f + (Level - 1) * 55f;

    public int GetStat(StatKind kind) => kind switch
    {
        StatKind.Str => Str,
        StatKind.Dex => Dex,
        StatKind.Int => Int,
        _ => 2
    };

    /// <summary>
    /// Individual stat ceiling per archetype so characters preserve strengths & weaknesses while always reaching 25 total stats cleanly.
    /// </summary>
    public int GetStatCap(StatKind kind) => (Archetype, kind) switch
    {
        (PawnArchetype.HeavyRig, StatKind.Str) => 14,
        (PawnArchetype.HeavyRig, StatKind.Dex) => 9,
        (PawnArchetype.HeavyRig, StatKind.Int) => 5,

        (PawnArchetype.Technician, StatKind.Str) => 9,
        (PawnArchetype.Technician, StatKind.Dex) => 14,
        (PawnArchetype.Technician, StatKind.Int) => 5,

        (PawnArchetype.Specialist, StatKind.Str) => 5,
        (PawnArchetype.Specialist, StatKind.Dex) => 9,
        (PawnArchetype.Specialist, StatKind.Int) => 14,

        (PawnArchetype.CryoCivilian, StatKind.Str) => 12,
        (PawnArchetype.CryoCivilian, StatKind.Dex) => 11,
        (PawnArchetype.CryoCivilian, StatKind.Int) => 11,

        // Generalist: 10 / 10 / 10 (sum 30 >= 25)
        (_, StatKind.Str) => 10,
        (_, StatKind.Dex) => 10,
        (_, StatKind.Int) => 10,
        _ => 10
    };

    /// <summary>
    /// Effective stat for a role (Security & Combat blend STR + DEX!).
    /// </summary>
    public float GetEffectiveRoleStat(CrewRole role)
    {
        if (role is CrewRole.Security or CrewRole.Expedition)
        {
            return Str * 0.6f + Dex * 0.4f;
        }
        StatKind primary = ModuleCatalog.Roles[role].PrimaryStat;
        return primary == StatKind.None ? 2f : GetStat(primary);
    }

    /// <summary>
    /// Balanced work efficiency curve: Stat 1 = 0.92x, Stat 2 = 1.00x, Stat 10 = 1.64x, Stat 14 = 1.96x (+ Veteran tier bonus).
    /// </summary>
    public float GetWorkEfficiency(CrewRole role)
    {
        if (IsInjured) return 0f;

        float effStat = GetEffectiveRoleStat(role);
        float mult = 0.84f + effStat * 0.08f; // 2 -> 1.00x, 14 -> 1.96x
        mult += VeteranTier * 0.04f;          // +4% per 5 levels (max +16% at Lv20)

        if (Mood < 40f) mult *= 0.84f;
        else if (Mood > 85f) mult *= 1.05f;

        if (CryoDazeHours > 0) mult *= 0.78f;

        mult *= Trait switch
        {
            PawnTrait.Tireless => 1.10f,
            PawnTrait.Meticulous => 1.06f,
            PawnTrait.VeteranMiner when role is CrewRole.Scavenging or CrewRole.Building => 1.15f,
            PawnTrait.Claustrophobic when Mood < 60f => 0.90f,
            _ => 1.0f
        };

        return Mathf.Max(0.50f, mult);
    }

    /// <summary>
    /// Higher relevant stat and Veteran tier reduce industrial/combat accident risk.
    /// </summary>
    public float GetSafetyFactor(CrewRole role)
    {
        float effStat = GetEffectiveRoleStat(role);
        float risk = 1.0f / (0.84f + effStat * 0.08f); // 2 -> 1.00x, 14 -> 0.51x
        risk *= 1.0f - VeteranTier * 0.05f;            // up to -20% risk at Lv20
        if (CryoDazeHours > 0) risk *= 1.22f;
        if (Trait == PawnTrait.Fragile) risk *= 1.32f;
        if (Trait == PawnTrait.Meticulous) risk *= 0.74f;
        return Mathf.Max(0.25f, risk);
    }

    public StatKind GetDominantUpcomingStat(StatKind fallback)
    {
        var choices = new (StatKind Kind, float Work, int Cur, int Cap)[]
        {
            (StatKind.Str, StrWorkXp + (fallback == StatKind.Str ? 0.01f : 0f), Str, GetStatCap(StatKind.Str)),
            (StatKind.Dex, DexWorkXp + (fallback == StatKind.Dex ? 0.01f : 0f), Dex, GetStatCap(StatKind.Dex)),
            (StatKind.Int, IntWorkXp + (fallback == StatKind.Int ? 0.01f : 0f), Int, GetStatCap(StatKind.Int))
        };

        StatKind best = StatKind.None;
        float bestWork = -1f;
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i].Cur >= choices[i].Cap) continue;
            if (choices[i].Work > bestWork)
            {
                bestWork = choices[i].Work;
                best = choices[i].Kind;
            }
        }
        return best;
    }
}

public sealed class InjuredState
{
    public int Light { get; set; }
    public int Moderate { get; set; }
    public int Severe { get; set; }
    public int Total => Light + Moderate + Severe;
}

public sealed class VoyageStats
{
    public int ModulesBuilt { get; set; }
    public int ModulesUpgraded { get; set; }
    public int TechsUnlocked { get; set; }
    public int PiratesRepelled { get; set; }
    public int ExpeditionsCompleted { get; set; }
    public int ColonistsHealed { get; set; }
    public int CrewDeaths { get; set; }
    public int CryoDeaths { get; set; }
    public int WorkAccidents { get; set; }
    public int TotalLevelUps { get; set; }
    public string FailureReasonKey { get; set; } = string.Empty;
}

public sealed class EventQuickAction
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty; // "repair_cryo" | "quick_heal"
    public Dictionary<ResourceType, float> Cost { get; set; } = new();
}

public sealed class GameEvent
{
    public string Id { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int TimestampHours { get; set; }
    public EventSeverity Severity { get; set; }
    public string? ImagePath { get; set; }
    public string? RoomId { get; set; }
    public EventQuickAction? Action { get; set; }
}

public sealed class Technology
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public TechCategory Category { get; set; }
    public int Tier { get; set; }
    public List<string> Requires { get; set; } = new();
    public Dictionary<ResourceType, float> Cost { get; set; } = new();
    public bool Unlocked { get; set; }
    public bool IsResearching { get; set; }
    public float Progress { get; set; }
    public float MaxProgress { get; set; }

    public string GetLocalizedName(string lang) => lang == "en" && !string.IsNullOrEmpty(NameEn) ? NameEn : Name;
    public string GetLocalizedDesc(string lang) => lang == "en" && !string.IsNullOrEmpty(DescriptionEn) ? DescriptionEn : Description;
}

public sealed class AnomalyOption
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public Dictionary<ResourceType, float> Cost { get; set; } = new();
    public string RewardDesc { get; set; } = string.Empty;
    public int MetaMineralReward { get; set; }
    public int MetaScrapReward { get; set; }
}

public sealed class Anomaly
{
    public string Id { get; set; } = string.Empty;
    public AnomalyType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int ExpiresIn { get; set; }
    public List<AnomalyOption> Options { get; set; } = new();
}

public sealed class Expedition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CrewCount { get; set; }
    public List<string> PawnIds { get; set; } = new();
    public int Duration { get; set; }
    public int RemainingTime { get; set; }
    public ExpeditionDifficulty Difficulty { get; set; }
    public ExpeditionType Type { get; set; }
}

public sealed class VisualCue
{
    public string RoomId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public Color TextColor { get; set; }
    public Color SparkColor { get; set; }
}

public sealed class AlertPill
{
    public string Id { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public EventSeverity Severity { get; set; }
    public string? FocusRoomId { get; set; }
    public string? OpenModal { get; set; }
}

public static class TimeFormatter
{
    public static string FormatHours(int totalHours, string lang = "tr")
    {
        bool en = lang == "en";
        if (totalHours <= 0) return en ? "0h" : "0 Saat";
        int months = totalHours / 720;
        int rem = totalHours % 720;
        int weeks = rem / 168;
        rem %= 168;
        int days = rem / 24;
        int hours = rem % 24;

        var parts = new List<string>();
        if (months > 0) parts.Add(en ? $"{months}mo" : $"{months} Ay");
        if (weeks > 0) parts.Add(en ? $"{weeks}w" : $"{weeks} Hafta");
        if (days > 0) parts.Add(en ? $"{days}d" : $"{days} Gün");
        if (hours > 0) parts.Add(en ? $"{hours}h" : $"{hours} Saat");
        return parts.Count > 0 ? string.Join(" ", parts) : (en ? "0h" : "0 Saat");
    }

    public static string ResourceLabel(ResourceType type, string lang = "tr")
    {
        bool en = lang == "en";
        return type switch
        {
            ResourceType.Oxygen => en ? "Oxygen" : "Oksijen",
            ResourceType.Energy => en ? "Energy" : "Enerji",
            ResourceType.Food => en ? "Food" : "Yiyecek",
            ResourceType.Water => en ? "Water" : "Su",
            ResourceType.Scrap => en ? "Scrap" : "Hurda",
            ResourceType.Minerals => en ? "Minerals" : "Maden",
            ResourceType.Medkit => en ? "Medkit" : "Medkit",
            _ => type.ToString()
        };
    }

    public static string StatLabel(StatKind stat) => stat switch
    {
        StatKind.Str => "STR",
        StatKind.Dex => "DEX",
        StatKind.Int => "INT",
        _ => "—"
    };

    public static string ArchetypeLabel(PawnArchetype arch, string lang = "tr")
    {
        bool en = lang == "en";
        return arch switch
        {
            PawnArchetype.HeavyRig => en ? "Heavy Rig (STR)" : "Ağır İşçi (STR)",
            PawnArchetype.Technician => en ? "Technician (DEX)" : "Teknisyen (DEX)",
            PawnArchetype.Specialist => en ? "Specialist (INT)" : "Bilim/Tıp (INT)",
            PawnArchetype.CryoCivilian => en ? "Cryo Colonist" : "Kriyo Kolonisti",
            _ => en ? "Watch Crew (Bal.)" : "Nöbetçi (Dengeli)"
        };
    }
}
