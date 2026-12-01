using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Every menu screen: title, pause, settings, controls, the year report, choosing a daughter,
/// the lineage and game over. Built from Hud's menu panel; the actions call back into Main.
/// </summary>
public sealed class Menus
{
    private readonly Main _main;
    private Hud Hud => _main.Hud;
    private Sim Sim => _main.Sim;

    public Menus(Main main) => _main = main;

    // ---------- title and pause ----------

    public void Title()
    {
        var buttons = new List<(string, Action)>();
        string? saved = SaveSlot.Describe();
        if (saved != null) buttons.Add(("Continue", _main.ContinueSaved));
        buttons.Add(("New colony", () =>
        {
            if (saved == null) _main.StartNewColony();
            else Confirm("Start a new colony?", "Your saved colony will be replaced (it stays in your lineage).",
                _main.StartNewColony, Title);
        }));
        buttons.Add(("Tutorial: the first spring", () =>
        {
            if (saved == null) _main.StartTutorial();
            else Confirm("Start the tutorial?", "Your saved colony will be replaced (it stays in your lineage).",
                _main.StartTutorial, Title);
        }));
        if (_main.Lineage.Colonies.Count > 0) buttons.Add(("Lineage", () => LineageScreen(Title)));
        buttons.Add(("Settings", () => SettingsScreen(Title)));
        buttons.Add(("Controls", () => Controls(Title)));
        buttons.Add(("Quit", _main.Quit));
        Hud.OpenMenu("Undermound",
            "Every tunnel you dig, your colony fills.\n\n"
            + "Dig the nest, mark nurseries and food stores, and guide your ants through a year in the garden. "
            + "Keep the queen dry when the rain comes, warm when winter falls, and safe from the wolf spider. "
            + "Raise winged queens in summer: every one that flies may found a colony of her own."
            + (saved != null ? $"\n\nSaved: {saved}." : "")
            + $"\n\nVersion {_main.Version}",
            buttons, extra: new SpecimenPlate(), width: 580);
        Hud.SetChromeVisible(false);
    }

    public void Pause()
    {
        Hud.OpenMenu("Paused",
            $"{Sim.ColonyName}  ·  generation {Sim.Generation}\n{Sim.Season}, year {Sim.Year}  ·  {Sim.Ants.Count} ants"
            + (Sim.Traits != Trait.None ? $"\nTraits: {TraitList(Sim.Traits)}" : ""),
            new (string, Action)[]
            {
                ("Resume", _main.Resume),
                ("Save", () => { _main.SaveNow(); Pause(); }),
                ("Settings", () => SettingsScreen(Pause)),
                ("Controls", () => Controls(Pause)),
                ("Field journal", () => Journal(Pause)),
                ("Lineage", () => LineageScreen(Pause)),
                ("Quit to title", () => { _main.SaveNow(quiet: true); _main.QuitToTitle(); }),
                ("Quit game", () => { _main.SaveNow(quiet: true); _main.Quit(); }),
            },
            back: _main.Resume);
    }

