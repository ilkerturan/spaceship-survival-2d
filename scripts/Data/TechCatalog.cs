using System;
using System.Collections.Generic;
using System.Linq;

namespace SpaceshipSurvival2D.Data;

public static class TechCatalog
{
    private static Technology Tech(
        string id,
        string nameTr, string nameEn,
        string descTr, string descEn,
        TechCategory category,
        int tier,
        string[] requires,
        Dictionary<ResourceType, float> cost,
        float maxProgress)
    {
        return new Technology
        {
            Id = id,
            Name = nameTr,
            NameEn = nameEn,
            Description = descTr,
            DescriptionEn = descEn,
            Category = category,
            Tier = tier,
            Requires = new List<string>(requires),
            Cost = cost,
            MaxProgress = maxProgress
        };
    }

    /// <summary>
    /// 48 technologies organized into 5 clean thematic branches (0 cycles, 0 cross-branch blind prereqs, 0 hidden T1/T2 capacity locks).
    /// Preserves all legacy TechIds for seamless backward-compatible save loading.
    /// </summary>
    public static List<Technology> CreateInitialTechnologies()
    {
        return new List<Technology>
        {
            // =========================================================
            // 1. LIFE SUPPORT & CRYO (10)
            // =========================================================
            Tech("t_cryo_1", "Kriyojenik Stabilizasyon", "Cryo Stabilization",
                "Kriyo salonundaki aşınma ve arıza riskini azaltır.", "Reduces wear and surge risk inside the Cryo Vault.",
                TechCategory.LifeCryo, 1, Array.Empty<string>(), new() { [ResourceType.Energy] = 450, [ResourceType.Scrap] = 20 }, 8),
            Tech("t_medbay", "Revir Projesi", "Medbay Initiative",
                "[YENİ ODA: Revir] Yaralı personeli tedavi eder ve kalıcı ölümleri önler.", "[NEW ROOM: Medbay] Treats injured crew and prevents fatal deterioration.",
                TechCategory.LifeCryo, 1, Array.Empty<string>(), new() { [ResourceType.Energy] = 550, [ResourceType.Scrap] = 35, [ResourceType.Minerals] = 20 }, 10),
            Tech("t_recreation_room", "Psikolojik Destek Modülü", "Psychological Care Protocol",
                "[YENİ ODA: Dinlenme Alanı] Mürettebat moralini yükseltir ve isyan riskini düşürür.", "[NEW ROOM: Recreation Lounge] Boosts morale and prevents mutinies.",
                TechCategory.LifeCryo, 1, Array.Empty<string>(), new() { [ResourceType.Energy] = 500, [ResourceType.Scrap] = 40, [ResourceType.Minerals] = 20 }, 10),

            Tech("t_cryo_thaw", "Hızlı Uyandırma Protokolü", "Rapid Thaw Protocol",
                "Kriyo uyandırma maliyetini 25 E'ye, uyanma sersemliğini 12s → 4s'ye indirir.", "Cuts cryo thaw cost to 25 E and grogginess from 12h to 4h.",
                TechCategory.LifeCryo, 2, new[] { "t_cryo_1" }, new() { [ResourceType.Energy] = 850, [ResourceType.Minerals] = 45 }, 14),
            Tech("t_medbay_auto_surgery", "Otonom Ameliyat Masası", "Auto-Surgery Rig",
                "Medkitsiz iyileşme 3 saate düşer; hafif yaralar Medkit harcamaz.", "Lowers slow-heal interval to 3h; light injuries need no Medkit.",
                TechCategory.LifeCryo, 2, new[] { "t_medbay" }, new() { [ResourceType.Energy] = 1100, [ResourceType.Scrap] = 75, [ResourceType.Minerals] = 50 }, 18),
            Tech("t_crew_morale", "Vardiya Psikolojisi", "Shift Psychology",
                "Dinlenme verimini +%35 artırır ve tüm ekipte kaza riskini %12 düşürür.", "Boosts Recreation output +35% and cuts crew-wide accident risk by 12%.",
                TechCategory.LifeCryo, 2, new[] { "t_recreation_room" }, new() { [ResourceType.Energy] = 900, [ResourceType.Minerals] = 45 }, 15),

            Tech("t_cryo_efficiency", "Düşük Güçlü Stasis", "Low-Power Stasis",
                "Kriyo salonunun saatlik enerji çekimini %35 azaltır.", "Reduces hourly Cryo Vault energy draw by 35%.",
                TechCategory.LifeCryo, 3, new[] { "t_cryo_thaw" }, new() { [ResourceType.Energy] = 1800, [ResourceType.Minerals] = 110 }, 24),
            Tech("t_medbay_2", "Hızlı Medkit Sentezi", "Rapid Medkit Synthesis",
                "Laboratuvarın Medkit sentez süresini 10 saatten 5 saate düşürür.", "Cuts Laboratory Medkit synthesis from 10h to 5h.",
                TechCategory.LifeCryo, 3, new[] { "t_medbay_auto_surgery" }, new() { [ResourceType.Energy] = 2000, [ResourceType.Minerals] = 120 }, 26),
            Tech("t_o2_scrubber", "Kapalı Devre O₂ Geri Kazanımı", "Closed-Loop O₂ Scrubbers",
                "Mürettebatın oksijen tüketimini %35 azaltır.", "Reduces crew oxygen consumption by 35%.",
                TechCategory.LifeCryo, 3, new[] { "t_cryo_1", "t_crew_morale" }, new() { [ResourceType.Energy] = 1700, [ResourceType.Scrap] = 110, [ResourceType.Minerals] = 90 }, 24),

            Tech("t_cryo_2", "Kriyojenik Mükemmellik", "Cryo Stasis Perfection",
                "Kriyo kazalarında anlık ölümü sıfırlar ve yeni uyandırılanlara +1 bonus başlangıç statı verir.", "Eliminates instant cryo fatalities and grants newly thawed colonists +1 bonus stat.",
                TechCategory.LifeCryo, 5, new[] { "t_cryo_efficiency", "t_medbay_2", "t_o2_scrubber" }, new() { [ResourceType.Energy] = 5500, [ResourceType.Scrap] = 320, [ResourceType.Minerals] = 320 }, 55),

            // =========================================================
            // 2. BIO-AGRICULTURE & WATER (9)
            // =========================================================
            Tech("t_water_1", "Basınçlı Su Tankları", "Pressurized Water Tanks",
                "[YENİ ODA: Su Tankı] Su depolama kapasitesini artıran tankı açar.", "[NEW ROOM: Water Tank] Unlocks pressurized water storage tanks.",
                TechCategory.BioAgri, 1, Array.Empty<string>(), new() { [ResourceType.Scrap] = 30, [ResourceType.Energy] = 300 }, 8),
            Tech("t_hydro_1", "Temel Sera Optimizasyonu", "Hydroponics Optimization",
                "[YENİ ODA: Gıda Deposu] Seraların su tüketimini yarıya indirir.", "[NEW ROOM: Food Storage] Cuts Hydroponics water draw in half.",
                TechCategory.BioAgri, 1, Array.Empty<string>(), new() { [ResourceType.Minerals] = 20, [ResourceType.Energy] = 450 }, 9),

            Tech("t_purifier_1", "Nano-Filtreleme", "Nano-Filtration",
                "Su Arıtıcı verimini işçi başına +3 Su/s artırır.", "Boosts Water Purifier output by +3 Water/h per worker.",
                TechCategory.BioAgri, 2, new[] { "t_water_1" }, new() { [ResourceType.Minerals] = 40, [ResourceType.Scrap] = 45 }, 14),
            Tech("t_greywater_loop", "Gri Su Geri Dönüşümü", "Greywater Reclamation",
                "Mürettebatın baz su tüketimini %30 azaltır.", "Reduces base crew water consumption by 30%.",
                TechCategory.BioAgri, 2, new[] { "t_water_1" }, new() { [ResourceType.Energy] = 750, [ResourceType.Scrap] = 50 }, 14),
            Tech("t_hydro_2", "Gelişmiş Gübreleme", "Nutrient Enrichment",
                "Tarım personelinin gıda üretimini işçi başına +1.5 artırır.", "Increases Food yield per Farmer by +1.5/h.",
                TechCategory.BioAgri, 2, new[] { "t_hydro_1" }, new() { [ResourceType.Minerals] = 45, [ResourceType.Water] = 80 }, 15),

            Tech("t_hydro_3", "Sentetik Protein Laboratuvarı", "Synthetic Protein Labs",
                "Hidroponik gıda üretimini ikiye katlar.", "Doubles Hydroponics food production.",
                TechCategory.BioAgri, 3, new[] { "t_hydro_2" }, new() { [ResourceType.Energy] = 1900, [ResourceType.Minerals] = 130, [ResourceType.Water] = 150 }, 26),
            Tech("t_algae_bioreactor", "Alg Biyoreaktörü", "Algae Bioreactors",
                "Her aktif Sera ek +0.6 O₂/s üretir ve su kaybını azaltır.", "Each active Hydroponics bay produces +0.6 O₂/h.",
                TechCategory.BioAgri, 3, new[] { "t_purifier_1", "t_hydro_2" }, new() { [ResourceType.Energy] = 1750, [ResourceType.Minerals] = 110, [ResourceType.Water] = 120 }, 24),

            Tech("t_nutri_ration", "Zenginleştirilmiş Rasyon", "Enriched Rations",
                "Mürettebatın gıda tüketimini %25 azaltır ve morali destekler.", "Reduces crew food consumption by 25% and stabilizes morale.",
                TechCategory.BioAgri, 4, new[] { "t_hydro_3" }, new() { [ResourceType.Energy] = 2800, [ResourceType.Minerals] = 190, [ResourceType.Water] = 180 }, 34),

            Tech("t_biosphere_closed", "Kapalı Biyosfer Döngüsü", "Closed Biosphere Loop",
                "Su arıtma ve gıda verimini +%35 artırarak sürdürülebilir koloni döngüsü kurar.", "Boosts ship-wide Water and Food efficiency by +35%.",
                TechCategory.BioAgri, 5, new[] { "t_algae_bioreactor", "t_nutri_ration", "t_greywater_loop" }, new() { [ResourceType.Energy] = 5200, [ResourceType.Minerals] = 350, [ResourceType.Water] = 250 }, 55),

            // =========================================================
            // 3. ENGINEERING, POWER & HULL (10)
            // =========================================================
            Tech("t_repair_1", "Otonom Onarım Botları", "Autonomous Repair Drones",
                "Onarım hızını artırır ve onarım hurda maliyetini yarıya indirir.", "Boosts repair speed and cuts repair Scrap cost in half.",
                TechCategory.EngineeringPower, 1, Array.Empty<string>(), new() { [ResourceType.Scrap] = 45, [ResourceType.Energy] = 500 }, 11),
            Tech("t_battery_1", "Yüksek Kapasiteli Bataryalar", "High-Density Batteries",
                "[YENİ ODA: Batarya] Batarya kapasitesini 2 katına çıkarır ve ek Batarya kurulumunu açar.", "[NEW ROOM: Battery] Doubles Battery storage and unlocks building extra Batteries.",
                TechCategory.EngineeringPower, 1, Array.Empty<string>(), new() { [ResourceType.Scrap] = 30, [ResourceType.Minerals] = 25 }, 10),

            Tech("t_generator_1", "Plazma Bobinleri", "Plasma Core Coils",
                "Her aktif Reaktörün enerji üretimini +75 E/s artırır.", "Adds +75 Energy/h to every active Reactor Generator.",
                TechCategory.EngineeringPower, 2, new[] { "t_battery_1" }, new() { [ResourceType.Minerals] = 75, [ResourceType.Scrap] = 65 }, 16),
            Tech("t_power_grid_smart", "Akıllı Güç Dağıtımı", "Smart Power Grid",
                "Tüm modüllerin saatlik enerji tüketimini %20 azaltır.", "Cuts hourly power draw of all modules by 20%.",
                TechCategory.EngineeringPower, 2, new[] { "t_battery_1" }, new() { [ResourceType.Energy] = 1000, [ResourceType.Minerals] = 60 }, 16),
            Tech("t_extra_room_1", "Gemi Genişletme Modülü I", "Hull Expansion Bay I",
                "Üst gövdedeki G1 genişletme bölmesini basınçlandırıp inşaata açar.", "Unlocks Dorsal Hull Expansion Bay G1 for construction.",
                TechCategory.EngineeringPower, 2, new[] { "t_repair_1" }, new() { [ResourceType.Scrap] = 95, [ResourceType.Energy] = 1400, [ResourceType.Minerals] = 75 }, 22),

            Tech("t_safety_harness", "Endüstriyel Güvenlik Protokolü", "Industrial Safety Rigging",
                "İnşaat, Onarım ve Toplayıcılıkta iş kazası ve ölüm riskini %30 azaltır.", "Cuts work accident & fatality risk by 30% for Building, Repair, and Scavenging.",
                TechCategory.EngineeringPower, 3, new[] { "t_repair_1" }, new() { [ResourceType.Energy] = 1600, [ResourceType.Scrap] = 110, [ResourceType.Minerals] = 80 }, 24),
            Tech("t_generator_mid", "Füzyon Çekirdekleri", "Fusion Core Injectors",
                "Her aktif Reaktörün enerji üretimini ilave +200 E/s artırır.", "Adds +200 Energy/h to every active Reactor Generator.",
                TechCategory.EngineeringPower, 3, new[] { "t_generator_1", "t_power_grid_smart" }, new() { [ResourceType.Energy] = 1800, [ResourceType.Scrap] = 150, [ResourceType.Minerals] = 160 }, 30),
            Tech("t_extra_room_2", "Gemi Genişletme Modülü II", "Hull Expansion Bay II",
                "Alt gövdedeki G2 genişletme bölmesini basınçlandırıp inşaata açar.", "Unlocks Ventral Hull Expansion Bay G2 for construction.",
                TechCategory.EngineeringPower, 3, new[] { "t_extra_room_1" }, new() { [ResourceType.Scrap] = 200, [ResourceType.Energy] = 2800, [ResourceType.Minerals] = 180 }, 36),

            Tech("t_generator_2", "Anti-Madde Reaktörleri", "Antimatter Reactors",
                "Her aktif Reaktörün enerji üretimini ilave +450 E/s artırır.", "Adds +450 Energy/h to every active Reactor Generator.",
                TechCategory.EngineeringPower, 4, new[] { "t_generator_mid" }, new() { [ResourceType.Scrap] = 240, [ResourceType.Minerals] = 320, [ResourceType.Energy] = 2400 }, 44),

            Tech("t_warp_drive", "Alcubierre Işık Hızı Motoru", "Alcubierre Warp Drive",
                "[YENİ ODA: Işık Hızı Motoru] Yeni Dünya hedefine ulaşmak için Warp sıçraması sağlar.", "[NEW ROOM: Warp Drive] Propels UNV Aegis-IV toward New Earth.",
                TechCategory.EngineeringPower, 5, new[] { "t_generator_2" }, new() { [ResourceType.Energy] = 6500, [ResourceType.Minerals] = 520, [ResourceType.Scrap] = 520 }, 80),

            // =========================================================
            // 4. RESOURCES, REFINERY & LOGISTICS (9)
            // =========================================================
            Tech("t_cargo_1", "Sıkıştırılmış Kargo", "Compressed Cargo Bays",
                "[YENİ ODA: Kargo Bölümü] Kargo kapasitesini 2 katına çıkarır ve Kargo inşasını açar.", "[NEW ROOM: Cargo Hold] Doubles Cargo Hold storage and unlocks Cargo Hold construction.",
                TechCategory.ResourceLogistics, 1, Array.Empty<string>(), new() { [ResourceType.Scrap] = 55 }, 9),
            Tech("t_scavenge_1", "Hedefli Toplayıcılık", "Targeted Salvage",
                "Göktaşı Yakalayıcılarda Maden bulma verimini artırır.", "Increases Mineral yield while scavenging.",
                TechCategory.ResourceLogistics, 1, Array.Empty<string>(), new() { [ResourceType.Energy] = 650, [ResourceType.Minerals] = 30 }, 11),

            Tech("t_scavenge_2", "Güçlendirilmiş Göktaşı Ağları", "Reinforced Grapple Nets",
                "Göktaşı Yakalayıcıların Hurda getirisini artırır.", "Increases Scrap yield from Debris Catchers.",
                TechCategory.ResourceLogistics, 2, new[] { "t_scavenge_1" }, new() { [ResourceType.Scrap] = 75, [ResourceType.Energy] = 900 }, 16),
            Tech("t_refinery", "Maden Rafinerisi", "Ore Smelting Refinery",
                "[YENİ ODA: Rafineri] Hurda işleyerek değerli Maden üretir.", "[NEW ROOM: Ore Refinery] Converts Scrap into refined Minerals.",
                TechCategory.ResourceLogistics, 2, new[] { "t_cargo_1" }, new() { [ResourceType.Scrap] = 95, [ResourceType.Energy] = 1100, [ResourceType.Minerals] = 45 }, 18),

            Tech("t_scavenge_3", "Lazerli Parçalayıcı", "Laser Cutter Arrays",
                "Toplayıcılık Hurda ve Maden verimini ciddi oranda yükseltir.", "Greatly boosts both Scrap and Mineral extraction.",
                TechCategory.ResourceLogistics, 3, new[] { "t_scavenge_2" }, new() { [ResourceType.Energy] = 2200, [ResourceType.Minerals] = 150, [ResourceType.Scrap] = 150 }, 28),
            Tech("t_scrap_recycle", "Modül Geri Dönüşümü", "Modular Reclamation",
                "Oda sökümünde Hurda iadesini 40 → 75'e, iptalde %50 → %80'e çıkarır.", "Boosts dismantle Scrap recovery to 75 and cancel refund to 80%.",
                TechCategory.ResourceLogistics, 3, new[] { "t_refinery" }, new() { [ResourceType.Energy] = 1600, [ResourceType.Scrap] = 130, [ResourceType.Minerals] = 100 }, 22),

            Tech("t_refinery_2", "Ağır Element İşleme", "Heavy Element Processing",
                "Rafinerilerin saatlik Maden üretimini ikiye katlar.", "Doubles Mineral output from Ore Refineries.",
                TechCategory.ResourceLogistics, 4, new[] { "t_refinery", "t_scrap_recycle" }, new() { [ResourceType.Energy] = 3200, [ResourceType.Scrap] = 260 }, 36),
            Tech("t_scavenge_anomaly", "Enkaz Geri Kazanımı", "Deep Salvage Recovery",
                "Uzay anomalilerinden 2.5x daha fazla kaynak elde edilmesini sağlar.", "Grants 2.5x resource yields from space anomalies.",
                TechCategory.ResourceLogistics, 4, new[] { "t_scavenge_3" }, new() { [ResourceType.Energy] = 3600, [ResourceType.Scrap] = 280, [ResourceType.Minerals] = 260 }, 40),

            Tech("t_scavenge_4", "Kütle Çekim Ağı", "Gravimetric Tractor Net",
                "Göktaşı Yakalayıcıların Hurda üretimini ikiye katlar.", "Doubles Scrap output from Debris Catchers.",
                TechCategory.ResourceLogistics, 5, new[] { "t_scavenge_anomaly", "t_refinery_2" }, new() { [ResourceType.Energy] = 5500, [ResourceType.Minerals] = 420 }, 58),

            // =========================================================
            // 5. SCANNING, RESCUE & DEFENSE / EVA (10)
            // =========================================================
            Tech("t_radar", "Derin Uzay Radarı", "Deep Space Radar",
                "[YENİ ODA: Radar Odası] Uzay anomalilerini, enkazları ve tehlikeleri tespit eder.", "[NEW ROOM: Deep Space Radar] Detects derelicts, asteroids, and threats.",
                TechCategory.ScanDefenseEva, 1, Array.Empty<string>(), new() { [ResourceType.Energy] = 750, [ResourceType.Minerals] = 40 }, 12),
            Tech("t_eva_suits", "EVA Basınç Zırhları", "EVA Pressure Suits",
                "Dış görev ve uzay çalışmaları sırasında yaralanma/ölüm riskini %25 azaltır.", "Cuts injury and fatality risk by 25% during away ops and hull work.",
                TechCategory.ScanDefenseEva, 1, Array.Empty<string>(), new() { [ResourceType.Energy] = 600, [ResourceType.Scrap] = 45, [ResourceType.Minerals] = 25 }, 11),

            Tech("t_armory", "Güvenlik Odası", "Security Armory Protocol",
                "[YENİ ODA: Güvenlik Odası] Korsan sızmalarına karşı Güvenlik Görevlileri donatır.", "[NEW ROOM: Security Armory] Arms Security officers against pirate boarders.",
                TechCategory.ScanDefenseEva, 2, new[] { "t_eva_suits" }, new() { [ResourceType.Energy] = 1100, [ResourceType.Scrap] = 85, [ResourceType.Minerals] = 60 }, 18),
            Tech("t_comms_array", "İletişim Odası", "Subspace Comms Array",
                "[YENİ ODA: İletişim Odası] Gezici uzay tüccarlarıyla takas kanalı açar.", "[NEW ROOM: Comms Array] Opens trade channels with roaming merchants.",
                TechCategory.ScanDefenseEva, 2, new[] { "t_radar" }, new() { [ResourceType.Energy] = 1200, [ResourceType.Minerals] = 75, [ResourceType.Scrap] = 65 }, 18),

            Tech("t_shields", "Enerji Kalkanı", "Deflector Shielding",
                "[YENİ ODA: Kalkan Jeneratörü] Dış darbe/meteor hasarını %50 azaltır.", "[NEW ROOM: Shield Generator] Cuts external impact damage by 50%.",
                TechCategory.ScanDefenseEva, 3, new[] { "t_radar" }, new() { [ResourceType.Energy] = 2400, [ResourceType.Minerals] = 160, [ResourceType.Scrap] = 130 }, 30),
            Tech("t_shuttle_bay", "Keşif Mekiği Hangarı", "Away Shuttle Hangar",
                "[YENİ ODA: Keşif Mekiği] Dış uzay kurtarma, enkaz ve sızma görevlerini açar.", "[NEW ROOM: Shuttle Bay] Launches away teams for salvage, rescue, and combat ops.",
                TechCategory.ScanDefenseEva, 3, new[] { "t_radar", "t_eva_suits" }, new() { [ResourceType.Energy] = 2600, [ResourceType.Minerals] = 180, [ResourceType.Scrap] = 180 }, 32),

            Tech("t_shuttle_armor", "Zırhlı Keşif Mekiği", "Armored Away Shuttle",
                "Keşif görev süresini %25, keşif yaralanma/ölüm riskini %40 azaltır.", "Cuts expedition duration by 25% and away-team casualty risk by 40%.",
                TechCategory.ScanDefenseEva, 4, new[] { "t_shuttle_bay" }, new() { [ResourceType.Energy] = 3400, [ResourceType.Scrap] = 260, [ResourceType.Minerals] = 220 }, 38),
            Tech("t_internal_turrets", "Koridor Savunma Taretleri", "Bulkhead Defense Turrets",
                "Korsan baskın gücünü pasif olarak %35 azaltır ve mürettebatı korur.", "Passively reduces pirate boarding strength by 35%.",
                TechCategory.ScanDefenseEva, 4, new[] { "t_armory" }, new() { [ResourceType.Energy] = 3200, [ResourceType.Scrap] = 280, [ResourceType.Minerals] = 200 }, 36),

            Tech("t_shields_2", "Kuantum Kalkanı", "Quantum Hull Field",
                "Kalkan aktifken alınan dış gövde hasarlarını %100 soğurur.", "Absorbs 100% of external hull impact damage while Shield is powered.",
                TechCategory.ScanDefenseEva, 5, new[] { "t_shields" }, new() { [ResourceType.Energy] = 6000, [ResourceType.Minerals] = 440 }, 60),
            Tech("t_long_range_beacon", "Derin Uzay İşaretçisi", "Deep Space Relay Beacon",
                "Warp hızını +%35 artırır ve radar tarama sıklığını yükseltir.", "Boosts Warp Drive speed by +35% and increases deep-space anomaly detection.",
                TechCategory.ScanDefenseEva, 5, new[] { "t_comms_array", "t_shuttle_armor" }, new() { [ResourceType.Energy] = 5800, [ResourceType.Minerals] = 420, [ResourceType.Scrap] = 360 }, 56)
        };
    }

