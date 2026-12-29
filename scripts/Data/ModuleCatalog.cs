using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceshipSurvival2D.Data;

public sealed class ModuleDefinition
{
    public ModuleType Type { get; init; }
    public string Label { get; init; } = string.Empty;
    public string LabelEn { get; init; } = string.Empty;
    public string ShortLabel { get; init; } = string.Empty;
    public string ShortLabelEn { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string DescriptionEn { get; init; } = string.Empty;
    public bool Buildable { get; init; }
    public float EnergyCost { get; init; } = 200f;
    public float ScrapCost { get; init; } = 50f;
    public float HourlyPowerDraw { get; init; }
    public int PowerPriority { get; init; } = 5; // 1 = highest (never cut first), 6 = lowest
    public string? RequiredTech { get; init; }
    public int MaxLevel { get; init; } = 1;
    public int MaxCount { get; init; } = 99;
    public Color FloorColor { get; init; }
    public Color AccentColor { get; init; }
    public CrewRole? AssociatedRole { get; init; }
    public int WorkersPerLevel { get; init; }
    public Func<int, string> UpgradePerk { get; init; } = _ => "Genel verimlilik artışı";
    public Func<int, string> UpgradePerkEn { get; init; } = _ => "General efficiency boost";

    public string GetLabel(string lang) => lang == "en" && !string.IsNullOrEmpty(LabelEn) ? LabelEn : Label;
    public string GetShortLabel(string lang) => lang == "en" && !string.IsNullOrEmpty(ShortLabelEn) ? ShortLabelEn : ShortLabel;
    public string GetDescription(string lang) => lang == "en" && !string.IsNullOrEmpty(DescriptionEn) ? DescriptionEn : Description;
}

public sealed class RoleDefinition
{
    public CrewRole Role { get; init; }
    public string Label { get; init; } = string.Empty;
    public string LabelEn { get; init; } = string.Empty;
    public string ShortLabel { get; init; } = string.Empty;
    public string ShortLabelEn { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string DescriptionEn { get; init; } = string.Empty;
    public string Stats { get; init; } = string.Empty;
    public string StatsEn { get; init; } = string.Empty;
    public Color UniformColor { get; init; }
    public ModuleType? TargetRoomType { get; init; }
    public StatKind PrimaryStat { get; init; } = StatKind.None;

    public string GetLabel(string lang) => lang == "en" && !string.IsNullOrEmpty(LabelEn) ? LabelEn : Label;
    public string GetShortLabel(string lang) => lang == "en" && !string.IsNullOrEmpty(ShortLabelEn) ? ShortLabelEn : ShortLabel;
    public string GetDescription(string lang) => lang == "en" && !string.IsNullOrEmpty(DescriptionEn) ? DescriptionEn : Description;
    public string GetStats(string lang) => lang == "en" && !string.IsNullOrEmpty(StatsEn) ? StatsEn : Stats;
}

public static class ModuleCatalog
{
    public static readonly IReadOnlyDictionary<ModuleType, ModuleDefinition> Modules =
        new Dictionary<ModuleType, ModuleDefinition>
        {
            [ModuleType.Empty] = new()
            {
                Type = ModuleType.Empty,
                Label = "Boş Alan", LabelEn = "Empty Bay",
                ShortLabel = "BOŞ", ShortLabelEn = "EMPTY",
                Description = "Basınçlandırılmış boş güverte bölmesi. Yeni bir modül inşa edilebilir.",
                DescriptionEn = "Pressurized empty deck bay ready for module construction.",
                Buildable = false, EnergyCost = 0, ScrapCost = 0,
                FloorColor = Color.FromHtml("#162033"), AccentColor = Color.FromHtml("#64748b")
            },
            [ModuleType.Locked] = new()
            {
                Type = ModuleType.Locked,
                Label = "Kilitli Gövde Bölmesi", LabelEn = "Sealed Hull Bay",
                ShortLabel = "KİLİTLİ", ShortLabelEn = "SEALED",
                Description = "Gemi Genişletme Modülü araştırması ile basınçlandırılıp inşaata açılır.",
                DescriptionEn = "Pressurize and unlock via Hull Expansion research.",
                Buildable = false, EnergyCost = 0, ScrapCost = 0,
                FloorColor = Color.FromHtml("#0e1525"), AccentColor = Color.FromHtml("#475569")
            },
            [ModuleType.Bridge] = new()
            {
                Type = ModuleType.Bridge,
                Label = "Komuta Köprüsü", LabelEn = "Command Bridge",
                ShortLabel = "KÖPRÜ", ShortLabelEn = "BRIDGE",
                Description = "KSG Aegis-IV gemisinin sinir merkezi. Tüm sektör telemetrisi buradan yönetilir.",
                DescriptionEn = "Nerve center of UNV Aegis-IV. All sector telemetry is coordinated here.",
                Buildable = false, EnergyCost = 0, ScrapCost = 0, PowerPriority = 1,
                FloorColor = Color.FromHtml("#14243b"), AccentColor = Color.FromHtml("#38bdf8")
            },
            [ModuleType.CryoBay] = new()
            {
                Type = ModuleType.CryoBay,
                Label = "Kriyo Uyku Salonu", LabelEn = "Cryo Vault",
                ShortLabel = "KRİYO", ShortLabelEn = "CRYO",
                Description = "300 kolonicinin dondurulmuş uykuda tutulduğu hayati bölme. Acil durumda 1 kolonist uyandırılabilir.",
                DescriptionEn = "Vital vault preserving frozen colonists. Emergency manual thaw available (+1 Crew).",
                Buildable = false, EnergyCost = 0, ScrapCost = 0, PowerPriority = 2,
                FloorColor = Color.FromHtml("#0f2537"), AccentColor = Color.FromHtml("#22d3ee")
            },
            [ModuleType.Generator] = new()
            {
                Type = ModuleType.Generator,
                Label = "Jeneratör", LabelEn = "Reactor Generator",
                ShortLabel = "REAKTÖR", ShortLabelEn = "REACTOR",
                Description = "Sürekli enerji üretir. (+120 Enerji/saat × Seviye)",
                DescriptionEn = "Generates continuous electrical power. (+120 Energy/h × Level)",
                Buildable = true, MaxLevel = 3, PowerPriority = 1,
                FloorColor = Color.FromHtml("#261f16"), AccentColor = Color.FromHtml("#facc15"),
                UpgradePerk = _ => "Enerji Üretimi: +120/saat",
                UpgradePerkEn = _ => "Energy Output: +120/h"
            },
            [ModuleType.LifeSupport] = new()
            {
                Type = ModuleType.LifeSupport,
                Label = "Yaşam Destek", LabelEn = "Life Support",
                ShortLabel = "O₂ DESTEK", ShortLabelEn = "O₂ UNIT",
                Description = "Oksijen üretir ve kabin basıncını korur. (+2 O₂/saat × Seviye, -10 Enerji/saat)",
                DescriptionEn = "Produces oxygen and sustains hull pressure. (+2 O₂/h × Level, -10 Energy/h)",
                Buildable = true, MaxLevel = 3, HourlyPowerDraw = 10f, PowerPriority = 1,
                FloorColor = Color.FromHtml("#122638"), AccentColor = Color.FromHtml("#38bdf8"),
                UpgradePerk = _ => "Oksijen Üretimi: +2/saat",
                UpgradePerkEn = _ => "Oxygen Output: +2/h"
            },
            [ModuleType.Hydroponics] = new()
            {
                Type = ModuleType.Hydroponics,
                Label = "Sera", LabelEn = "Hydroponics",
                ShortLabel = "SERA", ShortLabelEn = "HYDRO",
                Description = "Hidroponik yataklarda gıda üretir. (DEX odaklı, Kapasite: 5 × Seviye)",
                DescriptionEn = "Grows hydroponic food rations. (DEX-scaled, Capacity: 5 × Level)",
                Buildable = true, MaxLevel = 3, PowerPriority = 4,
                FloorColor = Color.FromHtml("#132a20"), AccentColor = Color.FromHtml("#4ade80"),
                AssociatedRole = CrewRole.Farming, WorkersPerLevel = 5,
                UpgradePerk = lvl => $"Maks. Tarım: +5 | Gıda Çarpanı: x{lvl + 1}",
                UpgradePerkEn = lvl => $"Max Farmers: +5 | Food Mult: x{lvl + 1}"
            },
            [ModuleType.Catcher] = new()
            {
                Type = ModuleType.Catcher,
                Label = "Göktaşı Yakalayıcı", LabelEn = "Debris Catcher",
                ShortLabel = "YAKALAYICI", ShortLabelEn = "CATCHER",
                Description = "Uzay enkazından Hurda ve Maden çeker. (STR odaklı, Kapasite: 4 × Seviye)",
                DescriptionEn = "Extracts Scrap and Minerals from space debris. (STR-scaled, Capacity: 4 × Level)",
                Buildable = true, MaxLevel = 3, PowerPriority = 5,
                FloorColor = Color.FromHtml("#21222b"), AccentColor = Color.FromHtml("#94a3b8"),
                AssociatedRole = CrewRole.Scavenging, WorkersPerLevel = 4,
                UpgradePerk = lvl => $"Maks. Toplayıcı: +4 | Hurda/Maden: x{lvl + 1}",
                UpgradePerkEn = lvl => $"Max Scavengers: +4 | Output: x{lvl + 1}"
            },
            [ModuleType.Battery] = new()
            {
                Type = ModuleType.Battery,
                Label = "Batarya", LabelEn = "Battery Bank",
                ShortLabel = "BATARYA", ShortLabelEn = "BATTERY",
                Description = "Maksimum enerji depolamasını artırır. (+1000 / +2000 Enerji × Seviye)",
                DescriptionEn = "Increases energy storage capacity. (+1000 / +2000 Energy × Level)",
                Buildable = true, RequiredTech = "t_battery_1", MaxLevel = 10, PowerPriority = 2,
                FloorColor = Color.FromHtml("#262216"), AccentColor = Color.FromHtml("#eab308"),
                UpgradePerk = _ => "Enerji Kapasitesi: +1000 (+2000)",
                UpgradePerkEn = _ => "Energy Capacity: +1000 (+2000)"
            },
            [ModuleType.WaterPurifier] = new()
            {
                Type = ModuleType.WaterPurifier,
                Label = "Su Arıtıcı", LabelEn = "Water Purifier",
                ShortLabel = "ARITICI", ShortLabelEn = "PURIFIER",
                Description = "Atık suyu geri dönüştürerek temiz su üretir. (DEX odaklı, Kapasite: 3 × Seviye)",
                DescriptionEn = "Recycles wastewater into potable water. (DEX-scaled, Capacity: 3 × Level)",
                Buildable = true, MaxLevel = 3, PowerPriority = 3,
                FloorColor = Color.FromHtml("#13243b"), AccentColor = Color.FromHtml("#60a5fa"),
                AssociatedRole = CrewRole.Purification, WorkersPerLevel = 3,
                UpgradePerk = lvl => $"Maks. Arıtma: +3 | Su Çarpanı: x{lvl + 1}",
                UpgradePerkEn = lvl => $"Max Purifiers: +3 | Water Mult: x{lvl + 1}"
            },
            [ModuleType.WaterTank] = new()
            {
                Type = ModuleType.WaterTank,
                Label = "Su Tankı", LabelEn = "Water Tank",
                ShortLabel = "SU TANKI", ShortLabelEn = "H₂O TANK",
                Description = "Maksimum su depolama kapasitesini artırır. (+500 Su × Seviye)",
                DescriptionEn = "Expands water storage capacity. (+500 Water × Level)",
                Buildable = true, RequiredTech = "t_water_1", MaxLevel = 10, PowerPriority = 3,
                FloorColor = Color.FromHtml("#122238"), AccentColor = Color.FromHtml("#3b82f6"),
                UpgradePerk = _ => "Su Kapasitesi: +500",
                UpgradePerkEn = _ => "Water Capacity: +500"
            },
            [ModuleType.FoodStorage] = new()
            {
                Type = ModuleType.FoodStorage,
                Label = "Gıda Deposu", LabelEn = "Food Cold Storage",
                ShortLabel = "GIDA DEPO", ShortLabelEn = "FOOD BAY",
                Description = "Soğuk hava depolarıyla maksimum gıda kapasitesini artırır. (+300 Gıda × Seviye)",
                DescriptionEn = "Cold storage expanding food ration capacity. (+300 Food × Level)",
                Buildable = true, RequiredTech = "t_hydro_1", MaxLevel = 10, PowerPriority = 4,
                FloorColor = Color.FromHtml("#271e17"), AccentColor = Color.FromHtml("#fb923c"),
                UpgradePerk = _ => "Gıda Kapasitesi: +300",
                UpgradePerkEn = _ => "Food Capacity: +300"
            },
            [ModuleType.CargoHold] = new()
            {
                Type = ModuleType.CargoHold,
                Label = "Kargo Bölümü", LabelEn = "Cargo Hold",
                ShortLabel = "KARGO", ShortLabelEn = "CARGO",
                Description = "Hurda ve Maden kapasitesini artırır. (+500 / +1000 × Seviye)",
                DescriptionEn = "Expands Scrap and Mineral capacity. (+500 / +1000 × Level)",
                Buildable = true, RequiredTech = "t_cargo_1", MaxLevel = 10, PowerPriority = 5,
                FloorColor = Color.FromHtml("#1e2430"), AccentColor = Color.FromHtml("#cbd5e1"),
                UpgradePerk = _ => "Hurda & Maden Kapasitesi: +500 (+1000)",
                UpgradePerkEn = _ => "Scrap & Mineral Cap: +500 (+1000)"
            },
            [ModuleType.Laboratory] = new()
            {
                Type = ModuleType.Laboratory,
                Label = "Laboratuvar", LabelEn = "Research Lab",
                ShortLabel = "LAB", ShortLabelEn = "LAB",
                Description = "Teknoloji ağacını açar ve düzenli Medkit sentezler. (INT odaklı, Maks. 1 adet, -10 Enerji/saat)",
                DescriptionEn = "Unlocks the tech tree and synthesizes Medkits. (INT-scaled, Max 1, -10 Energy/h)",
                Buildable = true, MaxLevel = 1, MaxCount = 1, HourlyPowerDraw = 10f, PowerPriority = 6,
                FloorColor = Color.FromHtml("#201833"), AccentColor = Color.FromHtml("#c084fc"),
                AssociatedRole = CrewRole.Research, WorkersPerLevel = 3
            },
            [ModuleType.Medbay] = new()
            {
                Type = ModuleType.Medbay,
                Label = "Revir", LabelEn = "Medbay",
                ShortLabel = "REVİR", ShortLabelEn = "MEDBAY",
                Description = "Yaralı mürettebatı ve kriyo kazazedelerini tedavi eder. (INT odaklı, Maks. 1 adet, -10 Enerji/saat)",
                DescriptionEn = "Treats injured crew and cryo casualties. (INT-scaled, Max 1, -10 Energy/h)",
                Buildable = true, RequiredTech = "t_medbay", MaxLevel = 1, MaxCount = 1, HourlyPowerDraw = 10f, PowerPriority = 3,
                FloorColor = Color.FromHtml("#2b1620"), AccentColor = Color.FromHtml("#f87171"),
                AssociatedRole = CrewRole.Medic, WorkersPerLevel = 3
            },
            [ModuleType.Radar] = new()
            {
                Type = ModuleType.Radar,
                Label = "Radar Odası", LabelEn = "Deep Space Radar",
                ShortLabel = "RADAR", ShortLabelEn = "RADAR",
                Description = "Uzay anomalilerini, enkazları ve tehlikeleri tespit eder. (Maks. 1 adet, -15 Enerji/saat)",
                DescriptionEn = "Scans deep space for derelicts, asteroids, and threats. (Max 1, -15 Energy/h)",
                Buildable = true, RequiredTech = "t_radar", MaxLevel = 1, MaxCount = 1, HourlyPowerDraw = 15f, PowerPriority = 5,
                FloorColor = Color.FromHtml("#122826"), AccentColor = Color.FromHtml("#34d399")
            },
            [ModuleType.Shield] = new()
            {
                Type = ModuleType.Shield,
                Label = "Kalkan Jeneratörü", LabelEn = "Shield Generator",
                ShortLabel = "KALKAN", ShortLabelEn = "SHIELD",
                Description = "Aktifken meteor/dış etken hasarını %50 (Kuantum ile %100) azaltır. (Maks. 1 adet, -15 Enerji/saat)",
                DescriptionEn = "Cuts hull impact damage by 50% (100% with Quantum Shield). (Max 1, -15 Energy/h)",
                Buildable = true, RequiredTech = "t_shields", MaxLevel = 1, MaxCount = 1, HourlyPowerDraw = 15f, PowerPriority = 4,
                FloorColor = Color.FromHtml("#181c3a"), AccentColor = Color.FromHtml("#818cf8")
            },
            [ModuleType.Refinery] = new()
            {
                Type = ModuleType.Refinery,
                Label = "Maden Rafinerisi", LabelEn = "Ore Refinery",
                ShortLabel = "RAFİNERİ", ShortLabelEn = "REFINERY",
                Description = "Saatte 2 Hurda + 10 Enerji işleyerek 1 Maden üretir. (Teknolojiyle 2x Maden)",
                DescriptionEn = "Refines 2 Scrap + 10 Energy into 1 Mineral/h. (2x with tech)",
                Buildable = true, RequiredTech = "t_refinery", MaxLevel = 3, HourlyPowerDraw = 10f, PowerPriority = 6,
                FloorColor = Color.FromHtml("#2c1c15"), AccentColor = Color.FromHtml("#f97316"),
                UpgradePerk = _ => "Saatlik Rafineri Kapasitesi: +1",
                UpgradePerkEn = _ => "Hourly Refinery Cycles: +1"
            },
            [ModuleType.RecreationRoom] = new()
            {
                Type = ModuleType.RecreationRoom,
                Label = "Dinlenme Alanı", LabelEn = "Recreation Lounge",
                ShortLabel = "DİNLENME", ShortLabelEn = "LOUNGE",
                Description = "Eğlence personeli ile mürettebat moralini yükseltir ve isyanları önler. (DEX odaklı)",
                DescriptionEn = "Raises crew morale and prevents mutinies. (DEX-scaled)",
                Buildable = true, RequiredTech = "t_recreation_room", MaxLevel = 2, MaxCount = 2, HourlyPowerDraw = 5f, PowerPriority = 6,
                FloorColor = Color.FromHtml("#28182b"), AccentColor = Color.FromHtml("#f472b6"),
                AssociatedRole = CrewRole.Entertainment, WorkersPerLevel = 5,
                UpgradePerk = _ => "Maks. Eğlence Personeli: +5",
                UpgradePerkEn = _ => "Max Morale Crew: +5"
            },
            [ModuleType.Armory] = new()
            {
                Type = ModuleType.Armory,
                Label = "Güvenlik Odası", LabelEn = "Security Armory",
                ShortLabel = "GÜVENLİK", ShortLabelEn = "ARMORY",
                Description = "Korsan sızmalarına karşı Güvenlik Görevlilerini donatır. (STR odaklı)",
                DescriptionEn = "Equips Security officers against pirate boarding. (STR-scaled)",
                Buildable = true, RequiredTech = "t_armory", MaxLevel = 2, MaxCount = 2, HourlyPowerDraw = 5f, PowerPriority = 5,
                FloorColor = Color.FromHtml("#2b1919"), AccentColor = Color.FromHtml("#ef4444"),
                AssociatedRole = CrewRole.Security, WorkersPerLevel = 3,
                UpgradePerk = _ => "Maks. Güvenlik: +3",
                UpgradePerkEn = _ => "Max Security: +3"
            },
            [ModuleType.CommsArray] = new()
            {
                Type = ModuleType.CommsArray,
                Label = "İletişim Odası", LabelEn = "Comms Array",
                ShortLabel = "İLETİŞİM", ShortLabelEn = "COMMS",
                Description = "Gezici uzay tüccarlarıyla temas kurarak takas yapmanızı sağlar. (-10 Enerji/saat)",
                DescriptionEn = "Contacts roaming trade vessels for resource bartering. (-10 Energy/h)",
                Buildable = true, RequiredTech = "t_comms_array", MaxLevel = 1, MaxCount = 1, HourlyPowerDraw = 10f, PowerPriority = 6,
                FloorColor = Color.FromHtml("#132733"), AccentColor = Color.FromHtml("#2dd4bf")
            },
            [ModuleType.ShuttleBay] = new()
            {
                Type = ModuleType.ShuttleBay,
                Label = "Keşif Mekiği", LabelEn = "Shuttle Bay",
                ShortLabel = "MEKİK", ShortLabelEn = "SHUTTLE",
                Description = "Dış uzay keşif, kurtarma ve sızma görevlerine ekip gönderir. (-10 Enerji/saat)",
                DescriptionEn = "Launches away teams for salvage, rescue, and combat ops. (-10 Energy/h)",
                Buildable = true, RequiredTech = "t_shuttle_bay", MaxLevel = 1, MaxCount = 1, HourlyPowerDraw = 10f, PowerPriority = 6,
                FloorColor = Color.FromHtml("#1b2434"), AccentColor = Color.FromHtml("#38bdf8")
            },
            [ModuleType.WarpDrive] = new()
            {
                Type = ModuleType.WarpDrive,
                Label = "Işık Hızı Motoru", LabelEn = "Warp Drive",
                ShortLabel = "WARP", ShortLabelEn = "WARP",
                Description = "Yeni Dünya modunda saatte 1500 Enerji ile hedefe %1.0 yaklaşır.",
                DescriptionEn = "Burns 1500 Energy/h to advance +1.0% toward New Earth.",
                Buildable = true, RequiredTech = "t_warp_drive", MaxLevel = 1, MaxCount = 2, PowerPriority = 6,
                FloorColor = Color.FromHtml("#1e1638"), AccentColor = Color.FromHtml("#a855f7")
            }
        };

