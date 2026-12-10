using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>
/// Runtime weapon model. All parts are separate named nodes so they can be animated individually
/// (Slide, Mag, Bolt, Pump, Hammer, Trigger, Blade, HandleA, HandleB...).
/// Sockets (Marker3D) tell where attachments, hands, muzzle flash and charms go.
/// </summary>
public partial class WeaponModel : Node3D
{
    public string WeaponId;
    public Node3D Muzzle, LeftHand, Eject, CharmSocket, SightSocket;
    public float AimHeight = 0.07f;     // height of the line of sight above the model origin
    public float AimZ = 0.0f;           // eye relief point (z) used for ADS
    public SpotLight3D Flashlight;
    public MeshInstance3D LaserBeam, LaserDot;
    public AnimationPlayer Anim;        // present when a .glb override contains animations
    public Dictionary<string, Transform3D> Rest = new();
    public bool HidesFlash, Quiet;

    public Node3D Part(string name) => FindChild(name, true, false) as Node3D;

    public void CaptureRest()
    {
        Rest.Clear();
        foreach (var n in FindChildren("*", "Node3D", true, false))
            if (n is Node3D n3 && !Rest.ContainsKey(n3.Name)) Rest[n3.Name] = n3.Transform;
    }

    public void ResetPart(string name)
    {
        var p = Part(name);
        if (p != null && Rest.TryGetValue(name, out var t)) p.Transform = t;
    }

    public bool HasAnim(string a) => Anim != null && Anim.HasAnimation(a);
}

/// <summary>
/// Builds every model in the game procedurally out of named primitive parts.
/// Any model can be replaced by dropping a .glb (or .tscn) into res://assets/models/... — see README.
/// </summary>
public static class ModelFactory
{
    // ------------------------------------------------------------------ primitives
    public static MeshInstance3D Box(Node3D p, string name, Vector3 size, Vector3 pos, Material m, Vector3? rot = null)
    {
        var mi = new MeshInstance3D { Name = name, Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = m };
        if (rot.HasValue) mi.RotationDegrees = rot.Value;
        p.AddChild(mi);
        return mi;
    }

    /// <summary>Cylinder lying along Z.</summary>
    public static MeshInstance3D CylZ(Node3D p, string name, float r, float len, Vector3 pos, Material m, int seg = 14, float r2 = -1)
    {
        var mi = new MeshInstance3D { Name = name, Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r2 < 0 ? r : r2, Height = len, RadialSegments = seg, Rings = 1 }, Position = pos, MaterialOverride = m };
        mi.RotationDegrees = new Vector3(90, 0, 0);
        p.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Cyl(Node3D p, string name, float r, float len, Vector3 pos, Material m, Vector3? rot = null, int seg = 14, float r2 = -1)
    {
        var mi = new MeshInstance3D { Name = name, Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r2 < 0 ? r : r2, Height = len, RadialSegments = seg, Rings = 1 }, Position = pos, MaterialOverride = m };
        if (rot.HasValue) mi.RotationDegrees = rot.Value;
        p.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Sph(Node3D p, string name, float r, Vector3 pos, Material m, Vector3? scale = null)
    {
        var mi = new MeshInstance3D { Name = name, Mesh = new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 16, Rings = 8 }, Position = pos, MaterialOverride = m };
        if (scale.HasValue) mi.Scale = scale.Value;
        p.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Capsule(Node3D p, string name, float r, float h, Vector3 pos, Material m, Vector3? rot = null)
    {
        var mi = new MeshInstance3D { Name = name, Mesh = new CapsuleMesh { Radius = r, Height = h, RadialSegments = 12, Rings = 4 }, Position = pos, MaterialOverride = m };
        if (rot.HasValue) mi.RotationDegrees = rot.Value;
        p.AddChild(mi);
        return mi;
    }

    /// <summary>Rear iron sight with a centre notch you can see through (two posts on a low base).</summary>
    public static Node3D Notch(Node3D p, Vector3 size, Vector3 pos, Material m)
    {
        var n = Pivot(p, "IronRear", pos);
        float post = size.X * 0.34f;
        Box(n, "Base", new Vector3(size.X, size.Y * 0.3f, size.Z), new Vector3(0, -size.Y * 0.35f, 0), m);
        Box(n, "PostL", new Vector3(post, size.Y, size.Z), new Vector3(-(size.X - post) / 2, 0, 0), m);
        Box(n, "PostR", new Vector3(post, size.Y, size.Z), new Vector3((size.X - post) / 2, 0, 0), m);
        return n;
    }

    public static Node3D Pivot(Node3D p, string name, Vector3 pos)
    {
        var n = new Node3D { Name = name, Position = pos };
        p.AddChild(n);
        return n;
    }

    static Marker3D Socket(Node3D p, string name, Vector3 pos)
    {
        var m = new Marker3D { Name = name, Position = pos };
        p.AddChild(m);
        return m;
    }

    /// <summary>Tries res://assets/models/&lt;path&gt;.glb / .gltf / .tscn / .blend</summary>
    public static Node3D TryLoad(string path)
    {
        foreach (var ext in new[] { ".glb", ".gltf", ".tscn", ".blend" })
        {
            var f = $"res://assets/models/{path}{ext}";
            if (ResourceLoader.Exists(f))
            {
                var ps = GD.Load<PackedScene>(f);
                if (ps?.Instantiate() is Node3D n) return n;
            }
        }
        return null;
    }

    public static void ApplyMaterialRecursive(Node n, Material m, bool skipNoSkin = true)
    {
        if (n is MeshInstance3D mi && !(skipNoSkin && mi.Name.ToString().ToLower().StartsWith("noskin")))
            mi.MaterialOverride = m;
        foreach (var c in n.GetChildren()) ApplyMaterialRecursive(c, m, skipNoSkin);
    }

    public static void SetLayerRecursive(Node n, uint layer)
    {
        if (n is VisualInstance3D v) v.Layers = layer;
        foreach (var c in n.GetChildren()) SetLayerRecursive(c, layer);
    }

    public static void SetShadowRecursive(Node n, GeometryInstance3D.ShadowCastingSetting s)
    {
        if (n is GeometryInstance3D g) g.CastShadow = s;
        foreach (var c in n.GetChildren()) SetShadowRecursive(c, s);
    }

