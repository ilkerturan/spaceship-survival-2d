using System;
using System.Collections.Generic;

namespace SpaceshipSurvival2D.Platform;

/// <summary>
/// Platform abstraction isolating Steamworks API from core gameplay logic (SOLID DIP).
/// Standalone builds use StandalonePlatformService; Steam builds compile with -p:DefineConstants=STEAM_BUILD.
/// </summary>
public interface IPlatformService
{
    string PlatformName { get; }
    bool IsSteamRunning { get; }
    bool IsOverlayActive { get; }

    event Action<bool>? OverlayToggled;
    event Action<string>? AchievementUnlocked;

    bool Initialize();
    void RunCallbacks();
    void Shutdown();

    bool UnlockAchievement(string achievementId);
    bool IsAchievementUnlocked(string achievementId);
    IReadOnlyCollection<string> GetUnlockedAchievements();

    void SetRichPresence(string key, string value);
    string GetCloudSaveRoot();
}

public static class PlatformRegistry
{
    public static IPlatformService CreateDefault()
    {
#if STEAM_BUILD
        var steam = new SteamPlatformService();
        if (steam.Initialize()) return steam;
#endif
        var standalone = new StandalonePlatformService();
        standalone.Initialize();
        return standalone;
    }
}
