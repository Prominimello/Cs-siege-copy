using Godot;
using System.Linq;

namespace BreachProtocol;

/// <summary>Follows a living actor over the shoulder, or orbits the map (free cam). Used for AI-only matches and when dead.</summary>
public partial class SpectatorCam : Camera3D
{
    public MatchController Match;
    public Actor Target;
    public bool FreeCam;
    public int TeamOnly = -1;
    float _orbit, _deadTimer;
    Vector2 _drag;
    float _yawOff, _pitchOff = -0.25f;

    public override void _Ready()
    {
        Current = true;
        Fov = 75;
        Far = 400;
        CullMask = 0xFFFFF;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Cycle(1);
    }

    Actor[] Candidates() => Match.Actors.Where(a => a.Alive && (TeamOnly < 0 || a.Team == TeamOnly)).ToArray();

    public void Cycle(int dir)
    {
        var c = Candidates();
        if (c.Length == 0) { Target = null; return; }
        int i = Target == null ? -1 : System.Array.IndexOf(c, Target);
        i = ((i + dir) % c.Length + c.Length) % c.Length;
        Target = c[i];
        FreeCam = false;
    }

    public void ToggleFree() => FreeCam = !FreeCam;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("spec_next") && e is InputEventKey) Cycle(1);
        if (e.IsActionPressed("spec_prev")) Cycle(-1);
        if (e is InputEventScreenDrag sd) { _yawOff -= sd.Relative.X * 0.005f; _pitchOff = Mathf.Clamp(_pitchOff - sd.Relative.Y * 0.003f, -1.2f, 0.4f); }
        if (e is InputEventMouseMotion mm && Input.IsMouseButtonPressed(MouseButton.Right)) { _yawOff -= mm.Relative.X * 0.005f; _pitchOff = Mathf.Clamp(_pitchOff - mm.Relative.Y * 0.003f, -1.2f, 0.4f); }
    }

    public override void _Process(double delta)
    {
        if (Match == null) return;
        float dt = (float)delta;
        Current = true;
        if (Target == null || !GodotObject.IsInstanceValid(Target) || !Target.Alive)
        {
            _deadTimer += dt;
            if (_deadTimer > 1.5f || Target == null) { _deadTimer = 0; Cycle(1); }
        }
        if (FreeCam || Target == null)
        {
            _orbit += dt * 0.08f;
            var c = Match.Map?.Interior.Count > 0 ? Match.Map.Interior.Aggregate(Vector3.Zero, (s, v) => s + v) / Match.Map.Interior.Count : Vector3.Zero;
            float r = Match.Map != null ? Mathf.Max(Match.Map.W, Match.Map.H) * Match.Map.Cell * 0.55f : 30;
            var pos = c + new Vector3(Mathf.Cos(_orbit + _yawOff) * r, 18 + _pitchOff * 10, Mathf.Sin(_orbit + _yawOff) * r);
            GlobalPosition = GlobalPosition.Lerp(pos, dt * 2);
            LookAt(c, Vector3.Up);
            return;
        }
        var t = Target;
        float yaw = t.Yaw + _yawOff;
        var basis = Basis.FromEuler(new Vector3(Mathf.Clamp(t.Pitch * 0.5f + _pitchOff, -1.3f, 0.6f), yaw, 0));
        var pivot = t.GlobalPosition + Vector3.Up * (t.EyeHeight + 0.15f);
        var want = pivot + basis * new Vector3(0.55f, 0.15f, 2.3f);
        // keep the camera out of walls
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(pivot, want, Layers.Solid));
        if (hit.Count > 0) want = (Vector3)hit["position"] + ((Vector3)hit["normal"]) * 0.2f;
        GlobalPosition = GlobalPosition.DistanceTo(want) > 6 ? want : GlobalPosition.Lerp(want, Mathf.Min(1, dt * 12));
        var look = pivot + basis * new Vector3(0, 0, -10);
        LookAt(look, Vector3.Up);
    }
}
