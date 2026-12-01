using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// The menus: the main menu, map lists (campaign, tutorial, challenges, endless) with what
/// is locked and the best scores, the setup screen (difficulty and doctrines), pause with
/// save and load slots, settings, achievements, help and the end-of-map screen.
/// </summary>
public partial class Hud
{
    public event Action<SimOptions>? StartRequested;
    public event Action<int>? LoadRequested;
    public event Action<int>? SaveRequested;
    public event Action? MainMenuRequested;
    public event Action? QuitRequested;
    public event Action<string>? PackChosen;

    private PanelContainer _modal = null!;
    private VBoxContainer _modalBody = null!;
    private Action? _back;

    public bool ModalOpen => _modal.Visible;

    private void BuildModal()
    {
        _modal = Box(_root, new Color(0.09f, 0.07f, 0.055f, 0.96f));
        _modal.CustomMinimumSize = new Vector2(680, 0);
        _modal.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.Minsize);
        _modal.GrowHorizontal = Control.GrowDirection.Both;
        _modal.GrowVertical = Control.GrowDirection.Both;
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 18);
        _modal.AddChild(margin);
        _modalBody = new VBoxContainer();
        _modalBody.AddThemeConstantOverride("separation", 10);
        margin.AddChild(_modalBody);
        _modal.Visible = false;
    }

    private VBoxContainer OpenModal(string title, Action? back = null)
    {
        Clear(_modalBody);
        _modal.Visible = true;
        _back = back;
        var t = Text(_modalBody, title, 28, Amber);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        CallDeferred(nameof(CentreModal));
        return _modalBody;
    }

    private void CentreModal()
    {
        var ms = _modal.GetCombinedMinimumSize();
        _modal.OffsetLeft = -ms.X / 2;
        _modal.OffsetRight = ms.X / 2;
        _modal.OffsetTop = -ms.Y / 2;
        _modal.OffsetBottom = ms.Y / 2;
    }

    public void CloseModal() => _modal.Visible = false;

    /// <summary>Esc in a menu: go back a screen, or close it.</summary>
    public void Back()
    {
        if (_back != null) _back();
        else CloseModal();
    }

    private HBoxContainer Row(Control parent, bool centre = true)
    {
        var r = new HBoxContainer { Alignment = centre ? BoxContainer.AlignmentMode.Center : BoxContainer.AlignmentMode.Begin };
        r.AddThemeConstantOverride("separation", 8);
        parent.AddChild(r);
        return r;
    }

    // ---------- main menu ----------

    public void ShowMainMenu()
    {
        var body = OpenModal(C.Pack.Title.ToUpperInvariant());
        _back = null;
        ((Label)body.GetChild(0)).AddThemeFontSizeOverride("font_size", 46);
        Text(body, C.Pack.Tagline, 18).HorizontalAlignment = HorizontalAlignment.Center;
        Text(body, C.Pack.Intro, 15, Muted, wrap: 640);
        var p = Data.Profile;
        int won = C.Maps.Count(m => m.Kind == "campaign" && p.MapsWon.Contains(m.Id));
        int total = C.Maps.Count(m => m.Kind == "campaign");
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        body.AddChild(col);
        void Big(string text, Action a, bool enabled = true)
        {
            var b = Btn(col, text, a, 19);
            b.Disabled = !enabled;
            b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            b.CustomMinimumSize = new Vector2(340, 0);
        }
        Big($"Campaign  ({won}/{total} won)", () => ShowMaps("campaign"), C.Maps.Any(m => m.Kind == "campaign"));
        Big("Tutorial", () => ShowMaps("tutorial"), C.Maps.Any(m => m.Kind == "tutorial"));
        Big("Challenges", () => ShowMaps("challenge"), C.Maps.Any(m => m.Kind == "challenge"));
        Big("Endless", () => ShowMaps("endless"), C.Maps.Any(m => m.Kind == "endless"));
        Big("Load game", () => ShowSlots(save: false, ShowMainMenu), Enumerable.Range(1, Data.SaveSlots).Any(s => Data.SlotInfo(s) != null));
        Big($"Achievements  ({p.Achievements.Count}/{C.Achievements.Count})", () => ShowAchievements(ShowMainMenu), C.Achievements.Count > 0);
        Big("Settings", () => ShowSettings(ShowMainMenu));
        Big("Quit", () => QuitRequested?.Invoke());
    }

    private static readonly Dictionary<string, string> KindNames = new()
    {
        ["campaign"] = "Campaign", ["tutorial"] = "Tutorial", ["challenge"] = "Challenges", ["endless"] = "Endless",
    };

    public void ShowMaps(string kind)
    {
        var body = OpenModal(KindNames.GetValueOrDefault(kind, kind), ShowMainMenu);
        var p = Data.Profile;
        foreach (var m in C.Maps.Where(m => m.Kind == kind).OrderBy(m => m.Order))
        {
            var map = m;
            bool open = p.IsOpen(m);
            var box = Box(body, new Color(0.14f, 0.11f, 0.08f, 1));
            var col = new VBoxContainer();
            box.AddChild(col);
            var head = Row(col, centre: false);
            Text(head, m.Name, 19, open ? Amber : Muted);
            string status = !open ? "locked: win the previous map" : p.MapsWon.Contains(m.Id) ? "won" : "";
            if (p.BestScores.TryGetValue(m.Id, out int best)) status += (status == "" ? "" : " · ") + $"best {best:N0}" + (m.Endless ? $" ({p.BestDays.GetValueOrDefault(m.Id)} days)" : "");
            Text(head, status, 13, Muted);
            head.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            Btn(head, "Play", () => ShowSetup(map, () => ShowMaps(kind)), 16).Disabled = !open;
            Text(col, m.Description + (m.Endless ? "" : $"  {m.Days} days."), 13, Muted, wrap: 600);
            if (m.Rewards.Length > 0 && open)
                Text(col, "Reward: " + string.Join(", ", m.Rewards.Select(RewardName)), 12, Ok);
        }
        Btn(body, "Back", ShowMainMenu).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
    }

    private string RewardName(string id) =>
        C.HasBuilding(id) ? C.Building(id).Name : C.Doctrines.FirstOrDefault(d => d.Id == id)?.Name ?? id;

    private string _difficulty = "normal";
    private readonly HashSet<string> _doctrines = new();

    public void ShowSetup(MapDef map, Action back)
    {
        var body = OpenModal(map.Name, back);
        Text(body, map.Description, 15, Muted, wrap: 640);
        var dr = Row(body);
        Text(dr, "Horde:", 15, Muted);
        var diffButtons = new List<Button>();
        foreach (var d in C.Pack.Difficulties)
        {
            var dd = d;
            var b = Btn(dr, d.Name, () => { _difficulty = dd.Id; foreach (var x in diffButtons) Highlight(x, x.GetMeta("id").AsString() == dd.Id); });
            b.SetMeta("id", d.Id);
            diffButtons.Add(b);
            Highlight(b, d.Id == _difficulty);
        }
        var available = Data.Profile.AvailableDoctrines(C).ToList();
        if (available.Count > 0 && map.Kind != "tutorial")
        {
            Text(body, $"Doctrines (choose up to {C.Pack.MaxDoctrines}):", 15, Amber);
            var grid = new GridContainer { Columns = 2 };
            body.AddChild(grid);
            _doctrines.IntersectWith(available.Select(d => d.Id));
            foreach (var d in available)
            {
                var dd = d;
                Button? btn = null;
                btn = Btn(grid, $"{d.Name}: {d.Description}", () =>
                {
                    if (_doctrines.Contains(dd.Id)) _doctrines.Remove(dd.Id);
                    else if (_doctrines.Count < C.Pack.MaxDoctrines) _doctrines.Add(dd.Id);
                    Highlight(btn!, _doctrines.Contains(dd.Id));
                }, 13);
                btn.Alignment = HorizontalAlignment.Left;
                btn.CustomMinimumSize = new Vector2(420, 0);
                btn.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                Highlight(btn, _doctrines.Contains(d.Id));
            }
            var locked = C.Doctrines.Count - available.Count;
            if (locked > 0) Text(body, $"{locked} more doctrine{(locked == 1 ? "" : "s")} unlock as campaign rewards.", 12, Muted);
        }
        var go = Row(body);
        Btn(go, "Back", back);
        Btn(go, "Begin", () =>
        {
            CloseModal();
            StartRequested?.Invoke(Data.Profile.Options(C, map.Id, _difficulty, _doctrines));
        }, 20);
    }

    // ---------- in game ----------

    public void ShowPause()
    {
        var body = OpenModal("Paused");
        _back = CloseModal;
        var col = new VBoxContainer();
        body.AddChild(col);
        foreach (var (text, act) in new (string, Action)[]
                 {
                     ("Resume", CloseModal), ("Save game", () => ShowSlots(save: true, ShowPause)), ("Load game", () => ShowSlots(save: false, ShowPause)),
                     ("Settings", () => ShowSettings(ShowPause)), ("How to play", () => ShowHelp(ShowPause)), ("Main menu", () => MainMenuRequested?.Invoke()),
                 })
        {
            var b = Btn(col, text, act, 18);
            b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            b.CustomMinimumSize = new Vector2(300, 0);
        }
    }

    public void ShowSlots(bool save, Action back)
    {
        var body = OpenModal(save ? "Save game" : "Load game", back);
        for (int s = 1; s <= Data.SaveSlots; s++)
        {
            int slot = s;
            string? info = Data.SlotInfo(s);
            var b = Btn(body, $"Slot {s}: {info ?? "empty"}", () =>
            {
                if (save) { SaveRequested?.Invoke(slot); ShowSlots(true, back); Banner($"Saved to slot {slot}", null, 2); }
                else { CloseModal(); LoadRequested?.Invoke(slot); }
            }, 17);
            b.Disabled = !save && info == null;
            b.CustomMinimumSize = new Vector2(420, 0);
            b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        }
        Btn(body, "Back", back).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
    }

    public void ShowSettings(Action back)
    {
        var body = OpenModal("Settings", back);
        var s = Data.Settings;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 20);
        body.AddChild(grid);
        void Slider(string name, float value, Action<float> set)
        {
            Text(grid, name, 15);
            var sl = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = value, CustomMinimumSize = new Vector2(260, 20), FocusMode = Control.FocusModeEnum.None };
            sl.ValueChanged += v => { set((float)v); Data.SaveSettings(); };
            grid.AddChild(sl);
        }
        void Toggle(string name, bool value, Action<bool> set)
        {
            Text(grid, name, 15);
            var cb = new CheckBox { ButtonPressed = value, FocusMode = Control.FocusModeEnum.None };
            cb.Toggled += v => { set(v); Data.SaveSettings(); };
            grid.AddChild(cb);
        }
        Slider("Master volume", s.Master, v => s.Master = v);
        Slider("Ambience", s.Music, v => s.Music = v);
        Slider("Sound effects", s.Effects, v => s.Effects = v);
        Slider("Camera speed", s.CameraSpeed / 2f, v => s.CameraSpeed = Mathf.Max(0.2f, v * 2));
        Toggle("Pan at screen edges", s.EdgePan, v => s.EdgePan = v);
        Toggle("Shadows", s.Shadows, v => s.Shadows = v);
        Toggle("Fullscreen", s.Fullscreen, v => s.Fullscreen = v);
        var sizes = DisplayPrefs.Available();
        var current = DisplayPrefs.Parse(s.Resolution ?? "");
        Text(grid, "Resolution", 15);
        grid.AddChild(DisplayPrefs.Options(new[] { "Default" }.Concat(sizes.Select(DisplayPrefs.Name)),
            current is { } c && sizes.Contains(c) ? sizes.IndexOf(c) + 1 : 0,
            i => { s.Resolution = i == 0 ? "" : DisplayPrefs.Key(sizes[i - 1]); Data.SaveSettings(); }));
        Text(grid, "Interface scale", 15);
        grid.AddChild(DisplayPrefs.Options(DisplayPrefs.UiScales.Select(DisplayPrefs.ScaleName),
            Array.FindIndex(DisplayPrefs.UiScales, v => Math.Abs(v - s.UiScale) < 0.01f),
            i => { s.UiScale = DisplayPrefs.UiScales[i]; Data.SaveSettings(); }));
        Toggle("Show frame rate", s.ShowFps, v => s.ShowFps = v);
        var packs = Data.Packs().ToList();
        if (packs.Count > 1)
        {
            Text(grid, "Theme (content pack)", 15);
            var opt = new OptionButton { FocusMode = Control.FocusModeEnum.None };
            foreach (var p in packs) opt.AddItem(p);
            opt.Selected = Math.Max(0, packs.IndexOf(C.Pack.Id));
            opt.ItemSelected += i => PackChosen?.Invoke(packs[(int)i]);
            grid.AddChild(opt);
        }
        Btn(body, "Back", back).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
    }

    public void ShowAchievements(Action back)
    {
        var body = OpenModal("Achievements", back);
        var got = Data.Profile.Achievements;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 20);
        body.AddChild(grid);
        foreach (var a in C.Achievements)
        {
            bool has = got.Contains(a.Id);
            Text(grid, (has ? "★ " : "☆ ") + a.Name, 15, has ? Amber : Muted);
            Text(grid, a.Description, 14, has ? Cream : Muted);
        }
        Btn(body, "Back", back).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
    }

    public void ShowHelp(Action? back = null)
    {
        var body = OpenModal("How to play", back);
        Text(body, string.Join("\n", C.Pack.Help.Select(h => "• " + h)), 15, Cream, wrap: 640);
        Text(body, "Build from the bar at the bottom; drag to draw walls and roads. Left-click selects, right-click cancels.\n" +
                   "WASD / right-drag pan · wheel zoom · Q/E turn · Tab supply view · Space pause · 1 2 3 speed · Esc menu · F5 quick save · F9 quick load",
            13, Muted, wrap: 640);
        Btn(body, back == null ? "Back to the game" : "Back", back ?? CloseModal).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
    }

    public void ShowEnd(Sim sim, List<string> gained)
    {
        bool won = sim.Outcome == Outcome.Victory;
        var body = OpenModal(won ? C.Text("end.win", "VICTORY") : C.Text("end.lose", "DEFEAT"));
        _back = null;
        ((Label)body.GetChild(0)).AddThemeColorOverride("font_color", won ? Amber : Danger);
        Text(body, sim.OutcomeReason, 17).HorizontalAlignment = HorizontalAlignment.Center;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 40);
        body.AddChild(grid);
        void R(string a, string b) { Text(grid, a, 16, Muted); Text(grid, b, 16); }
        R("Map", sim.Def.Name);
        R("Days survived", sim.Endless ? $"{sim.StatOf("daysSurvived")}" : $"{sim.StatOf("daysSurvived")} of {sim.Days}");
        R($"{C.Pack.EnemyOne} slain", $"{sim.StatOf("kills")}");
        R("Most settlers", $"{sim.StatOf("peakSettlers")}");
        R("Settlers lost", $"{sim.StatOf("settlersLost")}");
        R("Buildings lost", $"{sim.StatOf("buildingsLost")}");
        R("Ammunition fired", $"{sim.StatOf("ammoFired")}");
        if (C.Currency != null) R($"{C.Currency.Name} earned", $"{sim.StatOf("goldEarned"):0}");
        R("Difficulty", C.Pack.Difficulties.FirstOrDefault(d => d.Id == sim.Options.Difficulty)?.Name ?? sim.Options.Difficulty);
        Text(grid, "Score", 20, Amber);
        Text(grid, sim.Score.ToString("N0"), 20, Amber);
        foreach (var g in gained) Text(body, "✦ " + g, 15, Ok).HorizontalAlignment = HorizontalAlignment.Center;
        var row = Row(body);
        var next = sim.Def.Unlocks.Select(C.Map).FirstOrDefault(m => Data.Profile.IsOpen(m) && m.Kind == sim.Def.Kind);
        if (won && next != null) Btn(row, $"Next: {next.Name}", () => ShowSetup(next, () => ShowEnd(sim, gained)), 18);
        Btn(row, "Play again", () => ShowSetup(sim.Def, () => ShowEnd(sim, gained)), 18);
        Btn(row, "Main menu", () => MainMenuRequested?.Invoke(), 18);
    }
}
