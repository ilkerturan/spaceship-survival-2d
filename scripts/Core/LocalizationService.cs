using System;
using System.Collections.Generic;

namespace SpaceshipSurvival2D.Core;

/// <summary>
/// Full bilingual (TR / EN) localization table covering menus, HUD, inspector, modals, RPG stats, tutorial, Auto-Pause, and reports.
/// </summary>
public static class LocalizationService
{
    public static string CurrentLanguage { get; private set; } = "tr";
    public static event Action? LanguageChanged;

    private static readonly Dictionary<string, (string Tr, string En)> Strings = new()
    {
        ["app.title"] = ("KSG AEGIS-IV // UZAYDA HAYATTA KAL", "UNV AEGIS-IV // SPACESHIP SURVIVAL"),
        ["app.subtitle"] = ("Tepeden görünüşlü 2D koloni gemisi hayatta kalma simülasyonu", "Top-down 2D colony ark survival simulation"),
        ["menu.mode"] = ("Görev Modu", "Mission Mode"),
        ["menu.mode.survival"] = ("Sonsuz Hayatta Kalma\nDerin uzayda mümkün olduğunca dayan", "Endless Survival\nEndure deep space as long as possible"),
        ["menu.mode.new_earth"] = ("Yeni Dünya (Hikaye)\nWarp motoruyla hedefe ulaş", "New Earth (Story)\nPower Warp Drive to reach New Earth"),
        ["menu.difficulty"] = ("Zorluk Seviyesi", "Difficulty"),
        ["menu.diff.easy"] = ("Kolay (Rehberli)\nSu/Revir/Dinlenme Kurulu + 6 Tech", "Easy (Guided)\nPurifier/Medbay/Lounge Built + 6 Techs"),
        ["menu.diff.normal"] = ("Standart\n2 Açık Tech • 12s Güvenli Planlama", "Normal\n2 Starter Techs • 12h Safe Window"),
        ["menu.diff.hard"] = ("Acımasız (IXION)\n0 Tech • Kıtlık ve Yüksek Ölüm Riski", "Brutal (IXION)\n0 Tech • Scarcity & High Fatality Risk"),
        ["menu.trait"] = ("Kaptan Geçmişi", "Captain Dossier"),
        ["menu.trait.none"] = ("Sıradan Kaptan\nStandart protokoller", "Standard Captain\nBaseline protocols"),
        ["menu.trait.pirate"] = ("Eski Korsan Lideri\n-%50 baskın hasarı, özel pazarlık", "Former Raider\n-50% raid damage, raider parley"),
        ["menu.trait.botanist"] = ("Botanik Uzmanı\nAz su, +gıda, biyo-kurtarma", "Master Botanist\nLow water, +food, bio-salvage"),
        ["menu.trait.engineer"] = ("Baş Mühendis\n2x inşa/onarım, çekirdek sökümü", "Chief Engineer\n2x build/repair, core salvage"),
        ["menu.continue"] = ("Kaldığım Yerden Devam Et", "Continue Saved Voyage"),
        ["menu.new_game"] = ("Yeni Sefer Başlat", "Launch New Voyage"),
        ["menu.settings"] = ("Ayarlar", "Settings"),
        ["menu.paused"] = ("DURAKLATILDI", "PAUSED"),
        ["menu.resume"] = ("Oyuna Dön", "Resume"),
        ["menu.restart"] = ("Yeni Sefer Başlat (Sıfırla)", "Restart New Voyage"),
        ["menu.acknowledge"] = ("Yönergeyi Onayla & Başla", "Acknowledge & Begin Watch"),

        ["hud.layer"] = ("Katman:", "Overlay:"),
        ["hud.layer.normal"] = ("Normal", "Normal"),
        ["hud.layer.o2"] = ("O₂", "O₂"),
        ["hud.layer.power"] = ("Enerji", "Power"),
        ["hud.layer.damage"] = ("Hasar", "Hull"),
        ["hud.paused_banner"] = ("⏸ DURAKLATILDI — STRATEJİ & PLANLAMA MODU (Devam: Space)", "⏸ PAUSED — STRATEGY & PLANNING MODE (Resume: Space)"),
        ["hud.feed"] = ("SİSTEM GÜNLÜĞÜ & OLAYLAR", "SHIP TELEMETRY & LOGS"),
        ["hud.filter.all"] = ("Tümü", "All"),
        ["hud.filter.warn"] = ("Uyarı", "Warn"),
        ["hud.filter.crit"] = ("Kritik", "Crit"),
        ["hud.build"] = ("İnşa [B]", "Build [B]"),
        ["hud.crew"] = ("Mürettebat [G]", "Crew [G]"),
        ["hud.tech"] = ("Ar-Ge [T]", "Tech [T]"),
        ["hud.radar"] = ("Radar [R]", "Radar [R]"),
        ["hud.shuttle"] = ("Mekik [M]", "Shuttle [M]"),
        ["hud.emergency_repair"] = ("Acil Onarım", "Emergency Repair"),
        ["hud.center"] = ("Odakla [C]", "Center [C]"),
        ["hud.settings"] = ("Ayarlar", "Settings"),
        ["hud.menu"] = ("Menü", "Menu"),
        ["hud.go_room"] = ("Odaya Git", "Focus Room"),
        ["hud.close"] = ("✕ Kapat", "✕ Close"),
        ["hud.directives"] = ("KAPTAN YÖNERGELERİ", "CAPTAIN DIRECTIVES"),
        ["hud.tutorial"] = ("REHBERLİ ISINMA", "GUIDED TUTORIAL"),
        ["hud.skip_tutorial"] = ("Rehberi Atla", "Skip Tutorial"),
        ["hud.hide"] = ("Gizle", "Hide"),

        ["inspector.build_module"] = ("Modül İnşa Et", "Construct Module"),
        ["inspector.cancel_build"] = ("İptal (İade)", "Cancel (Refund)"),
        ["inspector.upgrade"] = ("Yükselt", "Upgrade"),
        ["inspector.dismantle"] = ("Sök", "Dismantle"),
        ["inspector.power_on"] = ("Güç: AÇIK (Kapat)", "Power: ON (Cut)"),
        ["inspector.power_off"] = ("Güç: KAPALI (Aç)", "Power: OFF (Restore)"),
        ["inspector.wake_cryo"] = ("Seçili Adayı Uyandır", "Thaw Candidate"),
        ["inspector.cryo_dossier"] = ("UYANDIRILABİLİR KRİYO KAPSÜLLERİ", "THAWABLE CRYO POD DOSSIERS"),
        ["inspector.follow"] = ("Takip Et [F]", "Follow [F]"),
        ["inspector.unfollow"] = ("Takibi Bırak [F]", "Unfollow [F]"),
        ["inspector.move_tip"] = ("Sağ tık: 4 yönlü hareket (yürümek DEX kazandırır) • Çatışma STR/DEX, beyin işi INT artırır (Maks 25 stat).", "Right-click floor: 4-way move (walking trains DEX) • Combat trains STR/DEX, lab/med trains INT (Max 25 stats)."),
        ["inspector.change_role"] = ("Görev Değiştir:", "Assign Role:"),
        ["inspector.health.healthy"] = ("Sağlıklı", "Healthy"),
        ["inspector.health.light"] = ("Hafif Yaralı", "Lightly Injured"),
        ["inspector.health.moderate"] = ("Orta Yaralı", "Moderately Injured"),
        ["inspector.health.severe"] = ("Ağır Yaralı (KRİTİK)", "Severely Injured (CRITICAL)"),
        ["inspector.cryo_daze"] = ("Kriyo Sersemliği", "Cryo Grogginess"),

        ["modal.build.title"] = ("MODÜL İNŞA ET", "CONSTRUCT MODULE"),
        ["modal.build.sub"] = ("Boş bölmeye kurulacak modülü seçin. İnşaat ve Ar-Ge artık eşzamanlı çalışabilir!", "Select a module to construct. Construction & Research now run in parallel!"),
        ["modal.build.no_slot"] = ("Kullanılabilir boş güverte bölmesi yok. Gövde Genişletme araştırın.", "No empty deck bays available. Research Hull Expansion."),
        ["modal.crew.title"] = ("MÜRETTEBAT & UZMANLIK YÖNETİMİ", "CREW & SPECIALIST ROSTER"),
        ["modal.crew.optimize"] = ("★ Uzmanları Otomatik Yerleştir", "★ Auto-Optimize Specialists"),
        ["modal.crew.roles"] = ("BÖLÜM ATAMALARI (En uygun stat otomatik seçilir)", "DEPARTMENT ALLOCATION (Picks best matching stat)"),
        ["modal.crew.roster"] = ("BİREYSEL MÜRETTEBAT (Sv. • Toplam/25 • STR/DEX/INT)", "INDIVIDUAL CREW (Lv. • Total/25 • STR/DEX/INT)"),
        ["modal.tech.title"] = ("TEKNOLOJİ AĞACI — 5 DAL / 48 TEKNOLOJİ", "TECH TREE — 5 BRANCHES / 48 TECHNOLOGIES"),
        ["modal.tech.pause"] = ("Araştırmayı Duraklat", "Pause Research"),
        ["modal.radar.title"] = ("DERİN UZAY RADARI", "DEEP SPACE RADAR"),
        ["modal.radar.empty"] = ("Radar temiz. Aktif sinyal veya anomali yok.", "Radar clear. No active anomalies detected."),
        ["modal.exp.title"] = ("KEŞİF MEKİĞİ YÖNETİMİ", "SHUTTLE EXPEDITIONS"),
        ["modal.exp.launch"] = ("KEŞİF MEKİĞİNİ FIRLAT", "LAUNCH SHUTTLE"),

        ["settings.title"] = ("AYARLAR & BAŞARIMLAR", "SETTINGS & ACHIEVEMENTS"),
        ["settings.subtitle"] = ("Görüntü, ölçekleme, otomatik duraklatma, dil ve başarım durumu", "Display, UI scale, Auto-Pause, language, and achievements"),
        ["settings.display"] = ("Ekran Modu", "Display Mode"),
        ["settings.windowed"] = ("Pencere", "Windowed"),
        ["settings.borderless"] = ("Çerçevesiz Tam Ekran", "Borderless Fullscreen"),
        ["settings.fullscreen"] = ("Tam Ekran", "Exclusive Fullscreen"),
        ["settings.vsync"] = ("VSync", "VSync"),
        ["settings.uiscale"] = ("Arayüz Ölçeği", "UI Scale"),
        ["settings.language"] = ("Dil / Language", "Language / Dil"),
        ["settings.overlay_pause"] = ("Steam Overlay oto-duraklatma", "Auto-pause on Steam Overlay"),
        ["settings.modal_pause"] = ("Panel açılınca oto-duraklatma", "Auto-pause when modals open"),
        ["settings.alert_pause"] = ("Kritik olayda oto-duraklatma", "Auto-pause on critical alerts"),
        ["settings.achievements"] = ("BAŞARIMLAR", "ACHIEVEMENTS"),
        ["end.won"] = ("YENİ DÜNYA'YA ULAŞILDI!", "NEW EARTH REACHED!"),
        ["end.lost"] = ("SEFER SONA ERDİ", "VOYAGE LOST"),
        ["end.report"] = ("SEFER İSTATİSTİK KARNESİ", "VOYAGE TELEMETRY REPORT")
    };

    public static void SetLanguage(string lang)
    {
        string normalized = lang == "en" ? "en" : "tr";
        if (CurrentLanguage == normalized) return;
        CurrentLanguage = normalized;
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        if (Strings.TryGetValue(key, out var pair))
        {
            return CurrentLanguage == "en" ? pair.En : pair.Tr;
        }
        return key;
    }

    public static string Bi(string tr, string en) => CurrentLanguage == "en" ? en : tr;
}