    /// <summary>
    /// The field journal: the colony's milestones (reached ones ticked, the next one marked) and how
    /// close this year is to earning each trait for its daughters.
    /// </summary>
    public void Journal(Action back)
    {
        var cols = new HBoxContainer();
        cols.AddThemeConstantOverride("separation", 28);
        var left = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 4);
        cols.AddChild(left);
        Heading(left, $"Milestones  ·  {Undermound.Core.Journal.Count(Sim)} of {Undermound.Core.Journal.All.Length}");
        var next = Undermound.Core.Journal.Next(Sim);
        foreach (var m in Undermound.Core.Journal.All)
        {
            bool done = Undermound.Core.Journal.Has(Sim, m), isNext = m == next;
            var row = new Label
            {
                Text = (done ? "✓  " : isNext ? "→  " : "·  ") + m.Title
                       + (isNext ? $"\n      {m.Goal}" + (m.Progress?.Invoke(Sim) is { Length: > 0 } p ? $" ({p})" : "") : ""),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(330, 0),
            };
            row.AddThemeColorOverride("font_color", done ? Hud.Ink : isNext ? Hud.Accent : FieldGuide.InkFaded);
            row.AddThemeFontSizeOverride("font_size", 15);
            left.AddChild(row);
        }
        var right = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 6);
        cols.AddChild(right);
        Heading(right, $"This year's daughters could carry");
        foreach (var (trait, text, progress, earned) in Lineage.Progress(Sim.YearSoFar()))
        {
            var name = new Label { Text = (earned ? "✓  " : "") + Sim.Name(trait) };
            name.AddThemeColorOverride("font_color", earned ? Hud.Accent : Hud.Ink);
            name.AddThemeFontSizeOverride("font_size", 15);
            right.AddChild(name);
            var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Value = progress, ShowPercentage = false, CustomMinimumSize = new Vector2(250, 8) };
            bar.AddThemeStyleboxOverride("background", Hud.Flat(FieldGuide.PaperDark, 3));
            bar.AddThemeStyleboxOverride("fill", Hud.Flat(earned ? FieldGuide.Rust : FieldGuide.PaperDeep, 3));
            right.AddChild(bar);
            var detail = new Label { Text = text };
            detail.AddThemeColorOverride("font_color", FieldGuide.InkFaded);
            detail.AddThemeFontSizeOverride("font_size", 13);
            right.AddChild(detail);
        }
        Hud.OpenMenu("Field journal",
            $"{Sim.ColonyName}  ·  generation {Sim.Generation}  ·  {Sim.Season.ToString().ToLower()}, year {Sim.Year}",
            new (string, Action)[] { ("Close", back) }, back: back, extra: cols, width: 760);
    }

    private static void Heading(Control parent, string text)
    {
        var h = new Label { Text = text };
        h.AddThemeColorOverride("font_color", Hud.Accent);
        h.AddThemeFontOverride("font", FieldGuide.HeadingItalic);
        h.AddThemeFontSizeOverride("font_size", 20);
        parent.AddChild(h);
    }

    public void Confirm(string title, string body, Action yes, Action no)
    {
        Hud.OpenMenu(title, body, new (string, Action)[] { ("Yes", yes), ("No", no) }, back: no);
    }

    // ---------- settings and controls ----------

    public void SettingsScreen(Action back)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        Hud.SliderRow(box, "Master volume", Settings.Master, v => { Settings.Master = v; Settings.Apply(); });
        Hud.SliderRow(box, "Music", Settings.Music, v => { Settings.Music = v; Settings.Apply(); });
        Hud.SliderRow(box, "Sound effects", Settings.Effects, v => { Settings.Effects = v; Settings.Apply(); });
        Hud.CheckRow(box, "Fullscreen", Settings.Fullscreen, on => { Settings.Fullscreen = on; Settings.Apply(); });
        var sizes = DisplayPrefs.Available();
        var current = DisplayPrefs.Parse(Settings.Resolution);
        OptionRow(box, "Resolution",
            new[] { "Default" }.Concat(sizes.Select(DisplayPrefs.Name)),
            current is { } c && sizes.Contains(c) ? sizes.IndexOf(c) + 1 : 0,
            i => { Settings.Resolution = i == 0 ? "" : DisplayPrefs.Key(sizes[i - 1]); Settings.Apply(); });
        OptionRow(box, "Interface scale",
            DisplayPrefs.UiScales.Select(DisplayPrefs.ScaleName),
            Array.FindIndex(DisplayPrefs.UiScales, v => Math.Abs(v - Settings.UiScale) < 0.01f),
            i => { Settings.UiScale = DisplayPrefs.UiScales[i]; Settings.Apply(); });
        Hud.CheckRow(box, "Autosave every season", Settings.Autosave, on => Settings.Autosave = on);
        Hud.CheckRow(box, "Show hints for new players", Settings.Tips, on => Settings.Tips = on);
        Hud.CheckRow(box, "Short years for new colonies (36 minutes)", Settings.ShortYears, on => Settings.ShortYears = on);
        void Done() { Settings.Save(); back(); }
        Hud.OpenMenu("Settings", null, new (string, Action)[] { ("Done", Done) }, back: Done, extra: box);
    }

    private static void OptionRow(Control parent, string name, IEnumerable<string> items, int selected, Action<int> chosen)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        var label = Hud.Text(row);
        label.Text = name;
        label.CustomMinimumSize = new Vector2(150, 0);
        row.AddChild(DisplayPrefs.Options(items, selected, chosen));
    }

    public void Controls(Action back)
    {
        var text =
            "Left drag ............ use the tool   (Shift + drag erases)\n"
            + "1–7 .................. Dig, Nursery, Store, Trail, Avoid, Cancel, Look\n"
            + "[  ] .................. brush size\n"
            + "Right drag, WASD .... move the camera\n"
            + "Mouse wheel ......... zoom toward the pointer\n"
            + "Look + click ant .... see what it is doing\n"
            + "F ..................... follow the picked ant   Q: the queen\n"
            + "Space, + , - ......... pause and speed (1×, 2×, 4×)\n"
            + "R ..................... rain now        T: show scent trails\n"
            + "J ..................... field journal (milestones and trait progress)\n"
            + "F5 / F9 .............. quick save / quick load\n"
            + "Esc ................... menu\n\n"
            + "Trail, Avoid and Cancel work on the surface (above the ground line); the other tools on the soil.";
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", Hud.Ink);
        label.AddThemeFontSizeOverride("font_size", 15);
        Hud.OpenMenu("Controls", null, new (string, Action)[] { ("Back", back) }, back: back, extra: label, width: 640);
    }

    // ---------- the year, daughters and the lineage ----------

    public void Report(YearReport r)
    {
        var buttons = new List<(string, Action)> { ("Into the new spring", _main.ContinueYear) };
        if (r.QueensFlown > 0) buttons.Add(("Follow a daughter to a new garden", () => Daughters(r, () => Report(r))));
        var earned = Lineage.Earned(r);
        Hud.OpenMenu($"Year {r.Year}",
            $"Winged queens flown: {r.QueensFlown}\n"
            + $"Largest colony: {r.PeakColony} ants\n"
            + $"Cells dug: {r.CellsDug}     Food gathered: {r.FoodGathered}\n"
            + $"Spiders driven off: {r.SpidersDrivenOff}\n"
            + $"Ants lost: {r.AntsLost}     Brood drowned: {r.BroodLost}\n\n"
            + (earned.Count > 0 ? $"This year's daughters could carry: {TraitList(earned.Aggregate(Trait.None, (a, t) => a | t))}.\n\n" : "")
            + (r.QueensFlown > 0
                ? "Somewhere out in the garden, your daughters are digging their first chambers. "
                  + "Carry on with this colony, or follow one of them and start again in a new garden."
                : "No queens flew this year. Grow the colony past 40 ants by summer to raise them."),
            buttons);
    }

    /// <summary>Choose which daughter to follow. Her colony starts fresh, carrying her traits.</summary>
    public void Daughters(YearReport year, Action back)
    {
        var daughters = _main.Lineage.Daughters(Sim.LineageId, year, Sim.Seed + Sim.Year * 31);
        var body = new StringBuilder("Each daughter carries a trait earned by the colony that raised her, and up to two of her mother's.\n\n");
        var buttons = new List<(string, Action)>();
        foreach (var d in daughters)
        {
            body.Append($"{d.Name}: ");
            body.Append(d.NewTrait != Trait.None ? Sim.Describe(d.NewTrait) : "no new trait this year");
            var inherited = d.Traits & ~d.NewTrait;
            if (inherited != Trait.None) body.Append($"\n      inherited: {TraitList(inherited)}");
            body.Append("\n\n");
            var pick = d;
            buttons.Add(($"Follow {d.Name}", () => Confirm($"Follow {pick.Name}?",
                $"{Sim.ColonyName} lives on in your lineage. {pick.Name} starts a new colony in a new garden"
                + (pick.Traits != Trait.None ? $", carrying: {TraitList(pick.Traits)}." : "."),
                () => _main.FollowDaughter(pick), () => Daughters(year, back))));
        }
        buttons.Add(("Back", back));
        Hud.OpenMenu("Your daughters", body.ToString().TrimEnd(), buttons, back: back, width: 640);
    }

    public void LineageScreen(Action back)
    {
        var lin = _main.Lineage;
        var text = new StringBuilder();
        foreach (var (c, depth) in lin.Tree())
        {
            string indent = new string(' ', depth * 4) + (depth > 0 ? "└ " : "");
            bool current = c.Id == Sim.LineageId;
            text.Append($"{indent}[b]{c.Name}[/b]{(current ? "  [color=#9e4a1a](this colony)[/color]" : "")}\n");
            text.Append($"{new string(' ', depth * 4 + (depth > 0 ? 2 : 0))}[color=#6b5a45]Generation {c.Generation}  ·  reached year {Math.Max(1, c.Years)}  ·  "
                        + $"{c.QueensFlown} queens flown  ·  peak {c.PeakColony} ants");
            if (c.Traits != Trait.None) text.Append($"  ·  {TraitList(c.Traits)}");
            text.Append("[/color]\n");
            string fate = c.Fate.Length > 0 ? c.Fate : "Alive";
            text.Append($"{new string(' ', depth * 4 + (depth > 0 ? 2 : 0))}[i]{fate}[/i]\n\n");
        }
        var label = new RichTextLabel
        {
            BbcodeEnabled = true,
            Text = text.Length > 0 ? text.ToString() : "No colonies yet.",
            CustomMinimumSize = new Vector2(640, 380),
            ScrollActive = true,
            FitContent = false,
        };
        label.AddThemeColorOverride("default_color", Hud.Ink);
        label.AddThemeFontSizeOverride("normal_font_size", 15);
        label.AddThemeFontSizeOverride("bold_font_size", 17);
        int colonies = lin.Colonies.Count, queens = lin.Colonies.Sum(c => c.QueensFlown);
        int deepest = lin.Colonies.Count == 0 ? 0 : lin.Colonies.Max(c => c.Generation);
        Hud.OpenMenu("Lineage",
            $"{colonies} {(colonies == 1 ? "colony" : "colonies")}  ·  {deepest} {(deepest == 1 ? "generation" : "generations")}  ·  {queens} winged queens flown in all",
            new (string, Action)[] { ("Back", back) }, back: back, extra: label, width: 720);
    }

    public void GameOver()
    {
        var buttons = new List<(string, Action)>();
        if (Sim.QueensFlown > 0)
        {
            // The colony is gone, but its daughters flew: the lineage can go on.
            var life = _main.LifeReport();
            buttons.Add(("Follow a daughter", () => Daughters(life, GameOver)));
        }
        buttons.Add(("Found a new colony", _main.StartNewColony));
        buttons.Add(("Title screen", _main.QuitToTitle));
        Hud.OpenMenu("The colony is lost",
            $"{Sim.GameOver}\n\n"
            + $"{Sim.ColonyName}, year {Sim.Year}, {Sim.Season.ToString().ToLower()}.   Winged queens flown in all: {Sim.QueensFlown}.   Cells dug: {Sim.CellsDug}."
            + (Sim.QueensFlown > 0 ? "\n\nBut its daughters flew. One of them can carry the lineage on." : ""),
            buttons, titleColour: Hud.Danger);
    }

    public static string TraitList(Trait traits)
    {
        var names = Enum.GetValues<Trait>().Where(t => t != Trait.None && (traits & t) != 0).Select(Sim.Name);
        return string.Join(", ", names);
    }
}
