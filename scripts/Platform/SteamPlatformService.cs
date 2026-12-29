#if STEAM_BUILD
using System;
using System.Collections.Generic;
using Godot;

namespace SpaceshipSurvival2D.Platform;

/// <summary>
/// Steamworks adapter skeleton compiled only when STEAM_BUILD is defined.
/// Wire Facepunch.Steamworks or Steamworks.NET calls inside the marked regions once AppID & SDK are approved.
/// Falls back cleanly to local achievement cache if Steam client is unavailable.
/// </summary>
public sealed class SteamPlatformService : IPlatformService
{
    public const uint PlaceholderAppId = 480; // Spacewar test AppID — replace with official Steam Direct AppID!

    private readonly StandalonePlatformService _fallback = new();
    private bool _initialized;
    private bool _overlayActive;

    public string PlatformName => _initialized ? "Steam" : "Steam (Fallback)";
    public bool IsSteamRunning => _initialized;
    public bool IsOverlayActive => _overlayActive;

    public event Action<bool>? OverlayToggled;
    public event Action<string>? AchievementUnlocked;

    public bool Initialize()
    {
        _fallback.Initialize();
        try
        {
            // TODO (Steamworks SDK):
            // Steamworks.SteamClient.Init(OfficialAppId, true);
            // Steamworks.SteamFriends.OnGameOverlayActivated += OnSteamOverlayActivated;
            // _initialized = Steamworks.SteamClient.IsValid;
            _initialized = false;
            GD.Print("[SteamPlatformService] STEAM_BUILD aktif ancak SDK bağlanmadı; Standalone yedeğine düşülüyor.");
            return _initialized;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SteamPlatformService] Steam init başarısız: {ex.Message}");
            _initialized = false;
            return false;
        }
    }

    private void OnSteamOverlayActivated(bool active)
    {
        _overlayActive = active;
        OverlayToggled?.Invoke(active);
    }

    public void RunCallbacks()
    {
        if (!_initialized) return;
        // TODO (Steamworks SDK): Steamworks.SteamClient.RunCallbacks();
    }

    public void Shutdown()
    {
        _fallback.Shutdown();
        if (!_initialized) return;
        // TODO (Steamworks SDK): Steamworks.SteamClient.Shutdown();
        _initialized = false;
    }

    public bool UnlockAchievement(string achievementId)
    {
        bool newlyUnlocked = _fallback.UnlockAchievement(achievementId);
        if (_initialized)
        {
            // TODO (Steamworks SDK):
            // var ach = new Steamworks.Data.Achievement(achievementId);
            // if (!ach.State) ach.Trigger();
        }
        if (newlyUnlocked) AchievementUnlocked?.Invoke(achievementId);
        return newlyUnlocked;
    }

    public bool IsAchievementUnlocked(string achievementId) => _fallback.IsAchievementUnlocked(achievementId);

    public IReadOnlyCollection<string> GetUnlockedAchievements() => _fallback.GetUnlockedAchievements();

    public void SetRichPresence(string key, string value)
    {
        if (!_initialized) return;
        // TODO (Steamworks SDK): Steamworks.SteamFriends.SetRichPresence(key, value);
    }

    public string GetCloudSaveRoot() => "user://";
}
#endif
