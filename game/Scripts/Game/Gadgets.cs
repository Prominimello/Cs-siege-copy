using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>Placed gadget that can be shot (breach charge, claymore, barbed wire, trip wire, bomb).</summary>
public partial class GadgetBody : StaticBody3D
{
    public string Kind;
    public Actor OwnerActor;
    public float Health = 40;
    public int SlotIndex;
    public bool Armed = true;
    public System.Action<GadgetBody> OnDestroyed;

    public void Damage(float amount, Actor by)
    {
        if (Health <= 0) return;
        Health -= amount;
        if (Health <= 0)
        {
            Fx.Impact(GlobalPosition, Vector3.Up, "metal");
            SoundBank.Play3D("impact_metal", GlobalPosition, 0, 0.8f);
            OnDestroyed?.Invoke(this);
            QueueFree();
        }
    }
}

/// <summary>Grenade style projectile.</summary>
public partial class Throwable : RigidBody3D
{
    public string Kind;
    public Actor OwnerActor;
    public float Fuse = 1.6f;
    float _t;
    bool _done;
    float _lastBounce;

    public override void _Ready()
    {
        ContactMonitor = true;
        MaxContactsReported = 2;
        BodyEntered += _ =>
        {
            if (_t - _lastBounce > 0.15f && LinearVelocity.Length() > 1.5f) { SoundBank.Play3D("bounce", GlobalPosition, -6, 1, 25); _lastBounce = _t; }
            if (Kind == "incendiary" && _t > 0.08f) Trigger();
        };
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += (float)delta;
        if (_t >= Fuse) Trigger();
    }

    void Trigger()
    {
        if (_done) return;
        _done = true;
        var pos = GlobalPosition;
        switch (Kind)
        {
            case "flash":
            case "flash_d":
                Gadgets.Flashbang(OwnerActor, pos);
                break;
            case "smoke":
                Fx.SmokePuff(pos, 4f, 12f);
                SoundBank.Play3D("smoke_hiss", pos, -4, 1, 30);
                MatchController.Current?.AddSmoke(pos, 4.2f, 12f);
                break;
            case "incendiary":
                Gadgets.SpawnFire(OwnerActor, pos);
                break;
        }
        QueueFree();
    }
}

public static class Gadgets
{
    static readonly RandomNumberGenerator Rng = new();
    static readonly Dictionary<Actor, List<GadgetBody>> Breaches = new();

    public static void ResetRound() => Breaches.Clear();

    public static bool Use(Actor a, string id, Vector3 origin, Vector3 dir)
    {
        var root = MatchController.Current?.GadgetRoot;
        if (root == null) return false;
        switch (id)
        {
            case "flash":
            case "flash_d":
            case "smoke":
            case "incendiary":
                Throw(a, id, origin, dir, root);
                return true;
            case "breach": return PlaceBreach(a, origin, dir, root);
            case "claymore": return PlaceClaymore(a, origin, dir, root);
            case "barbwire": return PlaceWire(a, origin, dir, root);
            case "tripwire": return PlaceTripwire(a, origin, dir, root);
        }
        return false;
    }

