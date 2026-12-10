using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>
/// Jointed physics ragdoll built from an operator rig (Hips/Torso/Head/Arm*/Forearm*/Leg*/Shin*).
/// Each bone becomes a RigidBody3D that takes over the bone's meshes; joints keep elbows and knees
/// bending the anatomically correct way. Ragdolls are capped (oldest removed first) and sink away
/// after a few seconds so they never pile up and cost frames.
/// Custom rigs: any bone missing from a custom model is simply skipped.
/// </summary>
public partial class Ragdoll : Node3D
{
    public static int MaxActive = 10;
    public static float Lifetime = 9f;
    static readonly LinkedList<Ragdoll> Active = new();

    public readonly Dictionary<string, RigidBody3D> Parts = new();
    public RigidBody3D Core => Parts.TryGetValue("Torso", out var t) ? t : (Parts.TryGetValue("Hips", out var h) ? h : null);
    public Vector3 Center => Core != null && IsInstanceValid(Core) ? Core.GlobalPosition : GlobalPosition;
    LinkedListNode<Ragdoll> _node;
    float _age;
    bool _fading;

    // bone -> (parent bone, mass, collision shape, shape offset)
    record BoneSpec(string Name, string Parent, float Mass, Shape3D Shape, Vector3 Offset);

    static List<BoneSpec> AllSpecs()
    {
        var l = new List<BoneSpec>
        {
            new("Hips", null, 12, new BoxShape3D { Size = new Vector3(0.34f, 0.2f, 0.2f) }, Vector3.Zero),
            new("Torso", "Hips", 24, new BoxShape3D { Size = new Vector3(0.4f, 0.5f, 0.25f) }, new Vector3(0, 0.27f, 0)),
            new("Head", "Torso", 5, new SphereShape3D { Radius = 0.13f }, new Vector3(0, 0.14f, 0)),
        };
        foreach (var s in new[] { "L", "R" })
        {
            l.Add(new("Arm" + s, "Torso", 3, new CapsuleShape3D { Radius = 0.065f, Height = 0.32f }, new Vector3(0, -0.14f, 0)));
            l.Add(new("Forearm" + s, "Arm" + s, 2, new CapsuleShape3D { Radius = 0.055f, Height = 0.34f }, new Vector3(0, -0.15f, 0)));
            l.Add(new("Leg" + s, "Hips", 9, new CapsuleShape3D { Radius = 0.085f, Height = 0.46f }, new Vector3(0, -0.21f, 0)));
            l.Add(new("Shin" + s, "Leg" + s, 5, new CapsuleShape3D { Radius = 0.07f, Height = 0.46f }, new Vector3(0, -0.21f, 0)));
        }
        return l;
    }

