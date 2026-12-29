using System.Collections.Generic;

namespace SpaceshipSurvival2D.Data;

/// <summary>
/// IXION-inspired grim, austere sci-fi survival narrative directives, Easy guided tutorial steps,
/// critical tech bridge logs, New Earth milestones, and epitaphs (TR + EN).
/// </summary>
public static class NarrativeCatalog
{
    public static string ShipName(string lang) => lang == "en" ? "UNV AEGIS-IV" : "KSG AEGIS-IV";

    public static (string Title, string Body) GetOpeningBriefing(GameMode mode, CaptainTrait trait, DifficultyLevel difficulty, string lang)
    {
        bool en = lang == "en";
        string diffHeader = difficulty switch
        {
            DifficultyLevel.Easy => en ? "GUIDED WATCH BRIEFING" : "REHBERLİ NÖBET BRİFİNGİ",
            DifficultyLevel.Hard => en ? "CRITICAL CRISIS PROTOCOL" : "KRİZ VE KITLIK PROTOKOLÜ",
            _ => en ? "WATCH SHIFT AWAKENED" : "NÖBETÇİ VARDİYA UYANDIRILDI"
        };

        string title = en
            ? $"DIRECTIVE 01 // UNV AEGIS-IV — {diffHeader}"
            : $"YÖNERGE 01 // KSG AEGIS-IV — {diffHeader}";

        string core = mode == GameMode.NewEarth
            ? (en
                ? "Earth's biosphere has fallen silent. Aboard UNV Aegis-IV, 300 colonists remain suspended in Cryo Vault stasis while 30 watch personnel maintain the hull.\n\nYour mandate is absolute: stabilize life support, unlock Alcubierre Warp technology, and reach the New Earth beacon before hull decay or mutiny claims the ark."
                : "Dünya biyosferi tamamen sessizleşti. KSG Aegis-IV güvertesinde 300 kolonist Kriyo Salonu'nda dondurulmuş uykuda, 30 kişilik nöbetçi ekip ise gövdeyi ayakta tutmak için uyandırıldı.\n\nGörevin kesin: yaşam desteğini dengele, Işık Hızı Motorunu geliştir ve gövde çökmeden ya da isyan çıkmadan Yeni Dünya sinyaline ulaş.")
            : (en
                ? "Long-range beacons are dead. UNV Aegis-IV drifts through uncharted deep space carrying humanity's last 300 cryo-sleepers and 30 awake crew.\n\nThere is no rescue fleet. Ration power, pause often to strategize, match specialists by STR/DEX/INT, and keep the ark breathing."
                : "Uzun menzilli işaretçiler sustu. KSG Aegis-IV, insanlığın son 300 kriyo yolcusu ve 30 uyanık mürettebatıyla haritasız derin uzayda sürükleniyor.\n\nKurtarma filosu yok. Plan yapmak için oyunu dilediğince duraklat, uzmanları STR/DEX/INT yeteneklerine göre yerleştir ve gemiyi hayatta tut.");

        string diffNote = difficulty switch
        {
            DifficultyLevel.Easy => en
                ? "\n\n[GUIDED WATCH — EASY]: Water Purifier, Medbay, and Recreation Lounge are pre-installed and 6 starter technologies are unlocked. First 24h are protected against fatal disasters so you can learn the deck calmly."
                : "\n\n[REHBERLİ ISINMA — KOLAY]: Su Arıtıcı, Revir ve Dinlenme Alanı hazır kurulu, 6 temel araştırma açık başlar. İlk 24 saat ölümcül büyük kazalar kapalıdır; kısa rehberle gemiyi güvenle öğrenebilirsin.",
            DifficultyLevel.Hard => en
                ? "\n\n[BRUTAL IXION PROTOCOL]: Zero pre-unlocked tech, scarce reserves, high consumption, and lethal accidents after Hour 4. Every watt and every specialist decision counts."
                : "\n\n[ACIMASIZ IXION PROTOKOLÜ]: 0 açık teknoloji, kıt başlangıç stoğu, yüksek tüketim ve 4. saatten itibaren ölümcül iş/kriyo riskleri. Her watt ve her atama hayati önemdedir.",
            _ => en
                ? "\n\n[STANDARD WATCH]: Water Storage and Hydroponics Optimization are unlocked. First 12h grant a safe planning window — build Water Purifier and Lab in the order you choose."
                : "\n\n[STANDART NÖBET]: Su Tankı ve Sera Optimizasyonu açık başlar. İlk 12 saat güvenli planlama penceresi sunar — Su Arıtıcı ve Laboratuvar stratejini kendi sıranla kur."
        };

        string traitNote = trait switch
        {
            CaptainTrait.PirateVeteran => en
                ? "\n\n[CAPTAIN — FORMER RAIDER]: Raid hull damage -50%, extra salvage, and exclusive raider parley."
                : "\n\n[KAPTAN — ESKİ KORSAN]: Baskın hasarı -%50, ekstra ganimet ve özel korsan pazarlığı aktif.",
            CaptainTrait.Botanist => en
                ? "\n\n[CAPTAIN — MASTER BOTANIST]: Lower Hydroponics water draw, higher food yield, and bio-ice salvage."
                : "\n\n[KAPTAN — BOTANİK UZMANI]: Düşük sera su tüketimi, yüksek gıda verimi ve biyo-buz hasadı aktif.",
            CaptainTrait.ChiefEngineer => en
                ? "\n\n[CAPTAIN — CHIEF ENGINEER]: 2x build/repair speed and derelict reactor core salvage."
                : "\n\n[KAPTAN — BAŞ MÜHENDİS]: 2x inşa/onarım hızı ve enkaz çekirdek sökümü aktif.",
            _ => ""
        };

        return (title, core + diffNote + traitNote);
    }

