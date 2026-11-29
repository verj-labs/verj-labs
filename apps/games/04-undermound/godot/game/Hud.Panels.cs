using System;
using System.Collections.Generic;
using Godot;

namespace Undermound.Game;

/// <summary>
/// The parts of the interface added for the beta: menus in the modal panel, the ant info panel,
/// the tutorial guide and short notices ("Colony saved").
/// </summary>
public partial class Hud
{
    private PanelContainer _antBox = null!, _guideBox = null!, _toastBox = null!;
    private Label _antText = null!, _guideTitle = null!, _guideText = null!, _guideStep = null!, _toast = null!;
    private Button _guideNext = null!;
    private Action? _onGuideNext, _onGuideSkip;
    private double _toastUntil;

    /// <summary>What Esc does while a menu is open (go back, or close); null when Esc should do nothing.</summary>
    public Action? ModalBack { get; private set; }

    // ---------- menus ----------

    /// <summary>
    /// Show a menu: a title, some text, optional extra content (sliders, lists) and a column of buttons.
    /// </summary>
    public void OpenMenu(string title, string? body, IEnumerable<(string Label, Action Act)> buttons,
                         Action? back = null, Color? titleColour = null, Control? extra = null, int width = 560)
    {
        foreach (var child in _modalBody.GetChildren())
        {
            _modalBody.RemoveChild(child);
            child.QueueFree();
        }
        _modal.CustomMinimumSize = new Vector2(width, 0);
        var t = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center };
        t.AddThemeColorOverride("font_color", titleColour ?? Accent);
        t.AddThemeFontOverride("font", FieldGuide.Heading);
        t.AddThemeFontSizeOverride("font_size", 40);
        _modalBody.AddChild(t);
        if (!string.IsNullOrEmpty(body))
        {
            var b = new Label { Text = body, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(width - 70, 0) };
            b.AddThemeColorOverride("font_color", Ink);
            b.AddThemeFontSizeOverride("font_size", 17);
            _modalBody.AddChild(b);
        }
        if (extra != null) _modalBody.AddChild(extra);
        var col = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        col.AddThemeConstantOverride("separation", 8);
        _modalBody.AddChild(col);
        foreach (var (label, act) in buttons)
        {
            var btn = MakeButton(label, act);
            btn.AddThemeFontSizeOverride("font_size", 20);
            btn.CustomMinimumSize = new Vector2(300, 0);
            col.AddChild(btn);
        }
        ModalBack = back;
        _modal.Visible = true;
        _modal.ResetSize();
    }

    public void CloseModal()
    {
        _modal.Visible = false;
        ModalBack = null;
        SetChromeVisible(true);
    }

    /// <summary>Hide the colony panels behind the title screen; they come back when a menu closes.</summary>
    public void SetChromeVisible(bool on)
    {
        _info.Visible = on;
        _logBox.Visible = on;
        _prio.Visible = on;
        _bar.Visible = on;
        if (!on) _hint.Visible = false;
    }

    /// <summary>A labelled slider row for settings.</summary>
    public static HSlider SliderRow(Control parent, string name, float value, Action<float> changed)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        var label = Text(row);
        label.Text = name;
        label.CustomMinimumSize = new Vector2(150, 0);
        var s = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = value, CustomMinimumSize = new Vector2(260, 24), FocusMode = Control.FocusModeEnum.None };
        var pct = Text(row);
        pct.Text = $"{value * 100:0}%";
        pct.CustomMinimumSize = new Vector2(50, 0);
        s.ValueChanged += v => { pct.Text = $"{v * 100:0}%"; changed((float)v); };
        row.AddChild(s);
        row.MoveChild(pct, 2);
        return s;
    }

    /// <summary>A labelled on/off row for settings.</summary>
    public static CheckButton CheckRow(Control parent, string name, bool value, Action<bool> changed)
    {
        var c = new CheckButton { Text = name, ButtonPressed = value, FocusMode = Control.FocusModeEnum.None };
        c.AddThemeColorOverride("font_color", Ink);
        c.AddThemeColorOverride("font_pressed_color", Ink);
        c.AddThemeColorOverride("font_hover_color", Accent);
        c.Toggled += on => changed(on);
        parent.AddChild(c);
        return c;
    }

    // ---------- the ant info panel ----------

    private void BuildAntPanel(Control root)
    {
        _antBox = Box();
        _antBox.Visible = false;
        _antBox.CustomMinimumSize = new Vector2(300, 0);
        root.AddChild(_antBox);
        _antText = Text(_antBox);
        _antText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _antText.CustomMinimumSize = new Vector2(272, 0);
    }

    /// <summary>Show what the picked ant is doing, or hide the panel (null).</summary>
    public void ShowAnt(string? text)
    {
        _antBox.Visible = text != null && !_modal.Visible;
        if (text != null) _antText.Text = text;
        _antBox.ResetSize();
    }

    // ---------- the tutorial guide ----------

    private void BuildGuide(Control root)
    {
        _guideBox = Box();
        _guideBox.Visible = false;
        _guideBox.CustomMinimumSize = new Vector2(430, 0);
        root.AddChild(_guideBox);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        _guideBox.AddChild(col);
        _guideStep = Text(col);
        _guideStep.AddThemeFontSizeOverride("font_size", 13);
        _guideStep.AddThemeColorOverride("font_color", FieldGuide.InkFaded);
        _guideTitle = Text(col);
        _guideTitle.AddThemeColorOverride("font_color", Accent);
        _guideTitle.AddThemeFontOverride("font", FieldGuide.Heading);
        _guideTitle.AddThemeFontSizeOverride("font_size", 25);
        _guideText = Text(col);
        _guideText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _guideText.CustomMinimumSize = new Vector2(404, 0);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        col.AddChild(row);
        _guideNext = MakeButton("Next", () => _onGuideNext?.Invoke());
        row.AddChild(_guideNext);
        row.AddChild(MakeButton("Skip tutorial", () => _onGuideSkip?.Invoke()));
    }

    public void ShowGuide(string step, string title, string text, bool next, Action onNext, Action onSkip)
    {
        _guideStep.Text = step;
        _guideTitle.Text = title;
        _guideText.Text = text;
        _guideNext.Visible = next;
        _onGuideNext = onNext;
        _onGuideSkip = onSkip;
        _guideBox.Visible = !_modal.Visible;
        _guideBox.ResetSize();
    }

    public void HideGuide() => _guideBox.Visible = false;

    public bool GuideVisible => _guideBox.Visible;

    // ---------- notices ----------

    private void BuildToast(Control root)
    {
        _toastBox = new PanelContainer { Visible = false };
        var style = Flat(new Color(0.12f, 0.3f, 0.12f, 0.92f), 8);
        style.ContentMarginLeft = 18; style.ContentMarginRight = 18; style.ContentMarginTop = 6; style.ContentMarginBottom = 6;
        _toastBox.AddThemeStyleboxOverride("panel", style);
        root.AddChild(_toastBox);
        _toast = new Label();
        _toast.AddThemeColorOverride("font_color", Colors.White);
        _toast.AddThemeFontSizeOverride("font_size", 17);
        _toastBox.AddChild(_toast);
    }

    /// <summary>A short message near the bottom of the screen for a few seconds.</summary>
    public void Toast(string text, bool error = false)
    {
        _toast.Text = text;
        ((StyleBoxFlat)_toastBox.GetThemeStylebox("panel")).BgColor = error
            ? new Color(0.5f, 0.1f, 0.08f, 0.92f) : new Color(0.12f, 0.3f, 0.12f, 0.92f);
        _toastUntil = Time.GetTicksMsec() / 1000.0 + 3.0;
        _toastBox.Visible = true;
        _toastBox.ResetSize();
    }

    private void UpdateToast()
    {
        if (_toastBox.Visible && Time.GetTicksMsec() / 1000.0 > _toastUntil) _toastBox.Visible = false;
    }

    private void PlaceExtras(Vector2 size)
    {
        _antBox.Position = new Vector2(18, size.Y - _antBox.Size.Y - 90);
        _guideBox.Position = new Vector2(size.X - _guideBox.Size.X - 18, _logBox.Visible ? _logBox.Position.Y + _logBox.Size.Y + 12 : 16);
        _toastBox.Position = new Vector2((size.X - _toastBox.Size.X) / 2, size.Y - _toastBox.Size.Y - 96);
    }
}
