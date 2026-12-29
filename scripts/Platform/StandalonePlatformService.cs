using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace SpaceshipSurvival2D.Platform;

/// <summary>
/// Offline/standalone platform service persisting achievements locally under user://achievements.json.
/// </summary>
public sealed class StandalonePlatformService : IPlatformService
{
    private const string AchievementsFile = "user://achievements.json";
    private readonly HashSet<string> _unlocked = new();

    public string PlatformName => "Standalone";
    public bool IsSteamRunning => false;
    public bool IsOverlayActive => false;

    public event Action<bool>? OverlayToggled;
    public event Action<string>? AchievementUnlocked;

    public bool Initialize()
    {
        LoadLocal();
        return true;
    }

    public void RunCallbacks()
    {
        // No external callbacks in standalone mode; keep event referenced cleanly.
        _ = OverlayToggled;
    }

    public void Shutdown()
    {
        SaveLocal();
    }

    public bool UnlockAchievement(string achievementId)
    {
        if (string.IsNullOrEmpty(achievementId)) return false;
        if (!_unlocked.Add(achievementId)) return false;
        SaveLocal();
        AchievementUnlocked?.Invoke(achievementId);
        return true;
    }

    public bool IsAchievementUnlocked(string achievementId) => _unlocked.Contains(achievementId);

    public IReadOnlyCollection<string> GetUnlockedAchievements() => _unlocked;

    public void SetRichPresence(string key, string value)
    {
        // No-op in standalone mode
    }

    public string GetCloudSaveRoot() => "user://";

    private void LoadLocal()
    {
        if (!FileAccess.FileExists(AchievementsFile)) return;
        try
        {
            using var f = FileAccess.Open(AchievementsFile, FileAccess.ModeFlags.Read);
            if (f == null) return;
            var list = JsonSerializer.Deserialize<List<string>>(f.GetAsText());
            if (list == null) return;
            foreach (var id in list) _unlocked.Add(id);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Standalone achievements load failed: {ex.Message}");
        }
    }

    private void SaveLocal()
    {
        try
        {
            string tmp = AchievementsFile + ".tmp";
            using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
            {
                f?.StoreString(JsonSerializer.Serialize(new List<string>(_unlocked)));
            }
            string absTmp = ProjectSettings.GlobalizePath(tmp);
            string absDst = ProjectSettings.GlobalizePath(AchievementsFile);
            DirAccess.RenameAbsolute(absTmp, absDst);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Standalone achievements save failed: {ex.Message}");
        }
    }
}