    // ------------------------------------------------------------------ weapons
    public static WeaponModel BuildWeapon(string weaponId, WeaponConfig cfg = null, InvItem skin = null, bool attachments = true)
    {
        var def = Catalog.Weapon(weaponId);
        var wm = new WeaponModel { Name = "Weapon_" + weaponId, WeaponId = weaponId };
        Material skinMat = def.Slot == Slot.Melee ? null : Mats.SkinFor(skin);

        string modelId = weaponId;
        var custom = TryLoad($"weapons/{modelId}");
        if (custom != null)
        {
            wm.AddChild(custom);
            if (skin != null && skinMat != null) ApplyMaterialRecursive(custom, skinMat);
            wm.Anim = custom.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
            wm.Muzzle = custom.FindChild("Socket_Muzzle", true, false) as Node3D ?? Socket(wm, "Socket_Muzzle", new Vector3(0, 0.03f, -0.6f));
            wm.SightSocket = custom.FindChild("Socket_Sight", true, false) as Node3D ?? Socket(wm, "Socket_Sight", new Vector3(0, 0.07f, -0.1f));
            wm.LeftHand = custom.FindChild("Socket_LeftHand", true, false) as Node3D ?? Socket(wm, "Socket_LeftHand", new Vector3(0, -0.02f, -0.3f));
            wm.Eject = custom.FindChild("Socket_Eject", true, false) as Node3D ?? Socket(wm, "Socket_Eject", new Vector3(0.03f, 0.04f, -0.08f));
            wm.CharmSocket = custom.FindChild("Socket_Charm", true, false) as Node3D ?? Socket(wm, "Socket_Charm", new Vector3(-0.035f, 0.0f, 0.02f));
            wm.AimHeight = wm.SightSocket.Position.Y;
            if (custom.FindChild("Socket_Grip", true, false) == null) Socket(wm, "Socket_Grip", new Vector3(0, -0.03f, -0.3f));
            if (custom.FindChild("Socket_Rail", true, false) == null) Socket(wm, "Socket_Rail", new Vector3(0.035f, 0.01f, -0.3f));
        }
        else
        {
            switch (weaponId)
            {
                case "m4": Rifle(wm, skinMat, 0.30f, 0.27f, 0.12f, 0.24f, 0, false, 0.085f); break;
                case "ak47": Rifle(wm, skinMat, 0.32f, 0.24f, 0.16f, 0.25f, 1, true, 0.08f); break;
                case "vx12": Rifle(wm, skinMat, 0.36f, 0.32f, 0.16f, 0.26f, 2, false, 0.095f); break;
                case "mp5": Rifle(wm, skinMat, 0.26f, 0.16f, 0.05f, 0.18f, 3, false, 0.08f); break;
                case "p90": P90(wm, skinMat); break;
                case "pump": Pump(wm, skinMat); break;
                case "sawedoff": SawedOff(wm, skinMat); break;
                case "m1911": Pistol(wm, skinMat, 0.2f, 0.032f, 0.026f, true, false); break;
                case "glock": Pistol(wm, skinMat, 0.185f, 0.034f, 0.028f, false, false); break;
                case "deagle": Pistol(wm, skinMat, 0.26f, 0.042f, 0.034f, true, true); break;
                case "mac10": Mac10(wm, skinMat); break;
                case "knife_hunting": Hunting(wm); break;
                case "knife_karambit": Karambit(wm); break;
                case "knife_butterfly": Butterfly(wm); break;
                default: FieldKnife(wm); break;
            }
        }

        if (def.Slot == Slot.Melee && skin != null)
        {
            var blade = Mats.SkinFor(skin);
            foreach (var bn in new[] { "Blade", "BladeTip" })
                if (wm.Part(bn) is Node3D b) ApplyMaterialRecursive(b, blade, false);
        }

        if (attachments && cfg != null && def.Slot != Slot.Melee) ApplyAttachments(wm, def, cfg);
        wm.CaptureRest();
        return wm;
    }

