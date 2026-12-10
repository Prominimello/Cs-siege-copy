using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>Particles, decals, debris and gore. Everything spawned here is capped and auto-cleaned so it never tanks FPS.</summary>
public static class Fx
{
    public static Node3D Root;               // set by the match
    static readonly Queue<Node3D> _decals = new();
    static readonly Queue<Node3D> _debris = new();
    const int MaxDecals = 160, MaxDebris = 70;
    static readonly RandomNumberGenerator Rng = new();
    static StandardMaterial3D _bulletHole, _bloodDecalMat;
    static Texture2D _holeTex, _bloodTex, _scorchTex;

    public static bool Gore => Profile.D.Settings.Gore;

    public static void Reset(Node3D root)
    {
        Root = root;
        _decals.Clear();
        _debris.Clear();
    }

    // ------------------------------------------------------------ procedural textures
    static Texture2D RadialTex(Color inner, Color outer, int size, float hardness, bool splatter)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var rng = new RandomNumberGenerator { Seed = (ulong)size * 7 + (ulong)(splatter ? 3 : 1) };
        float[] blobs = new float[24];
        for (int i = 0; i < blobs.Length; i++) blobs[i] = rng.Randf();
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float edge = 1f;
                if (splatter)
                {
                    int bi = (int)((ang + Mathf.Pi) / Mathf.Tau * 12) % 12;
                    edge = 0.55f + 0.45f * blobs[bi];
                }
                float a = Mathf.Clamp((edge - d) / (1 - hardness) , 0, 1);
                var c = inner.Lerp(outer, Mathf.Clamp(d / edge, 0, 1));
                c.A *= a;
                img.SetPixel(x, y, c);
            }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static Texture2D HoleTex => _holeTex ??= RadialTex(new Color(0.02f, 0.02f, 0.02f, 1), new Color(0.15f, 0.13f, 0.12f, 0.6f), 32, 0.6f, false);
    static Texture2D BloodTex => _bloodTex ??= RadialTex(new Color(0.35f, 0.0f, 0.0f, 0.95f), new Color(0.22f, 0.0f, 0.0f, 0.8f), 64, 0.85f, true);
    static Texture2D ScorchTex => _scorchTex ??= RadialTex(new Color(0.02f, 0.02f, 0.02f, 0.9f), new Color(0.1f, 0.08f, 0.06f, 0.0f), 64, 0.2f, true);

    // ------------------------------------------------------------ decals
    public static Decal SpawnDecal(Texture2D tex, Vector3 pos, Vector3 normal, float size, Node3D parent = null, float depth = 0.25f, float life = 0)
    {
        if (Root == null || !GodotObject.IsInstanceValid(Root)) return null;
        var d = new Decal { TextureAlbedo = tex, Size = new Vector3(size, depth, size), CullMask = Layers.VisWorld | Layers.VisOwnBody };
        d.UpperFade = 0.1f; d.LowerFade = 0.1f;
        (parent ?? Root).AddChild(d);
        d.GlobalPosition = pos;
        // decal projects along its local -Y, so align +Y with the surface normal
        var n = normal.Normalized();
        var up = Mathf.Abs(n.Dot(Vector3.Up)) > 0.95f ? Vector3.Forward : Vector3.Up;
        var x = up.Cross(n).Normalized();
        var z = x.Cross(n);
        d.GlobalBasis = new Basis(x, n, z).Rotated(n, Rng.Randf() * Mathf.Tau);
        _decals.Enqueue(d);
        while (_decals.Count > MaxDecals)
        {
            var old = _decals.Dequeue();
            if (GodotObject.IsInstanceValid(old)) old.QueueFree();
        }
        if (life > 0) Root.GetTree().CreateTimer(life).Timeout += () => { if (GodotObject.IsInstanceValid(d)) d.QueueFree(); };
        return d;
    }

    public static void BulletHole(Vector3 pos, Vector3 normal, Node3D attachTo = null) =>
        SpawnDecal(HoleTex, pos, normal, 0.06f + Rng.Randf() * 0.02f, attachTo, 0.12f);

    public static void BloodSplat(Vector3 pos, Vector3 normal, float size = 0.6f, Node3D attachTo = null)
    {
        if (!Gore) size *= 0.5f;
        SpawnDecal(BloodTex, pos, normal, size * (0.7f + Rng.Randf() * 0.6f), attachTo, 0.4f);
    }

    public static void Scorch(Vector3 pos, Vector3 normal, float size = 2f) => SpawnDecal(ScorchTex, pos, normal, size, null, 1f);

    // ------------------------------------------------------------ particles
    static CpuParticles3D Burst(Vector3 pos, Vector3 dir, Color color, int amount, float speed, float life, float size, float spread = 35, float gravity = -9.8f, bool emissive = false)
    {
        if (Root == null || !GodotObject.IsInstanceValid(Root)) return null;
        var p = new CpuParticles3D
        {
            Emitting = false, OneShot = true, Amount = Mathf.Max(1, amount), Lifetime = life, Explosiveness = 0.95f,
            Direction = Vector3.Forward, Spread = spread, InitialVelocityMin = speed * 0.4f, InitialVelocityMax = speed,
            Gravity = new Vector3(0, gravity, 0), ScaleAmountMin = size * 0.5f, ScaleAmountMax = size, LocalCoords = false,
        };
        var mesh = new QuadMesh { Size = Vector2.One * 0.1f };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = color, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = emissive ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true
        };
        mesh.Material = mat;
        p.Mesh = mesh;
        var grad = new Gradient();
        grad.SetColor(0, color); grad.SetColor(1, new Color(color, 0));
        p.ColorRamp = grad;
        Root.AddChild(p);
        p.GlobalPosition = pos;
        if (dir.LengthSquared() > 0.001f) p.LookAt(pos + dir, Mathf.Abs(dir.Normalized().Y) > 0.98f ? Vector3.Right : Vector3.Up);
        p.Emitting = true;
        Root.GetTree().CreateTimer(life + 0.5f).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.QueueFree(); };
        return p;
    }

    public static void Impact(Vector3 pos, Vector3 normal, string surface)
    {
        var col = surface switch { "wood" => new Color(0.55f, 0.4f, 0.25f), "metal" => new Color(1f, 0.85f, 0.5f), _ => new Color(0.6f, 0.58f, 0.55f) };
        Burst(pos, normal, col, 8, 3.5f, 0.5f, 0.35f, 30, -9.8f, surface == "metal");
        Burst(pos, normal, new Color(0.7f, 0.68f, 0.65f, 0.4f), 3, 0.6f, 0.9f, 1.4f, 20, 0.3f);
    }

    public static void Blood(Vector3 pos, Vector3 dir, float amount = 1f)
    {
        int n = (int)((Gore ? 18 : 6) * amount);
        Burst(pos, dir, new Color(0.5f, 0.02f, 0.02f, 0.95f), n, 3.2f * Mathf.Sqrt(amount), 0.7f, 0.45f, 28, -12f);
        Burst(pos, dir, new Color(0.4f, 0.0f, 0.0f, 0.45f), Mathf.Max(2, n / 4), 0.8f, 0.6f, 1.6f, 50, -2f);
    }

    public static void MuzzleFlash(Node3D muzzle, bool big)
    {
        if (muzzle == null || !GodotObject.IsInstanceValid(muzzle)) return;
        var flash = new Node3D();
        muzzle.AddChild(flash);
        var mat = Mats.Std(new Color(1f, 0.75f, 0.35f), 1, 0, 6f, true, true);
        float s = big ? 0.14f : 0.08f;
        for (int i = 0; i < 3; i++)
        {
            var q = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(s, s * 2.2f) }, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            q.Position = new Vector3(0, 0, -s);
            q.RotationDegrees = new Vector3(90, i * 60 + Rng.Randf() * 30, 0);
            flash.AddChild(q);
        }
        var light = new OmniLight3D { LightColor = new Color(1, 0.7f, 0.35f), LightEnergy = big ? 3f : 1.6f, OmniRange = 4f, ShadowEnabled = false };
        flash.AddChild(light);
        flash.GetTree().CreateTimer(0.045f).Timeout += () => { if (GodotObject.IsInstanceValid(flash)) flash.QueueFree(); };
    }

    public static void Tracer(Vector3 from, Vector3 to)
    {
        if (Root == null || !GodotObject.IsInstanceValid(Root)) return;
        var len = from.DistanceTo(to);
        if (len < 2f) return;
        var mi = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.012f, Mathf.Min(len, 6f)) },
            MaterialOverride = Mats.Std(new Color(1f, 0.85f, 0.5f, 0.75f), 1, 0, 4f, true, true),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        Root.AddChild(mi);
        mi.GlobalPosition = from;
        mi.LookAt(to, Mathf.Abs((to - from).Normalized().Y) > 0.98f ? Vector3.Right : Vector3.Up);
        var tw = mi.CreateTween();
        tw.TweenProperty(mi, "global_position", to, Mathf.Clamp(len / 400f, 0.02f, 0.2f));
        tw.TweenCallback(Callable.From(mi.QueueFree));
    }

    public static void ShellEject(Node3D eject, bool shotgun)
    {
        if (eject == null || Root == null || !GodotObject.IsInstanceValid(eject)) return;
        var rb = new RigidBody3D { CollisionLayer = Layers.Debris, CollisionMask = Layers.World, Mass = 0.01f };
        var mesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = shotgun ? 0.01f : 0.005f, BottomRadius = shotgun ? 0.01f : 0.005f, Height = shotgun ? 0.06f : 0.025f, RadialSegments = 6 },
            MaterialOverride = shotgun ? Mats.Std(new Color(0.7f, 0.1f, 0.1f), 0.5f) : Mats.Std(new Color(0.8f, 0.6f, 0.2f), 0.3f, 0.9f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        rb.AddChild(mesh);
        rb.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.01f, 0.03f, 0.01f) } });
        Root.AddChild(rb);
        rb.GlobalTransform = eject.GlobalTransform;
        rb.LinearVelocity = eject.GlobalBasis.X * (1.5f + Rng.Randf()) + Vector3.Up * 1.5f;
        rb.AngularVelocity = new Vector3(Rng.Randf() * 20, Rng.Randf() * 20, 0);
        rb.GetTree().CreateTimer(1.5f).Timeout += () => { if (GodotObject.IsInstanceValid(rb)) rb.QueueFree(); };
    }

    // ------------------------------------------------------------ debris
    public static RigidBody3D Debris(Vector3 pos, Vector3 size, Material mat, Vector3 impulse, float life = 4f)
    {
        if (Root == null || !GodotObject.IsInstanceValid(Root)) return null;
        var rb = new RigidBody3D { CollisionLayer = Layers.Debris, CollisionMask = Layers.World, Mass = Mathf.Max(0.05f, size.X * size.Y * size.Z * 400) };
        var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat };
        rb.AddChild(mi);
        rb.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        Root.AddChild(rb);
        rb.GlobalPosition = pos;
        rb.ApplyImpulse(impulse * rb.Mass);
        rb.AngularVelocity = new Vector3(Rng.RandfRange(-8, 8), Rng.RandfRange(-8, 8), Rng.RandfRange(-8, 8));
        Track(rb, life);
        return rb;
    }

    /// <summary>Registers a node for capped, timed cleanup (shrinks away instead of popping).</summary>
    public static void Track(Node3D n, float life)
    {
        _debris.Enqueue(n);
        while (_debris.Count > MaxDebris)
        {
            var old = _debris.Dequeue();
            if (GodotObject.IsInstanceValid(old)) old.QueueFree();
        }
        n.GetTree().CreateTimer(life).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(n)) return;
            var tw = n.CreateTween();
            tw.TweenProperty(n, "scale", Vector3.One * 0.01f, 0.6f);
            tw.TweenCallback(Callable.From(n.QueueFree));
        };
    }

    public static void Explosion(Vector3 pos, float radius)
    {
        if (Root == null) return;
        Burst(pos, Vector3.Up, new Color(1f, 0.6f, 0.2f), 30, 9f, 0.45f, 2.2f, 180, 0, true);
        Burst(pos, Vector3.Up, new Color(0.25f, 0.23f, 0.22f, 0.7f), 16, 2.5f, 2.5f, 6f, 180, 0.6f);
        Burst(pos, Vector3.Up, new Color(1f, 0.8f, 0.3f), 20, 14f, 0.8f, 0.25f, 180, -9.8f, true);
        var light = new OmniLight3D { LightColor = new Color(1f, 0.6f, 0.3f), LightEnergy = 12f, OmniRange = radius * 3f };
        Root.AddChild(light);
        light.GlobalPosition = pos;
        var tw = light.CreateTween();
        tw.TweenProperty(light, "light_energy", 0f, 0.4f);
        tw.TweenCallback(Callable.From(light.QueueFree));
        SoundBank.Play3D("explosion", pos, 6, Rng.RandfRange(0.9f, 1.05f), 150);
        if (Root.GetViewport().GetCamera3D() is Camera3D cam) CameraShake.Add(Mathf.Clamp(1.5f - cam.GlobalPosition.DistanceTo(pos) / 20f, 0, 1.2f));
    }

    public static void SmokePuff(Vector3 pos, float radius, float duration)
    {
        var p = new CpuParticles3D
        {
            Amount = Boot.IsMobile ? 24 : 48, Lifetime = 4f, Preprocess = 0f, Explosiveness = 0.0f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = radius * 0.6f,
            Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.1f, InitialVelocityMax = 0.4f, Gravity = new Vector3(0, 0.05f, 0),
            ScaleAmountMin = 6f, ScaleAmountMax = 10f, LocalCoords = false
        };
        var mesh = new QuadMesh { Size = Vector2.One * 0.6f };
        mesh.Material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.78f, 0.78f, 0.78f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true, AlbedoTexture = RadialTex(Colors.White, new Color(1, 1, 1, 0), 32, 0.0f, false)
        };
        p.Mesh = mesh;
        var grad = new Gradient();
        grad.SetColor(0, new Color(1, 1, 1, 0)); grad.SetColor(1, new Color(1, 1, 1, 0));
        grad.AddPoint(0.15f, new Color(1, 1, 1, 0.9f)); grad.AddPoint(0.8f, new Color(1, 1, 1, 0.8f));
        p.ColorRamp = grad;
        Root.AddChild(p);
        p.GlobalPosition = pos;
        p.Emitting = true;
        Root.GetTree().CreateTimer(duration).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.Emitting = false; };
        Root.GetTree().CreateTimer(duration + 4.5f).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.QueueFree(); };
    }

    public static CpuParticles3D Fire(Vector3 pos, float radius, float duration)
    {
        var p = new CpuParticles3D
        {
            Amount = Boot.IsMobile ? 30 : 70, Lifetime = 0.9f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(radius * 0.8f, 0.05f, radius * 0.8f),
            Direction = Vector3.Up, Spread = 15, InitialVelocityMin = 0.8f, InitialVelocityMax = 2.2f, Gravity = new Vector3(0, 1.5f, 0),
            ScaleAmountMin = 1.5f, ScaleAmountMax = 3.5f, LocalCoords = false
        };
        var mesh = new QuadMesh { Size = Vector2.One * 0.35f };
        mesh.Material = new StandardMaterial3D
        {
            AlbedoColor = Colors.White, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoTexture = RadialTex(Colors.White, new Color(1, 1, 1, 0), 32, 0.0f, false)
        };
        p.Mesh = mesh;
        var grad = new Gradient();
        grad.SetColor(0, new Color(1f, 0.9f, 0.4f, 1f)); grad.SetColor(1, new Color(0.3f, 0.05f, 0f, 0f));
        grad.AddPoint(0.4f, new Color(1f, 0.4f, 0.05f, 0.8f));
        p.ColorRamp = grad;
        Root.AddChild(p);
        p.GlobalPosition = pos;
        p.Emitting = true;
        var light = new OmniLight3D { LightColor = new Color(1f, 0.5f, 0.15f), LightEnergy = 3f, OmniRange = radius * 3 };
        p.AddChild(light);
        light.Position = new Vector3(0, 0.6f, 0);
        var snd = SoundBank.Play3D("fire_loop", pos, -2, 1, 30, p);
        Root.GetTree().CreateTimer(duration).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(p)) return;
            p.Emitting = false;
            snd?.Stop();
            light.QueueFree();
        };
        Root.GetTree().CreateTimer(duration + 1.2f).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.QueueFree(); };
        return p;
    }
}

/// <summary>Simple global trauma based camera shake.</summary>
public static class CameraShake
{
    public static float Trauma;
    public static void Add(float t) => Trauma = Mathf.Clamp(Trauma + t, 0, 1.5f);
    public static Vector3 Sample(float time, float delta)
    {
        Trauma = Mathf.Max(0, Trauma - delta * 1.4f);
        float s = Trauma * Trauma;
        return new Vector3(Mathf.Sin(time * 37) * s * 2.5f, Mathf.Sin(time * 41 + 1) * s * 2.5f, Mathf.Sin(time * 29 + 2) * s * 1.5f);
    }
}
