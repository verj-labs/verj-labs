using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// The Look tool: pick an ant (or the queen) to see what it is doing, and follow it with the
/// camera. A small amber ring marks the picked ant.
/// </summary>
public partial class Inspector : Node3D
{
    private const int QueenId = -2;
    private const int None = -1;

    private readonly Main _main;
    private readonly AntView _ants;
    private MeshInstance3D _ring = null!;
    private int _picked = None;
    private bool _follow;

    public Inspector(Main main, AntView ants)
    {
        _main = main;
        _ants = ants;
    }

    public bool Picked => _picked != None;

    public override void _Ready()
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.74f, 0.3f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.6f, 0.2f),
            EmissionEnergyMultiplier = 1.6f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = true,
        };
        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.42f, OuterRadius = 0.5f, Rings = 24, RingSegments = 8 },
            MaterialOverride = mat,
            RotationDegrees = new Vector3(90, 0, 0),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_ring);
    }

    private Sim Sim => _main.Sim;

    public void PickAt(Vector2 screen)
    {
        var p = _main.Rig.PointOnSlab(screen);
        if (p == null) { Clear(); return; }
        var at = new Vector3(p.Value.X, p.Value.Y, 0);
        int best = None;
        float bestD = 1.6f;
        foreach (var a in Sim.Ants)
        {
            var pos = _ants.AntPosition(a.Id);
            if (pos == null) continue;
            float d = (pos.Value - at).Length();
            if (d < bestD) { bestD = d; best = a.Id; }
        }
        if (Sim.QueenAlive && (_ants.QueenPosition - at).Length() < bestD) best = QueenId;
        _picked = best;
        if (best == None) _follow = false;
    }

    /// <summary>Pick an ant by id (scripted scenes).</summary>
    public void Pick(int id, bool follow)
    {
        _picked = id;
        _follow = follow;
    }

    public void PickQueen()
    {
        if (!Sim.QueenAlive) return;
        _picked = QueenId;
        _follow = true;
        if (_main.Rig.Distance > 22) _main.Rig.Distance = 18;
    }

    public void ToggleFollow()
    {
        if (_picked == None) { _main.Hud.Toast("Pick an ant with Look (7) first, or press Q for the queen."); return; }
        _follow = !_follow;
        if (_follow && _main.Rig.Distance > 22) _main.Rig.Distance = 18;
    }

    public void Clear()
    {
        _picked = None;
        _follow = false;
    }

    public void Update(bool running)
    {
        Vector3? pos = null;
        string? text = null;
        if (_picked == QueenId && Sim.QueenAlive)
        {
            pos = _ants.QueenPosition;
            text = QueenText();
        }
        else if (_picked >= 0)
        {
            var a = Sim.FindAnt(_picked);
            pos = a == null ? null : _ants.AntPosition(a.Id);
            if (a != null) text = AntText(a);
        }
        if (pos == null && _picked != None)
        {
            _main.Hud.Toast(_picked == QueenId ? "The queen is gone." : "That ant is gone.");
            Clear();
        }
        _ring.Visible = pos != null;
        if (pos != null)
        {
            _ring.Position = pos.Value + new Vector3(0, 0.15f, Layout.FrontZ + 0.05f);
            if (_follow)
            {
                var rig = _main.Rig;
                rig.Target = rig.Target.Lerp(new Vector3(pos.Value.X, pos.Value.Y + 0.5f, 0), 0.12f);
                rig.Apply();
            }
        }
        _main.Hud.ShowAnt(text == null ? null : text + (_follow ? "\n\nFollowing  ·  F to stop, Esc to let go" : "\n\nF to follow  ·  Esc to let go"));
    }

    private string AntText(Ant a)
    {
        string who = a.Caste switch
        {
            Caste.Soldier => "Soldier",
            Caste.Alate => "Winged queen",
            _ => "Worker",
        };
        string doing = a.Job switch
        {
            AntJob.ToDig => "Going to dig",
            AntJob.Digging => "Digging",
            AntJob.CarrySoil => "Carrying soil up to the mound",
            AntJob.DropSoil => "Dropping soil on the mound",
            AntJob.ForageOut => "Out looking for food",
            AntJob.CarryFood => "Carrying food home",
            AntJob.ReturnHome => "Heading home",
            AntJob.Resting => "Resting",
            AntJob.Nursing => "Tending the brood",
            AntJob.Guarding => "Guarding the entrance",
            AntJob.Fighting => "Fighting the spider!",
            AntJob.AlateWaiting => "Waiting for a warm rain to fly",
            AntJob.ToFlight => "Climbing out to fly",
            AntJob.Flying => "Flying away to found a colony",
            _ => "Deciding what to do",
        };
        if (a.Grabbed) doing = "Caught by the spider!";
        if (Sim.IsFounder(a))
        {
            who = "The founding queen";
            doing = Sim.Founding switch
            {
                FoundingStage.Landing => "Coming down after her wedding flight",
                FoundingStage.Sealed => "Sealed in, laying and tending her first brood",
                _ => a.Carrying == Carry.Soil ? "Carrying soil out of her chamber" : "Digging her founding chamber",
            };
            var w0 = Sim.World;
            return $"{who}\n{doing}\n{(w0.Y(a.Cell) == 0 ? "On the surface" : $"{w0.Y(a.Cell)} cells down")}  ·  {Sim.TempAt(a.Cell):0}°C\n"
                   + $"Eggs {Sim.Eggs}   Larvae {Sim.Larvae}   Reserves {Sim.Food:0}";
        }
        var w = Sim.World;
        int depth = w.Y(a.Cell);
        string where = depth == 0 ? "On the surface" : $"{depth} cells down";
        string line = $"{who} #{a.Id}\n{doing}\n{where}  ·  {Sim.TempAt(a.Cell):0}°C";
        if (a.Caste == Caste.Soldier) line += $"\nHealth {a.Hp:0.0} / {Sim.SoldierHp:0}";
        if (w.Water[a.Cell] > 0.6f) line += "\nUnder water!";
        else if (a.Chill > 3) line += "\nFreezing!";
        return line;
    }

    private string QueenText()
    {
        var w = Sim.World;
        int depth = w.Y(Sim.QueenCell);
        string state = Sim.QueenInDanger ? "In danger!"
            : Sim.Season == Season.Winter ? "Resting through the winter"
            : Sim.Food < Sim.LayingReserve ? "Holding back eggs: the store is low"
            : "Laying eggs";
        return $"The queen\n{state}\n{depth} cells down  ·  {Sim.TempAt(Sim.QueenCell):0}°C\n"
               + $"Eggs {Sim.Eggs}   Larvae {Sim.Larvae}";
    }
}
