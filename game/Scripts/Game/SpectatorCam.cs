using Godot;
using System.Linq;

namespace BreachProtocol;

/// <summary>
/// Spectator camera with several views (cycle with C or the CAM button, or pick with 1-6):
///  First person · Over the shoulder · Chase · Orbit · Tactical (top-down, cut away above the target's floor) · Free fly.
/// Used for AI-only matches (mobile) and after the player dies.
/// </summary>
public partial class SpectatorCam : Camera3D
{
    public enum View { FirstPerson, Shoulder, Chase, Orbit, Tactical, Free }
    public static readonly string[] ViewNames = { "FIRST PERSON", "SHOULDER", "CHASE", "ORBIT", "TACTICAL", "FREE CAM" };

    public MatchController Match;
    public Actor Target;
    public View Mode = View.Shoulder;
    public static View StartView = View.Shoulder;   // dev / settings default
    public bool FreeCam => Mode == View.Free;
    public int TeamOnly = -1;
    float _orbit, _deadTimer;
    float _yawOff, _pitchOff = -0.25f;
    float _freeYaw, _freePitch = -0.4f;
    Node3D _hiddenHead;

    public override void _Ready()
    {
        Current = true;
        Fov = 75;
        Far = 400;
        CullMask = 0xFFFFF;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Cycle(1);
        SetView(StartView);
    }

    Actor[] Candidates() => Match.Actors.Where(a => a.Alive && (TeamOnly < 0 || a.Team == TeamOnly)).ToArray();

    public void Cycle(int dir)
    {
        var c = Candidates();
        if (c.Length == 0) { Target = null; return; }
        int i = Target == null ? -1 : System.Array.IndexOf(c, Target);
        i = ((i + dir) % c.Length + c.Length) % c.Length;
        SetTarget(c[i]);
        if (Mode == View.Free) Mode = View.Shoulder;
    }

    void SetTarget(Actor a)
    {
        RestoreHead();
        Target = a;
    }

    /// <summary>Next camera view. Free fly needs a keyboard, so touch devices skip it.</summary>
    public void NextView()
    {
        int n = System.Enum.GetValues<View>().Length;
        var next = (View)(((int)Mode + 1) % n);
        if (next == View.Free && Boot.IsMobile) next = View.FirstPerson;
        SetView(next);
    }

    public void ToggleFree() => NextView();

    public void SetView(View v)
    {
        RestoreHead();
        if (v == View.Free) { _freeYaw = Rotation.Y; _freePitch = Mathf.Clamp(Rotation.X, -1.4f, 1.4f); }
        Mode = v;
        _yawOff = 0; _pitchOff = v == View.Chase ? -0.35f : -0.25f;
        Projection = ProjectionType.Perspective;
        Near = 0.05f;
    }

    void RestoreHead()
    {
        if (_hiddenHead != null && GodotObject.IsInstanceValid(_hiddenHead)) _hiddenHead.Visible = true;
        _hiddenHead = null;
    }

