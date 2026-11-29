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
        Hud.OpenMenu("UNDERMOUND",
            "Every tunnel you dig, your colony fills.\n\n"
            + "Dig the nest, mark nurseries and food stores, and guide your ants through a year in the garden. "
            + "Keep the queen dry when the rain comes, warm when winter falls, and safe from the wolf spider. "
            + "Raise winged queens in summer: every one that flies may found a colony of her own."
            + (saved != null ? $"\n\nSaved: {saved}." : "")
            + $"\n\nVersion {_main.Version}",
            buttons);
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
                ("Lineage", () => LineageScreen(Pause)),
                ("Quit to title", () => { _main.SaveNow(quiet: true); _main.QuitToTitle(); }),
                ("Quit game", () => { _main.SaveNow(quiet: true); _main.Quit(); }),
            },
            back: _main.Resume);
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
        Hud.CheckRow(box, "Autosave every season", Settings.Autosave, on => Settings.Autosave = on);
        Hud.CheckRow(box, "Show hints for new players", Settings.Tips, on => Settings.Tips = on);
        void Done() { Settings.Save(); back(); }
        Hud.OpenMenu("Settings", null, new (string, Action)[] { ("Done", Done) }, back: Done, extra: box);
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
            + "F5 / F9 .............. quick save / quick load\n"
            + "Esc ................... menu\n\n"
            + "Trail, Avoid and Cancel work on the surface (above the ground line); the other tools on the soil.";
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", Hud.Cream);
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
            text.Append($"{indent}[b]{c.Name}[/b]{(current ? "  [color=#ffbd4d](this colony)[/color]" : "")}\n");
            text.Append($"{new string(' ', depth * 4 + (depth > 0 ? 2 : 0))}[color=#cfc3a8]Generation {c.Generation}  ·  reached year {Math.Max(1, c.Years)}  ·  "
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
        label.AddThemeColorOverride("default_color", Hud.Cream);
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