    public static readonly IReadOnlyList<ModuleDefinition> BuildableList =
        Modules.Values.Where(m => m.Buildable).ToList();

    public static readonly IReadOnlyDictionary<CrewRole, RoleDefinition> Roles =
        new Dictionary<CrewRole, RoleDefinition>
        {
            [CrewRole.Idle] = new()
            {
                Role = CrewRole.Idle,
                Label = "Boşta", LabelEn = "Idle",
                ShortLabel = "Boşta", ShortLabelEn = "Idle",
                Description = "Atama bekliyor, koridorlarda devriye gezer.",
                DescriptionEn = "Awaiting assignment; patrols main corridor.",
                Stats = "0 Enerji/saat", StatsEn = "0 Energy/h",
                UniformColor = Color.FromHtml("#94a3b8"), PrimaryStat = StatKind.None
            },
            [CrewRole.Farming] = new()
            {
                Role = CrewRole.Farming,
                Label = "Tarım", LabelEn = "Farming",
                ShortLabel = "Tarım", ShortLabelEn = "Farm",
                Description = "Seralarda hidroponik gıda üretir.",
                DescriptionEn = "Cultivates hydroponic food rations.",
                Stats = "DEX • -5 E, -2 Su, +3 Gıda/s", StatsEn = "DEX • -5 E, -2 H₂O, +3 Food/h",
                UniformColor = Color.FromHtml("#4ade80"), TargetRoomType = ModuleType.Hydroponics, PrimaryStat = StatKind.Dex
            },
            [CrewRole.Repair] = new()
            {
                Role = CrewRole.Repair,
                Label = "Onarım", LabelEn = "Repair",
                ShortLabel = "Onarım", ShortLabelEn = "Repair",
                Description = "Hasarlı odaları ve kriyo kapsüllerini onarır.",
                DescriptionEn = "Repairs damaged modules and cryo pods.",
                Stats = "DEX • -5 E/s (Hurda harcar)", StatsEn = "DEX • -5 E/h (uses Scrap)",
                UniformColor = Color.FromHtml("#fb923c"), PrimaryStat = StatKind.Dex
            },
            [CrewRole.Building] = new()
            {
                Role = CrewRole.Building,
                Label = "İnşaat/Yıkım", LabelEn = "Construction",
                ShortLabel = "İnşaat", ShortLabelEn = "Build",
                Description = "Yeni modül inşaatı, yükseltme ve sökümü tamamlar.",
                DescriptionEn = "Builds, upgrades, and dismantles ship modules.",
                Stats = "STR • -10 E/s", StatsEn = "STR • -10 E/h",
                UniformColor = Color.FromHtml("#facc15"), PrimaryStat = StatKind.Str
            },
            [CrewRole.Scavenging] = new()
            {
                Role = CrewRole.Scavenging,
                Label = "Toplayıcılık", LabelEn = "Scavenging",
                ShortLabel = "Toplayıcı", ShortLabelEn = "Scav",
                Description = "Göktaşı Yakalayıcıda hurda ve maden toplar.",
                DescriptionEn = "Operates debris catchers for Scrap & Minerals.",
                Stats = "STR • -10 E, +3 Hurda, +1 Maden/s", StatsEn = "STR • -10 E, +3 Scrap, +1 Min/h",
                UniformColor = Color.FromHtml("#cbd5e1"), TargetRoomType = ModuleType.Catcher, PrimaryStat = StatKind.Str
            },
            [CrewRole.Purification] = new()
            {
                Role = CrewRole.Purification,
                Label = "Su Arıtma", LabelEn = "Purification",
                ShortLabel = "Arıtma", ShortLabelEn = "Water",
                Description = "Su Arıtıcıda temiz su üretir.",
                DescriptionEn = "Purifies clean water from ship reclamation loops.",
                Stats = "DEX • -10 E, +5 Su/s", StatsEn = "DEX • -10 E, +5 Water/h",
                UniformColor = Color.FromHtml("#60a5fa"), TargetRoomType = ModuleType.WaterPurifier, PrimaryStat = StatKind.Dex
            },
            [CrewRole.Research] = new()
            {
                Role = CrewRole.Research,
                Label = "Araştırma", LabelEn = "Research",
                ShortLabel = "Ar-Ge", ShortLabelEn = "R&D",
                Description = "Laboratuvarda aktif teknolojiyi geliştirir.",
                DescriptionEn = "Advances active research in the Laboratory.",
                Stats = "INT • -20 E/s", StatsEn = "INT • -20 E/h",
                UniformColor = Color.FromHtml("#c084fc"), TargetRoomType = ModuleType.Laboratory, PrimaryStat = StatKind.Int
            },
            [CrewRole.Medic] = new()
            {
                Role = CrewRole.Medic,
                Label = "Sıhhiye", LabelEn = "Medic",
                ShortLabel = "Sıhhiye", ShortLabelEn = "Medic",
                Description = "Revirde yaralı mürettebatı tedavi eder.",
                DescriptionEn = "Treats injured crew in the Medbay.",
                Stats = "INT • -5 E/s", StatsEn = "INT • -5 E/h",
                UniformColor = Color.FromHtml("#f87171"), TargetRoomType = ModuleType.Medbay, PrimaryStat = StatKind.Int
            },
            [CrewRole.Entertainment] = new()
            {
                Role = CrewRole.Entertainment,
                Label = "Eğlence", LabelEn = "Morale Officer",
                ShortLabel = "Moral", ShortLabelEn = "Morale",
                Description = "Dinlenme alanında geminin moralini yükseltir.",
                DescriptionEn = "Runs crew recreation to boost morale.",
                Stats = "DEX • +2 Moral/s", StatsEn = "DEX • +2 Morale/h",
                UniformColor = Color.FromHtml("#f472b6"), TargetRoomType = ModuleType.RecreationRoom, PrimaryStat = StatKind.Dex
            },
            [CrewRole.Security] = new()
            {
                Role = CrewRole.Security,
                Label = "Güvenlik", LabelEn = "Security",
                ShortLabel = "Güvenlik", ShortLabelEn = "Sec",
                Description = "Korsan sızmalarına karşı gemiyi savunur.",
                DescriptionEn = "Defends ship corridors against pirate boarders.",
                Stats = "STR/DEX • -5 E/s", StatsEn = "STR/DEX • -5 E/h",
                UniformColor = Color.FromHtml("#ef4444"), TargetRoomType = ModuleType.Armory, PrimaryStat = StatKind.Str
            },
            [CrewRole.Expedition] = new()
            {
                Role = CrewRole.Expedition,
                Label = "Keşif Görevi", LabelEn = "Expedition",
                ShortLabel = "Keşif", ShortLabelEn = "Away",
                Description = "Keşif mekiğiyle dış uzay görevinde.",
                DescriptionEn = "Deployed aboard away shuttle.",
                Stats = "Dış Görevde", StatsEn = "Away Mission",
                UniformColor = Color.FromHtml("#38bdf8"), TargetRoomType = ModuleType.ShuttleBay, PrimaryStat = StatKind.Str
            }
        };

    public static readonly CrewRole[] AssignableRoles =
    {
        CrewRole.Farming,
        CrewRole.Repair,
        CrewRole.Building,
        CrewRole.Scavenging,
        CrewRole.Purification,
        CrewRole.Research,
        CrewRole.Medic,
        CrewRole.Entertainment,
        CrewRole.Security
    };
}