    public override void _ExitTree() => RestoreHead();

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("spec_next") && e is InputEventKey) Cycle(1);
        if (e.IsActionPressed("spec_prev")) Cycle(-1);
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (k.Keycode == Key.C) NextView();
            if (k.Keycode >= Key.Key1 && k.Keycode <= Key.Key6) SetView((View)(k.Keycode - Key.Key1));
        }
        Vector2 rel = Vector2.Zero;
        if (e is InputEventScreenDrag sd) rel = sd.Relative;
        if (e is InputEventMouseMotion mm && Input.IsMouseButtonPressed(MouseButton.Right)) rel = mm.Relative;
        if (rel != Vector2.Zero)
        {
            if (Mode == View.Free) { _freeYaw -= rel.X * 0.004f; _freePitch = Mathf.Clamp(_freePitch - rel.Y * 0.004f, -1.5f, 1.5f); }
            else { _yawOff -= rel.X * 0.005f; _pitchOff = Mathf.Clamp(_pitchOff - rel.Y * 0.003f, -1.2f, 0.4f); }
        }
    }

    public override void _Process(double delta)
    {
        if (Match == null) return;
        float dt = (float)delta;
        Current = true;
        if (Mode != View.Free && (Target == null || !GodotObject.IsInstanceValid(Target) || !Target.Alive))
        {
            RestoreHead();
            _deadTimer += dt;
            if (_deadTimer > 1.5f || Target == null) { _deadTimer = 0; Cycle(1); }
        }
        if (Mode == View.Free) { FreeFly(dt); return; }
        if (Target == null) { Overview(dt); return; }
        switch (Mode)
        {
            case View.FirstPerson: FirstPerson(dt); break;
            case View.Orbit: OrbitTarget(dt); break;
            case View.Tactical: Tactical(dt); break;
            default: Follow(dt, Mode == View.Chase ? new Vector3(0, 1.4f, 4.2f) : new Vector3(0.55f, 0.15f, 2.3f)); break;
        }
    }

    void FirstPerson(float dt)
    {
        var t = Target;
        if (_hiddenHead == null && t.Head != null && GodotObject.IsInstanceValid(t.Head)) { _hiddenHead = t.Head; _hiddenHead.Visible = false; }
        Projection = ProjectionType.Perspective;
        Near = 0.05f;
        var basis = Basis.FromEuler(new Vector3(t.Pitch, t.Yaw, 0));
        // smooth slightly so bot aim snapping isn't nauseating
        var want = new Transform3D(basis, t.EyePos + basis * new Vector3(0, 0, -0.12f));
        GlobalTransform = GlobalTransform.InterpolateWith(want, Mathf.Min(1, dt * 20));
    }

    void Follow(float dt, Vector3 offset)
    {
        var t = Target;
        Projection = ProjectionType.Perspective;
        float yaw = t.Yaw + _yawOff;
        var basis = Basis.FromEuler(new Vector3(Mathf.Clamp(t.Pitch * 0.5f + _pitchOff, -1.3f, 0.6f), yaw, 0));
        var pivot = t.GlobalPosition + Vector3.Up * (t.EyeHeight + 0.15f);
        var want = pivot + basis * offset;
        want = KeepOutOfWalls(pivot, want);
        GlobalPosition = GlobalPosition.DistanceTo(want) > 6 ? want : GlobalPosition.Lerp(want, Mathf.Min(1, dt * 12));
        LookAt(pivot + basis * new Vector3(0, 0, -10), Vector3.Up);
    }

    void OrbitTarget(float dt)
    {
        var t = Target;
        Projection = ProjectionType.Perspective;
        _orbit += dt * 0.35f;
        var pivot = t.GlobalPosition + Vector3.Up * 1.2f;
        float a = _orbit + _yawOff;
        var want = pivot + new Vector3(Mathf.Cos(a) * 3.6f, 1.4f + _pitchOff * 2f, Mathf.Sin(a) * 3.6f);
        want = KeepOutOfWalls(pivot, want);
        GlobalPosition = GlobalPosition.Lerp(want, Mathf.Min(1, dt * 6));
        LookAt(pivot, Vector3.Up);
    }

    /// <summary>Top-down orthographic view; everything above the target's floor is cut away by the near plane.</summary>
    void Tactical(float dt)
    {
        var t = Target;
        var map = Match.Map;
        Projection = ProjectionType.Orthogonal;
        float span = map != null ? Mathf.Max(map.W, map.H) * map.Cell : 60;
        Size = Mathf.Lerp(Size <= 1 ? span * 0.6f : Size, span * 0.62f, Mathf.Min(1, dt * 4));
        int floor = map?.FloorOf(t.GlobalPosition) ?? 0;
        float cut = floor * MapInfo.FloorH + MapBuilder.WallH - 0.08f;
        float height = 80f;
        var focus = t.GlobalPosition.Lerp(map != null ? map.Bounds.GetCenter() : Vector3.Zero, 0.55f);
        var want = new Vector3(focus.X, height, focus.Z + 0.01f);
        GlobalPosition = GlobalPosition.Lerp(want, Mathf.Min(1, dt * 4));
        Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
        Near = Mathf.Max(0.05f, GlobalPosition.Y - cut);
        Far = GlobalPosition.Y + 5;
    }

    void FreeFly(float dt)
    {
        Projection = ProjectionType.Perspective;
        Near = 0.05f; Far = 400;
        Rotation = new Vector3(_freePitch, _freeYaw, 0);
        var move = Vector3.Zero;
        if (Input.IsKeyPressed(Key.W)) move += -Basis.Z;
        if (Input.IsKeyPressed(Key.S)) move += Basis.Z;
        if (Input.IsKeyPressed(Key.A)) move += -Basis.X;
        if (Input.IsKeyPressed(Key.D)) move += Basis.X;
        if (Input.IsKeyPressed(Key.E) || Input.IsKeyPressed(Key.Space)) move += Vector3.Up;
        if (Input.IsKeyPressed(Key.Q) || Input.IsKeyPressed(Key.Ctrl)) move += Vector3.Down;
        float speed = Input.IsKeyPressed(Key.Shift) ? 22f : 8f;
        GlobalPosition += move.Normalized() * speed * dt;
        if (Match.Map != null)
        {
            var b = Match.Map.Bounds;
            GlobalPosition = GlobalPosition.Clamp(b.Position - new Vector3(5, 0, 5) + Vector3.Up * 0.3f, b.End + new Vector3(5, 30, 5));
        }
    }

    void Overview(float dt)
    {
        Projection = ProjectionType.Perspective;
        _orbit += dt * 0.08f;
        var c = Match.Map?.Interior.Count > 0 ? Match.Map.Interior.Aggregate(Vector3.Zero, (s, v) => s + v) / Match.Map.Interior.Count : Vector3.Zero;
        float r = Match.Map != null ? Mathf.Max(Match.Map.W, Match.Map.H) * Match.Map.Cell * 0.55f : 30;
        var pos = c + new Vector3(Mathf.Cos(_orbit + _yawOff) * r, 22 + _pitchOff * 10, Mathf.Sin(_orbit + _yawOff) * r);
        GlobalPosition = GlobalPosition.Lerp(pos, dt * 2);
        LookAt(c, Vector3.Up);
    }

    Vector3 KeepOutOfWalls(Vector3 pivot, Vector3 want)
    {
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(pivot, want, Layers.Solid));
        return hit.Count > 0 ? (Vector3)hit["position"] + ((Vector3)hit["normal"]) * 0.2f : want;
    }
}