    static void Throw(Actor a, string id, Vector3 origin, Vector3 dir, Node3D root)
    {
        var t = new Throwable { Kind = id, OwnerActor = a, Mass = 0.4f, CollisionLayer = Layers.Debris, CollisionMask = Layers.World | Layers.Destructible, Fuse = id == "smoke" ? 1.8f : (id == "incendiary" ? 3f : 1.5f) };
        t.ContinuousCd = true;
        t.PhysicsMaterialOverride = new PhysicsMaterial { Bounce = 0.35f, Friction = 0.8f };
        t.AddChild(ModelFactory.BuildGadget(id));
        t.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.05f } });
        root.AddChild(t);
        t.GlobalPosition = origin + dir * 0.5f + Vector3.Down * 0.1f;
        t.LinearVelocity = dir * 15f + Vector3.Up * 2.5f + a.Velocity * 0.5f;
        t.AngularVelocity = new Vector3(Rng.RandfRange(-8, 8), Rng.RandfRange(-8, 8), Rng.RandfRange(-8, 8));
        SoundBank.Play3D("throw", origin, -6, 1, 15);
    }

    static Godot.Collections.Dictionary Ray(Actor a, Vector3 from, Vector3 to, uint mask)
    {
        var q = PhysicsRayQueryParameters3D.Create(from, to, mask, a.ExcludeRids);
        return a.GetWorld3D().DirectSpaceState.IntersectRay(q);
    }

    static GadgetBody MakeBody(Actor a, string kind, Node3D root, Vector3 shapeSize, Vector3 shapeOffset, float hp)
    {
        var g = new GadgetBody { Kind = kind, OwnerActor = a, Health = hp, CollisionLayer = Layers.Gadgets, CollisionMask = 0 };
        g.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = shapeSize }, Position = shapeOffset });
        g.AddChild(ModelFactory.BuildGadget(kind));
        root.AddChild(g);
        return g;
    }

    // ------------------------------------------------------------------ breach charge
    static bool PlaceBreach(Actor a, Vector3 origin, Vector3 dir, Node3D root)
    {
        var hit = Ray(a, origin, origin + dir * 2.6f, Layers.Solid);
        if (hit.Count == 0) { a.Match?.Toast(a, "Aim at a wooden wall, barricade or reinforcement"); return false; }
        var col = (GodotObject)hit["collider"];
        if (col is not Destructible) { a.Match?.Toast(a, "Breach charges only stick to wood or reinforcements"); return false; }
        var pos = (Vector3)hit["position"];
        var nrm = (Vector3)hit["normal"];
        var g = MakeBody(a, "breach", root, new Vector3(0.3f, 0.2f, 0.05f), Vector3.Zero, 30);
        g.GlobalPosition = pos + nrm * 0.03f;
        g.LookAt(pos - nrm, Mathf.Abs(nrm.Y) > 0.95f ? Vector3.Forward : Vector3.Up);
        g.SlotIndex = System.Array.IndexOf(a.GadgetIds, "breach");
        if (!Breaches.TryGetValue(a, out var list)) Breaches[a] = list = new List<GadgetBody>();
        list.Add(g);
        g.OnDestroyed = b => list.Remove(b);
        SoundBank.Play3D("plant", pos, -4, 1.2f, 20);
        a.Match?.Toast(a, "Breach charge placed. Press the gadget key again to detonate");
        if (!a.IsPlayer)
            a.GetTree().CreateTimer(2.2f).Timeout += () => Detonate(g);
        return true;
    }

    public static bool TryDetonate(Actor a, int slot = -1)
    {
        if (!Breaches.TryGetValue(a, out var list) || list.Count == 0) return false;
        if (slot >= 0 && a.GadgetIds[slot] != "breach") return false;
        foreach (var g in list.ToArray()) Detonate(g);
        list.Clear();
        return true;
    }

    static void Detonate(GadgetBody g)
    {
        if (!GodotObject.IsInstanceValid(g) || g.Health <= 0) return;
        g.Health = 0;
        var pos = g.GlobalPosition;
        var fwd = -g.GlobalBasis.Z;
        var owner = g.OwnerActor;
        g.QueueFree();
        Combat.Explode(owner, pos, 3.2f, 90, "breach", true);
        // debris flies away from the attacker side
        for (int i = 0; i < 3; i++) Fx.Debris(pos + fwd * 0.3f, new Vector3(0.2f, 0.12f, 0.04f), Mats.Std(Mats.Wood, 0.7f), fwd * 8 + Vector3.Up * 2, 3f);
    }

    // ------------------------------------------------------------------ claymore
    static bool PlaceClaymore(Actor a, Vector3 origin, Vector3 dir, Node3D root)
    {
        var flat = new Vector3(dir.X, 0, dir.Z).Normalized();
        var ground = Ray(a, origin + flat * 1.0f, origin + flat * 1.0f + Vector3.Down * 3f, Layers.Solid);
        if (ground.Count == 0) return false;
        var pos = (Vector3)ground["position"];
        var g = MakeBody(a, "claymore", root, new Vector3(0.22f, 0.15f, 0.06f), new Vector3(0, 0.1f, 0), 20);
        g.GlobalPosition = pos;
        g.LookAt(pos + flat, Vector3.Up);
        var beam = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.004f, 0.004f, 2.5f) }, MaterialOverride = Mats.Std(new Color(1, 0.1f, 0.1f, 0.6f), 0.5f, 0, 3, true, true), Position = new Vector3(0, 0.12f, -1.25f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        g.AddChild(beam);
        var watcher = new GadgetWatcher { Body = g, Mode = 0 };
        g.AddChild(watcher);
        SoundBank.Play3D("beep", pos, -6, 1, 15);
        return true;
    }

    // ------------------------------------------------------------------ barbed wire
    static bool PlaceWire(Actor a, Vector3 origin, Vector3 dir, Node3D root)
    {
        var flat = new Vector3(dir.X, 0, dir.Z).Normalized();
        var ground = Ray(a, origin + flat * 1.4f, origin + flat * 1.4f + Vector3.Down * 3f, Layers.Solid);
        if (ground.Count == 0) return false;
        var pos = (Vector3)ground["position"];
        var g = MakeBody(a, "barbwire", root, new Vector3(1.8f, 0.6f, 0.6f), new Vector3(0, 0.3f, 0), 60);
        g.GlobalPosition = pos;
        g.LookAt(pos + flat, Vector3.Up);
        g.AddChild(new GadgetWatcher { Body = g, Mode = 1 });
        SoundBank.Play3D("barbwire", pos, -2, 1, 20);
        return true;
    }

    // ------------------------------------------------------------------ trip wire
    static bool PlaceTripwire(Actor a, Vector3 origin, Vector3 dir, Node3D root)
    {
        var flat = new Vector3(dir.X, 0, dir.Z).Normalized();
        var ground = Ray(a, origin + flat * 1.2f, origin + flat * 1.2f + Vector3.Down * 3f, Layers.Solid);
        if (ground.Count == 0) return false;
        var center = (Vector3)ground["position"] + Vector3.Up * 0.25f;
        var perp = flat.Cross(Vector3.Up).Normalized();
        var hl = Ray(a, center, center - perp * 3.5f, Layers.Solid);
        var hr = Ray(a, center, center + perp * 3.5f, Layers.Solid);
        var pl = hl.Count > 0 ? (Vector3)hl["position"] : center - perp * 1.2f;
        var pr = hr.Count > 0 ? (Vector3)hr["position"] : center + perp * 1.2f;
        if (pl.DistanceTo(pr) < 0.5f) return false;
        var mid = (pl + pr) / 2;
        var g = MakeBody(a, "tripwire", root, new Vector3(0.08f, 0.1f, 0.08f), Vector3.Zero, 15);
        g.GlobalPosition = pl;
        var g2 = ModelFactory.BuildGadget("tripwire");
        g.AddChild(g2);
        g2.GlobalPosition = pr;
        var len = pl.DistanceTo(pr);
        var wire = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.003f, 0.003f, len) }, MaterialOverride = Mats.Std(new Color(0.75f, 0.75f, 0.7f), 0.3f, 0.8f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        g.AddChild(wire);
        wire.GlobalPosition = mid;
        wire.LookAt(pr, Vector3.Up);
        g.AddChild(new GadgetWatcher { Body = g, Mode = 2, A = pl, B = pr });
        SoundBank.Play3D("wire", center, -4, 1, 15);
        return true;
    }

    // ------------------------------------------------------------------ effects
    public static void Flashbang(Actor owner, Vector3 pos)
    {
        SoundBank.Play3D("flashbang", pos, 4, 1, 120);
        var light = new OmniLight3D { LightEnergy = 25, OmniRange = 18, LightColor = Colors.White };
        Fx.Root.AddChild(light);
        light.GlobalPosition = pos;
        var tw = light.CreateTween();
        tw.TweenProperty(light, "light_energy", 0f, 0.25f);
        tw.TweenCallback(Callable.From(light.QueueFree));
        var match = MatchController.Current;
        if (match == null) return;
        var space = Fx.Root.GetWorld3D().DirectSpaceState;
        foreach (var a in match.Actors)
        {
            if (!a.Alive) continue;
            var eye = a.EyePos;
            float dist = eye.DistanceTo(pos);
            if (dist > 22) continue;
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(pos + Vector3.Up * 0.1f, eye, Layers.Solid));
            if (hit.Count > 0) continue;
            float facing = a.AimForward.Dot((pos - eye).Normalized());
            float s = facing > 0.5f ? 1f : (facing > 0 ? 0.65f : (dist < 5 ? 0.3f : 0));
            s *= Mathf.Clamp(1.2f - dist / 22f, 0, 1);
            if (s > 0.05f) a.Flash(s);
        }
    }

    public static void SpawnFire(Actor owner, Vector3 pos)
    {
        var space = Fx.Root.GetWorld3D().DirectSpaceState;
        var g = space.IntersectRay(PhysicsRayQueryParameters3D.Create(pos + Vector3.Up * 0.2f, pos + Vector3.Down * 3, Layers.Solid));
        if (g.Count > 0) pos = (Vector3)g["position"];
        SoundBank.Play3D("explosion", pos, -8, 1.6f, 40);
        Fx.Fire(pos, 2.4f, 7f);
        Fx.Scorch(pos, Vector3.Up, 3.5f);
        var zone = new FireZone { Owner2 = owner, Radius = 2.6f, Duration = 7f };
        MatchController.Current?.GadgetRoot.AddChild(zone);
        zone.GlobalPosition = pos;
    }
}

