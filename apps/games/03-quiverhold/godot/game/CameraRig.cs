using Godot;

namespace Quiverhold.Game;

/// <summary>
/// The strategy camera: looks down at about 55 degrees, pans with WASD, the arrow keys,
/// right-drag or the screen edges, turns in 45-degree steps with Q/E and zooms with the wheel,
/// tilting lower as it comes in so close-ups feel like standing on the wall.
/// </summary>
public partial class CameraRig : Node3D
{
    public Camera3D Camera { get; private set; } = null!;
    public Vector3 Target = new(36, 0, 36);
    public float Distance = 42;
    public float Yaw;                  // degrees
    public float? PitchOverride;
    public bool EdgePan = true;
    public float MapSize = 72;
    public float SpeedScale = 1;

    private float _yawShown;
    private bool _dragging;
    private CameraAttributesPractical _attributes = null!;

    public const float MinDistance = 7, MaxDistance = 95;

    public override void _Ready()
    {
        _attributes = new CameraAttributesPractical();
        Camera = new Camera3D { Fov = 40, Near = 0.1f, Far = 600, Attributes = _attributes };
        AddChild(Camera);
        _yawShown = Yaw;
        Apply();
    }

    public void SetDepthOfField(bool on, float focus)
    {
        _attributes.DofBlurFarEnabled = on;
        _attributes.DofBlurFarDistance = focus + 8;
        _attributes.DofBlurFarTransition = focus * 1.2f;
        _attributes.DofBlurNearEnabled = false;
        _attributes.DofBlurAmount = 0.1f;
    }

    public float Pitch => PitchOverride ?? Mathf.Lerp(-34f, -58f, Mathf.Clamp((Distance - MinDistance) / 45f, 0, 1));

    public void Snap()
    {
        _yawShown = Yaw;
        Apply();
    }

    public void Apply()
    {
        Target.X = Mathf.Clamp(Target.X, -4, MapSize + 4);
        Target.Z = Mathf.Clamp(Target.Z, -4, MapSize + 4);
        Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
        var basis = new Basis(Vector3.Up, Mathf.DegToRad(_yawShown)) * new Basis(Vector3.Right, Mathf.DegToRad(Pitch));
        Camera.GlobalTransform = new Transform3D(basis, Target + basis * new Vector3(0, 0, Distance));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) Zoom(0.87f, mb.Position);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) Zoom(1 / 0.87f, mb.Position);
            else if (mb.ButtonIndex == MouseButton.Middle) _dragging = mb.Pressed;
        }
        else if (e is InputEventMouseMotion mm && (_dragging || (mm.ButtonMask & MouseButtonMask.Right) != 0))
        {
            float per = Distance * 0.0016f;
            var right = new Basis(Vector3.Up, Mathf.DegToRad(_yawShown)) * Vector3.Right;
            var fwd = new Basis(Vector3.Up, Mathf.DegToRad(_yawShown)) * Vector3.Forward;
            Target += (-right * mm.Relative.X + fwd * mm.Relative.Y) * per;
            Apply();
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Q) Yaw -= 45;
            else if (key.Keycode == Key.E) Yaw += 45;
        }
    }

    private void Zoom(float factor, Vector2 mouse)
    {
        var before = Ground(mouse);
        Distance *= factor;
        Apply();
        var after = Ground(mouse);
        if (before.HasValue && after.HasValue) Target += before.Value - after.Value;
        Apply();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1;
        if (EdgePan && DisplayServer.WindowIsFocused())
        {
            var vp = GetViewport();
            var m = vp.GetMousePosition();
            var size = vp.GetVisibleRect().Size;
            if (m.X >= 0 && m.Y >= 0 && m.X <= size.X && m.Y <= size.Y)
            {
                if (m.X < 4) move.X -= 1;
                if (m.X > size.X - 4) move.X += 1;
                if (m.Y < 4) move.Y -= 1;
                if (m.Y > size.Y - 4) move.Y += 1;
            }
        }
        bool turning = Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(_yawShown), Mathf.DegToRad(Yaw))) > 0.001f;
        if (turning) _yawShown = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yawShown), Mathf.DegToRad(Yaw), Mathf.Min(1, dt * 9)));
        if (move == Vector2.Zero && !turning) return;
        var basis = new Basis(Vector3.Up, Mathf.DegToRad(_yawShown));
        Target += (basis * new Vector3(move.X, 0, move.Y)) * Distance * 0.9f * SpeedScale * dt;
        Apply();
    }

    /// <summary>The point on the ground (y = 0) under a screen position.</summary>
    public Vector3? Ground(Vector2 screen)
    {
        var origin = Camera.ProjectRayOrigin(screen);
        var dir = Camera.ProjectRayNormal(screen);
        if (dir.Y > -1e-4f) return null;
        float t = -origin.Y / dir.Y;
        return origin + dir * t;
    }
}
