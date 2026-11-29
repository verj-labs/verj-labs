using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// The interface: goods and their rate per minute, the day and wave clock, the build menu by
/// category, the selected building's panel, alerts you can click to jump to, a banner for
/// dusk and dawn, and the title and end-of-map screens.
/// </summary>
public partial class Hud : CanvasLayer
{
    public event Action<Kind?>? BuildPicked;
    public event Action<int>? SpeedPicked;
    public event Action? SupplyToggled;
    public event Action<Alert>? AlertClicked;
    public event Action<Difficulty, int>? StartPressed;
    public event Action? RestartPressed;
    public event Action<Building, Priority>? PriorityPicked;
    public event Action<Building>? PauseToggled;
    public event Action<Building>? DemolishPressed;
    public event Action<float>? CarrierShareChanged;

    private static readonly Color PanelCol = new(0.11f, 0.085f, 0.065f, 0.9f);
    private static readonly Color Edge = new(0.45f, 0.33f, 0.2f);
    private static readonly Color Cream = new(0.96f, 0.91f, 0.8f);
    private static readonly Color Muted = new(0.75f, 0.68f, 0.57f);
    private static readonly Color Amber = new(1f, 0.75f, 0.3f);
    private static readonly Color Danger = new(1f, 0.45f, 0.38f);
    private static readonly Color Ok = new(0.6f, 0.9f, 0.5f);

    private Control _root = null!;
    private Label _day = null!, _clock = null!, _wave = null!, _settlers = null!;
    private ProgressBar _dayBar = null!;
    private readonly Label[] _goods = new Label[Goods.Count];
    private readonly Button[] _speeds = new Button[4];
    private Button _supply = null!;
    private HBoxContainer _tabs = null!, _buildRow = null!;
    private Category _category = Category.Gather;
    private readonly Dictionary<Kind, Button> _buildButtons = new();
    private VBoxContainer _alerts = null!;
    private PanelContainer _alertBox = null!;
    private PanelContainer _select = null!;
    private VBoxContainer _selectBody = null!;
    private Label _hint = null!, _banner = null!;
    private PanelContainer _bannerBox = null!;
    private float _bannerTime;
    private PanelContainer _modal = null!;
    private VBoxContainer _modalBody = null!;
    private PanelContainer _bar = null!, _top = null!;
    private HSlider _share = null!;
    private Label _shareLabel = null!;
    private Building? _selected;
    private int _alertStamp = -1;
    private float _alertsTime = -1;

    // Rates: totals sampled every few sim seconds.
    private readonly Queue<(float T, int[] Totals)> _samples = new();
    private float _lastSample = -100;

    public bool ModalOpen => _modal.Visible;
    public Kind? Tool { get; private set; }

    public override void _Ready()
    {
        var theme = new Theme { DefaultFontSize = 15 };
        _root = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        BuildTop();
        BuildBottom();
        BuildAlerts();
        BuildSelection();
        BuildBanner();
        BuildModal();
    }

    // ---------- building blocks ----------