    static void Rifle(WeaponModel w, Material skin, float rl, float hl, float bl, float sl, int magStyle, bool wood, float rh)
    {
        var furniture = wood ? Mats.Std(Mats.Wood, 0.6f) : skin;
        float rz = 0.06f - rl / 2f;
        Box(w, "Body", new Vector3(0.055f, rh, rl), new Vector3(0, 0.03f, rz), skin);
        Box(w, "TopRail", new Vector3(0.03f, 0.012f, rl * 0.9f), new Vector3(0, 0.03f + rh / 2 + 0.006f, rz), Mats.Metal);
        float hz0 = 0.06f - rl;
        Box(w, "Handguard", new Vector3(0.06f, rh * 0.75f, hl), new Vector3(0, 0.03f, hz0 - hl / 2), furniture);
        float bz0 = hz0 - hl;
        CylZ(w, "Barrel", 0.011f, bl + 0.04f, new Vector3(0, 0.035f, bz0 - bl / 2 + 0.02f), Mats.Metal);
        Box(w, "IronFront", new Vector3(0.008f, 0.045f, 0.012f), new Vector3(0, 0.03f + rh / 2 + 0.02f, hz0 - hl + 0.02f), Mats.Metal);
        Notch(w, new Vector3(0.03f, 0.03f, 0.02f), new Vector3(0, 0.03f + rh / 2 + 0.02f, 0.03f), Mats.Metal);
        Box(w, "Stock", new Vector3(0.045f, rh * 1.1f, sl), new Vector3(0, 0.015f, 0.06f + sl / 2), furniture);
        Box(w, "Buttpad", new Vector3(0.048f, rh * 1.3f, 0.02f), new Vector3(0, 0.01f, 0.06f + sl), Mats.Rubber);
        Box(w, "PistolGrip", new Vector3(0.032f, 0.1f, 0.045f), new Vector3(0, -0.055f, 0.02f), Mats.Rubber, new Vector3(-18, 0, 0));
        Box(w, "Trigger", new Vector3(0.006f, 0.022f, 0.008f), new Vector3(0, -0.02f, -0.02f), Mats.Metal);
        Box(w, "Bolt", new Vector3(0.02f, 0.015f, 0.035f), new Vector3(0.03f, 0.05f, -0.04f), Mats.Metal);
        var mag = Pivot(w, "Mag", new Vector3(0, -0.02f, -0.085f));
        switch (magStyle)
        {
            case 0: Box(mag, "MagBody", new Vector3(0.026f, 0.14f, 0.06f), new Vector3(0, -0.06f, 0), Mats.Metal, new Vector3(8, 0, 0)); break;
            case 1:
                Box(mag, "MagBody", new Vector3(0.028f, 0.09f, 0.065f), new Vector3(0, -0.045f, 0), skin, new Vector3(6, 0, 0));
                Box(mag, "MagCurve", new Vector3(0.028f, 0.09f, 0.065f), new Vector3(0, -0.12f, -0.025f), skin, new Vector3(28, 0, 0));
                break;
            case 2: Box(mag, "MagBody", new Vector3(0.03f, 0.1f, 0.075f), new Vector3(0, -0.045f, 0), Mats.Metal); break;
            default:
                Box(mag, "MagBody", new Vector3(0.022f, 0.08f, 0.04f), new Vector3(0, -0.04f, 0), Mats.Metal, new Vector3(8, 0, 0));
                Box(mag, "MagCurve", new Vector3(0.022f, 0.08f, 0.04f), new Vector3(0, -0.11f, -0.018f), Mats.Metal, new Vector3(25, 0, 0));
                break;
        }
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0.035f, bz0 - bl - 0.005f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.03f + rh / 2 + 0.012f, rz + 0.02f));
        Socket(w, "Socket_Grip", new Vector3(0, 0.03f - rh * 0.375f, hz0 - hl * 0.55f));
        Socket(w, "Socket_Rail", new Vector3(0.033f, 0.03f, hz0 - hl * 0.5f));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(0, 0.0f, hz0 - hl * 0.5f));
        w.Eject = Socket(w, "Socket_Eject", new Vector3(0.03f, 0.04f, -0.06f));
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(-0.03f, 0.0f, 0.07f));
        w.AimHeight = 0.03f + rh / 2 + 0.03f;
    }

    static void P90(WeaponModel w, Material skin)
    {
        Box(w, "Body", new Vector3(0.06f, 0.11f, 0.48f), new Vector3(0, 0.02f, -0.08f), skin);
        Box(w, "Thumbhole", new Vector3(0.062f, 0.05f, 0.07f), new Vector3(0, -0.05f, 0.04f), Mats.Rubber);
        Box(w, "Foregrip", new Vector3(0.05f, 0.07f, 0.05f), new Vector3(0, -0.06f, -0.2f), skin, new Vector3(-10, 0, 0));
        CylZ(w, "Barrel", 0.012f, 0.06f, new Vector3(0, 0.03f, -0.35f), Mats.Metal);
        Box(w, "Trigger", new Vector3(0.006f, 0.02f, 0.008f), new Vector3(0, -0.03f, -0.13f), Mats.Metal);
        Notch(w, new Vector3(0.03f, 0.04f, 0.1f), new Vector3(0, 0.1f, -0.06f), Mats.Metal);
        Box(w, "IronFront", new Vector3(0.008f, 0.02f, 0.01f), new Vector3(0, 0.095f, -0.25f), Mats.Metal);
        var mag = Pivot(w, "Mag", new Vector3(0, 0.08f, -0.1f));
        Box(mag, "MagBody", new Vector3(0.05f, 0.022f, 0.3f), Vector3.Zero, Mats.Glass);
        Box(mag, "MagRounds", new Vector3(0.04f, 0.015f, 0.28f), Vector3.Zero, Mats.Std(new Color(0.75f, 0.6f, 0.2f), 0.3f, 0.9f));
        Box(w, "Bolt", new Vector3(0.012f, 0.012f, 0.03f), new Vector3(0.032f, 0.04f, -0.25f), Mats.Metal);
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0.03f, -0.385f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.12f, -0.08f));
        Socket(w, "Socket_Grip", new Vector3(0, -0.03f, -0.2f));
        Socket(w, "Socket_Rail", new Vector3(0.034f, 0.04f, -0.25f));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(0, -0.04f, -0.2f));
        w.Eject = Socket(w, "Socket_Eject", new Vector3(0, -0.05f, 0.02f));
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(-0.032f, 0.0f, 0.1f));
        w.AimHeight = 0.135f;
    }

    static void Pump(WeaponModel w, Material skin)
    {
        Box(w, "Body", new Vector3(0.05f, 0.075f, 0.2f), new Vector3(0, 0.03f, -0.05f), skin);
        CylZ(w, "Barrel", 0.016f, 0.5f, new Vector3(0, 0.05f, -0.4f), Mats.Metal);
        CylZ(w, "MagTube", 0.014f, 0.42f, new Vector3(0, 0.015f, -0.36f), Mats.Metal);
        var pump = Pivot(w, "Pump", new Vector3(0, 0.015f, -0.33f));
        CylZ(pump, "PumpGrip", 0.024f, 0.16f, Vector3.Zero, skin);
        Box(w, "Stock", new Vector3(0.045f, 0.08f, 0.26f), new Vector3(0, 0.0f, 0.18f), skin, new Vector3(-6, 0, 0));
        Box(w, "Buttpad", new Vector3(0.048f, 0.1f, 0.02f), new Vector3(0, -0.015f, 0.31f), Mats.Rubber, new Vector3(-6, 0, 0));
        Box(w, "Trigger", new Vector3(0.006f, 0.022f, 0.008f), new Vector3(0, -0.02f, -0.02f), Mats.Metal);
        Box(w, "IronFront", new Vector3(0.008f, 0.012f, 0.008f), new Vector3(0, 0.072f, -0.63f), Mats.Std(new Color(1, 0.5f, 0.1f), 0.4f, 0, 1.5f));
        Notch(w, new Vector3(0.02f, 0.012f, 0.012f), new Vector3(0, 0.074f, 0.0f), Mats.Metal);
        var mag = Pivot(w, "Mag", new Vector3(0, -0.02f, -0.08f));
        CylZ(mag, "Shell", 0.01f, 0.06f, Vector3.Zero, Mats.Std(new Color(0.75f, 0.1f, 0.1f), 0.5f));
        mag.Visible = false;
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0.05f, -0.655f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.07f, -0.05f));
        Socket(w, "Socket_Grip", new Vector3(0, -0.01f, -0.33f));
        Socket(w, "Socket_Rail", new Vector3(0.03f, 0.05f, -0.45f));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(0, 0.0f, -0.33f));
        w.Eject = Socket(w, "Socket_Eject", new Vector3(0.03f, 0.04f, -0.05f));
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(-0.03f, 0.0f, 0.06f));
        w.AimHeight = 0.08f;
    }

    static void SawedOff(WeaponModel w, Material skin)
    {
        Box(w, "Body", new Vector3(0.06f, 0.05f, 0.1f), new Vector3(0, 0.035f, -0.03f), Mats.Metal);
        var barrels = Pivot(w, "Barrels", new Vector3(0, 0.035f, -0.05f));
        CylZ(barrels, "BarrelL", 0.016f, 0.26f, new Vector3(-0.016f, 0.0f, -0.13f), skin);
        CylZ(barrels, "BarrelR", 0.016f, 0.26f, new Vector3(0.016f, 0.0f, -0.13f), skin);
        Box(barrels, "Forend", new Vector3(0.05f, 0.03f, 0.12f), new Vector3(0, -0.025f, -0.08f), Mats.Std(Mats.Wood, 0.6f));
        Box(w, "PistolGrip", new Vector3(0.035f, 0.11f, 0.05f), new Vector3(0, -0.03f, 0.05f), Mats.Std(Mats.Wood, 0.6f), new Vector3(-30, 0, 0));
        Box(w, "Hammer", new Vector3(0.01f, 0.02f, 0.01f), new Vector3(0, 0.07f, 0.01f), Mats.Metal);
        Box(w, "Trigger", new Vector3(0.006f, 0.02f, 0.008f), new Vector3(0, -0.005f, 0.0f), Mats.Metal);
        var mag = Pivot(w, "Mag", new Vector3(0, 0.035f, -0.04f));
        CylZ(mag, "Shell", 0.012f, 0.05f, Vector3.Zero, Mats.Std(new Color(0.75f, 0.1f, 0.1f), 0.5f));
        mag.Visible = false;
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0.035f, -0.32f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.06f, -0.04f));
        Socket(w, "Socket_Grip", new Vector3(0, 0.0f, -0.15f));
        Socket(w, "Socket_Rail", new Vector3(0.0f, 0.005f, -0.2f));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(0, 0.0f, -0.14f));
        w.Eject = Socket(w, "Socket_Eject", new Vector3(0, 0.04f, -0.05f));
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(-0.03f, -0.02f, 0.04f));
        w.AimHeight = 0.065f;
    }

    static void Pistol(WeaponModel w, Material skin, float len, float sh, float sw, bool hammer, bool big)
    {
        var frameMat = big ? skin : Mats.Rubber;
        var slide = Pivot(w, "Slide", new Vector3(0, 0.035f, -len / 2 + 0.03f));
        Box(slide, "SlideBody", new Vector3(sw, sh, len), Vector3.Zero, skin);
        Box(slide, "IronFront", new Vector3(0.005f, 0.008f, 0.006f), new Vector3(0, sh / 2 + 0.004f, -len / 2 + 0.01f), Mats.Metal);
        Notch(slide, new Vector3(sw * 0.9f, 0.008f, 0.008f), new Vector3(0, sh / 2 + 0.004f, len / 2 - 0.012f), Mats.Metal);
        CylZ(w, "Barrel", 0.008f, len * 0.95f, new Vector3(0, 0.04f, -len / 2 + 0.03f), Mats.Metal);
        Box(w, "Frame", new Vector3(sw * 0.95f, 0.022f, len * 0.75f), new Vector3(0, 0.008f, -len * 0.3f + 0.02f), frameMat);
        Box(w, "Grip", new Vector3(sw * 1.05f, 0.11f, 0.045f), new Vector3(0, -0.045f, 0.015f), big ? Mats.Rubber : frameMat, new Vector3(-14, 0, 0));
        Box(w, "TriggerGuard", new Vector3(0.006f, 0.008f, 0.04f), new Vector3(0, -0.018f, -0.03f), frameMat);
        Box(w, "Trigger", new Vector3(0.005f, 0.018f, 0.006f), new Vector3(0, -0.005f, -0.02f), Mats.Metal);
        if (hammer) Box(w, "Hammer", new Vector3(0.008f, 0.016f, 0.01f), new Vector3(0, 0.05f, 0.04f), Mats.Metal, new Vector3(-20, 0, 0));
        var mag = Pivot(w, "Mag", new Vector3(0, -0.04f, 0.017f));
        Box(mag, "MagBody", new Vector3(sw * 0.8f, 0.1f, 0.032f), new Vector3(0, -0.012f, 0), Mats.Metal, new Vector3(-14, 0, 0));
        Box(mag, "MagBase", new Vector3(sw * 1.1f, 0.01f, 0.04f), new Vector3(0, -0.062f, 0.012f), Mats.Rubber, new Vector3(-14, 0, 0));
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0.04f, -len + 0.025f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.035f + sh / 2, 0.0f));
        Socket(w, "Socket_Grip", new Vector3(0, 0.0f, -len * 0.6f));
        Socket(w, "Socket_Rail", new Vector3(0, 0.0f, -len * 0.62f));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(-0.02f, -0.04f, 0.01f));
        w.Eject = Socket(w, "Socket_Eject", new Vector3(0.02f, 0.045f, -0.02f));
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(0.0f, -0.1f, 0.03f));
        w.AimHeight = 0.035f + sh / 2 + 0.008f;
    }

    static void Mac10(WeaponModel w, Material skin)
    {
        Box(w, "Body", new Vector3(0.05f, 0.08f, 0.24f), new Vector3(0, 0.03f, -0.07f), skin);
        CylZ(w, "Barrel", 0.01f, 0.06f, new Vector3(0, 0.045f, -0.21f), Mats.Metal);
        Box(w, "Grip", new Vector3(0.035f, 0.12f, 0.045f), new Vector3(0, -0.055f, 0.0f), Mats.Rubber, new Vector3(-5, 0, 0));
        Box(w, "Strap", new Vector3(0.012f, 0.02f, 0.06f), new Vector3(0, -0.005f, -0.17f), Mats.Std(new Color(0.15f, 0.12f, 0.08f), 0.9f));
        Box(w, "Stock", new Vector3(0.005f, 0.04f, 0.12f), new Vector3(0.028f, 0.03f, 0.1f), Mats.Metal);
        Box(w, "Bolt", new Vector3(0.012f, 0.012f, 0.02f), new Vector3(0, 0.077f, -0.06f), Mats.Metal);
        Box(w, "Trigger", new Vector3(0.005f, 0.018f, 0.006f), new Vector3(0, -0.012f, -0.035f), Mats.Metal);
        Box(w, "IronFront", new Vector3(0.006f, 0.015f, 0.006f), new Vector3(0, 0.078f, -0.18f), Mats.Metal);
        Notch(w, new Vector3(0.02f, 0.015f, 0.006f), new Vector3(0, 0.078f, 0.04f), Mats.Metal);
        var mag = Pivot(w, "Mag", new Vector3(0, -0.06f, 0.0f));
        Box(mag, "MagBody", new Vector3(0.026f, 0.2f, 0.035f), new Vector3(0, -0.05f, 0), Mats.Metal, new Vector3(-5, 0, 0));
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0.045f, -0.245f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.072f, -0.07f));
        Socket(w, "Socket_Grip", new Vector3(0, -0.012f, -0.15f));
        Socket(w, "Socket_Rail", new Vector3(0.027f, 0.03f, -0.13f));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(0, -0.02f, -0.15f));
        w.Eject = Socket(w, "Socket_Eject", new Vector3(0.027f, 0.05f, -0.06f));
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(-0.027f, 0.0f, 0.02f));
        w.AimHeight = 0.09f;
    }

    // ---- knives: Blade / Handle / Guard named; butterfly: HandleA + HandleB rotate around pivots
    static Material Steel => Mats.Std(new Color(0.75f, 0.77f, 0.8f), 0.18f, 1f);

    static void FieldKnife(WeaponModel w)
    {
        Box(w, "Handle", new Vector3(0.025f, 0.03f, 0.11f), new Vector3(0, 0, 0.02f), Mats.Rubber);
        Box(w, "Guard", new Vector3(0.05f, 0.012f, 0.008f), new Vector3(0, 0.0f, -0.037f), Mats.Metal);
        var blade = Pivot(w, "Blade", new Vector3(0, 0.0f, -0.04f));
        Box(blade, "BladeBody", new Vector3(0.004f, 0.03f, 0.14f), new Vector3(0, 0.0f, -0.07f), Steel);
        Box(blade, "BladeTip", new Vector3(0.004f, 0.021f, 0.03f), new Vector3(0, 0.005f, -0.148f), Steel, new Vector3(30, 0, 0));
        KnifeSockets(w);
    }

    static void Hunting(WeaponModel w)
    {
        Box(w, "Handle", new Vector3(0.028f, 0.034f, 0.12f), new Vector3(0, 0, 0.025f), Mats.Std(Mats.Wood, 0.5f));
        Box(w, "Pommel", new Vector3(0.032f, 0.036f, 0.015f), new Vector3(0, 0, 0.09f), Mats.Metal);
        Box(w, "Guard", new Vector3(0.012f, 0.07f, 0.01f), new Vector3(0, 0.0f, -0.038f), Mats.Metal);
        var blade = Pivot(w, "Blade", new Vector3(0, 0.0f, -0.045f));
        Box(blade, "BladeBody", new Vector3(0.005f, 0.038f, 0.17f), new Vector3(0, -0.002f, -0.085f), Steel);
        Box(blade, "BladeTip", new Vector3(0.005f, 0.03f, 0.05f), new Vector3(0, 0.002f, -0.18f), Steel, new Vector3(-28, 0, 0));
        Box(blade, "Spine", new Vector3(0.006f, 0.006f, 0.1f), new Vector3(0, 0.017f, -0.06f), Mats.Metal);
        KnifeSockets(w);
    }

    static void Karambit(WeaponModel w)
    {
        var handle = Pivot(w, "Handle", Vector3.Zero);
        Box(handle, "HandleBody", new Vector3(0.024f, 0.03f, 0.11f), new Vector3(0, 0, 0.0f), Mats.Rubber, new Vector3(-15, 0, 0));
        var ring = new MeshInstance3D { Name = "Ring", Mesh = new TorusMesh { InnerRadius = 0.016f, OuterRadius = 0.026f, Rings = 16, RingSegments = 8 }, MaterialOverride = Mats.Metal, Position = new Vector3(0, -0.015f, 0.07f), RotationDegrees = new Vector3(0, 0, 90) };
        w.AddChild(ring);
        var blade = Pivot(w, "Blade", new Vector3(0, 0.012f, -0.05f));
        for (int i = 0; i < 6; i++)
        {
            float a = i * 14f;
            float rad = Mathf.DegToRad(a);
            var pos = new Vector3(0, -0.06f + Mathf.Cos(rad) * 0.06f, -Mathf.Sin(rad) * 0.06f);
            Box(blade, i == 5 ? "BladeTip" : $"BladeSeg{i}", new Vector3(0.004f, 0.022f - i * 0.0025f, 0.022f), pos + new Vector3(0, 0.06f - 0.06f, 0), Steel, new Vector3(-a, 0, 0));
        }
        KnifeSockets(w);
    }

    static void Butterfly(WeaponModel w)
    {
        var pa = Pivot(w, "HandleA", new Vector3(0.0f, 0.0f, -0.05f));
        Box(pa, "HandleABody", new Vector3(0.01f, 0.022f, 0.12f), new Vector3(-0.008f, 0, 0.06f), Mats.Metal);
        var pb = Pivot(w, "HandleB", new Vector3(0.0f, 0.0f, -0.05f));
        Box(pb, "HandleBBody", new Vector3(0.01f, 0.022f, 0.12f), new Vector3(0.008f, 0, 0.06f), Mats.Metal);
        var latch = Box(w, "Latch", new Vector3(0.02f, 0.006f, 0.01f), new Vector3(0, -0.01f, 0.11f), Mats.Metal);
        var blade = Pivot(w, "Blade", new Vector3(0, 0, -0.05f));
        Box(blade, "BladeBody", new Vector3(0.004f, 0.024f, 0.11f), new Vector3(0, 0.0f, -0.055f), Steel);
        Box(blade, "BladeTip", new Vector3(0.004f, 0.016f, 0.025f), new Vector3(0, 0.004f, -0.115f), Steel, new Vector3(30, 0, 0));
        KnifeSockets(w);
    }

    static void KnifeSockets(WeaponModel w)
    {
        w.Muzzle = Socket(w, "Socket_Muzzle", new Vector3(0, 0, -0.2f));
        w.SightSocket = Socket(w, "Socket_Sight", new Vector3(0, 0.05f, 0));
        w.LeftHand = Socket(w, "Socket_LeftHand", new Vector3(0, 0, 0.02f));
        w.Eject = Socket(w, "Socket_Eject", Vector3.Zero);
        w.CharmSocket = Socket(w, "Socket_Charm", new Vector3(0, 0, 0.1f));
        w.AimHeight = 0.05f;
    }

    // ------------------------------------------------------------------ attachments
    /// <summary>Height of each sight's aim line above the sight socket.</summary>
    public static float SightLine(string id) => id switch
    {
        "reddot" => 0.04f, "holo" => 0.045f, "reflex" => 0.022f, "acog15" => 0.042f, "prism15" => 0.045f, _ => 0f
    };

    public static void ApplyAttachments(WeaponModel w, WeaponDef def, WeaponConfig cfg)
    {
        foreach (AttachType t in System.Enum.GetValues(typeof(AttachType)))
        {
            var id = cfg.Get(t);
            if (id == "none" || !def.Allowed.Contains(id)) continue;
            Node3D socket = t switch
            {
                AttachType.Sight => w.SightSocket,
                AttachType.Barrel => w.Muzzle,
                AttachType.Grip => w.Part("Socket_Grip"),
                _ => w.Part("Socket_Rail"),
            };
            if (socket == null) continue;
            var att = BuildAttachment(id);
            socket.AddChild(att);
            var a = Catalog.Attachments[id];
            if (t == AttachType.Sight)
            {
                w.AimHeight = socket.Position.Y + SightLine(id);
                if (w.Part("IronRear") is Node3D ir) ir.Visible = false;
                if (w.Part("IronFront") is Node3D iff && def.Class != WeaponClass.Pistol) iff.Visible = false;
            }
            if (t == AttachType.Barrel)
            {
                // move the muzzle point to the end of the attachment
                var len = id switch { "suppressor" => 0.16f, "flashhider" => 0.05f, "compensator" => 0.05f, _ => 0.06f };
                var newMuzzle = new Marker3D { Name = "Socket_MuzzleEnd", Position = new Vector3(0, 0, -len) };
                socket.AddChild(newMuzzle);
                w.Muzzle = newMuzzle;
                w.HidesFlash = a.HidesFlash; w.Quiet = a.Quiet;
            }
            if (t == AttachType.Rail)
            {
                if (a.Flashlight)
                {
                    w.Flashlight = new SpotLight3D { Name = "Flashlight", LightEnergy = 4f, SpotRange = 22f, SpotAngle = 22f, ShadowEnabled = false, Position = new Vector3(0, 0, -0.07f), LightColor = new Color(1, 0.97f, 0.9f) };
                    att.AddChild(w.Flashlight);
                }
                if (a.Laser)
                {
                    var beamMat = Mats.Std(new Color(1, 0.05f, 0.05f, 0.5f), 0.5f, 0, 4f, true, true);
                    w.LaserBeam = new MeshInstance3D { Name = "LaserBeam", Mesh = new CylinderMesh { TopRadius = 0.0012f, BottomRadius = 0.0012f, Height = 1f, RadialSegments = 4 }, MaterialOverride = beamMat, RotationDegrees = new Vector3(90, 0, 0), Position = new Vector3(0, 0, -0.55f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    att.AddChild(w.LaserBeam);
                }
            }
        }
        if (!string.IsNullOrEmpty(cfg.Charm) && Catalog.Charms.ContainsKey(cfg.Charm) && w.CharmSocket != null)
            w.CharmSocket.AddChild(BuildCharm(cfg.Charm, true));
    }

    public static Node3D BuildAttachment(string id)
    {
        var custom = TryLoad($"attachments/{id}");
        if (custom != null) { custom.Name = "Att_" + id; return custom; }
        var n = new Node3D { Name = "Att_" + id };
        switch (id)
        {
            case "reddot":
                Box(n, "Mount", new Vector3(0.025f, 0.012f, 0.04f), new Vector3(0, 0.006f, 0), Mats.Metal);
                CylZ(n, "Tube", 0.017f, 0.06f, new Vector3(0, 0.04f, 0), Mats.Rubber);
                CylZ(n, "Lens", 0.014f, 0.062f, new Vector3(0, 0.04f, 0), Mats.Glass);
                Sph(n, "Dot", 0.0012f, new Vector3(0, 0.04f, -0.028f), Mats.RedDot);
                break;
            case "holo":
                Box(n, "Base", new Vector3(0.034f, 0.016f, 0.08f), new Vector3(0, 0.008f, 0), Mats.Rubber);
                Box(n, "HoodL", new Vector3(0.004f, 0.04f, 0.05f), new Vector3(-0.017f, 0.035f, -0.01f), Mats.Rubber);
                Box(n, "HoodR", new Vector3(0.004f, 0.04f, 0.05f), new Vector3(0.017f, 0.035f, -0.01f), Mats.Rubber);
                Box(n, "HoodT", new Vector3(0.038f, 0.004f, 0.05f), new Vector3(0, 0.057f, -0.01f), Mats.Rubber);
                Box(n, "Lens", new Vector3(0.03f, 0.036f, 0.002f), new Vector3(0, 0.037f, -0.02f), Mats.Glass);
                var ring = new MeshInstance3D { Name = "Reticle", Mesh = new TorusMesh { InnerRadius = 0.0035f, OuterRadius = 0.0042f, Rings = 16, RingSegments = 4 }, MaterialOverride = Mats.RedDot, Position = new Vector3(0, 0.045f, -0.021f), RotationDegrees = new Vector3(90, 0, 0) };
                n.AddChild(ring);
                Sph(n, "Dot", 0.0007f, new Vector3(0, 0.045f, -0.021f), Mats.RedDot);
                break;
            case "reflex":
                Box(n, "Base", new Vector3(0.022f, 0.01f, 0.035f), new Vector3(0, 0.005f, 0), Mats.Rubber);
                Box(n, "Frame", new Vector3(0.022f, 0.025f, 0.004f), new Vector3(0, 0.02f, -0.014f), Mats.Rubber);
                Box(n, "Lens", new Vector3(0.018f, 0.018f, 0.002f), new Vector3(0, 0.022f, -0.012f), Mats.Glass);
                Sph(n, "Dot", 0.0008f, new Vector3(0, 0.022f, -0.013f), Mats.RedDot);
                break;
            case "acog15":
                Box(n, "Mount", new Vector3(0.025f, 0.015f, 0.05f), new Vector3(0, 0.007f, 0), Mats.Metal);
                CylZ(n, "Tube", 0.016f, 0.1f, new Vector3(0, 0.042f, 0), Mats.Rubber, 14, 0.019f);
                CylZ(n, "Lens", 0.013f, 0.102f, new Vector3(0, 0.042f, 0), Mats.Glass);
                Box(n, "Turret", new Vector3(0.012f, 0.012f, 0.012f), new Vector3(0, 0.062f, 0), Mats.Rubber);
                Sph(n, "Dot", 0.001f, new Vector3(0, 0.042f, -0.045f), Mats.Std(new Color(1, 0.6f, 0.05f), 0.5f, 0, 5, false, true));
                break;
            case "prism15":
                Box(n, "Body", new Vector3(0.03f, 0.04f, 0.07f), new Vector3(0, 0.03f, 0), Mats.Rubber);
                Box(n, "Lens", new Vector3(0.024f, 0.024f, 0.072f), new Vector3(0, 0.045f, 0), Mats.Glass);
                Sph(n, "Dot", 0.001f, new Vector3(0, 0.045f, -0.035f), Mats.RedDot);
                break;
            case "suppressor": CylZ(n, "Can", 0.019f, 0.16f, new Vector3(0, 0, -0.08f), Mats.Rubber, 16); break;
            case "flashhider":
                CylZ(n, "Hider", 0.014f, 0.05f, new Vector3(0, 0, -0.025f), Mats.Metal, 6);
                break;
            case "compensator":
                Box(n, "Comp", new Vector3(0.026f, 0.024f, 0.05f), new Vector3(0, 0, -0.025f), Mats.Metal);
                Box(n, "Port", new Vector3(0.028f, 0.006f, 0.01f), new Vector3(0, 0.01f, -0.035f), Mats.Rubber);
                break;
            case "muzzlebrake":
                Box(n, "Brake", new Vector3(0.036f, 0.022f, 0.06f), new Vector3(0, 0, -0.03f), Mats.Metal);
                Box(n, "PortL", new Vector3(0.04f, 0.014f, 0.008f), new Vector3(0, 0, -0.02f), Mats.Rubber);
                Box(n, "PortR", new Vector3(0.04f, 0.014f, 0.008f), new Vector3(0, 0, -0.042f), Mats.Rubber);
                break;
            case "vertical": Cyl(n, "Grip", 0.014f, 0.08f, new Vector3(0, -0.045f, 0), Mats.Rubber); break;
            case "angled": Box(n, "Grip", new Vector3(0.026f, 0.03f, 0.07f), new Vector3(0, -0.016f, 0.01f), Mats.Rubber, new Vector3(-25, 0, 0)); break;
            case "stubby": Cyl(n, "Grip", 0.016f, 0.04f, new Vector3(0, -0.025f, 0), Mats.Rubber); break;
            case "flashlight":
                CylZ(n, "Light", 0.012f, 0.07f, new Vector3(0.012f, 0, -0.03f), Mats.Rubber);
                CylZ(n, "LightLens", 0.011f, 0.002f, new Vector3(0.012f, 0, -0.066f), Mats.Std(new Color(1, 1, 0.9f), 0.2f, 0, 2f));
                break;
            case "laser":
                Box(n, "Laser", new Vector3(0.02f, 0.022f, 0.05f), new Vector3(0.01f, 0, -0.02f), Mats.Std(new Color(0.2f, 0.22f, 0.15f), 0.7f));
                Sph(n, "Emitter", 0.003f, new Vector3(0.01f, 0, -0.046f), Mats.RedDot);
                break;
        }
        return n;
    }

    // ------------------------------------------------------------------ charms
    public static Node3D BuildCharm(string id, bool hanging)
    {
        var def = Catalog.Charms[id];
        var root = new Node3D { Name = "Charm_" + id };
        var custom = TryLoad($"charms/{id}");
        Node3D body;
        var swing = Pivot(root, "Swing", Vector3.Zero);
        if (hanging)
        {
            Cyl(swing, "Chain", 0.0015f, 0.035f, new Vector3(0, -0.0175f, 0), Mats.Metal);
        }
        body = Pivot(swing, "Body", new Vector3(0, hanging ? -0.045f : 0, 0));
        if (custom != null) { body.AddChild(custom); return root; }
        var m = Mats.Std(def.Color, 0.4f, 0.1f);
        var black = Mats.Std(Colors.Black, 0.6f);
        float s = 0.012f;
        switch (def.Shape)
        {
            case 0:
                Box(body, "Die", Vector3.One * s * 1.6f, Vector3.Zero, m, new Vector3(20, 30, 10));
                Sph(body, "Pip", s * 0.2f, new Vector3(0, 0, s * 0.82f), black);
                break;
            case 1:
                Sph(body, "Skull", s, Vector3.Zero, m);
                Box(body, "Jaw", new Vector3(s * 1.2f, s * 0.5f, s * 0.9f), new Vector3(0, -s * 0.8f, s * 0.15f), m);
                Sph(body, "EyeL", s * 0.28f, new Vector3(-s * 0.4f, 0, s * 0.8f), black);
                Sph(body, "EyeR", s * 0.28f, new Vector3(s * 0.4f, 0, s * 0.8f), black);
                break;
            case 2:
                Cyl(body, "StarA", s * 1.1f, s * 0.4f, Vector3.Zero, Mats.Std(def.Color, 0.25f, 0.9f), new Vector3(90, 0, 0), 5);
                Cyl(body, "StarB", s * 1.1f, s * 0.4f, Vector3.Zero, Mats.Std(def.Color, 0.25f, 0.9f), new Vector3(90, 0, 180), 5);
                break;
            case 3:
                Sph(body, "DuckBody", s, Vector3.Zero, m, new Vector3(1.2f, 0.9f, 1));
                Sph(body, "DuckHead", s * 0.65f, new Vector3(0, s * 0.9f, -s * 0.4f), m);
                Box(body, "Beak", new Vector3(s * 0.6f, s * 0.2f, s * 0.5f), new Vector3(0, s * 0.85f, -s * 1.05f), Mats.Std(new Color(1, 0.5f, 0), 0.5f));
                break;
            case 4:
                Sph(body, "HeartL", s * 0.6f, new Vector3(-s * 0.45f, s * 0.3f, 0), m);
                Sph(body, "HeartR", s * 0.6f, new Vector3(s * 0.45f, s * 0.3f, 0), m);
                Box(body, "HeartTip", Vector3.One * s * 1.1f, new Vector3(0, -s * 0.25f, 0), m, new Vector3(0, 0, 45));
                break;
            default:
                Cyl(body, "CrownBand", s, s * 0.8f, Vector3.Zero, Mats.Std(def.Color, 0.25f, 0.95f), null, 10);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.Tau / 5;
                    Cyl(body, $"Point{i}", 0.0001f, s * 0.8f, new Vector3(Mathf.Cos(a) * s * 0.85f, s * 0.75f, Mathf.Sin(a) * s * 0.85f), Mats.Std(def.Color, 0.25f, 0.95f), null, 4, s * 0.3f);
                }
                Sph(body, "Gem", s * 0.25f, new Vector3(0, 0, s), Mats.Std(new Color(0.9f, 0.1f, 0.2f), 0.1f, 0.2f, 0.5f));
                break;
        }
        return root;
    }

    // ------------------------------------------------------------------ operators
    /// <summary>
    /// Humanoid made of pivots: Hips > Torso > Head / ArmL / ArmR ; Hips > LegL / LegR.
    /// Each limb pivot has a child mesh. Names are fixed so animation + dismemberment + hitboxes find them.
    /// Override with res://assets/models/operators/&lt;opId&gt;.glb containing nodes with the same names.
    /// </summary>
    public static Node3D BuildOperator(OperatorDef op, bool isBot = false, int variant = 0)
    {
        var root = new Node3D { Name = "Operator_" + op.Id };
        var custom = TryLoad($"operators/{op.Id}");
        if (custom != null) { root.AddChild(custom); return root; }

        var cloth = Mats.Std(op.Primary.Lerp(new Color(0.5f, 0.5f, 0.5f), variant * 0.06f), 0.85f);
        var vest = Mats.Std(op.Primary.Darkened(0.35f), 0.8f);
        var accent = Mats.Std(op.Accent, 0.6f, 0, 0.6f);
        var skinTone = new[] { new Color(0.86f, 0.68f, 0.55f), new Color(0.62f, 0.45f, 0.32f), new Color(0.4f, 0.27f, 0.18f), new Color(0.93f, 0.78f, 0.66f) };
        var skin = Mats.Std(skinTone[variant % skinTone.Length], 0.7f);
        var boots = Mats.Std(new Color(0.08f, 0.07f, 0.06f), 0.8f);
        var helmetMat = Mats.Std(op.Primary.Darkened(0.2f), 0.6f, 0.1f);
        var gloves = Mats.Std(new Color(0.1f, 0.1f, 0.1f), 0.8f);

        var hips = Pivot(root, "Hips", new Vector3(0, 0.95f, 0));
        Box(hips, "PelvisMesh", new Vector3(0.34f, 0.18f, 0.2f), new Vector3(0, 0.0f, 0), cloth);

        var torso = Pivot(hips, "Torso", new Vector3(0, 0.08f, 0));
        Box(torso, "TorsoMesh", new Vector3(0.4f, 0.5f, 0.22f), new Vector3(0, 0.25f, 0), cloth);
        Box(torso, "Vest", new Vector3(0.43f, 0.38f, 0.27f), new Vector3(0, 0.27f, 0), vest);
        Box(torso, "Pouches", new Vector3(0.3f, 0.1f, 0.06f), new Vector3(0, 0.15f, -0.16f), vest);
        Box(torso, "Patch", new Vector3(0.08f, 0.05f, 0.01f), new Vector3(0.12f, 0.38f, -0.14f), accent);
        Box(torso, "Backpack", new Vector3(0.3f, 0.3f, 0.1f), new Vector3(0, 0.28f, 0.17f), vest);

        var head = Pivot(torso, "Head", new Vector3(0, 0.52f, 0));
        Box(head, "Neck", new Vector3(0.1f, 0.1f, 0.1f), new Vector3(0, 0.03f, 0), skin);
        Sph(head, "HeadMesh", 0.115f, new Vector3(0, 0.15f, 0), skin, new Vector3(1, 1.1f, 1.05f));
        Sph(head, "Helmet", 0.13f, new Vector3(0, 0.2f, 0.01f), helmetMat, new Vector3(1.03f, 0.85f, 1.08f));
        Box(head, "Visor", new Vector3(0.2f, 0.05f, 0.03f), new Vector3(0, 0.16f, -0.11f), Mats.Std(new Color(0.05f, 0.05f, 0.06f), 0.1f, 0.6f));
        Box(head, "Mask", new Vector3(0.16f, 0.07f, 0.04f), new Vector3(0, 0.08f, -0.1f), Mats.Std(op.Primary.Darkened(0.5f), 0.9f));

        foreach (var side in new[] { -1, 1 })
        {
            string s = side < 0 ? "L" : "R";
            var arm = Pivot(torso, "Arm" + s, new Vector3(0.25f * side, 0.45f, 0));
            Capsule(arm, "UpperArm" + s, 0.065f, 0.32f, new Vector3(0, -0.14f, 0), cloth);
            Box(arm, "Shoulder" + s, new Vector3(0.14f, 0.08f, 0.14f), new Vector3(0, -0.01f, 0), vest);
            var fore = Pivot(arm, "Forearm" + s, new Vector3(0, -0.29f, 0));
            Capsule(fore, "ForearmMesh" + s, 0.055f, 0.28f, new Vector3(0, -0.12f, 0), cloth);
            Sph(fore, "Hand" + s, 0.05f, new Vector3(0, -0.28f, 0), gloves);

            var leg = Pivot(hips, "Leg" + s, new Vector3(0.11f * side, -0.06f, 0));
            Capsule(leg, "Thigh" + s, 0.085f, 0.45f, new Vector3(0, -0.21f, 0), cloth);
            Box(leg, "KneePad" + s, new Vector3(0.12f, 0.1f, 0.06f), new Vector3(0, -0.42f, -0.06f), vest);
            var shin = Pivot(leg, "Shin" + s, new Vector3(0, -0.43f, 0));
            Capsule(shin, "ShinMesh" + s, 0.07f, 0.42f, new Vector3(0, -0.2f, 0), cloth);
            Box(shin, "Foot" + s, new Vector3(0.12f, 0.08f, 0.24f), new Vector3(0, -0.42f, -0.05f), boots);
        }
        return root;
    }

    /// <summary>Hostage / civilian model (same rig names).</summary>
    public static Node3D BuildHostage()
    {
        var op = new OperatorDef { Id = "hostage", Primary = new Color(0.75f, 0.68f, 0.5f), Accent = new Color(1, 1, 1) };
        var n = BuildOperator(op, true, 3);
        if (n.FindChild("Helmet", true, false) is Node3D h) h.Visible = false;
        if (n.FindChild("Visor", true, false) is Node3D v) v.Visible = false;
        if (n.FindChild("Vest", true, false) is Node3D vv) vv.Visible = false;
        if (n.FindChild("Backpack", true, false) is Node3D bp) bp.Visible = false;
        if (n.FindChild("Mask", true, false) is MeshInstance3D mk) mk.MaterialOverride = Mats.Std(new Color(0.9f, 0.9f, 0.85f), 0.9f);
        return n;
    }

    // ------------------------------------------------------------------ gadgets
    public static Node3D BuildGadget(string id)
    {
        var custom = TryLoad($"gadgets/{id}");
        if (custom != null) return custom;
        var n = new Node3D { Name = "Gadget_" + id };
        var g = Catalog.Gadgets.TryGetValue(id, out var gd) ? gd : null;
        var col = Mats.Std(g?.Color ?? Colors.Gray, 0.6f, 0.2f);
        switch (id)
        {
            case "flash":
            case "flash_d":
                Cyl(n, "Can", 0.025f, 0.1f, Vector3.Zero, Mats.Std(new Color(0.3f, 0.32f, 0.3f), 0.5f, 0.5f));
                Cyl(n, "Band", 0.026f, 0.02f, new Vector3(0, 0.02f, 0), col);
                Box(n, "Spoon", new Vector3(0.012f, 0.06f, 0.006f), new Vector3(0.027f, 0.03f, 0), Mats.Metal);
                break;
            case "smoke":
                Cyl(n, "Can", 0.03f, 0.12f, Vector3.Zero, Mats.Std(new Color(0.35f, 0.4f, 0.3f), 0.6f, 0.3f));
                Cyl(n, "Band", 0.031f, 0.025f, new Vector3(0, 0.035f, 0), Mats.Std(new Color(0.9f, 0.9f, 0.9f), 0.6f));
                break;
            case "incendiary":
                Sph(n, "Ball", 0.04f, Vector3.Zero, Mats.Std(new Color(0.6f, 0.15f, 0.05f), 0.5f, 0.3f));
                Cyl(n, "Cap", 0.015f, 0.03f, new Vector3(0, 0.045f, 0), Mats.Metal);
                Sph(n, "Light", 0.008f, new Vector3(0, 0.03f, -0.035f), Mats.Std(new Color(1, 0.4f, 0), 0.5f, 0, 4f, false, true));
                break;
            case "breach":
                Box(n, "Plate", new Vector3(0.3f, 0.2f, 0.04f), Vector3.Zero, Mats.Std(new Color(0.25f, 0.25f, 0.22f), 0.6f));
                Box(n, "Charge", new Vector3(0.24f, 0.14f, 0.04f), new Vector3(0, 0, -0.03f), col);
                Sph(n, "Light", 0.012f, new Vector3(0.1f, 0.06f, -0.055f), Mats.Std(new Color(1, 0.1f, 0.05f), 0.5f, 0, 4f, false, true));
                break;
            case "claymore":
                Box(n, "Body", new Vector3(0.22f, 0.12f, 0.05f), new Vector3(0, 0.1f, 0), col, new Vector3(0, 0, 0));
                Cyl(n, "LegL", 0.004f, 0.08f, new Vector3(-0.08f, 0.03f, 0.01f), Mats.Metal, new Vector3(15, 0, 10));
                Cyl(n, "LegR", 0.004f, 0.08f, new Vector3(0.08f, 0.03f, 0.01f), Mats.Metal, new Vector3(15, 0, -10));
                Sph(n, "Light", 0.008f, new Vector3(0, 0.17f, -0.02f), Mats.Std(new Color(1, 0.1f, 0.05f), 0.5f, 0, 4f, false, true));
                break;
            case "barbwire":
                for (int i = 0; i < 6; i++)
                {
                    var t = new MeshInstance3D { Name = $"Coil{i}", Mesh = new TorusMesh { InnerRadius = 0.3f, OuterRadius = 0.33f, Rings = 12, RingSegments = 4 }, MaterialOverride = Mats.Std(new Color(0.5f, 0.5f, 0.48f), 0.4f, 0.8f), Position = new Vector3(-0.75f + i * 0.3f, 0.3f, 0), RotationDegrees = new Vector3(0, 0, 90 + (i % 2) * 15) };
                    n.AddChild(t);
                }
                break;
            case "tripwire":
                Box(n, "Anchor", new Vector3(0.06f, 0.08f, 0.04f), new Vector3(0, 0.04f, 0), col);
                Sph(n, "Light", 0.008f, new Vector3(0, 0.09f, 0), Mats.Std(new Color(1, 0.1f, 0.05f), 0.5f, 0, 4f, false, true));
                break;
            case "bomb":
                Box(n, "Case", new Vector3(0.3f, 0.12f, 0.2f), new Vector3(0, 0.06f, 0), Mats.Std(new Color(0.2f, 0.22f, 0.18f), 0.7f));
                Box(n, "Screen", new Vector3(0.1f, 0.005f, 0.06f), new Vector3(0.05f, 0.123f, 0), Mats.Std(new Color(0.2f, 1f, 0.3f), 0.3f, 0, 2f));
                Cyl(n, "Antenna", 0.004f, 0.18f, new Vector3(-0.1f, 0.2f, 0.06f), Mats.Metal);
                Sph(n, "Light", 0.012f, new Vector3(-0.1f, 0.29f, 0.06f), Mats.Std(new Color(1, 0.1f, 0.05f), 0.5f, 0, 5f, false, true));
                break;
            default:
                Box(n, "Box", Vector3.One * 0.1f, Vector3.Zero, col);
                break;
        }
        return n;
    }
}

