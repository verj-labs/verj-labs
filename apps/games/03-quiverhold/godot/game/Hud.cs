using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// The in-game interface, built entirely from the content pack: goods (with rates per
/// minute), the day and wave clock, the build menu by the pack's categories, the selected
/// building's panel (priority, recipe, upgrade, trade orders), clickable alerts, the current
/// objective, arrows to tonight's nests and a banner. Menus live in Menus.cs.
/// </summary>
public partial class Hud : CanvasLayer
{
    public event Action<BuildingDef?>? BuildPicked;
    public event Action<int>? SpeedPicked;
    public event Action? SupplyToggled;
    public event Action<Alert>? AlertClicked;
    public event Action<Building, Priority>? PriorityPicked;
    public event Action<Building>? PauseToggled;
    public event Action<Building>? DemolishPressed;
    public event Action<Building>? UpgradePressed;
    public event Action<Building, int>? RecipePicked;
    public event Action<Building, int, int, int>? TradeSet;
    public event Action<float>? CarrierShareChanged;
    public event Action? MenuPressed;

    private static readonly Color PanelCol = new(0.11f, 0.085f, 0.065f, 0.9f);
    private static readonly Color Edge = new(0.45f, 0.33f, 0.2f);
    private static readonly Color Cream = new(0.96f, 0.91f, 0.8f);
    private static readonly Color Muted = new(0.75f, 0.68f, 0.57f);
    private static readonly Color Amber = new(1f, 0.75f, 0.3f);
    private static readonly Color Danger = new(1f, 0.45f, 0.38f);
    private static readonly Color Ok = new(0.6f, 0.9f, 0.5f);

    private Content C => Data.C;
    private Control _root = null!;
    private Label _day = null!, _clock = null!, _wave = null!, _settlers = null!;
    private ProgressBar _dayBar = null!;
    private readonly List<(GoodDef Good, Label Value)> _goods = new();
    private readonly Button[] _speeds = new Button[4];
    private Button _supply = null!;
    private HBoxContainer _tabs = null!, _buildRow = null!;
    private string _category = "";
    private readonly Dictionary<BuildingDef, Button> _buildButtons = new();
    private VBoxContainer _alerts = null!;
    private PanelContainer _alertBox = null!, _select = null!, _bar = null!, _top = null!, _shareBox = null!, _objectiveBox = null!;
    private VBoxContainer _selectBody = null!;
    private Label _hint = null!, _banner = null!, _objective = null!, _shareLabel = null!;
    private PanelContainer _bannerBox = null!;
    private float _bannerTime;
    private HSlider _share = null!;
    private Building? _selected;
    private Sim? _sim;
    private int _alertStamp = -1;
    private float _alertsTime = -1;
    private WaveArrows _arrows = null!;
    private readonly Queue<(float T, int[] Totals)> _samples = new();
    private float _lastSample = -100;

    public BuildingDef? Tool { get; private set; }
    public Camera3D? Camera { set => _arrows.Camera = value; }

