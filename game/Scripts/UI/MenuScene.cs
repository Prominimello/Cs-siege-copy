using Godot;

namespace BreachProtocol;

/// <summary>
/// Live 3D backdrop behind the main menu: your equipped attacker and defender with their guns on a dark
/// stage, coloured key lights, drifting dust and a slow camera drift. Purely visual (ignores input).
/// Swap the operators' look by dropping models in res://assets/models/operators/ (see README).
/// </summary>
public partial class MenuScene : SubViewportContainer
{
    SubViewport _vp;
    Camera3D _cam;
    Node3D _stage;
    float _t;
    public float Focus;          // 0 = centred, -1 = attacker, +1 = defender
    float _focus;

    public override void _Ready()
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        _vp = new SubViewport { OwnWorld3D = true, Msaa3D = Boot.IsMobile ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X, HandleInputLocally = false };
        // render at reduced resolution on phones; it's a backdrop
        if (Boot.IsMobile) StretchShrink = 2;
        AddChild(_vp);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("07090d"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.35f, 0.4f, 0.5f), AmbientLightEnergy = 0.35f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4,
            GlowEnabled = true, GlowIntensity = 0.8f, GlowBloom = 0.12f, GlowHdrThreshold = 0.9f,
            FogEnabled = true, FogLightColor = new Color("141a24"), FogDensity = 0.06f,
            AdjustmentEnabled = true, AdjustmentContrast = 1.12f, AdjustmentSaturation = 1.1f,
        };
        _vp.AddChild(new WorldEnvironment { Environment = env });

        _stage = new Node3D();
        _vp.AddChild(_stage);
        // floor: dark polished concrete with a hex grid ring
        _stage.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(30, 30) }, MaterialOverride = Mats.Std(new Color("0d1016"), 0.35f, 0.2f) });
        for (int i = 0; i < 2; i++)
        {
            var ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.98f, OuterRadius = 1.02f, Rings = 48, RingSegments = 4 }, MaterialOverride = Mats.Std(i == 0 ? Ui.AttackCol : Ui.DefenseCol, 0.3f, 0, 2.2f), Position = new Vector3(i == 0 ? -1.15f : 1.15f, 0.005f, 0), Scale = new Vector3(1, 0.02f, 1) };
            _stage.AddChild(ring);
        }
        // back wall panels
        for (int i = -6; i <= 6; i++)
        {
            float h = 3 + Mathf.Abs(i % 3) * 0.8f;
            _stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.1f, h, 0.2f) }, MaterialOverride = Mats.Std(new Color("12161e"), 0.6f, 0.3f), Position = new Vector3(i * 1.2f, h / 2, -4.5f - Mathf.Abs(i) * 0.15f) });
            if (i % 2 == 0)
                _stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, h * 0.8f, 0.02f) }, MaterialOverride = Mats.Std(i < 0 ? Ui.AttackCol : Ui.DefenseCol, 0.3f, 0, 3f), Position = new Vector3(i * 1.2f + 0.5f, h * 0.45f, -4.38f - Mathf.Abs(i) * 0.15f) });
        }

        AddOperator(Side.Attack, new Vector3(-1.15f, 0, 0), 205);
        AddOperator(Side.Defense, new Vector3(1.15f, 0, 0), 155);

        // lights: warm key on the attacker, cool key on the defender, white rim from behind
        _vp.AddChild(new SpotLight3D { LightColor = Ui.AttackCol.Lightened(0.3f), LightEnergy = 9, SpotRange = 9, SpotAngle = 28, Position = new Vector3(-3.2f, 4.5f, 3), ShadowEnabled = !Boot.IsMobile, RotationDegrees = new Vector3(-48, -32, 0) });
        _vp.AddChild(new SpotLight3D { LightColor = Ui.DefenseCol.Lightened(0.3f), LightEnergy = 9, SpotRange = 9, SpotAngle = 28, Position = new Vector3(3.2f, 4.5f, 3), ShadowEnabled = !Boot.IsMobile, RotationDegrees = new Vector3(-48, 32, 0) });
        _vp.AddChild(new OmniLight3D { LightColor = new Color(0.85f, 0.9f, 1f), LightEnergy = 3, OmniRange = 6, Position = new Vector3(0, 3, -2.5f) });
        _vp.AddChild(new OmniLight3D { LightColor = new Color(0.9f, 0.9f, 1f), LightEnergy = 0.6f, OmniRange = 8, Position = new Vector3(0, 1.5f, 4) });

        // dust motes
        var dust = new CpuParticles3D
        {
            Amount = Boot.IsMobile ? 60 : 160, Lifetime = 8, Preprocess = 8, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(5, 2, 3),
            Direction = new Vector3(0.2f, 1, 0), Spread = 40, Gravity = new Vector3(0, -0.02f, 0), InitialVelocityMin = 0.03f, InitialVelocityMax = 0.12f,
            ScaleAmountMin = 0.5f, ScaleAmountMax = 1.4f, Position = new Vector3(0, 2, 0),
            Mesh = new QuadMesh { Size = new Vector2(0.025f, 0.025f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, AlbedoColor = new Color(1, 0.9f, 0.75f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } },
        };
        _vp.AddChild(dust);

        _cam = new Camera3D { Fov = 38, Near = 0.05f, Position = new Vector3(0, 1.45f, 5.6f) };
        _vp.AddChild(_cam);
    }

    void AddOperator(Side side, Vector3 pos, float yawDeg)
    {
        var opId = side == Side.Attack ? Profile.D.EquippedAttacker : Profile.D.EquippedDefender;
        var op = Catalog.Op(opId);
        var lo = Profile.Loadout(op.Id);
        string gun = op.Primaries != null && op.Primaries.Length > 0 ? op.Primaries[Mathf.Clamp(lo.Primary, 0, op.Primaries.Length - 1)] : null;
        var root = new Node3D { Position = pos, RotationDegrees = new Vector3(0, yawDeg, 0) };
        _stage.AddChild(root);
        var body = ModelFactory.BuildOperator(op);
        root.AddChild(body);
        if (gun != null && body.FindChild("Torso", true, false) is Node3D torso)
        {
            var pivot = new Node3D { Position = new Vector3(0.12f, 0.3f, -0.28f), RotationDegrees = new Vector3(-38, 12, 0) };
            torso.AddChild(pivot);
            var w = ModelFactory.BuildWeapon(gun, Profile.Config(gun), Profile.SkinFor(gun), true);
            if (w.Flashlight != null) w.Flashlight.Visible = false;
            pivot.AddChild(w);
            RigIK.HoldWeapon(body.FindChild("ArmL", true, false) as Node3D, body.FindChild("ForearmL", true, false) as Node3D,
                body.FindChild("ArmR", true, false) as Node3D, body.FindChild("ForearmR", true, false) as Node3D, w, body);
        }
        // relaxed stance: weight on one leg
        if (body.FindChild("LegL", true, false) is Node3D ll) ll.RotationDegrees = new Vector3(8, 0, 3);
        if (body.FindChild("ShinL", true, false) is Node3D sl) sl.RotationDegrees = new Vector3(-14, 0, 0);
        if (body.FindChild("LegR", true, false) is Node3D lr) lr.RotationDegrees = new Vector3(-4, 0, -2);
        if (body.FindChild("Head", true, false) is Node3D hd) hd.RotationDegrees = new Vector3(-4, side == Side.Attack ? -12 : 12, 0);
    }

    public override void _Process(double delta)
    {
        if (_cam == null) return;
        float dt = (float)delta;
        _t += dt;
        _focus = Mathf.Lerp(_focus, Focus, Mathf.Min(1, dt * 2.5f));
        // slow cinematic drift + breathing
        _cam.Position = new Vector3(_focus * 0.7f + Mathf.Sin(_t * 0.13f) * 0.35f, 1.5f + Mathf.Sin(_t * 0.21f) * 0.06f, 6.2f - Mathf.Abs(_focus) * 0.4f);
        _cam.LookAt(new Vector3(_focus * 0.8f, 0.95f, 0), Vector3.Up);
        _stage.Position = new Vector3(0, Mathf.Sin(_t * 0.9f) * 0.002f, 0);
    }
}