    public static (string Title, string Body)? GetTechMilestoneLog(string techId, string lang)
    {
        bool en = lang == "en";
        return techId switch
        {
            "t_medbay" => (
                en ? "MEDBAY PROTOCOL ONLINE" : "REVİR PROTOKOLÜ AÇILDI",
                en ? "Trauma bays approved. Build a Medbay and staff high-INT medics to stop severe injuries from turning fatal."
                   : "Travma birimi onaylandı. Ağır yaralıların ölmesini önlemek için Revir kurup yüksek INT sıhhiyeciler ata."
            ),
            "t_radar" => (
                en ? "DEEP SPACE OPTICS READY" : "DERİN UZAY TARAMASI HAZIR",
                en ? "Radar schematics decoded. Watch for drifting derelicts — and keep Security ready for raider ambushes."
                   : "Radar şemaları çözüldü. Sürüklenen enkazları tarayabilirsin — ancak korsan pusularına karşı tetikte ol."
            ),
            "t_shuttle_bay" => (
                en ? "SHUTTLE HANGAR CERTIFIED" : "KEŞİF MEKİĞİ ONAYLANDI",
                en ? "External operations unlocked. High-STR and high-DEX away teams yield greater salvage with lower casualty risk."
                   : "Dış uzay operasyonları açıldı. Yüksek STR ve DEX'li ekipler daha fazla ganimet toplar ve daha az kayıp verir."
            ),
            "t_warp_drive" => (
                en ? "ALCUBIERRE FIELD STABILIZED" : "ALCUBIERRE ALANI STABİLİZE EDİLDİ",
                en ? "Warp Drive schematics complete! Build the drive and sustain 1500 Energy/h to burn toward New Earth."
                   : "Işık Hızı Motoru hazır! Motoru kur ve Yeni Dünya'ya sıçramak için saatlik 1500 Enerji sağla."
            ),
            "t_cryo_2" => (
                en ? "CRYO STASIS PERFECTION" : "KRİYO MÜKEMMELLİĞİ",
                en ? "Zero-loss cryo stasis achieved. Future thawed colonists awaken sharper with +1 bonus starting stat."
                   : "Sıfır kayıplı kriyo döngüsü tamamlandı. Bundan sonra uyandırılan koloniciler +1 bonus stat ile uyanacak."
            ),
            _ => null
        };
    }

    public static (string Title, string Body) GetNewEarthMilestone(int percentMark, string lang)
    {
        bool en = lang == "en";
        return percentMark switch
        {
            25 => (
                en ? "SECTOR II // OUTER BELT DRIFT (25%)" : "SEKTÖR II // DIŞ KUŞAK SÜRÜKLENMESİ (%25)",
                en ? "Aegis-IV clears the outer debris field. Hull sensors register micro-meteor showers ahead — keep Repair and Shield systems ready."
                   : "Aegis-IV dış enkaz kuşağını aştı. Gövde sensörleri ileride mikro-meteor fırtınaları saptıyor — Onarım ve Kalkan sistemlerini hazır tut."
            ),
            50 => (
                en ? "SECTOR III // THE SILENT NEBULA (50%)" : "SEKTÖR III // SESSİZ BULUTSU (%50)",
                en ? "Halfway to New Earth. Ionized nebula dust strains the power grid and weighs heavily on crew morale."
                   : "Yeni Dünya yolunun yarısındasın. İyonize bulutsu tozu enerji şebekesini zorluyor ve mürettebat moralini aşağı çekiyor."
            ),
            75 => (
                en ? "SECTOR IV // WRECK OF UNV BOREALIS (75%)" : "SEKTÖR IV // KARDEŞ GEMİ BOREALIS ENKAZI (%75)",
                en ? "Long-range optics pass the frozen hulk of sister ark UNV Borealis. Aegis-IV may be humanity's final ark."
                   : "Uzun menzilli optikler kardeş gemi KSG Borealis'in donmuş enkazının yanından geçti. Aegis-IV insanlığın kalan tek gemisi olabilir."
            ),
            _ => (
                en ? "FINAL APPROACH // NEW EARTH BEACON (90%)" : "SON YAKLAŞIM // YENİ DÜNYA SİNYALİ (%90)",
                en ? "Spectroscopy confirms liquid oceans and breathable atmosphere ahead. Hold the hull together for the final burn!"
                   : "Spektroskopi ileride sıvı okyanuslar ve solunabilir atmosfer doğruladı. Son warp sıçraması için gövdeyi ayakta tut!"
            )
        };
    }