    private static StyleBoxFlat Style(Color bg, Color? border = null, int radius = 6, int pad = 8)
    {
        var s = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border ?? Edge,
            CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius, CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
            ContentMarginLeft = pad, ContentMarginRight = pad, ContentMarginTop = pad * 0.6f, ContentMarginBottom = pad * 0.6f,
        };
        s.SetBorderWidthAll(border == null ? 2 : 2);
        return s;
    }

    private static PanelContainer Box(Control parent, Color? bg = null)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Style(bg ?? PanelCol));
        parent.AddChild(p);
        return p;
    }

    private static Label Text(Control parent, string text = "", int size = 15, Color? color = null)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Cream);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.6f));
        l.AddThemeConstantOverride("shadow_offset_y", 1);
        parent.AddChild(l);
        return l;
    }

    private static Button Btn(Control parent, string text, Action onPress, int size = 15)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        b.AddThemeColorOverride("font_color", Cream);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_pressed_color", new Color(1, 0.9f, 0.6f));
        b.AddThemeColorOverride("font_disabled_color", new Color(0.55f, 0.5f, 0.45f));
        b.AddThemeStyleboxOverride("normal", Style(new Color(0.24f, 0.17f, 0.11f), Edge, 5, 8));
        b.AddThemeStyleboxOverride("hover", Style(new Color(0.34f, 0.24f, 0.15f), Amber, 5, 8));
        b.AddThemeStyleboxOverride("pressed", Style(new Color(0.45f, 0.3f, 0.15f), Amber, 5, 8));
        b.AddThemeStyleboxOverride("disabled", Style(new Color(0.16f, 0.13f, 0.1f), new Color(0.3f, 0.24f, 0.18f), 5, 8));
        b.Pressed += onPress;
        parent.AddChild(b);
        return b;
    }

    private static void Highlight(Button b, bool on) =>
        b.AddThemeStyleboxOverride("normal", Style(on ? new Color(0.5f, 0.33f, 0.14f) : new Color(0.24f, 0.17f, 0.11f), on ? Amber : Edge, 5, 8));

    private static void Clear(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            n.RemoveChild(c);
            c.QueueFree();
        }
    }

    // ---------- top bar ----------

    private void BuildTop()
    {
        _top = Box(_root);
        _top.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 8);
        _top.GrowVertical = Control.GrowDirection.End;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        _top.AddChild(row);

        var dayCol = new VBoxContainer { CustomMinimumSize = new Vector2(270, 0) };
        row.AddChild(dayCol);
        var dayRow = new HBoxContainer();
        dayCol.AddChild(dayRow);
        _day = Text(dayRow, "Day 1 of 8", 18, Amber);
        _clock = Text(dayRow, "", 15);
        _dayBar = new ProgressBar { MinValue = 0, MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(240, 7) };
        var fill = Style(new Color(0.95f, 0.75f, 0.35f), new Color(0, 0, 0, 0), 3, 0);
        _dayBar.AddThemeStyleboxOverride("fill", fill);
        _dayBar.AddThemeStyleboxOverride("background", Style(new Color(0.06f, 0.06f, 0.1f), new Color(0, 0, 0, 0), 3, 0));
        dayCol.AddChild(_dayBar);
        _wave = Text(dayCol, "", 13, Muted);

        var sep = new VSeparator();
        row.AddChild(sep);
        _settlers = Text(row, "", 16);
        _settlers.CustomMinimumSize = new Vector2(150, 0);
        for (int g = 0; g < Goods.Count; g++)
        {
            var col = new VBoxContainer();
            row.AddChild(col);
            var name = Text(col, Goods.Names[g], 12, Goods.IsAmmo((Good)g) ? Amber : Muted);
            _goods[g] = Text(col, "0", 16);
            col.CustomMinimumSize = new Vector2(Goods.IsAmmo((Good)g) ? 84 : 70, 0);
            name.TooltipText = g switch
            {
                (int)Good.Food => "Food in storage. Each settler eats 1 a minute; growth needs a surplus.",
                (int)Good.Arrows => "Arrows in storage + in towers' magazines.",
                _ => $"{Goods.Names[g]} in storage.",
            };
        }
        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddChild(spacer);
        _supply = Btn(row, "Supply view", () => SupplyToggled?.Invoke());
        _supply.TooltipText = "Tab: towers by ammo, stores, and every carrier's route";
        string[] names = { "II", "1x", "2x", "3x" };
        for (int s = 0; s < 4; s++)
        {
            int speed = s;
            _speeds[s] = Btn(row, names[s], () => SpeedPicked?.Invoke(speed));
            _speeds[s].CustomMinimumSize = new Vector2(38, 0);
        }
    }

    // ---------- build menu ----------

    private static readonly (Category Cat, string Name)[] Tabs =
    {
        (Category.Gather, "Gather"), (Category.Make, "Make"), (Category.Store, "Store"),
        (Category.Defend, "Defend"), (Category.Walls, "Walls & Roads"), (Category.Homes, "Homes"),
    };

    private void BuildBottom()
    {
        _bar = Box(_root);
        _bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide, Control.LayoutPresetMode.Minsize, 8);
        _bar.GrowVertical = Control.GrowDirection.Begin;
        var col = new VBoxContainer();
        _bar.AddChild(col);
        _hint = Text(col, "", 14, Muted);
        _tabs = new HBoxContainer();
        col.AddChild(_tabs);
        foreach (var (cat, name) in Tabs)
        {
            var c = cat;
            var b = Btn(_tabs, name, () => { _category = c; FillBuildRow(); }, 14);
            b.SetMeta("cat", (int)cat);
        }
        _buildRow = new HBoxContainer();
        _buildRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(_buildRow);
        FillBuildRow();
    }

    private void FillBuildRow()
    {
        Clear(_buildRow);
        _buildButtons.Clear();
        foreach (Button t in _tabs.GetChildren().OfType<Button>())
            Highlight(t, (int)t.GetMeta("cat") == (int)_category);
        foreach (var d in Defs.All.Where(d => d.Category == _category && d.Kind != Kind.TownHall))
        {
            var k = d.Kind;
            string cost = d.Wood + d.Stone == 0 ? "free" : string.Join(" ", new[] { d.Wood > 0 ? $"{d.Wood} logs" : "", d.Stone > 0 ? $"{d.Stone} stone" : "" }.Where(s => s != ""));
            var b = Btn(_buildRow, $"{d.Name}\n{cost}", () => PickTool(Tool == k ? null : k), 14);
            b.CustomMinimumSize = new Vector2(128, 50);
            b.TooltipText = d.Description + (d.Workers > 0 ? $"\nWorkers: {d.Workers}" : "") + $"\nSize {d.Size}x{d.Size}";
            _buildButtons[k] = b;
        }
    }

    public void PickTool(Kind? k)
    {
        Tool = k;
        if (k != null && Defs.Of(k.Value).Category != _category)
        {
            _category = Defs.Of(k.Value).Category;
            FillBuildRow();
        }
        BuildPicked?.Invoke(k);
    }

    public void SetHint(string text, bool bad = false)
    {
        _hint.Text = text;
        _hint.AddThemeColorOverride("font_color", bad ? Danger : Muted);
    }

    public void SetBarVisible(bool on)
    {
        _bar.Visible = on;
        _top.Visible = on;
        _alertBox.Visible = on;
        if (!on) _select.Visible = false;
    }

    // ---------- alerts ----------

    private void BuildAlerts()
    {
        _alertBox = Box(_root, new Color(0.08f, 0.06f, 0.05f, 0.75f));
        _alertBox.CustomMinimumSize = new Vector2(340, 0);
        _alertBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 8);
        _alertBox.GrowHorizontal = Control.GrowDirection.Begin;
        _alertBox.GrowVertical = Control.GrowDirection.End;
        _alertBox.OffsetTop += 84;
        _alertBox.OffsetBottom += 84;
        _alerts = new VBoxContainer();
        _alerts.AddThemeConstantOverride("separation", 3);
        _alertBox.AddChild(_alerts);
    }

    private void ShowAlerts(Sim sim)
    {
        int stamp = 17;
        foreach (var a in sim.Alerts) stamp = unchecked(stamp * 31 + a.Key.GetHashCode() + (int)(a.Time * 10));
        if (stamp == _alertStamp && sim.Time - _alertsTime < 2) return;
        _alertStamp = stamp;
        _alertsTime = sim.Time;
        Clear(_alerts);
        var recent = sim.Alerts.Where(a => sim.Time - a.Time < 45).Reverse().Take(6).ToList();
        _alertBox.Visible = recent.Count > 0 && _bar.Visible;
        foreach (var a in recent)
        {
            var alert = a;
            var col = a.Severity switch { Severity.Danger => Danger, Severity.Warning => Amber, _ => Cream };
            var b = new Button { Text = a.Text, Flat = true, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None };
            b.AddThemeColorOverride("font_color", col);
            b.AddThemeColorOverride("font_hover_color", Colors.White);
            b.AddThemeFontSizeOverride("font_size", 14);
            b.TooltipText = "Click to look";
            b.Pressed += () => AlertClicked?.Invoke(alert);
            _alerts.AddChild(b);
        }
    }

    // ---------- selection ----------

    private void BuildSelection()
    {
        _select = Box(_root);
        _select.CustomMinimumSize = new Vector2(330, 0);
        _select.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 8);
        _select.GrowVertical = Control.GrowDirection.Begin;
        _select.GrowHorizontal = Control.GrowDirection.End;
        _select.OffsetTop -= 142;
        _select.OffsetBottom -= 142;
        _selectBody = new VBoxContainer();
        _select.AddChild(_selectBody);
        _select.Visible = false;

        // The carrier share lives in a small settler panel at the left.
        var share = Box(_root, new Color(0.08f, 0.06f, 0.05f, 0.75f));
        var col = new VBoxContainer();
        share.AddChild(col);
        _shareLabel = Text(col, "", 13, Muted);
        _share = new HSlider { MinValue = 0.15, MaxValue = 0.7, Step = 0.05, Value = 0.35, CustomMinimumSize = new Vector2(220, 18), FocusMode = Control.FocusModeEnum.None };
        _share.ValueChanged += v => CarrierShareChanged?.Invoke((float)v);
        col.AddChild(_share);
        share.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 8);
        share.OffsetTop += 84;
        share.OffsetBottom += 84;
        _shareBox = share;
    }

    private PanelContainer _shareBox = null!;

    public void Select(Building? b)
    {
        _selected = b;
        RebuildSelection();
    }

    private string _selectKey = "";

    private void RebuildSelection()
    {
        Clear(_selectBody);
        _select.Visible = _selected != null && _bar.Visible;
        if (_selected == null) return;
        var b = _selected;
        Text(_selectBody, b.Def.Name, 19, Amber);
        var info = Text(_selectBody, "", 14);
        info.SetMeta("info", true);
        info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        info.CustomMinimumSize = new Vector2(310, 0);
        var desc = Text(_selectBody, b.Def.Description, 13, Muted);
        desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        desc.CustomMinimumSize = new Vector2(310, 0);
        if (b.Kind == Kind.TownHall) return;
        var row = new HBoxContainer();
        _selectBody.AddChild(row);
        if (b.Def.Workers > 0 && b.Built)
        {
            foreach (var p in new[] { Priority.Low, Priority.Normal, Priority.High })
            {
                var pr = p;
                var btn = Btn(row, p.ToString(), () => { PriorityPicked?.Invoke(b, pr); RebuildSelection(); }, 13);
                Highlight(btn, b.Priority == p);
            }
            if (b.Def.IsProducer) Btn(row, b.Paused ? "Resume" : "Pause", () => { PauseToggled?.Invoke(b); RebuildSelection(); }, 13);
        }
        Btn(row, b.Built ? "Demolish" : "Cancel", () => DemolishPressed?.Invoke(b), 13);
    }

    private void UpdateSelection(Sim sim)
    {
        if (_selected == null) return;
        if (_selected.Dead) { Select(null); return; }
        var b = _selected;
        var lines = new List<string>();
        if (!b.Built)
        {
            string mats = $"logs {b.Delivered[0]}/{b.Def.Wood}" + (b.Def.Stone > 0 ? $", stone {b.Delivered[1]}/{b.Def.Stone}" : "");
            lines.Add($"Under construction: {mats}");
            lines.Add($"Building {b.Progress / Math.Max(0.1f, b.Def.BuildTime) * 100:0}%  ({b.Builders} builder{(b.Builders == 1 ? "" : "s")})");
        }
        else
        {
            lines.Add($"Health {b.Hp:0}/{b.Def.Hp:0}");
            if (b.Def.Workers > 0) lines.Add(b.Def.IsTower ? $"Crew {b.Workers}/{b.Def.Workers}" : $"Workers {b.Workers}/{b.Def.Workers}  ·  priority {b.Priority}");
            if (b.Def.Ammo is { } ammo) lines.Add($"{Goods.Name(ammo)}: {b.Ammo}/{b.Def.Magazine}  (+{b.Incoming[(int)ammo]} on the way)");
            if (b.Def.IsTower) lines.Add($"Range {b.Def.Range:0.#}  ·  damage {b.Def.Damage:0}{(b.Def.Pierce ? " (pierces armour)" : "")}{(b.Def.Splash > 0 ? " (splash)" : "")}");
            if (b.Def.Input is { } i1) lines.Add($"In: {Goods.Name(i1)} {b.Stock[(int)i1]}/{b.Def.InputCap}" + (b.Def.Input2 is { } i2 ? $", {Goods.Name(i2)} {b.Stock[(int)i2]}/{b.Def.InputCap}" : ""));
            if (b.Def.Output is { } o) lines.Add($"Out: {Goods.Name(o)} {b.Stock[(int)o]}/{b.Def.OutputCap}" + (b.Def.Resource != null || b.Kind == Kind.Farm ? $"  ·  yield {sim.YieldAt(b) * 100:0}%" : ""));
            if (b.Def.IsStorage)
            {
                var held = Enumerable.Range(0, Goods.Count).Where(g => b.Def.StoreCap![g] > 0 && b.Stock[g] > 0).Select(g => $"{Goods.Names[g]} {b.Stock[g]}");
                lines.Add("Holds: " + (held.Any() ? string.Join(", ", held) : "nothing yet"));
            }
            if (b.Status != "") lines.Add(b.Status);
        }
        string text = string.Join("\n", lines);
        foreach (var c in _selectBody.GetChildren())
            if (c is Label l && l.HasMeta("info")) l.Text = text;
    }

    // ---------- banner and modal ----------

    private void BuildBanner()
    {
        _bannerBox = Box(_root, new Color(0.06f, 0.04f, 0.04f, 0.82f));
        _banner = Text(_bannerBox, "", 26, Amber);
        _bannerBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize);
        _bannerBox.GrowHorizontal = Control.GrowDirection.Both;
        _bannerBox.OffsetTop = 110;
        _banner.HorizontalAlignment = HorizontalAlignment.Center;
        _bannerBox.Visible = false;
    }

    public void Banner(string text, Color? color = null, float seconds = 4)
    {
        _banner.Text = text;
        _banner.AddThemeColorOverride("font_color", color ?? Amber);
        _bannerBox.Visible = true;
        _bannerTime = seconds;
        _bannerBox.ResetSize();
        var bs = _bannerBox.GetCombinedMinimumSize();
        _bannerBox.OffsetLeft = -bs.X / 2;
        _bannerBox.OffsetRight = bs.X / 2;
        _bannerBox.OffsetTop = 110;
        _bannerBox.OffsetBottom = 110 + bs.Y;
    }

    private void BuildModal()
    {
        _modal = Box(_root, new Color(0.09f, 0.07f, 0.055f, 0.95f));
        _modal.CustomMinimumSize = new Vector2(620, 0);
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

    private void OpenModal()
    {
        Clear(_modalBody);
        _modal.Visible = true;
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

    private Difficulty _difficulty = Difficulty.Normal;
    private int _days = 8;

    public void ShowTitle()
    {
        OpenModal();
        var t = Text(_modalBody, "QUIVERHOLD", 46, Amber);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var s = Text(_modalBody, "Your walls are only as strong as your supply lines.", 18, Cream);
        s.HorizontalAlignment = HorizontalAlignment.Center;
        var body = Text(_modalBody,
            "Settle Ashen Vale. Fell trees, make arrows, and have your carriers bring them to the towers.\n" +
            "Every dusk the Hollowed come out of the Blight's nests; at dawn they burn away.\n" +
            "A tower with no arrows is a wooden post. Survive the final siege on the last night to win.", 15, Muted);
        body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.CustomMinimumSize = new Vector2(580, 0);
        var diffRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _modalBody.AddChild(diffRow);
        Text(diffRow, "Horde:  ", 15, Muted);
        var diffButtons = new List<Button>();
        foreach (var d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
        {
            var dd = d;
            var b = Btn(diffRow, d.ToString(), () => { _difficulty = dd; foreach (var x in diffButtons) Highlight(x, x.Text == dd.ToString()); });
            diffButtons.Add(b);
            Highlight(b, d == _difficulty);
        }
        var dayRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _modalBody.AddChild(dayRow);
        Text(dayRow, "Length: ", 15, Muted);
        var dayButtons = new List<Button>();
        foreach (var (n, label) in new[] { (5, "Short (5 days)"), (8, "Standard (8 days)"), (12, "Long (12 days)") })
        {
            int nn = n;
            var b = Btn(dayRow, label, () => { _days = nn; foreach (var x in dayButtons) Highlight(x, x.GetMeta("days").AsInt32() == nn); });
            b.SetMeta("days", n);
            dayButtons.Add(b);
            Highlight(b, n == _days);
        }
        var controls = Text(_modalBody,
            "Build from the bar at the bottom; drag to draw walls and roads.  Left-click selects.  Right-click cancels.\n" +
            "WASD / right-drag pan · wheel zoom · Q/E turn · Tab supply view · Space pause · 1 2 3 speed · F1 help", 13, Muted);
        controls.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        controls.CustomMinimumSize = new Vector2(580, 0);
        controls.HorizontalAlignment = HorizontalAlignment.Center;
        var start = Btn(_modalBody, "Begin the landing", () => { CloseModal(); StartPressed?.Invoke(_difficulty, _days); }, 20);
        start.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        CallDeferred(nameof(CentreModal));
    }

    public void ShowHelp()
    {
        OpenModal();
        Text(_modalBody, "How Quiverhold works", 24, Amber);
        var t = Text(_modalBody,
            "• Lumber Camps fell trees near them. A Fletcher turns 1 log into 10 arrows.\n" +
            "• Carriers walk goods to where they are needed. Towers come first, then sites, then workshops.\n" +
            "• Archer Towers, Catapults and Ballistae need a crew of one and fire what you make. Watch their bars.\n" +
            "• A Depot holds ammunition near the walls so towers refill fast during a wave.\n" +
            "• Houses and food grow your settlers. Settlers not working in buildings are your carriers and builders.\n" +
            "• Outposts extend where you may build. The best stone and iron are far out, near the Blight.\n" +
            "• Runners and crows hunt carriers; carriers run for shelter when the horde is close.\n" +
            "• Brutes shrug off arrows: use catapults and ballistae. Wallbreakers smash walls.\n" +
            "• Tab shows the supply view: towers by ammo, stores, and every carrier's route.", 15, Cream);
        t.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        t.CustomMinimumSize = new Vector2(600, 0);
        Btn(_modalBody, "Back to the valley", CloseModal, 17).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        CallDeferred(nameof(CentreModal));
    }

    public void ShowEnd(Sim sim)
    {
        OpenModal();
        bool won = sim.Outcome == Outcome.Victory;
        var t = Text(_modalBody, won ? "THE VALLEY HOLDS" : "THE VALLEY IS LOST", 38, won ? Amber : Danger);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var r = Text(_modalBody, sim.OutcomeReason, 17, Cream);
        r.HorizontalAlignment = HorizontalAlignment.Center;
        var sc = sim.Score;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 40);
        _modalBody.AddChild(grid);
        void Row(string a, string b) { Text(grid, a, 16, Muted); Text(grid, b, 16, Cream); }
        Row("Days survived", $"{sc.DaysSurvived} of {sim.Days}");
        Row("Hollowed slain", sc.Kills.ToString());
        Row("Most settlers", sc.PeakSettlers.ToString());
        Row("Settlers lost", sc.SettlersLost.ToString());
        Row("Buildings lost", sc.BuildingsLost.ToString());
        Row("Ammunition fired", sc.AmmoFired.ToString());
        Row("Ammunition left", sc.AmmoLeft.ToString());
        Row("Horde", $"{sim.Difficulty}");
        Text(grid, "Score", 20, Amber);
        Text(grid, sc.Total.ToString("N0"), 20, Amber);
        Btn(_modalBody, "Play again", () => RestartPressed?.Invoke(), 19).SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        CallDeferred(nameof(CentreModal));
    }

    // ---------- every frame ----------

    public void Show(Sim sim, int speed, bool supply, double delta)
    {
        int day = Math.Min(sim.Day, sim.Days);
        _day.Text = sim.FinalNight ? $"Day {day}/{sim.Days} · FINAL" : $"Day {day} of {sim.Days}";
        _day.AddThemeColorOverride("font_color", sim.FinalNight ? Danger : Amber);
        _clock.Text = sim.IsNight ? $"   Night · dawn in {Clock(sim.UntilDawn)}" : $"   Dusk in {Clock(sim.UntilDusk)}";
        _clock.AddThemeColorOverride("font_color", sim.IsNight ? Danger : sim.UntilDusk < 30 ? Amber : Cream);
        _dayBar.Value = sim.DayTime / Config.DayLength;
        string from = string.Join(" & ", sim.TonightFrom.Select(n => n.Name.Replace("the ", "")));
        _wave.Text = sim.IsNight
            ? $"{sim.Enemies.Count} Hollowed in the valley" + (sim.Pending > 0 ? $", {sim.Pending} more coming" : "")
            : $"Tonight: ~{sim.WaveSize + (sim.FinalNight ? 1 : 0)} from {from}";

        _settlers.Text = $"Settlers {sim.Settlers}/{sim.Housing}\n{sim.WorkersAssigned} at work · {sim.Carriers.Count} carry";
        _settlers.AddThemeColorOverride("font_color", sim.Hungry ? Danger : Cream);
        Sample(sim);
        var rates = Rates(sim);
        for (int g = 0; g < Goods.Count; g++)
        {
            int total = sim.Total((Good)g, Goods.IsAmmo((Good)g));
            string rate = rates == null ? "" : rates[g] == 0 ? "" : rates[g] > 0 ? $"  +{rates[g]}" : $"  {rates[g]}";
            _goods[g].Text = total + rate;
            bool low = g == (int)Good.Food ? sim.Hungry || total < sim.Settlers : false;
            _goods[g].AddThemeColorOverride("font_color", low ? Danger : Cream);
        }
        for (int s = 0; s < 4; s++) Highlight(_speeds[s], s == speed);
        Highlight(_supply, supply);
        _shareLabel.Text = $"Keep {(int)Math.Round(sim.CarrierShare * 100)}% of settlers free to carry and build";

        foreach (var (k, b) in _buildButtons)
        {
            b.Disabled = !sim.CanAfford(k);
            Highlight(b, Tool == k);
        }
        ShowAlerts(sim);
        UpdateSelection(sim);
        if (_bannerTime > 0)
        {
            _bannerTime -= (float)delta;
            _bannerBox.Modulate = new Color(1, 1, 1, Math.Clamp(_bannerTime, 0, 1));
            if (_bannerTime <= 0) _bannerBox.Visible = false;
        }
        _shareBox.Visible = _bar.Visible;
    }

    private static string Clock(float s)
    {
        int t = (int)MathF.Ceiling(s);
        return $"{t / 60}:{t % 60:00}";
    }

    private void Sample(Sim sim)
    {
        if (sim.Time - _lastSample < 5) return;
        if (sim.Time < _lastSample) _samples.Clear();
        _lastSample = sim.Time;
        _samples.Enqueue((sim.Time, Enumerable.Range(0, Goods.Count).Select(g => sim.Total((Good)g, Goods.IsAmmo((Good)g))).ToArray()));
        while (_samples.Count > 13) _samples.Dequeue();
    }

    /// <summary>Change per minute over the last minute of game time.</summary>
    private int[]? Rates(Sim sim)
    {
        if (_samples.Count < 3) return null;
        var (t0, first) = _samples.Peek();
        var (t1, last) = _samples.Last();
        float minutes = (t1 - t0) / 60f;
        if (minutes <= 0) return null;
        return Enumerable.Range(0, Goods.Count).Select(g => (int)MathF.Round((last[g] - first[g]) / minutes)).ToArray();
    }
}
