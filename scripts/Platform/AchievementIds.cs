using System.Collections.Generic;

namespace SpaceshipSurvival2D.Platform;

public sealed record AchievementMeta(string Id, string TitleTr, string TitleEn, string DescTr, string DescEn);

public static class AchievementIds
{
    public const string FirstModule = "ACH_FIRST_MODULE";
    public const string FirstUpgrade = "ACH_FIRST_UPGRADE";
    public const string FirstTech = "ACH_FIRST_TECH";
    public const string Tier5Tech = "ACH_TIER5_TECH";
    public const string Survive24H = "ACH_SURVIVE_24H";
    public const string Survive168H = "ACH_SURVIVE_168H";
    public const string ZeroDeaths72H = "ACH_ZERO_DEATHS_72H";
    public const string HealColonist = "ACH_HEAL_COLONIST";
    public const string RepelPirates = "ACH_REPEL_PIRATES";
    public const string FirstExpedition = "ACH_FIRST_EXPEDITION";
    public const string ExpandHull = "ACH_EXPAND_HULL";
    public const string ReachNewEarth = "ACH_REACH_NEW_EARTH";

    public static readonly IReadOnlyDictionary<string, AchievementMeta> Catalog =
        new Dictionary<string, AchievementMeta>
        {
            [FirstModule] = new(FirstModule, "İlk Modül", "First Module", "Boş bir güverte bölmesine ilk modülü inşa et.", "Construct your first module in an empty bay."),
            [FirstUpgrade] = new(FirstUpgrade, "Gelişmiş Mühendislik", "Advanced Engineering", "Herhangi bir modülü yükselt.", "Upgrade any ship module."),
            [FirstTech] = new(FirstTech, "Bilimsel Atılım", "Scientific Breakthrough", "İlk teknoloji araştırmasını tamamla.", "Complete your first research technology."),
            [Tier5Tech] = new(Tier5Tech, "İleri Uygarlık", "End-Game Tech", "5. Aşama bir teknoloji aç.", "Unlock any Tier 5 technology."),
            [Survive24H] = new(Survive24H, "İlk Gün", "First Day", "Derin uzayda 24 saat hayatta kal.", "Survive 24 in-game hours in deep space."),
            [Survive168H] = new(Survive168H, "Bir Hafta", "One Full Week", "Derin uzayda 1 hafta (168 saat) hayatta kal.", "Survive one full week (168 hours) in deep space."),
            [ZeroDeaths72H] = new(ZeroDeaths72H, "Kusursuz Nöbet", "Flawless Watch", "300 kolonicinin tamamını koruyarak 72 saat dayan.", "Survive 72 hours with all 300 colonists alive."),
            [HealColonist] = new(HealColonist, "Hayat Kurtarıcı", "Lifesaver", "Revirde yaralı bir kolonisti iyileştir.", "Heal an injured colonist in the Medbay."),
            [RepelPirates] = new(RepelPirates, "Korsan Avcısı", "Pirate Repeller", "Bir korsan saldırısını başarıyla püskürt.", "Successfully repel a pirate ambush."),
            [FirstExpedition] = new(FirstExpedition, "Dış Görev", "Away Team", "İlk keşif mekiği görevini tamamla.", "Complete your first shuttle expedition."),
            [ExpandHull] = new(ExpandHull, "Gövde Genişletme", "Hull Expansion", "Kilitli gövde genişletme bölmesini aç.", "Pressurize and unlock a hull expansion bay."),
            [ReachNewEarth] = new(ReachNewEarth, "Yeni Yuva", "New Home", "Yeni Dünya modunda hedefe %100 ulaş.", "Reach New Earth in Story Mode.")
        };
}
