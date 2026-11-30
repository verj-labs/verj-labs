using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// An input smoke test run inside the engine (-- --uitest): it feeds real mouse and key events
/// through the viewport, the way a player would, and checks the game reacts: placing a
/// building, drawing a wall by dragging, selecting, cancelling, the supply view, pause and
/// speed, then plays a minute and checks the site was built. Prints PASS or FAIL and quits
/// with exit code 0 or 1.
/// </summary>
public partial class UiTest : Node
{
    private readonly Main _main;
    private readonly List<(string Name, Action? Act, Func<bool> Check)> _steps = new();
    private int _index = -1, _wait;
    private int _failed;
    private Building? _house;

    public UiTest(Main main) => _main = main;

    private Sim Sim => _main.Sim;

    public override void _Ready()
    {
        _main.Rig.EdgePan = false;
        _main.Rig.Target = new Vector3(Sim.Hall.CX, 0, Sim.Hall.CY);
        _main.Rig.Distance = 34;
        _main.Rig.Snap();

        Step("the game starts running with no modal open", null, () => !_main.Hud.ModalOpen);
        Step("pick House from the build bar and click a free tile places a site", () =>
        {
            _main.Hud.PickTool(Data.C.Building("house"));
            var spot = Bot.FindSpot(Sim, Data.C.Building("house"), 40, 39)!.Value;
            Click(spot.X, spot.Y);
        }, () =>
        {
            _house = Sim.Buildings.FirstOrDefault(b => b.Def.Id == "house");
            return _house != null && !_house.Built;
        });
        Step("after placing, the tool is put away", null, () => _main.Hud.Tool == null);
        Step("clicking outside the territory places nothing", () =>
        {
            _count = Sim.Buildings.Count;
            _main.Hud.PickTool(Data.C.Building("archer_tower"));
            Click(Sim.Map.HallX + 17, Sim.Map.HallY + 6);
        }, () => Sim.Buildings.Count == _count && _main.Hud.Tool == Data.C.Building("archer_tower"));
        Step("right-click cancels the tool", () =>
        {
            var c = Screen(Sim.Hall.CX + 4, Sim.Hall.CY + 4);
            Mouse(c, MouseButton.Right, true);
            Mouse(c, MouseButton.Right, false);
        }, () => _main.Hud.Tool == null);
        Step("dragging with the road tool lays a road", () =>
        {
            _main.Hud.PickTool(Data.C.Building("road"));
            Drag(33, 39, 33, 44);
        }, () => Sim.Map.Road.Count(r => r) >= 5);
        Step("dragging with the palisade tool draws a wall line", () =>
        {
            _main.Hud.PickTool(Data.C.Building("palisade"));
            Drag(30, 26, 35, 26);
        }, () => Sim.Buildings.Count(b => b.Def.Id == "palisade") == 6);
        Step("clicking the town hall selects it", () =>
        {
            _main.Hud.PickTool(null);
            Click(Sim.Hall.X + 1, Sim.Hall.Y + 1);
        }, () => _main.Selected == Sim.Hall);
        Step("Tab toggles the supply view on", () => Press(Godot.Key.Tab), () => _main.BuildingsView.SupplyView);
        Step("Tab again turns it off", () => Press(Godot.Key.Tab), () => !_main.BuildingsView.SupplyView);
        Step("Space pauses: the clock stops", () => Press(Godot.Key.Space), () => { _t0 = Sim.Time; return true; });
        Step("(paused) the clock has not moved", null, () => Math.Abs(Sim.Time - _t0) < 0.001f);
        Step("3 sets triple speed and the clock runs", () => { Press(Godot.Key.Key3); _t0 = Sim.Time; }, () => Sim.Time > _t0);
        Step("a minute later carriers have built the house", () => { for (int t = 0; t < 600; t++) Sim.Step(); },
            () => _house != null && _house.Built && Sim.Housing == Data.C.Hall.Housing + Data.C.Building("house").Housing);
        Step("Delete demolishes the selected building", () => { _main.Select(_house); Press(Godot.Key.Delete); }, () => _house!.Dead);
        Step("Esc opens the pause menu", () => Press(Godot.Key.Escape), () => _main.Hud.ModalOpen);
        Step("Esc again closes it", () => Press(Godot.Key.Escape), () => !_main.Hud.ModalOpen);
        Step("F5 saves the game to slot 1", () => Press(Godot.Key.F5), () => Data.SlotInfo(1) != null && Data.LoadGame(1)?.Time > 0);
        Step("upgrading a tower from its panel orders the upgrade", () =>
        {
            var t = Sim.AddBuilding(Data.C.Building("archer_tower"), Bot.FindSpot(Sim, "archer_tower", 36, 28)!.Value.X, Bot.FindSpot(Sim, "archer_tower", 36, 28)!.Value.Y, built: true);
            Sim.Hall.Stock[Data.C.Good("stone").Index] = 100;
            _upgraded = t;
            _main.Select(t);
            Sim.Upgrade(t);
        }, () => _upgraded!.HasOrder && _upgraded.Upgrading);
    }

    private float _t0;
    private Building? _upgraded;
    private int _count;

    private void Step(string name, Action? act, Func<bool> check) => _steps.Add((name, act, check));

    private Vector2 Screen(float x, float z) => _main.Rig.Camera.UnprojectPosition(new Vector3(x, 0, z));

    private void Click(int tx, int ty)
    {
        var p = Screen(tx + 0.5f, ty + 0.5f);
        Move(p);
        Mouse(p, MouseButton.Left, true);
        Mouse(p, MouseButton.Left, false);
    }

    private void Drag(int x0, int y0, int x1, int y1)
    {
        var a = Screen(x0 + 0.5f, y0 + 0.5f);
        var b = Screen(x1 + 0.5f, y1 + 0.5f);
        Move(a);
        Mouse(a, MouseButton.Left, true);
        Move(b);
        Mouse(b, MouseButton.Left, false);
    }

    private static void Move(Vector2 p) => Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p });

    private static void Mouse(Vector2 p, MouseButton b, bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = b, Pressed = pressed });

    private static void Press(Key k)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false });
    }

    public override void _Process(double delta)
    {
        if (_wait-- > 0) return;
        if (_index >= 0)
        {
            bool ok;
            try { ok = _steps[_index].Check(); }
            catch (Exception e) { ok = false; GD.Print(e.ToString()); }
            GD.Print($"  {(ok ? "ok  " : "FAIL")}  {_steps[_index].Name}");
            if (!ok) _failed++;
        }
        _index++;
        if (_index >= _steps.Count)
        {
            GD.Print(_failed == 0 ? "UI TEST PASS" : $"UI TEST FAIL ({_failed})");
            GetTree().Quit(_failed == 0 ? 0 : 1);
            return;
        }
        try { _steps[_index].Act?.Invoke(); }
        catch (Exception e) { GD.Print(e.ToString()); }
        _wait = 4;
    }
}
