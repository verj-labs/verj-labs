using System.Collections.Generic;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Little puffs of soil where a cell is dug out, so digging feels physical. A small pool of
/// specks drawn with one MultiMesh; each drifts, settles and fades in under a second.
/// </summary>
public partial class DustView : Node3D
{
    private const int Max = 240;
    private const float Life = 0.8f;

    private struct Speck { public Vector3 Pos, Vel; public float Age, Size; public Color Col; }

    private readonly List<Speck> _specks = new();
    private MultiMeshInstance3D _mesh = null!;
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        };
        _mesh = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                InstanceCount = Max,
                VisibleInstanceCount = 0,
                Mesh = new QuadMesh { Size = new Vector2(0.12f, 0.12f) },
            },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
        _rng.Seed = 7;
    }

    /// <summary>Puff dust at every cell the simulation dug this tick.</summary>
    public void Spawn(Sim sim)
    {
        var w = sim.World;
        foreach (int cell in sim.DugCells)
        {
            var c = Layout.CellCentre(w.X(cell), w.Y(cell));
            var col = Palette.Soil(w.Base[cell]).Lightened(0.15f);
            for (int k = 0; k < 7 && _specks.Count < Max; k++)
                _specks.Add(new Speck
                {
                    Pos = c + new Vector3(_rng.RandfRange(-0.4f, 0.4f), _rng.RandfRange(-0.4f, 0.4f), Layout.FrontZ - 0.1f),
                    Vel = new Vector3(_rng.RandfRange(-1.2f, 1.2f), _rng.RandfRange(0.2f, 1.6f), _rng.RandfRange(0.1f, 0.6f)),
                    Size = _rng.RandfRange(0.6f, 1.5f),
                    Col = col,
                });
        }
    }

    public void Update(double delta)
    {
        float dt = (float)delta;
        var mm = _mesh.Multimesh;
        int n = 0;
        for (int i = _specks.Count - 1; i >= 0; i--)
        {
            var s = _specks[i];
            s.Age += dt;
            if (s.Age >= Life) { _specks.RemoveAt(i); continue; }
            s.Vel.Y -= 3.5f * dt;
            s.Vel *= 1f - 2.5f * dt;
            s.Pos += s.Vel * dt;
            _specks[i] = s;
            float f = 1f - s.Age / Life;
            mm.SetInstanceTransform(n, new Transform3D(Basis.Identity.Scaled(Vector3.One * s.Size * (0.6f + 0.6f * f)), s.Pos));
            mm.SetInstanceColor(n, new Color(s.Col, 0.85f * f));
            n++;
        }
        mm.VisibleInstanceCount = n;
    }
}
