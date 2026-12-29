using System;
using System.Collections.Generic;
using Godot;
using SpaceshipSurvival2D.Data;

namespace SpaceshipSurvival2D.UI;

public static class UiTheme
{
    public static readonly Color BgDarkest = Color.FromHtml("#060a14");
    public static readonly Color BgPanel = new(0.045f, 0.07f, 0.13f, 0.93f);
    public static readonly Color BgCard = new(0.075f, 0.115f, 0.195f, 0.96f);
    public static readonly Color BorderDefault = Color.FromHtml("#22304a");
    public static readonly Color NeonBlue = Color.FromHtml("#38bdf8");
    public static readonly Color NeonGreen = Color.FromHtml("#4ade80");
    public static readonly Color NeonRed = Color.FromHtml("#f87171");
    public static readonly Color NeonAmber = Color.FromHtml("#fbbf24");
    public static readonly Color NeonPurple = Color.FromHtml("#c084fc");
    public static readonly Color TextPrimary = Color.FromHtml("#e2e8f0");
    public static readonly Color TextMuted = Color.FromHtml("#94a3b8");

    private static readonly Dictionary<string, Texture2D?> ImageCache = new();
    private static readonly Dictionary<string, StyleBoxFlat> StyleCache = new();

    public static StyleBoxFlat MakePanelStyle(Color? bg = null, Color? border = null, int radius = 8, int padH = 10, int padV = 8, int borderWidth = 1)
    {
        Color bgCol = bg ?? BgPanel;
        Color bdCol = border ?? BorderDefault;
        string key = $"{bgCol.ToRgba32()}_{bdCol.ToRgba32()}_{radius}_{padH}_{padV}_{borderWidth}";
        if (StyleCache.TryGetValue(key, out var cached)) return cached;

        var box = new StyleBoxFlat
        {
            BgColor = bgCol,
            BorderColor = bdCol,
            BorderWidthBottom = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV
        };
        StyleCache[key] = box;
        return box;
    }

    public static Button MakeButton(string text, Color? accent = null, bool active = false, int fontSize = 14)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.All,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        Color border = accent ?? BorderDefault;
        Color normalBg = active
            ? new Color(border.R, border.G, border.B, 0.28f)
            : new Color(0.08f, 0.12f, 0.21f, 0.94f);
        Color hoverBg = new(border.R, border.G, border.B, active ? 0.38f : 0.22f);
        Color pressedBg = new(border.R, border.G, border.B, 0.45f);

        btn.AddThemeStyleboxOverride("normal", MakePanelStyle(normalBg, active ? border : BorderDefault, 6, 10, 6));
        btn.AddThemeStyleboxOverride("hover", MakePanelStyle(hoverBg, border, 6, 10, 6));
        btn.AddThemeStyleboxOverride("pressed", MakePanelStyle(pressedBg, border, 6, 10, 6));
        btn.AddThemeStyleboxOverride("focus", MakePanelStyle(hoverBg, NeonBlue, 6, 10, 6, borderWidth: 2));
        btn.AddThemeStyleboxOverride("disabled", MakePanelStyle(new Color(0.05f, 0.08f, 0.14f, 0.6f), new Color(0.15f, 0.2f, 0.3f, 0.5f), 6, 10, 6));

        btn.AddThemeColorOverride("font_color", active ? Colors.White : TextPrimary);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_focus_color", Colors.White);
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.45f, 0.5f, 0.6f));
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        return btn;
    }

    public static Label MakeLabel(string text, int fontSize = 14, Color? color = null)
    {
        var lbl = new Label { Text = text };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", color ?? TextPrimary);
        return lbl;
    }

    /// <summary>
    /// Export-safe (.pck compatible) texture loader.
    /// Respects AssetPolicy.UseExternalImages so external/AI images stay disabled until legal/license review completes.
    /// </summary>
    public static Texture2D? LoadEventTexture(string? resPath)
    {
        if (!AssetPolicy.UseExternalImages || string.IsNullOrEmpty(resPath)) return null;
        if (ImageCache.TryGetValue(resPath, out var cached)) return cached;

        Texture2D? tex = null;
        if (ResourceLoader.Exists(resPath))
        {
            tex = GD.Load<Texture2D>(resPath);
        }

        if (tex == null && FileAccess.FileExists(resPath))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(resPath);
            if (bytes.Length > 0)
            {
                var img = new Image();
                Error err = resPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    ? img.LoadPngFromBuffer(bytes)
                    : resPath.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
                        ? img.LoadWebpFromBuffer(bytes)
                        : img.LoadJpgFromBuffer(bytes);
                if (err == Error.Ok)
                {
                    tex = ImageTexture.CreateFromImage(img);
                }
            }
        }

        ImageCache[resPath] = tex;
        return tex;
    }
}