    public override void _Ready()
    {
        var theme = new Theme { DefaultFontSize = 15 };
        _root = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _arrows = new WaveArrows { MouseFilter = Control.MouseFilterEnum.Ignore };
        _arrows.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_arrows);
        _category = C.Pack.Categories.FirstOrDefault()?.Id ?? "";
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
            BgColor = bg, BorderColor = border ?? Edge,
            CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius, CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
            ContentMarginLeft = pad, ContentMarginRight = pad, ContentMarginTop = pad * 0.6f, ContentMarginBottom = pad * 0.6f,
        };
        s.SetBorderWidthAll(2);
        return s;
    }

    private static PanelContainer Box(Control parent, Color? bg = null)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Style(bg ?? PanelCol));
        parent.AddChild(p);
        return p;
    }

    private static Label Text(Control parent, string text = "", int size = 15, Color? color = null, float wrap = 0)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Cream);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.6f));
        l.AddThemeConstantOverride("shadow_offset_y", 1);
        if (wrap > 0) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(wrap, 0); }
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

    private string CostText(int[] cost)
    {
        var parts = new List<string>();
        for (int g = 0; g < cost.Length; g++) if (cost[g] > 0) parts.Add($"{cost[g]} {C.Goods[g].Name.ToLower()}");
        return parts.Count == 0 ? "free" : string.Join(", ", parts);
    }

    // ---------- top bar ----------

    private void BuildTop()
    {
        _top = Box(_root);
        _top.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 8);
        _top.GrowVertical = Control.GrowDirection.End;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _top.AddChild(row);
        var dayCol = new VBoxContainer { CustomMinimumSize = new Vector2(262, 0) };
        row.AddChild(dayCol);
        var dayRow = new HBoxContainer();
        dayCol.AddChild(dayRow);
        _day = Text(dayRow, "", 18, Amber);
        _clock = Text(dayRow, "", 15);
        _dayBar = new ProgressBar { MinValue = 0, MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(250, 7) };
        _dayBar.AddThemeStyleboxOverride("fill", Style(new Color(0.95f, 0.75f, 0.35f), new Color(0, 0, 0, 0), 3, 0));
        _dayBar.AddThemeStyleboxOverride("background", Style(new Color(0.06f, 0.06f, 0.1f), new Color(0, 0, 0, 0), 3, 0));
        dayCol.AddChild(_dayBar);
        _wave = Text(dayCol, "", 13, Muted);
        _wave.ClipText = true;
        _wave.CustomMinimumSize = new Vector2(262, 0);
        row.AddChild(new VSeparator());
        _settlers = Text(row, "", 15);
        _settlers.CustomMinimumSize = new Vector2(140, 0);
        // Goods in two rows, so a pack with many goods still fits.
        var hudGoods = C.Goods.Where(g => g.Hud).ToList();
        var grid = new GridContainer { Columns = Math.Max(1, (hudGoods.Count + 1) / 2) };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 0);
        row.AddChild(grid);
        foreach (var g in hudGoods)
        {
            var cell = new HBoxContainer { CustomMinimumSize = new Vector2(112, 0) };
            grid.AddChild(cell);
            var name = Text(cell, g.Name, 12, g.IsAmmo ? Amber : g.IsCurrency ? new Color(1f, 0.85f, 0.3f) : Muted);
            name.TooltipText = g.IsAmmo ? $"{g.Name} in storage and in towers." : g.IsCurrency ? "The treasury." : $"{g.Name} in storage.";
            name.MouseFilter = Control.MouseFilterEnum.Stop;
            _goods.Add((g, Text(cell, "0", 14)));
        }
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _supply = Btn(row, "Supply", () => SupplyToggled?.Invoke());
        _supply.TooltipText = "Tab: towers by ammo, stores, and every carrier's route";
        string[] names = { "II", "1x", "2x", "3x" };
        for (int s = 0; s < 4; s++)
        {
            int speed = s;
            _speeds[s] = Btn(row, names[s], () => SpeedPicked?.Invoke(speed));
            _speeds[s].CustomMinimumSize = new Vector2(36, 0);
        }
        Btn(row, "Menu", () => MenuPressed?.Invoke()).TooltipText = "Esc: pause, save, load, settings";
    }

    // ---------- build menu ----------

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
        foreach (var cat in C.Pack.Categories)
        {
            string id = cat.Id;
            var b = Btn(_tabs, cat.Name, () => { _category = id; FillBuildRow(); }, 14);
            b.SetMeta("cat", id);
        }
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 58), VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
        col.AddChild(scroll);
        _buildRow = new HBoxContainer();
        _buildRow.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_buildRow);
        FillBuildRow();
    }

    private void FillBuildRow()
    {
        Clear(_buildRow);
        _buildButtons.Clear();
        foreach (Button t in _tabs.GetChildren().OfType<Button>()) Highlight(t, t.GetMeta("cat").AsString() == _category);
        foreach (var d in C.Buildings.Where(d => d.Category == _category && !d.Hall))
        {
            var def = d;
            var b = Btn(_buildRow, d.Name, () => PickTool(Tool == def ? null : def), 13);
            b.CustomMinimumSize = new Vector2(118, 48);
            _buildButtons[d] = b;
        }
        RefreshBuildRow();
    }

    private void RefreshBuildRow()
    {
        foreach (var (d, b) in _buildButtons)
        {
            bool locked = _sim != null && !_sim.IsUnlocked(d), disabled = _sim != null && _sim.IsDisabled(d);
            var cost = _sim?.CostOf(d) ?? d.CostArr;
            b.Text = $"{d.Name}\n{(locked ? "locked" : disabled ? "not here" : CostText(cost))}";
            b.TooltipText = d.Description + (d.Workers > 0 ? $"\nWorkers: {d.Workers}" : "") + $"\nSize {d.Size}x{d.Size}" +
                            (locked ? "\nWin campaign maps to unlock it." : "") + (d.Upgrades.Length > 0 ? $"\nUpgrades: {string.Join(", ", d.Upgrades.Select(u => u.Name))}" : "");
        }
    }

    public void PickTool(BuildingDef? d)
    {
        Tool = d;
        if (d != null && d.Category != _category)
        {
            _category = d.Category;
            FillBuildRow();
        }
        BuildPicked?.Invoke(d);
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
        _shareBox.Visible = on;
        _objectiveBox.Visible = on && _objective.Text != "";
        _arrows.Visible = on;
        if (!on) _select.Visible = false;
    }

    // ---------- alerts and objectives ----------

    private void BuildAlerts()
    {
        _alertBox = Box(_root, new Color(0.08f, 0.06f, 0.05f, 0.75f));
        _alertBox.CustomMinimumSize = new Vector2(340, 0);
        _alerts = new VBoxContainer();
        _alerts.AddThemeConstantOverride("separation", 3);
        _alertBox.AddChild(_alerts);
        _alertBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 8);
        _alertBox.GrowHorizontal = Control.GrowDirection.Begin;
        _alertBox.GrowVertical = Control.GrowDirection.End;
        _alertBox.OffsetTop += 84;
        _alertBox.OffsetBottom += 84;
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
        _select.CustomMinimumSize = new Vector2(340, 0);
        _selectBody = new VBoxContainer();
        _select.AddChild(_selectBody);
        _select.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 8);
        _select.GrowVertical = Control.GrowDirection.Begin;
        _select.GrowHorizontal = Control.GrowDirection.End;
        _select.OffsetTop -= 150;
        _select.OffsetBottom -= 150;
        _select.Visible = false;

        _shareBox = Box(_root, new Color(0.08f, 0.06f, 0.05f, 0.75f));
        var col = new VBoxContainer();
        _shareBox.AddChild(col);
        _shareLabel = Text(col, "", 13, Muted);
        _share = new HSlider { MinValue = 0.15, MaxValue = 0.7, Step = 0.05, Value = 0.35, CustomMinimumSize = new Vector2(240, 18), FocusMode = Control.FocusModeEnum.None };
        _share.ValueChanged += v => CarrierShareChanged?.Invoke((float)v);
        col.AddChild(_share);
        _shareBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 8);
        _shareBox.OffsetTop += 84;
        _shareBox.OffsetBottom += 84;

        _objectiveBox = Box(_root, new Color(0.12f, 0.1f, 0.05f, 0.85f));
        _objective = Text(_objectiveBox, "", 15, Amber, wrap: 300);
        _objectiveBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 8);
        _objectiveBox.OffsetTop += 140;
        _objectiveBox.OffsetBottom += 140;
        _objectiveBox.Visible = false;
    }

    public void Select(Building? b)
    {
        _selected = b;
        RebuildSelection();
    }

    private void RebuildSelection()
    {
        Clear(_selectBody);
        _select.Visible = _selected != null && _bar.Visible && _sim != null;
        if (_selected == null || _sim == null) return;
        var b = _selected;
        var d = b.Def;
        Text(_selectBody, d.Name + (b.Level > 0 ? $"  (level {b.Level + 1})" : ""), 19, Amber);
        var info = Text(_selectBody, "", 14, wrap: 320);
        info.SetMeta("info", true);
        Text(_selectBody, d.Description, 13, Muted, wrap: 320);
        if (d.Hall) return;
        var row = new HBoxContainer();
        _selectBody.AddChild(row);
        if (d.Workers > 0 && b.Built)
        {
            foreach (var p in new[] { Priority.Low, Priority.Normal, Priority.High })
            {
                var pr = p;
                Highlight(Btn(row, p.ToString(), () => { PriorityPicked?.Invoke(b, pr); RebuildSelection(); }, 13), b.Priority == p);
            }
            if (d.IsProducer || d.Planter != null || d.Market != null) Btn(row, b.Paused ? "Resume" : "Pause", () => { PauseToggled?.Invoke(b); RebuildSelection(); }, 13);
        }
        Btn(row, b.Built ? "Demolish" : "Cancel", () => DemolishPressed?.Invoke(b), 13);
        if (b.Built && d.Producer is { Recipes.Length: > 1 } p2)
        {
            var rrow = new HBoxContainer();
            _selectBody.AddChild(rrow);
            Text(rrow, "Make: ", 13, Muted);
            for (int r = 0; r < p2.Recipes.Length; r++)
            {
                int ri = r;
                var rec = p2.Recipes[r];
                var btn = Btn(rrow, rec.Name != "" ? rec.Name : rec.Id, () => { RecipePicked?.Invoke(b, ri); RebuildSelection(); }, 13);
                btn.TooltipText = $"{CostText(Arr(rec.Ins))} → {CostText(Arr(rec.Outs))} every {rec.Time:0.#} s";
                Highlight(btn, b.Recipe == r);
            }
        }
        if (b.Built && b.NextUpgrade is { } u && !b.HasOrder)
        {
            var cost = _sim.Scaled(u.CostArr);
            var up = Btn(_selectBody, $"Upgrade: {u.Name} ({CostText(cost)})", () => { UpgradePressed?.Invoke(b); RebuildSelection(); }, 13);
            up.Disabled = !_sim.CanAfford(cost);
            up.TooltipText = UpgradeText(u);
        }
        if (b.Built && d.Market != null) MarketPanel(b);
    }

    private int[] Arr((int Good, int N)[] pairs)
    {
        var a = new int[C.Goods.Count];
        foreach (var (g, n) in pairs) a[g] += n;
        return a;
    }

    private static string UpgradeText(UpgradeDef u)
    {
        var parts = new List<string>();
        if (u.Hp > 0) parts.Add($"+{u.Hp:0} health");
        if (u.Range > 0) parts.Add($"+{u.Range:0.#} range");
        if (u.Damage > 0) parts.Add($"+{u.Damage:0} damage");
        if (u.Magazine > 0) parts.Add($"+{u.Magazine:0} magazine");
        if (u.Speed > 0) parts.Add($"+{u.Speed * 100:0}% speed");
        return string.Join(", ", parts);
    }

    /// <summary>Per good: sell above a line, or buy below one. -1 is off.</summary>
    private void MarketPanel(Building m)
    {
        Text(_selectBody, "Trade orders (stock line):", 13, Amber);
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 6);
        _selectBody.AddChild(grid);
        foreach (var g in C.Goods.Where(g => !g.IsCurrency))
        {
            int gi = g.Index;
            Text(grid, g.Name, 13);
            Text(grid, $"{_sim!.SellPrice(m, gi):0.#}/{_sim.BuyPrice(m, gi):0.#}", 12, Muted).TooltipText = "Sell / buy price each";
            var mode = new OptionButton { FocusMode = Control.FocusModeEnum.None };
            mode.AddItem("—"); mode.AddItem("Sell above"); mode.AddItem("Buy below");
            mode.Selected = m.SellAbove[gi] >= 0 ? 1 : m.BuyBelow[gi] >= 0 ? 2 : 0;
            var line = new SpinBox { MinValue = 0, MaxValue = 999, Step = 10, Value = Math.Max(m.SellAbove[gi], m.BuyBelow[gi]) < 0 ? 50 : Math.Max(m.SellAbove[gi], m.BuyBelow[gi]), CustomMinimumSize = new Vector2(80, 0) };
            void Apply()
            {
                int v = (int)line.Value;
                TradeSet?.Invoke(m, gi, mode.Selected == 1 ? v : -1, mode.Selected == 2 ? v : -1);
            }
            mode.ItemSelected += _ => Apply();
            line.ValueChanged += _ => Apply();
            grid.AddChild(mode);
            grid.AddChild(line);
        }
    }

    private void UpdateSelection(Sim sim)
    {
        if (_selected == null) return;
        if (_selected.Dead) { Select(null); return; }
        var b = _selected;
        var d = b.Def;
        var lines = new List<string>();
        if (b.HasOrder)
        {
            var parts = new List<string>();
            for (int g = 0; g < C.Goods.Count; g++) if (b.OrderCost[g] > 0 && g != C.CurrencyIndex) parts.Add($"{C.Goods[g].Name.ToLower()} {b.OrderDelivered[g]}/{b.OrderCost[g]}");
            lines.Add((b.Upgrading ? "Upgrading: " : "Under construction: ") + string.Join(", ", parts));
            lines.Add($"Work {b.Progress / Math.Max(0.1f, b.OrderTime) * 100:0}%  ({b.Builders} builder{(b.Builders == 1 ? "" : "s")})");
        }
        if (b.Built)
        {
            lines.Add($"Health {b.Hp:0}/{b.MaxHp:0}");
            if (d.Workers > 0) lines.Add(d.Tower != null ? $"Crew {b.Workers}/{d.Workers}" : $"Workers {b.Workers}/{d.Workers}  ·  priority {b.Priority}");
            if (d.Tower is { } t)
            {
                if (!t.Infinite)
                    lines.Add($"Ammo {sim.Loaded(b)}/{sim.Magazine(b)}: " + string.Join(", ", t.Ammo.Select(a => $"{C.Goods[a.GoodIndex].Name.ToLower()} {b.Stock[a.GoodIndex]}")));
                lines.Add($"Range {sim.Range(b):0.#}" + (t.Pierce ? " · pierces armour" : "") + (t.Splash > 0 ? " · splash" : "") + (t.Air ? " · hits air" : ""));
            }
            if (d.Producer is { } p && p.Recipes.Length > 0)
            {
                var r = p.Recipes[Math.Clamp(b.Recipe, 0, p.Recipes.Length - 1)];
                if (r.Ins.Length > 0) lines.Add("In: " + string.Join(", ", r.Ins.Select(i => $"{C.Goods[i.Good].Name.ToLower()} {b.Stock[i.Good]}")));
                lines.Add("Out: " + string.Join(", ", r.Outs.Select(o => $"{C.Goods[o.Good].Name.ToLower()} {b.Stock[o.Good]}")) + (d.FertileBonus > 0 ? $" · yield {sim.YieldAt(b) * 100:0}%" : ""));
            }
            if (d.Harvester is { } h) lines.Add("Out: " + string.Join(", ", h.Outs.Select(o => $"{C.Goods[o.Good].Name.ToLower()} {b.Stock[o.Good]}")) + $" · yield {sim.YieldAt(b) * 100:0}%");
            if (d.IsStorage && d.Market == null)
            {
                var held = Enumerable.Range(0, C.Goods.Count).Where(g => b.Stock[g] > 0).Select(g => $"{C.Goods[g].Name} {b.Stock[g]}");
                lines.Add("Holds: " + (held.Any() ? string.Join(", ", held) : "nothing yet"));
            }
            if (d.Carts > 0) lines.Add($"Carts: {sim.Carriers.Count(c => c.IsCart && c.Stable == b.Id)}/{d.Carts}" + (sim.Paths.RoadBeside(b) ? "" : " · needs a road beside it!"));
            if (b.Status != "") lines.Add(b.Status);
        }
        string text = string.Join("\n", lines);
        foreach (var c in _selectBody.GetChildren())
            if (c is Label l && l.HasMeta("info")) l.Text = text;
    }

    // ---------- banner ----------

    private void BuildBanner()
    {
        _bannerBox = Box(_root, new Color(0.06f, 0.04f, 0.04f, 0.82f));
        _banner = Text(_bannerBox, "", 26, Amber);
        _banner.HorizontalAlignment = HorizontalAlignment.Center;
        _bannerBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize);
        _bannerBox.GrowHorizontal = Control.GrowDirection.Both;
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

    // ---------- every frame ----------

    public void Show(Sim sim, int speed, bool supply, double delta)
    {
        bool fresh = _sim != sim;
        _sim = sim;
        if (fresh) { RefreshBuildRow(); _share.SetValueNoSignal(sim.CarrierShare); }
        int day = sim.Endless ? sim.Day : Math.Min(sim.Day, sim.Days);
        if (sim.Phase == Phase.Landing)
        {
            _day.Text = "Landing";
            _clock.Text = "";
            _wave.Text = C.Text("landing", "Choose where to place your hall.");
        }
        else
        {
            _day.Text = sim.Endless ? $"Day {day}" : sim.FinalNight ? $"Day {day}/{sim.Days} · FINAL" : $"Day {day} of {sim.Days}";
            _day.AddThemeColorOverride("font_color", sim.FinalNight ? Danger : Amber);
            _clock.Text = sim.IsNight ? $"   Night · dawn in {Clock(sim.UntilDawn)}" : $"   Dusk in {Clock(sim.UntilDusk)}";
            _clock.AddThemeColorOverride("font_color", sim.IsNight ? Danger : sim.UntilDusk < 30 ? Amber : Cream);
            string from = string.Join(" & ", sim.TonightFrom.Select(n => n.Name.Replace("the ", "")));
            _wave.Text = sim.IsNight
                ? $"{sim.Enemies.Count} in the valley" + (sim.Pending > 0 ? $", {sim.Pending} more coming" : "")
                : $"Tonight: ~{sim.WaveSize + (sim.BossNight(sim.Day) ? 1 : 0)} from {from}";
        }
        _dayBar.Value = sim.DayTime / Config.DayLength;
        _settlers.Text = $"Settlers {sim.Settlers}/{sim.Housing}\n{sim.WorkersAssigned} work · {sim.Carriers.Count} carry";
        _settlers.AddThemeColorOverride("font_color", sim.Hungry ? Danger : Cream);
        Sample(sim);
        var rates = Rates();
        foreach (var (g, label) in _goods)
        {
            int total = sim.Total(g.Index, g.IsAmmo);
            if (g.IsFood) total = sim.FoodTotal();
            int r = rates == null ? 0 : rates[g.Index];
            label.Text = total + (r == 0 ? "" : r > 0 ? $" +{r}" : $" {r}");
            label.AddThemeColorOverride("font_color", g.IsFood && (sim.Hungry || total < sim.Settlers) ? Danger : Cream);
        }
        for (int s = 0; s < 4; s++) Highlight(_speeds[s], s == speed);
        Highlight(_supply, supply);
        _shareLabel.Text = $"Keep {(int)Math.Round(sim.CarrierShare * 100)}% of settlers free to carry and build";
        foreach (var (d, b) in _buildButtons)
        {
            b.Disabled = sim.Phase != Phase.Playing || !sim.IsUnlocked(d) || sim.IsDisabled(d) || !sim.CanAfford(d);
            Highlight(b, Tool == d);
        }
        if (Engine.GetFramesDrawn() % 30 == 0) RefreshBuildRow();
        ShowAlerts(sim);
        UpdateSelection(sim);
        var o = sim.CurrentObjective;
        _objective.Text = o == null ? "" : $"Objective {sim.Objective + 1}/{sim.Def.Objectives.Length}: {o.Text}";
        _objectiveBox.Visible = o != null && _bar.Visible;
        _arrows.Sim = sim;
        _arrows.QueueRedraw();
        if (_bannerTime > 0)
        {
            _bannerTime -= (float)delta;
            _bannerBox.Modulate = new Color(1, 1, 1, Math.Clamp(_bannerTime, 0, 1));
            if (_bannerTime <= 0) _bannerBox.Visible = false;
        }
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
        _samples.Enqueue((sim.Time, C.Goods.Select(g => g.IsFood ? sim.FoodTotal() : sim.Total(g.Index, g.IsAmmo)).ToArray()));
        while (_samples.Count > 13) _samples.Dequeue();
    }

    private int[]? Rates()
    {
        if (_samples.Count < 3) return null;
        var (t0, first) = _samples.Peek();
        var (t1, last) = _samples.Last();
        float minutes = (t1 - t0) / 60f;
        if (minutes <= 0) return null;
        return Enumerable.Range(0, first.Length).Select(g => (int)MathF.Round((last[g] - first[g]) / minutes)).ToArray();
    }
}