/// <summary>Per-tick logic for placed gadgets: 0 claymore, 1 barbed wire, 2 trip wire.</summary>
public partial class GadgetWatcher : Node
{
    public GadgetBody Body;
    public int Mode;
    public Vector3 A, B;
    float _armedAt = -1;
    float _lastRattle;
    bool _fired;

    public override void _PhysicsProcess(double delta)
    {
        var match = MatchController.Current;
        if (match == null || !GodotObject.IsInstanceValid(Body) || Body.Health <= 0) return;
        float now = (float)(Time.GetTicksMsec() / 1000.0);
        if (_armedAt < 0) _armedAt = now + 1.0f;
        if (now < _armedAt || _fired) return;
        var owner = Body.OwnerActor;
        foreach (var a in match.Actors)
        {
            if (!a.Alive) continue;
            bool enemy = owner == null || match.AreEnemies(owner, a);
            var p = a.GlobalPosition;
            switch (Mode)
            {
                case 0:
                    if (!enemy) break;
                    var local = Body.ToLocal(p);
                    if (local.Z < 0 && local.Z > -2.6f && Mathf.Abs(local.X) < 0.4f && Mathf.Abs(local.Y) < 1.2f) Fire(0.25f, 5f, 150, Body.GlobalPosition + Vector3.Up * 0.15f, -Body.GlobalBasis.Z);
                    break;
                case 1:
                    var l = Body.ToLocal(p);
                    if (Mathf.Abs(l.X) < 1.0f && Mathf.Abs(l.Z) < 0.45f && Mathf.Abs(l.Y) < 1f)
                    {
                        a.SlowMul = 0.3f;
                        a.SlowUntil = (float)(Time.GetTicksMsec() / 1000.0) + 0.25f;
                        if (enemy) a.TakeDamage(3f * (float)delta, BodyPart.LegL, owner, p, Vector3.Up, DmgType.Fire, "barbwire", 0);
                        if (now - _lastRattle > 0.5f && new Vector2(a.Velocity.X, a.Velocity.Z).Length() > 0.3f)
                        {
                            _lastRattle = now;
                            SoundBank.Play3D("barbwire", p, -2, (float)GD.RandRange(0.9, 1.1), 25);
                            match.Noise(a, p, 15);
                        }
                    }
                    break;
                case 2:
                    if (!enemy) break;
                    var seg = B - A;
                    var ap = new Vector3(p.X - A.X, 0, p.Z - A.Z);
                    var s2 = new Vector3(seg.X, 0, seg.Z);
                    float t = Mathf.Clamp(ap.Dot(s2) / Mathf.Max(0.001f, s2.LengthSquared()), 0, 1);
                    var closest = A + seg * t;
                    float d = new Vector2(p.X - closest.X, p.Z - closest.Z).Length();
                    if (d < 0.35f && Mathf.Abs(p.Y - (A.Y - 0.25f)) < 1f) Fire(0.15f, 4f, 125, closest, null);
                    break;
            }
        }
    }

