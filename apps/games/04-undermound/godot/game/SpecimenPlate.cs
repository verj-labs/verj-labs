using System.Collections.Generic;
using Godot;

namespace Undermound.Game;

/// <summary>
/// A natural-history plate for the title screen: a black garden ant drawn as a specimen in ink,
/// with a figure number, its Latin name and labelled parts, like a page from a field guide.
/// </summary>
public partial class SpecimenPlate : Control
{
    public SpecimenPlate()
    {
        CustomMinimumSize = new Vector2(500, 158);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private static Vector2[] Ellipse(Vector2 c, float rx, float ry, float rot = 0, int n = 36)
    {
        var pts = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n;
            var p = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry).Rotated(rot);
            pts[i] = c + p;
        }
        return pts;
    }

    private void Part(Vector2 c, float rx, float ry, float rot = 0)
    {
        var pts = Ellipse(c, rx, ry, rot);
        DrawColoredPolygon(pts, new Color(0.24f, 0.17f, 0.12f));
        var closed = new List<Vector2>(pts) { pts[0] };
        DrawPolyline(closed.ToArray(), FieldGuide.Ink, 1.2f, true);
        // A soft highlight, as a careful illustrator would leave the paper showing.
        DrawColoredPolygon(Ellipse(c + new Vector2(-rx * 0.25f, -ry * 0.45f), rx * 0.45f, ry * 0.22f, rot - 0.2f, 18), new Color(1, 1, 1, 0.22f));
    }

    private void Leg(params Vector2[] pts) => DrawPolyline(pts, FieldGuide.Ink, 1.6f, true);

    private void Label(Vector2 from, Vector2 to, string text)
    {
        DrawLine(from, to, new Color(FieldGuide.Ink, 0.7f), 0.8f, true);
        DrawString(FieldGuide.HeadingItalic, to + new Vector2(4, 4), text, HorizontalAlignment.Left, -1, 14, FieldGuide.InkFaded);
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(FieldGuide.Rule, 0.5f), false, 1f);
        // The ant, facing right, about 180 px long.
        var o = new Vector2(150, 92);
        float k = 6.2f;
        Vector2 P(float x, float y) => o + new Vector2(x, y) * k;
        // legs (behind the body)
        foreach (var (hip, knee, foot) in new[] { (P(-1, -1), P(-6, -6.5f), P(-11, 2.5f)), (P(1, -1), P(1.5f, -7), P(-1, 3)), (P(2.6f, -1.2f), P(7, -6.8f), P(10.5f, 2.5f)) })
            Leg(hip, knee, foot);
        // antennae: elbowed, as in all ants
        Leg(P(7.4f, -4.2f), P(9.5f, -8.8f), P(14f, -10.2f));
        Leg(P(7.1f, -4f), P(10.6f, -7.2f), P(14.6f, -7.8f));
        Part(P(-5.4f, -3.6f), 5.2f * k, 3.7f * k, -0.08f);   // gaster
        Part(P(-0.6f, -2.6f), 0.7f * k, 1.0f * k);           // petiole
        Part(P(1.4f, -3.6f), 3.2f * k, 2.1f * k, 0.08f);     // mesosoma
        Part(P(6.6f, -4.4f), 2.6f * k, 2.4f * k, 0.15f);     // head
        DrawCircle(P(7.6f, -5.2f), 2.2f, FieldGuide.Ink);    // eye
        Label(P(-7.5f, -6.5f), new Vector2(30, 24), "gaster");
        Label(P(1.5f, -5.5f), new Vector2(150, 18), "mesosoma");
        Label(P(8.2f, -3.4f), new Vector2(236, 66), "head");
        Label(P(12.5f, -9.6f), new Vector2(262, 16), "antenna (elbowed)");
        Label(P(-0.6f, -1.5f), new Vector2(160, 140), "petiole (the waist)");
        // the plate's caption
        float x = 320;
        DrawString(FieldGuide.HeadingItalic, new Vector2(x, 70), "Fig. 1", HorizontalAlignment.Left, -1, 20, FieldGuide.Rust);
        DrawString(FieldGuide.HeadingItalic, new Vector2(x, 96), "Lasius niger", HorizontalAlignment.Left, -1, 22, FieldGuide.Ink);
        DrawString(FieldGuide.Body, new Vector2(x, 118), "the black garden ant", HorizontalAlignment.Left, -1, 14, FieldGuide.InkFaded);
        DrawString(FieldGuide.Body, new Vector2(x, 138), "worker, 3–5 mm", HorizontalAlignment.Left, -1, 14, FieldGuide.InkFaded);
    }
}