/// <summary>Arrows at the screen edge pointing to tonight's nests, with the countdown.</summary>
public partial class WaveArrows : Control
{
    public Camera3D? Camera;
    public Sim? Sim;

    public override void _Draw()
    {
        if (Camera == null || Sim == null || Sim.Phase != Phase.Playing || Sim.IsNight) return;
        var size = GetViewportRect().Size;
        var centre = size / 2;
        var font = GetThemeDefaultFont();
        foreach (var n in Sim.TonightFrom)
        {
            var world = new Vector3(n.X + 0.5f, 0, n.Y + 0.5f);
            if (Camera.IsPositionBehind(world)) continue;
            var p = Camera.UnprojectPosition(world);
            bool on = p.X > 60 && p.Y > 110 && p.X < size.X - 60 && p.Y < size.Y - 170;
            var dir = (p - centre).Normalized();
            var at = on ? p : centre + dir * Mathf.Min((size.X / 2 - 70) / Mathf.Max(0.01f, Mathf.Abs(dir.X)), (size.Y / 2 - 150) / Mathf.Max(0.01f, Mathf.Abs(dir.Y)));
            var col = Sim.UntilDusk < 30 ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.8f, 0.35f);
            var tip = at + dir * 18;
            var side = new Vector2(-dir.Y, dir.X) * 11;
            DrawColoredPolygon(new[] { tip, at - dir * 6 + side, at - dir * 6 - side }, col);
            int t = (int)Sim.UntilDusk;
            DrawString(font, at - dir * 30 - new Vector2(40, -5), $"{n.Name.Replace("the ", "")} {t / 60}:{t % 60:00}", HorizontalAlignment.Center, 80, 13, col);
        }
    }
}