/// <summary>Tiny two-bone IK for the procedural operator rig (bones point down -Y).</summary>
public static class RigIK
{
    public const float UpperLen = 0.29f, ForeLen = 0.30f;

    public static void SolveArm(Node3D arm, Node3D fore, Vector3 target, Vector3 pole, Vector3 rightRef)
    {
        if (arm == null || fore == null) return;
        var s = arm.GlobalPosition;
        var toT = target - s;
        float len = toT.Length();
        if (len < 0.001f) return;
        var dir = toT / len;
        float d = Mathf.Clamp(len, 0.08f, UpperLen + ForeLen - 0.005f);
        float cosA = (UpperLen * UpperLen + d * d - ForeLen * ForeLen) / (2 * UpperLen * d);
        float angA = Mathf.Acos(Mathf.Clamp(cosA, -1f, 1f));
        var bend = pole - dir * pole.Dot(dir);
        if (bend.LengthSquared() < 1e-5f) bend = Vector3.Down - dir * Vector3.Down.Dot(dir);
        bend = bend.Normalized();
        var elbowDir = dir * Mathf.Cos(angA) + bend * Mathf.Sin(angA);
        var elbow = s + elbowDir * UpperLen;
        Point(arm, elbowDir, rightRef);
        Point(fore, (s + dir * d - elbow).Normalized(), rightRef);
    }