    void Fire(float delay, float radius, float dmg, Vector3 pos, Vector3? facing)
    {
        _fired = true;
        SoundBank.Play3D("beep", pos, 2, 1.5f, 20);
        var body = Body;
        GetTree().CreateTimer(delay).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(body)) return;
            Combat.Explode(body.OwnerActor, pos, radius, dmg, body.Kind, false, facing);
            body.QueueFree();
        };
    }
}

public partial class FireZone : Node3D
{
    public Actor Owner2;
    public float Radius = 2.5f, Duration = 7f;
    float _t, _tick;

    public override void _PhysicsProcess(double delta)
    {
        _t += (float)delta; _tick += (float)delta;
        if (_t > Duration) { QueueFree(); return; }
        if (_tick < 0.25f) return;
        _tick = 0;
        var match = MatchController.Current;
        if (match == null) return;
        foreach (var a in match.Actors)
        {
            if (!a.Alive) continue;
            var d = a.GlobalPosition - GlobalPosition;
            if (new Vector2(d.X, d.Z).Length() < Radius && Mathf.Abs(d.Y) < 1.6f)
                a.TakeDamage(7f, BodyPart.Torso, Owner2, a.ChestPos, Vector3.Up, DmgType.Fire, "incendiary", 0);
        }
    }
}
