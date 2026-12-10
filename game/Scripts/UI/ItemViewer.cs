using Godot;

namespace BreachProtocol;

/// <summary>Self-contained 3D preview (own world, lights, camera). Drag to rotate, wheel / pinch to zoom.</summary>
public partial class ItemViewer : SubViewportContainer
{
    SubViewport _vp;
    Node3D _pivot, _content;
    Camera3D _cam;
    float _yaw = -0.6f, _pitch = 0.15f, _dist = 1.2f, _targetDist = 1.2f;
    bool _dragging;
    public bool AutoRotate = true;
    float _idle;
    Vector3 _focus;

    public override void _Ready()
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Stop;
        _vp = new SubViewport { OwnWorld3D = true, TransparentBg = false, Msaa3D = Viewport.Msaa.Msaa4X, HandleInputLocally = false };
        AddChild(_vp);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("10141a"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.55f, 0.6f, 0.7f), AmbientLightEnergy = 0.6f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, GlowEnabled = true, GlowIntensity = 0.4f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Bg
        };
        var sky = new ProceduralSkyMaterial { SkyTopColor = new Color("1a2230"), SkyHorizonColor = new Color("3a4658"), GroundBottomColor = new Color("0a0c10"), GroundHorizonColor = new Color("2a3240") };
        env.Sky = new Sky { SkyMaterial = sky };
        env.ReflectedLightSource = Godot.Environment.ReflectionSource.Sky;
        _vp.AddChild(new WorldEnvironment { Environment = env });
        var key = new DirectionalLight3D { LightEnergy = 1.6f, RotationDegrees = new Vector3(-40, -35, 0), ShadowEnabled = true };
        var rim = new DirectionalLight3D { LightEnergy = 1.0f, LightColor = new Color(0.6f, 0.75f, 1f), RotationDegrees = new Vector3(-20, 150, 0) };
        var fill = new OmniLight3D { LightEnergy = 0.5f, OmniRange = 8, Position = new Vector3(-1.5f, 2.5f, 2.5f) };
        _vp.AddChild(key); _vp.AddChild(rim); _vp.AddChild(fill);
        // floor disc
        var floor = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 0.02f, RadialSegments = 48 }, MaterialOverride = Mats.Std(new Color("161b22"), 0.9f, 0f), Position = new Vector3(0, -0.01f, 0) };
        _vp.AddChild(floor);
        _pivot = new Node3D();
        _vp.AddChild(_pivot);
        _cam = new Camera3D { Fov = 35, Near = 0.01f };
        _vp.AddChild(_cam);
    }

    public void Clear()
    {
        if (_content != null && IsInstanceValid(_content)) _content.QueueFree();
        _content = null;
    }

    void Set(Node3D n, Vector3 focus, float dist)
    {
        Clear();
        _content = n;
        _pivot.AddChild(n);
        _focus = focus;
        _dist = _targetDist = dist;
    }

    public void ShowWeapon(string weaponId, WeaponConfig cfg, InvItem skin)
    {
        var def = Catalog.Weapon(weaponId);
        var w = ModelFactory.BuildWeapon(weaponId, cfg, skin, true);
        if (w.Flashlight != null) w.Flashlight.Visible = false;
        var holder = new Node3D();
        holder.AddChild(w);
        bool knife = def.Slot == Slot.Melee;
        // lift onto the stand, centre the model
        w.Position = new Vector3(0, 0.25f, knife ? 0.05f : (def.Slot == Slot.Secondary ? 0.08f : 0.15f));
        holder.RotationDegrees = new Vector3(0, 90, 0);
        float dist = knife ? 0.55f : def.Slot == Slot.Secondary ? 0.6f : 1.05f;
        Set(holder, new Vector3(0, 0.26f, 0), dist);
    }

    public void ShowItem(InvItem it)
    {
        if (it.ItemId.StartsWith("knife:"))
        {
            ShowWeapon(it.ItemId.Split(':')[1], null, it);
            return;
        }
        var s = Catalog.Skins[it.ItemId];
        ShowWeapon(s.WeaponId, null, it);
    }

    public void ShowOperator(OperatorDef op, string weaponId, WeaponConfig cfg, InvItem skin)
    {
        var root = new Node3D();
        var body = ModelFactory.BuildOperator(op);
        root.AddChild(body);
        // idle "ready" pose
        if (body.FindChild("ArmR", true, false) is Node3D ar) ar.RotationDegrees = new Vector3(-60, 0, 18);
        if (body.FindChild("ArmL", true, false) is Node3D al) al.RotationDegrees = new Vector3(-70, 0, -38);
        if (body.FindChild("ForearmR", true, false) is Node3D fr) fr.RotationDegrees = new Vector3(-45, 0, 0);
        if (body.FindChild("ForearmL", true, false) is Node3D fl) fl.RotationDegrees = new Vector3(-12, 0, 0);
        WeaponModel held = null;
        if (weaponId != null && body.FindChild("Torso", true, false) is Node3D torso)
        {
            var pivot = new Node3D { Position = new Vector3(0.12f, 0.36f, -0.3f), RotationDegrees = new Vector3(-20, 0, 0) };
            torso.AddChild(pivot);
            var w = ModelFactory.BuildWeapon(weaponId, cfg, skin, true);
            if (w.Flashlight != null) w.Flashlight.Visible = false;
            pivot.AddChild(w);
            held = w;
        }
        root.RotationDegrees = new Vector3(0, 200, 0);
        Set(root, new Vector3(0, 1.0f, 0), 3.6f);
        if (held != null && held.IsInsideTree())
            RigIK.HoldWeapon(body.FindChild("ArmL", true, false) as Node3D, body.FindChild("ForearmL", true, false) as Node3D,
                body.FindChild("ArmR", true, false) as Node3D, body.FindChild("ForearmR", true, false) as Node3D, held, body);
        _yaw = 0; _pitch = 0.05f;
    }

    public void ShowCharm(string id)
    {
        var c = ModelFactory.BuildCharm(id, false);
        c.Position = new Vector3(0, 0.12f, 0);
        c.Scale = Vector3.One * 4;
        Set(c, new Vector3(0, 0.12f, 0), 0.6f);
    }

    public void ShowCase(CaseDef c)
    {
        var n = new Node3D();
        var mat = Mats.Std(c.Color, 0.45f, 0.4f);
        ModelFactory.Box(n, "Case", new Vector3(0.7f, 0.32f, 0.45f), new Vector3(0, 0.17f, 0), mat);
        ModelFactory.Box(n, "Lid", new Vector3(0.72f, 0.06f, 0.47f), new Vector3(0, 0.35f, 0), Mats.Std(c.Color.Lightened(0.15f), 0.4f, 0.5f));
        ModelFactory.Box(n, "Handle", new Vector3(0.2f, 0.04f, 0.04f), new Vector3(0, 0.4f, 0), Mats.Metal);
        ModelFactory.Box(n, "Latch", new Vector3(0.08f, 0.08f, 0.02f), new Vector3(0, 0.3f, 0.235f), Mats.Std(Ui.Accent, 0.3f, 0.8f));
        var label = new Label3D { Text = c.Name.ToUpper(), FontSize = 48, PixelSize = 0.0025f, Position = new Vector3(0, 0.2f, 0.228f), Modulate = Colors.White, OutlineSize = 6 };
        n.AddChild(label);
        Set(n, new Vector3(0, 0.2f, 0), 1.6f);
    }

    public void ShowGadget(string id)
    {
        var g = ModelFactory.BuildGadget(id);
        g.Position = new Vector3(0, 0.15f, 0);
        Set(g, new Vector3(0, 0.15f, 0), id == "barbwire" ? 3f : 0.9f);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left) _dragging = mb.Pressed;
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) _targetDist *= 0.9f;
            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) _targetDist *= 1.1f;
        }
        if (e is InputEventMouseMotion mm && _dragging) { _yaw -= mm.Relative.X * 0.01f; _pitch = Mathf.Clamp(_pitch + mm.Relative.Y * 0.006f, -0.6f, 1.2f); _idle = 0; }
        if (e is InputEventScreenDrag sd) { _yaw -= sd.Relative.X * 0.01f; _pitch = Mathf.Clamp(_pitch + sd.Relative.Y * 0.006f, -0.6f, 1.2f); _idle = 0; }
        if (e is InputEventMagnifyGesture mg) _targetDist /= mg.Factor;
    }

    public override void _Process(double delta)
    {
        if (_cam == null) return;
        float dt = (float)delta;
        _idle += dt;
        if (AutoRotate && _idle > 2.5f && !_dragging) _yaw += dt * 0.35f;
        _dist = Mathf.Lerp(_dist, Mathf.Clamp(_targetDist, 0.25f, 8f), dt * 8);
        var b = Basis.FromEuler(new Vector3(-_pitch, _yaw, 0));
        _cam.Position = _focus + b * new Vector3(0, 0, _dist);
        _cam.LookAt(_focus, Vector3.Up);
    }
}