    static void Point(Node3D bone, Vector3 dir, Vector3 rightRef)
    {
        var y = -dir;
        var x = rightRef - y * rightRef.Dot(y);
        if (x.LengthSquared() < 1e-5f) x = y.Cross(Vector3.Forward);
        x = x.Normalized();
        var z = x.Cross(y).Normalized();
        bone.GlobalBasis = new Basis(x, y, z);
    }

    /// <summary>Right (or left) hand only, on the weapon origin (knife grip).</summary>
    public static void HoldOneHand(Node3D arm, Node3D fore, WeaponModel w, Node3D body, bool right)
    {
        if (w == null || !GodotObject.IsInstanceValid(w) || !w.IsInsideTree()) return;
        var b = body.GlobalBasis;
        var r = b.X.Normalized();
        SolveArm(arm, fore, w.GlobalPosition, -b.Y * 0.7f + r * (right ? 0.8f : -0.8f) + b.Z * 0.3f, r);
    }

    /// <summary>Put both hands on a held weapon: right on the grip, left on the LeftHand socket.</summary>
    public static void HoldWeapon(Node3D armL, Node3D foreL, Node3D armR, Node3D foreR, WeaponModel w, Node3D body)
    {
        if (w == null || !GodotObject.IsInstanceValid(w) || !w.IsInsideTree()) return;
        var b = body.GlobalBasis;
        var right = b.X.Normalized();
        var grip = w.GlobalTransform * new Vector3(0, -0.06f, 0.06f);
        SolveArm(armR, foreR, grip, -b.Y * 0.6f + right * 0.8f + b.Z * 0.2f, right);
        var lh = w.LeftHand != null && GodotObject.IsInstanceValid(w.LeftHand) ? w.LeftHand.GlobalPosition : w.GlobalTransform * new Vector3(0, -0.04f, -0.22f);
        SolveArm(armL, foreL, lh, -b.Y * 0.7f - right * 0.8f, right);
    }
}
