using Godot;

namespace BreachProtocol;

/// <summary>Hostage: kneels in a room, can be picked up by attackers and carried out to an extraction zone.</summary>
public partial class Hostage : Node3D
{
    public Actor Carrier;
    public float Health = 100;
    public bool Dead;
    public bool Extracted;
    Node3D _body, _hips, _legL, _legR, _shinL, _shinR, _armL, _armR;
    float _walk;

    public override void _Ready()
    {
        _body = ModelFactory.BuildHostage();
        AddChild(_body);
        _hips = _body.FindChild("Hips", true, false) as Node3D;
        _legL = _body.FindChild("LegL", true, false) as Node3D; _legR = _body.FindChild("LegR", true, false) as Node3D;
        _shinL = _body.FindChild("ShinL", true, false) as Node3D; _shinR = _body.FindChild("ShinR", true, false) as Node3D;
        _armL = _body.FindChild("ArmL", true, false) as Node3D; _armR = _body.FindChild("ArmR", true, false) as Node3D;
        foreach (var (node, r, h) in new (string, float, float)[] { ("Head", 0.15f, 0.15f), ("Torso", 0.3f, 0.25f), ("Hips", 0.25f, 0f) })
        {
            if (_body.FindChild(node, true, false) is not Node3D n) continue;
            var a = new Area3D { CollisionLayer = Layers.Hitboxes, CollisionMask = 0, Monitoring = false };
            a.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = r }, Position = new Vector3(0, h, 0) });
            a.SetMeta("hostage", this);
            n.AddChild(a);
        }
        // a little light so the hostage is easy to spot
        var l = new OmniLight3D { LightColor = new Color(1f, 0.9f, 0.6f), LightEnergy = 0.6f, OmniRange = 3, Position = new Vector3(0, 2.2f, 0) };
        AddChild(l);
        Kneel();
    }

    void Kneel()
    {
        if (_hips == null) return;
        _hips.Position = new Vector3(0, 0.55f, 0);
        _legL.RotationDegrees = new Vector3(-10, 0, 0); _legR.RotationDegrees = new Vector3(-10, 0, 0);
        _shinL.RotationDegrees = new Vector3(100, 0, 0); _shinR.RotationDegrees = new Vector3(100, 0, 0);
        _armL.RotationDegrees = new Vector3(25, 0, -8); _armR.RotationDegrees = new Vector3(25, 0, 8);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Dead) return;
        if (Carrier != null)
        {
            if (!GodotObject.IsInstanceValid(Carrier) || !Carrier.Alive) { Drop(GlobalPosition); return; }
            var back = Carrier.GlobalBasis.Z;
            var target = Carrier.GlobalPosition + back * 0.75f + Carrier.GlobalBasis.X * 0.25f;
            GlobalPosition = GlobalPosition.Lerp(target, (float)delta * 10f);
            Rotation = new Vector3(0, Carrier.Rotation.Y, 0);
            float sp = new Vector2(Carrier.Velocity.X, Carrier.Velocity.Z).Length();
            _walk += (float)delta * sp * 2.5f;
            float s = Mathf.Sin(_walk) * Mathf.Clamp(sp / 3, 0, 1);
            _hips.Position = new Vector3(0, 0.92f, 0);
            _legL.RotationDegrees = new Vector3(s * 28, 0, 0); _legR.RotationDegrees = new Vector3(-s * 28, 0, 0);
            _shinL.RotationDegrees = new Vector3(Mathf.Max(0, -s) * 35, 0, 0); _shinR.RotationDegrees = new Vector3(Mathf.Max(0, s) * 35, 0, 0);
        }
    }

    public void Pickup(Actor a)
    {
        Carrier = a;
        a.CarryingHostage = this;
        if (a.Slot == 0) a.SwitchTo(1);
        SoundBank.Play3D("grunt_breath", GlobalPosition + Vector3.Up, 0, 1.2f, 20, null, "Voice");
    }

    public void Drop(Vector3 pos)
    {
        if (Carrier != null && GodotObject.IsInstanceValid(Carrier)) Carrier.CarryingHostage = null;
        Carrier = null;
        GlobalPosition = pos;
        Kneel();
    }

    public void TakeDamage(float dmg, Actor by)
    {
        if (Dead) return;
        Health -= dmg;
        SoundBank.Play3D("grunt_hurt2", GlobalPosition + Vector3.Up, 0, 1.3f, 30, null, "Voice");
        if (Health <= 0)
        {
            Dead = true;
            if (Carrier != null) Carrier.CarryingHostage = null;
            Carrier = null;
            SoundBank.Play3D("grunt_death", GlobalPosition + Vector3.Up, 0, 1.3f, 40, null, "Voice");
            var tw = CreateTween();
            tw.TweenProperty(this, "rotation_degrees", new Vector3(-85, RotationDegrees.Y, 0), 0.6f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
            MatchController.Current?.OnHostageKilled(by);
        }
    }

    public void ExplosionNear(Vector3 pos, float radius, float maxDmg, Actor by)
    {
        float d = (GlobalPosition + Vector3.Up * 0.7f).DistanceTo(pos);
        if (d < radius) TakeDamage(maxDmg * (1 - d / radius), by);
    }
}

/// <summary>The bomb (CS style carrier, siege style rules handled by MatchController).</summary>
public partial class BombItem : Node3D
{
    public Actor Carrier;
    public bool Planted;
    public int SiteIndex = -1;
    Node3D _model;
    float _beep;
    public float BeepRate = 1f;

    public override void _Ready()
    {
        _model = ModelFactory.BuildGadget("bomb");
        AddChild(_model);
        AddChild(new OmniLight3D { LightColor = new Color(1, 0.15f, 0.1f), LightEnergy = 0.5f, OmniRange = 2.5f, Position = new Vector3(0, 0.4f, 0) });
    }

    public override void _Process(double delta)
    {
        if (Carrier != null && GodotObject.IsInstanceValid(Carrier))
        {
            Visible = false;
            GlobalPosition = Carrier.GlobalPosition;
            return;
        }
        Visible = true;
        if (!Planted) _model.RotationDegrees += new Vector3(0, (float)delta * 40, 0);
        else
        {
            _beep -= (float)delta;
            if (_beep <= 0)
            {
                _beep = BeepRate;
                SoundBank.Play3D("bomb_beep", GlobalPosition + Vector3.Up * 0.2f, -2, 1, 45);
            }
        }
    }
}

/// <summary>Floating marker (site letters, extraction, etc).</summary>
public partial class Marker : Node3D
{
    public static Marker Create(string text, Color color, float height = 2.6f)
    {
        var m = new Marker();
        var l = new Label3D
        {
            Text = text, Modulate = color, FontSize = 96, OutlineSize = 18, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = false, PixelSize = 0.006f, Position = new Vector3(0, height, 0), Shaded = false
        };
        m.AddChild(l);
        return m;
    }
}
