using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

public enum DmgType { Bullet, Pellet, Melee, Explosion, Fire }

/// <summary>Anything made of wood: wall panels, door/window barricades, tables, crates, shelves.</summary>
public partial class Destructible : StaticBody3D
{
    public enum Kind { WallPanel, Barricade, Prop, Plate, Glass }
    public Kind Type;
    public float Health = 120, MaxHealth = 120;
    public WallCell Cell;
    public Vector3 Size;
    public Material Mat;
    public bool AffectsNav;
    public static event System.Action NavDirty;
    public static void ClearNavDirty() => NavDirty = null;
    static readonly RandomNumberGenerator Rng = new();

    public string Surface => Type switch { Kind.Plate => "metal", Kind.Glass => "glass", _ => "wood" };

    public static Destructible Create(Kind kind, Vector3 size, Material mat, float hp, bool blocksNav)
    {
        var d = new Destructible { Type = kind, Health = hp, MaxHealth = hp, Size = size, Mat = mat, AffectsNav = blocksNav };
        // panels that are real walls are also on the World layer so the nav mesh treats them as solid
        d.CollisionLayer = Layers.Destructible | (blocksNav ? Layers.World : 0);
        d.CollisionMask = 0;
        d.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        return d;
    }

    /// <summary>Returns true if the hit was absorbed (bullet stops).</summary>
    public bool Damage(float amount, DmgType type, Vector3 point, Vector3 dir, float power = 1f)
    {
        if (Health <= 0) return true;
        if (Type == Kind.Plate)
        {
            if (type == DmgType.Explosion) Cell?.BreachHit(dir);
            return true;
        }
        if (Cell != null && Cell.Reinforced)
        {
            if (type == DmgType.Explosion) { Cell.BreachHit(dir); return true; }
            return true; // bullets & melee do nothing to reinforced walls
        }
        float mul = type switch
        {
            DmgType.Bullet => 0.3f * power,
            DmgType.Pellet => 0.3f * power,
            DmgType.Melee => 1f,
            DmgType.Fire => 0.5f,
            _ => 10f
        };
        Health -= amount * mul;
        // visual: darken / shake a little
        if (GetChildCount() > 1 && GetChild(1) is Node3D vis)
        {
            var tw = CreateTween();
            var basePos = vis.Position;
            tw.TweenProperty(vis, "position", basePos + dir.Normalized() * 0.01f, 0.03f);
            tw.TweenProperty(vis, "position", basePos, 0.05f);
        }
        if (Type == Kind.Glass) { Break(dir, 2f); return false; }
        if (Health <= 0) Break(dir, type == DmgType.Explosion ? 7f : 3f);
        // shotguns and explosions punch through with less energy; bullets also pass through thin wood
        return type == DmgType.Melee;
    }

    public void Break(Vector3 dir, float force)
    {
        if (!IsInsideTree()) return;
        Health = 0;
        var gp = GlobalPosition;
        var basis = GlobalBasis;
        int pieces = Type == Kind.Prop ? 5 : (Type == Kind.Glass ? 7 : 4);
        for (int i = 0; i < pieces; i++)
        {
            var local = new Vector3(Rng.RandfRange(-0.4f, 0.4f) * Size.X, Rng.RandfRange(-0.4f, 0.4f) * Size.Y, 0);
            var sz = new Vector3(Mathf.Max(0.08f, Size.X * Rng.RandfRange(0.2f, 0.5f)), Mathf.Max(0.06f, Size.Y * Rng.RandfRange(0.15f, 0.35f)), Mathf.Max(0.03f, Mathf.Min(Size.Z, 0.08f)));
            var imp = dir.Normalized() * force * Rng.RandfRange(0.5f, 1.2f) + new Vector3(Rng.RandfRange(-1, 1), Rng.RandfRange(0, 2), Rng.RandfRange(-1, 1));
            Fx.Debris(gp + basis * local, sz, Mat, imp, 3.5f + Rng.Randf() * 1.5f);
        }
        SoundBank.Play3D(Type == Kind.Glass && SoundBank.HasFile("glass_break") ? "glass_break" : "wood_break", gp, 0, Rng.RandfRange(0.85f, 1.15f) * (Type == Kind.Glass ? 1.4f : 1f));
        Fx.Impact(gp, dir, Surface);
        if (AffectsNav) NavDirty?.Invoke();
        Cell?.PanelBroken(this);
        QueueFree();
    }
}

/// <summary>A 1-cell section of wooden wall: 3 stacked breakable panels + optional metal reinforcement.</summary>
public partial class WallCell : Node3D
{
    public readonly List<Destructible> Panels = new();
    public bool Reinforced;
    public int ReinforceHits;
    public Destructible Plate;
    public bool Horizontal;
    public float Width, Height;
    public ulong LastBreachFrame;
    public Vector3 InsideNormal = Vector3.Forward; // side the defenders reinforce from

    public void Reinforce(Material plateMat)
    {
        if (Reinforced || Panels.Count < 3) return;
        Reinforced = true;
        ReinforceHits = 2;
        var size = new Vector3(Width * 0.98f, Height * 0.98f, 0.06f);
        Plate = Destructible.Create(Destructible.Kind.Plate, size, plateMat, 9999, true);
        Plate.Cell = this;
        Plate.Name = "ReinforcePlate";
        var vis = new Node3D();
        Plate.AddChild(vis);
        vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = plateMat });
        for (int i = 0; i < 3; i++)
            vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size.X, 0.12f, 0.08f) }, MaterialOverride = Mats.Std(new Color(0.25f, 0.27f, 0.3f), 0.4f, 0.8f), Position = new Vector3(0, -size.Y * 0.35f + i * size.Y * 0.35f, 0) });
        AddChild(Plate);
        // local space: wall runs along X, thickness along Z. Put plate on the inside face.
        float side = InsideNormal.Dot(GlobalBasis.Z) >= 0 ? 1 : -1;
        Plate.Position = new Vector3(0, Height / 2, 0.12f * side);
        SoundBank.Play3D("impact_metal", GlobalPosition + Vector3.Up, 0, 0.7f);
    }

    public void BreachHit(Vector3 dir)
    {
        // one breach charge = one hit even if its blast touches several panels
        var f = Engine.GetProcessFrames();
        if (f == LastBreachFrame) return;
        LastBreachFrame = f;
        ReinforceHits--;
        SoundBank.Play3D("impact_metal", GlobalPosition + Vector3.Up * 1.5f, 4, 0.6f);
        if (ReinforceHits <= 0)
        {
            Reinforced = false;
            if (Plate != null && GodotObject.IsInstanceValid(Plate))
            {
                for (int i = 0; i < 3; i++)
                    Fx.Debris(Plate.GlobalPosition + Vector3.Up * (i - 1) * 0.8f, new Vector3(Width * 0.45f, 0.6f, 0.05f), Plate.Mat, dir * 6, 4f);
                Plate.QueueFree();
                Plate = null;
            }
            foreach (var p in Panels.ToArray())
                if (GodotObject.IsInstanceValid(p)) p.Break(dir, 7f);
        }
        else if (Plate != null)
        {
            // dent the plate visually
            Plate.Scale = new Vector3(1, 1, 1.6f);
            Plate.RotationDegrees = new Vector3(Rng(), 0, Rng());
        }
    }

    static float Rng() => (float)GD.RandRange(-3.0, 3.0);

    public void PanelBroken(Destructible d) => Panels.Remove(d);
}