    public static string GetFailureEpitaph(string reasonKey, string lang)
    {
        bool en = lang == "en";
        return reasonKey switch
        {
            "starvation" => en
                ? "Food reserves dropped to zero. The corridors of UNV Aegis-IV fell silent as starvation claimed the last watch shift."
                : "Gıda stokları tamamen tükendi. KSG Aegis-IV koridorları açlığın son nöbetçileri de teslim almasıyla sessizliğe gömüldü.",
            "oxygen" => en
                ? "Life support failed to hold atmospheric pressure. Oxygen depleted across every deck."
                : "Yaşam destek kabin basıncını koruyamadı. Oksijen tüm güvertelerde tükenerek görevi sonlandırdı.",
            "cryo_collapse" => en
                ? "The Cryo Vault suffered catastrophic thermal failure. Every frozen colonist was lost in the dark."
                : "Kriyo Uyku Salonu termal çöküş yaşadı. Dondurulmuş kolonicilerin tamamı karanlıkta kaybedildi.",
            "hull_failure" => en
                ? "Every ship system went dark under cascading hull damage. UNV Aegis-IV is now an empty derelict."
                : "Zincirleme gövde hasarıyla tüm sistemler çöktü. KSG Aegis-IV artık sürüklenen bir enkaza dönüştü.",
            "scrap_lock" => en
                ? "With zero Scrap and broken Debris Catchers, further hull repairs became mathematically impossible."
                : "Sıfır hurda ve bozuk yakalayıcılarla gövde onarımı matematiksel olarak imkansızlaştı.",
            "crew_wiped" => en
                ? "The last awake crew member perished on duty. No one remains to steer the ark or wake the vault."
                : "Son uyanık mürettebat üyesi de görev başında hayatını kaybetti. Gemiyi yönetecek kimse kalmadı.",
            _ => en
                ? "The ark's voyage ended in the silent void."
                : "Koloni gemisinin yolculuğu derin uzayın sessizliğinde sona erdi."
        };
    }

    /// <summary>
    /// 5-step short guided tutorial for Easy mode (skippable anytime).
    /// </summary>
    public static List<(string Id, string TitleTr, string TitleEn, string DescTr, string DescEn)> EasyTutorialSteps => new()
    {
        (
            "tut_lab",
            "Adım 1/5: Laboratuvar Kur",
            "Step 1/5: Build Research Lab",
            "Ü5 veya A5 boş bölmesine tıkla (veya [B]) ve Laboratuvar inşa et. İnşaat ve araştırma artık aynı anda yürüyebilir!",
            "Click empty bay Ü5/A5 (or press [B]) to build a Research Lab. Construction & R&D now run in parallel!"
        ),
        (
            "tut_optimize",
            "Adım 2/5: Uzmanları Yerleştir",
            "Step 2/5: Optimize Specialists",
            "Mürettebat [G] ekranını aç ve '★ Uzmanları Otomatik Yerleştir' butonuna tıkla. STR/DEX/INT doğru odalara yerleşir.",
            "Open Crew [G] and click '★ Auto-Optimize Specialists' so STR/DEX/INT profiles match their stations."
        ),
        (
            "tut_tech",
            "Adım 3/5: İlk Araştırmayı Başlat",
            "Step 3/5: Launch First Research",
            "Laboratuvar bitince Ar-Ge [T] ekranını aç (5 dal, 48 teknoloji) ve stratejine uygun ilk araştırmayı başlat.",
            "Once Lab finishes, open Tech [T] (5 branches, 48 techs) and start your first technology."
        ),
        (
            "tut_cryo",
            "Adım 4/5: Kriyodan Kolonist Uyandır",
            "Step 4/5: Thaw a Cryo Colonist",
            "Soldaki Kriyo Salonu'na tıkla, 3 dondurulmuş aday kapsül dosyasını incele ve ihtiyacına uygun 1 kolonisti uyandır.",
            "Select the Cryo Vault on the left, review 3 frozen candidate dossiers, and thaw 1 colonist."
        ),
        (
            "tut_radar",
            "Adım 5/5: Derin Uzay Radarı Kur",
            "Step 5/5: Build Deep Space Radar",
            "Tarama & Savunma dalından Radarı açıp kur; enkazlar, tüccarlar ve acil sinyallerle gemiyi büyüt!",
            "Unlock and build Deep Space Radar from Scan & Defense to discover derelicts, traders, and distress pods!"
        )
    };

    public static List<(string Id, string Tr, string En)> OnboardingDirectives => new()
    {
        ("dir_water", "1. Su Arıtıcı kur ve DEX personeli ata", "1. Build a Water Purifier & assign DEX crew"),
        ("dir_lab", "2. Boş bölmeye Laboratuvar kur", "2. Build a Research Lab in an empty bay"),
        ("dir_tech", "3. İlk teknoloji araştırmasını tamamla", "3. Complete your first technology"),
        ("dir_radar", "4. Derin Uzay Radarı kur", "4. Construct Deep Space Radar")
    };
}