    /// <summary>Turns <paramref name="body"/> (an operator model) into a ragdoll. Returns null if the rig has no bones.</summary>
    public static Ragdoll Create(Node3D body, Vector3 velocity, Vector3 hitDir, float force, BodyPart hitPart, Node3D hitBone)
    {
        if (Fx.Root == null || body == null) return null;
        var specs = AllSpecs();
        var bones = new Dictionary<string, Node3D>();
        foreach (var sp in specs)
            if (body.FindChild(sp.Name, true, false) is Node3D b && body.IsAncestorOf(b)) bones[sp.Name] = b;
        if (!bones.ContainsKey("Hips") && !bones.ContainsKey("Torso")) return null;

        // hinge limits are measured from the pose at creation, so start elbows/knees from a near-straight
        // anatomical pose (aim IK can leave the forearm twisted, which would flip the elbow limit)
        foreach (var kv in bones)
        {
            if (kv.Key.StartsWith("Forearm")) kv.Value.Rotation = new Vector3(Mathf.DegToRad(20), 0, 0);
            else if (kv.Key.StartsWith("Shin")) kv.Value.Rotation = new Vector3(Mathf.DegToRad(-6), 0, 0);
            else if (kv.Key.StartsWith("Arm")) kv.Value.Rotation = new Vector3(kv.Value.Rotation.X, 0, kv.Value.Rotation.Z);
        }
        var rd = new Ragdoll { Name = "Ragdoll" };
        Fx.Root.AddChild(rd);
        // capture every bone pose before anything moves
        var pose = new Dictionary<string, Transform3D>();
        foreach (var kv in bones) pose[kv.Key] = kv.Value.GlobalTransform.Orthonormalized();
        var boneSet = new HashSet<Node3D>(bones.Values);

        foreach (var sp in specs)
        {
            if (!bones.TryGetValue(sp.Name, out var bone)) continue;
            var rb = new RigidBody3D
            {
                Name = "RB_" + sp.Name, Mass = sp.Mass,
                CollisionLayer = Layers.Debris, CollisionMask = Layers.World | Layers.Destructible,
                LinearDamp = 0.15f, AngularDamp = 2.5f, ContinuousCd = sp.Name is "Torso" or "Hips",
            };
            rd.AddChild(rb);
            rb.GlobalTransform = pose[sp.Name];
            rb.AddChild(new CollisionShape3D { Shape = sp.Shape, Position = sp.Offset });
            // move the bone's own meshes (not child bones) onto the rigid body, keeping their local transforms
            foreach (var c in bone.GetChildren())
            {
                if (c is Node3D n && boneSet.Contains(n)) continue;
                if (c is Area3D) { c.QueueFree(); continue; }
                if (c.Name == "WeaponPivot") continue;
                bone.RemoveChild(c);
                rb.AddChild(c);
            }
            rb.LinearVelocity = velocity;
            rd.Parts[sp.Name] = rb;
        }

        // joints
        foreach (var sp in specs)
        {
            if (sp.Parent == null || !rd.Parts.TryGetValue(sp.Name, out var child) || !rd.Parts.TryGetValue(sp.Parent, out var parent)) continue;
            var at = pose[sp.Name];
            Joint3D j;
            if (sp.Name.StartsWith("Forearm") || sp.Name.StartsWith("Shin"))
            {
                // hinge around the bone's X axis. The joint's Z axis is the hinge axis, so rotate Z onto X.
                var h = new HingeJoint3D();
                h.GlobalTransform = new Transform3D(at.Basis * new Basis(Vector3.Up, Mathf.Pi / 2), at.Origin);
                bool knee = sp.Name.StartsWith("Shin");
                h.SetFlag(HingeJoint3D.Flag.UseLimit, true);
                // knees fold backwards (shin swings to +Z), elbows fold forwards (forearm swings to -Z)
                h.SetParam(HingeJoint3D.Param.LimitLower, Mathf.DegToRad(knee ? -2 : -120));
                h.SetParam(HingeJoint3D.Param.LimitUpper, Mathf.DegToRad(knee ? 85 : 18));
                h.SetParam(HingeJoint3D.Param.LimitSoftness, 0.9f);
                h.SetParam(HingeJoint3D.Param.LimitRelaxation, 1f);
                j = h;
            }
            else
            {
                var c = new ConeTwistJoint3D();
                // cone axis is the joint's X axis: point it down the bone (-Y)
                c.GlobalTransform = new Transform3D(at.Basis * new Basis(Vector3.Back, -Mathf.Pi / 2), at.Origin);
                float swing = sp.Name switch { "Torso" => 22, "Head" => 35, _ when sp.Name.StartsWith("Arm") => 80, _ => 55 };
                float twist = sp.Name switch { "Torso" => 15, "Head" => 40, _ => 25 };
                c.SetParam(ConeTwistJoint3D.Param.SwingSpan, Mathf.DegToRad(swing));
                c.SetParam(ConeTwistJoint3D.Param.TwistSpan, Mathf.DegToRad(twist));
                c.SetParam(ConeTwistJoint3D.Param.Softness, 0.8f);
                c.SetParam(ConeTwistJoint3D.Param.Relaxation, 1f);
                j = c;
            }
            rd.AddChild(j);
            j.NodeA = j.GetPathTo(parent);
            j.NodeB = j.GetPathTo(child);
            j.ExcludeNodesFromCollision = true;
        }

        // leftover nodes on the original body (weapon pivot etc.) are discarded
        body.QueueFree();

        // impulse: most of it at the part that was hit, the rest through the core so the whole body reacts
        var flat = hitDir.LengthSquared() < 0.001f ? Vector3.Forward : hitDir.Normalized();
        RigidBody3D hitRb = null;
        if (hitBone != null) rd.Parts.TryGetValue(hitBone.Name, out hitRb);
        hitRb ??= rd.Core;
        float total = 0; foreach (var p in rd.Parts.Values) total += p.Mass;
        hitRb?.ApplyImpulse(flat * force * total * 0.12f);
        rd.Core?.ApplyImpulse((flat * 0.5f + Vector3.Up * 0.12f) * force * total * 0.08f);
        if (rd.Parts.TryGetValue("Head", out var head) && hitPart == BodyPart.Head) head.ApplyImpulse(flat * force * 1.2f);

        rd.Register();
        return rd;
    }

    void Register()
    {
        _node = Active.AddLast(this);
        while (Active.Count > MaxActive)
        {
            var old = Active.First.Value;
            Active.RemoveFirst();
            old._node = null;
            if (IsInstanceValid(old)) old.QueueFree();
        }
    }

    public override void _ExitTree()
    {
        if (_node != null) { Active.Remove(_node); _node = null; }
    }

    public override void _PhysicsProcess(double delta)
    {
        _age += (float)delta;
        // put bodies to sleep once settled; saves physics time with many corpses around
        if (_age > 4f && !_fading)
            foreach (var p in Parts.Values)
                if (IsInstanceValid(p) && p.LinearVelocity.LengthSquared() < 0.02f) p.Sleeping = true;
        if (_age > Lifetime && !_fading) FadeOut();
    }

    /// <summary>Sinks the body into the floor, then frees it.</summary>
    public void FadeOut()
    {
        if (_fading) return;
        _fading = true;
        foreach (var p in Parts.Values)
        {
            if (!IsInstanceValid(p)) continue;
            p.Freeze = true;
            p.CollisionLayer = 0; p.CollisionMask = 0;
        }
        var tw = CreateTween().SetParallel();
        foreach (var p in Parts.Values)
            if (IsInstanceValid(p)) tw.TweenProperty(p, "global_position", p.GlobalPosition + Vector3.Down * 0.7f, 2.5f).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(QueueFree));
    }

    /// <summary>Forget all ragdolls (their nodes are freed with the level).</summary>
    public static void ClearAll()
    {
        foreach (var r in Active) r._node = null;
        Active.Clear();
    }
}
