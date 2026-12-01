using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Undermound.Game;

/// <summary>
/// Resolution and interface scale. Windowed, the resolution is the window's size; fullscreen, the
/// window fills the screen and the 3D view renders at the chosen resolution (lower is faster),
/// while the interface stays sharp. The interface scale enlarges or shrinks every panel and label.
/// </summary>
public static class DisplayPrefs
{
    public static readonly Vector2I[] Sizes =
    {
        new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160),
    };

    public static readonly float[] UiScales = { 0.75f, 0.85f, 1f, 1.15f, 1.25f, 1.5f, 1.75f, 2f };

    private static Vector2I _appliedSize;
    private static bool _appliedFullscreen;

    private static bool Headless => DisplayServer.GetName() == "headless";

    private static Vector2I Screen => DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen());

    /// <summary>The sizes that fit this screen ("" means the game's default window).</summary>
    public static List<Vector2I> Available()
    {
        if (Headless) return Sizes.ToList();
        var screen = Screen;
        var fit = Sizes.Where(s => s.X <= screen.X && s.Y <= screen.Y).ToList();
        if (!fit.Contains(screen)) fit.Add(screen);
        return fit.OrderBy(s => s.X * s.Y).ToList();
    }

    public static string Key(Vector2I size) => $"{size.X}x{size.Y}";

    public static string Name(Vector2I size) => $"{size.X} × {size.Y}";

    public static Vector2I? Parse(string key)
    {
        var parts = key.Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w > 0 && h > 0
            ? new Vector2I(w, h) : null;
    }

    public static string ScaleName(float scale) => $"{scale * 100:0}%";

    public static void Apply(bool fullscreen, string resolution, float uiScale)
    {
        if (Headless) return;
        var root = ((SceneTree)Engine.GetMainLoop()).Root;
        root.ContentScaleFactor = Math.Clamp(uiScale, 0.5f, 3f);

        var mode = fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != mode) DisplayServer.WindowSetMode(mode);

        var screen = Screen;
        var chosen = Parse(resolution);
        if (fullscreen)
        {
            root.Scaling3DScale = chosen is { } c ? Math.Clamp(c.Y / (float)screen.Y, 0.25f, 1f) : 1f;
        }
        else
        {
            root.Scaling3DScale = 1f;
            // The default window is 1600 × 900 pixels, which is tiny on a Retina screen: start at the
            // largest 16:9 size that fits comfortably instead.
            if (chosen == null && !_started) chosen = Fitting(DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen()).Size);
            // Resize only when the choice changes, so moving a volume slider never snaps the window back.
            if (chosen is { } size && (size != _appliedSize || _appliedFullscreen))
            {
                size = new Vector2I(Math.Min(size.X, screen.X), Math.Min(size.Y, screen.Y));
                DisplayServer.WindowSetSize(size);
                var origin = DisplayServer.ScreenGetPosition(DisplayServer.WindowGetCurrentScreen());
                DisplayServer.WindowSetPosition(origin + (screen - size) / 2);
                _appliedSize = size;
            }
        }
        _appliedFullscreen = fullscreen;
        if (!_started)
        {
            // Opened from Finder while another app is in front, the window can start behind it.
            DisplayServer.WindowMoveToForeground();
            _started = true;
        }
    }

    private static bool _started;

    private static Vector2I Fitting(Vector2I usable)
    {
        var room = new Vector2I((int)(usable.X * 0.85f), (int)(usable.Y * 0.85f));
        int w = Math.Min(room.X, room.Y * 16 / 9);
        return new Vector2I(w, w * 9 / 16);
    }

    /// <summary>A labelled drop-down row; <paramref name="chosen"/> gets the picked index.</summary>
    public static OptionButton Options(IEnumerable<string> items, int selected, Action<int> chosen)
    {
        var opt = new OptionButton { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(200, 0) };
        foreach (var item in items) opt.AddItem(item);
        opt.Selected = Math.Max(0, selected);
        opt.ItemSelected += i => chosen((int)i);
        return opt;
    }
}
