using System;
using System.Text.Json;
using Godot;

namespace SpaceshipSurvival2D.Core;

public enum DisplayWindowMode
{
    Windowed = 0,
    BorderlessFullscreen = 1,
    ExclusiveFullscreen = 2
}

public sealed class GameSettingsData
{
    public int SettingsVersion { get; set; } = 2;
    public DisplayWindowMode WindowMode { get; set; } = DisplayWindowMode.Windowed;
    public bool VsyncEnabled { get; set; } = true;
    public int UiScalePercent { get; set; } = 100; // 85..135
    public float MasterVolume { get; set; } = 0.85f; // 0..1
    public float SfxVolume { get; set; } = 0.85f; // 0..1
    public string Language { get; set; } = "tr"; // "tr" | "en"
    public bool AutoPauseOnOverlay { get; set; } = true;
    public bool AutoPauseOnModal { get; set; } = true;
    public bool AutoPauseOnAlert { get; set; } = true;
}

public sealed class SettingsService
{
    private const string SettingsPath = "user://settings.json";

    public GameSettingsData Current { get; private set; } = new();
    public event Action? SettingsChanged;

    public void LoadAndApply(Window? rootWindow)
    {
        if (FileAccess.FileExists(SettingsPath))
        {
            try
            {
                using var f = FileAccess.Open(SettingsPath, FileAccess.ModeFlags.Read);
                if (f != null)
                {
                    var loaded = JsonSerializer.Deserialize<GameSettingsData>(f.GetAsText());
                    if (loaded != null)
                    {
                        if (loaded.SettingsVersion < 2)
                        {
                            loaded.AutoPauseOnModal = true;
                            loaded.AutoPauseOnAlert = true;
                            loaded.SettingsVersion = 2;
                        }
                        Current = loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"Ayarlar okunamadı, varsayılanlara dönüldü: {ex.Message}");
                Current = new GameSettingsData();
            }
        }

        Current.UiScalePercent = Math.Clamp(Current.UiScalePercent, 85, 135);
        Current.MasterVolume = Mathf.Clamp(Current.MasterVolume, 0f, 1f);
        Current.SfxVolume = Mathf.Clamp(Current.SfxVolume, 0f, 1f);
        if (Current.Language is not ("tr" or "en")) Current.Language = "tr";

        ApplyRuntime(rootWindow);
    }

    public void ApplyRuntime(Window? rootWindow)
    {
        LocalizationService.SetLanguage(Current.Language);

        if (DisplayServer.GetName() != "headless")
        {
            DisplayServer.WindowMode targetMode = Current.WindowMode switch
            {
                DisplayWindowMode.BorderlessFullscreen => DisplayServer.WindowMode.Fullscreen,
                DisplayWindowMode.ExclusiveFullscreen => DisplayServer.WindowMode.ExclusiveFullscreen,
                _ => DisplayServer.WindowMode.Windowed
            };
            if (DisplayServer.WindowGetMode() != targetMode)
            {
                DisplayServer.WindowSetMode(targetMode);
            }

            DisplayServer.WindowSetVsyncMode(
                Current.VsyncEnabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);

            if (rootWindow != null)
            {
                rootWindow.ContentScaleFactor = Current.UiScalePercent / 100f;
            }
        }

        int masterIdx = AudioServer.GetBusIndex("Master");
        if (masterIdx >= 0)
        {
            AudioServer.SetBusMute(masterIdx, Current.MasterVolume <= 0.001f);
            AudioServer.SetBusVolumeDb(masterIdx, Mathf.LinearToDb(Mathf.Max(0.0001f, Current.MasterVolume)));
        }

        SettingsChanged?.Invoke();
    }

    public void Save()
    {
        try
        {
            string tmp = SettingsPath + ".tmp";
            string json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
            {
                f?.StoreString(json);
            }
            DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(tmp), ProjectSettings.GlobalizePath(SettingsPath));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Ayarlar kaydedilemedi: {ex.Message}");
        }
    }
}