    public static string CategoryLabel(TechCategory cat, string lang)
    {
        bool en = lang == "en";
        return cat switch
        {
            TechCategory.LifeCryo => en ? "Life & Cryo" : "Yaşam & Kriyo",
            TechCategory.BioAgri => en ? "Bio & Water" : "Tarım & Su",
            TechCategory.EngineeringPower => en ? "Power & Hull" : "Güç & Gövde",
            TechCategory.ResourceLogistics => en ? "Resources" : "Kaynak & Lojistik",
            TechCategory.ScanDefenseEva => en ? "Scan & Defense" : "Tarama & Savunma",
            _ => cat.ToString()
        };
    }

    /// <summary>
    /// Validates that the tech graph is an acyclic DAG with valid prereq IDs (used on startup in Debug / headless verification).
    /// </summary>
    public static List<string> ValidateGraph(IReadOnlyList<Technology> techs)
    {
        var errors = new List<string>();
        var map = techs.ToDictionary(t => t.Id);

        foreach (var t in techs)
        {
            foreach (var req in t.Requires)
            {
                if (!map.TryGetValue(req, out var parent))
                    errors.Add($"Missing prerequisite '{req}' on '{t.Id}'");
                else if (parent.Tier >= t.Tier)
                    errors.Add($"Tier inversion on '{t.Id}' (T{t.Tier}) requiring '{req}' (T{parent.Tier})");
            }
        }

        // Cycle detection via 3-color DFS
        var state = new Dictionary<string, int>(); // 0=unvisited, 1=visiting, 2=done
        bool HasCycle(string id)
        {
            state[id] = 1;
            foreach (var req in map[id].Requires)
            {
                if (!map.ContainsKey(req)) continue;
                int s = state.GetValueOrDefault(req, 0);
                if (s == 1) return true;
                if (s == 0 && HasCycle(req)) return true;
            }
            state[id] = 2;
            return false;
        }

        foreach (var t in techs)
        {
            if (state.GetValueOrDefault(t.Id, 0) == 0 && HasCycle(t.Id))
                errors.Add($"Cycle detected involving '{t.Id}'");
        }

        return errors;
    }
}
