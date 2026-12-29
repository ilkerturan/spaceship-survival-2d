using System;
using Godot;

namespace SpaceshipSurvival2D.Data;

public static class CrewNames
{
    private static readonly string[] FirstNames =
    {
        "Deniz", "Elif", "Kaan", "Selin", "Mert", "Defne", "Arda", "Zeynep",
        "Emre", "Ece", "Baran", "Nil", "Kerem", "Ceren", "Umut", "Derin",
        "Ozan", "Aslı", "Bora", "İrem", "Alp", "Duru", "Can", "Lina",
        "Sarp", "Maya", "Ege", "Ada", "Kuzey", "Nehir", "Tuna", "Pelin",
        "Rüzgar", "Sude", "Yiğit", "Alya", "Doruk", "Beren", "Atlas", "Güneş"
    };

    private static readonly string[] LastNames =
    {
        "Yılmaz", "Kaya", "Demir", "Çelik", "Şahin", "Yıldız", "Aydın", "Arslan",
        "Aksoy", "Korkmaz", "Öztürk", "Karaca", "Polat", "Kurt", "Erdoğan", "Koç",
        "Vural", "Alkan", "Tekin", "Sönmez", "Bayrak", "Turan", "Bilgin", "Yalçın"
    };

    private static readonly Color[] SkinTones =
    {
        Color.FromHtml("#f5d0b5"),
        Color.FromHtml("#e8b490"),
        Color.FromHtml("#d49a73"),
        Color.FromHtml("#b87a52"),
        Color.FromHtml("#8d5536")
    };

    private static readonly Color[] HairColors =
    {
        Color.FromHtml("#1e293b"),
        Color.FromHtml("#3f2a1d"),
        Color.FromHtml("#713f12"),
        Color.FromHtml("#92400e"),
        Color.FromHtml("#cbd5e1"),
        Color.FromHtml("#7f1d1d")
    };

    public static (string Name, string Callsign, Color Skin, Color Hair) CreateIdentity(int index)
    {
        int i = Math.Abs(index);
        string first = FirstNames[i % FirstNames.Length];
        string last = LastNames[(i * 7 + 3) % LastNames.Length];
        return (
            $"{first} {last}",
            first,
            SkinTones[i % SkinTones.Length],
            HairColors[(i * 3 + 1) % HairColors.Length]
        );
    }

    /// <summary>
    /// Rolls a fixed 6-point starting budget (avg 2+2+2 = 6) with clear archetype strengths & weaknesses so 6 + 19 level-ups = 25 total stats!
    /// </summary>
    public static (int Str, int Dex, int Int, PawnArchetype Archetype, PawnTrait Trait) RollInitialStats(Random rng, bool isCryoCivilian = false)
    {
        PawnArchetype arch;
        int str, dex, intel;

        if (isCryoCivilian)
        {
            arch = PawnArchetype.CryoCivilian;
            int roll = rng.Next(4);
            (str, dex, intel) = roll switch
            {
                0 => (3, 2, 1),
                1 => (1, 3, 2),
                2 => (1, 2, 3),
                _ => (2, 2, 2)
            };
        }
        else
        {
            int pick = rng.Next(100);
            if (pick < 28)
            {
                arch = PawnArchetype.HeavyRig;
                (str, dex, intel) = rng.Next(3) switch
                {
                    0 => (4, 1, 1),
                    1 => (3, 2, 1),
                    _ => (3, 1, 2)
                };
            }
            else if (pick < 58)
            {
                arch = PawnArchetype.Technician;
                (str, dex, intel) = rng.Next(3) switch
                {
                    0 => (1, 4, 1),
                    1 => (2, 3, 1),
                    _ => (1, 3, 2)
                };
            }
            else if (pick < 82)
            {
                arch = PawnArchetype.Specialist;
                (str, dex, intel) = rng.Next(3) switch
                {
                    0 => (1, 1, 4),
                    1 => (1, 2, 3),
                    _ => (2, 1, 3)
                };
            }
            else
            {
                arch = PawnArchetype.Generalist;
                (str, dex, intel) = (2, 2, 2);
            }
        }

        PawnTrait trait = rng.NextDouble() < 0.42
            ? PawnTrait.None
            : (PawnTrait)rng.Next(1, 7);

        return (str, dex, intel, arch, trait);
    }

    public static CryoCandidate CreateCryoCandidate(Random rng, int podNumber)
    {
        int seed = rng.Next(1, 100000);
        var (name, callsign, _, _) = CreateIdentity(seed);
        var (str, dex, intel, arch, trait) = RollInitialStats(rng, isCryoCivilian: rng.NextDouble() < 0.55);
        return new CryoCandidate
        {
            Id = $"cryo_{podNumber}_{seed}",
            PodCode = $"P-{podNumber:D3}",
            Name = name,
            Callsign = callsign,
            Archetype = arch,
            Str = str,
            Dex = dex,
            Int = intel,
            Trait = trait,
            ColorSeed = seed
        };
    }

    public static string TraitLabel(PawnTrait trait, string lang)
    {
        bool en = lang == "en";
        return trait switch
        {
            PawnTrait.Optimist => en ? "Optimist (+Mood)" : "İyimser (+Moral)",
            PawnTrait.Claustrophobic => en ? "Claustrophobic (-Low Mood Eff.)" : "Klostrofobik (Düşük Moralde Yavaş)",
            PawnTrait.VeteranMiner => en ? "Void Rig Veteran (+15% Build/Scav)" : "Enkaz Kıdemlisi (+%15 İnşa/Topla)",
            PawnTrait.Tireless => en ? "Tireless (+10% Work Speed)" : "Yorulmaz (+%10 Çalışma Hızı)",
            PawnTrait.Meticulous => en ? "Meticulous (-26% Accident Risk)" : "Titiz (-%26 Kaza Riski)",
            PawnTrait.Fragile => en ? "Fragile (+32% Injury Risk)" : "Hassas (+%32 Yaralanma Riski)",
            _ => en ? "Standard Profile" : "Standart Profil"
        };
    }
}
