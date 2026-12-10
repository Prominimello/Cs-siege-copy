using Godot;

namespace BreachProtocol;

/// <summary>
/// First person weapon + arms. Procedural animations drive the named parts of the WeaponModel
/// (Mag, Slide, Bolt, Pump, Barrels, Blade, HandleA, HandleB). If a custom .glb with an AnimationPlayer
/// is used, animations named draw / fire / reload / reload_empty / inspect / inspect_rare / inspect_spam / slash play instead.
/// </summary>
public partial class ViewModel : Node3D
{
    public WeaponModel Model;
    public WeaponState Weapon;
    Node3D _anim, _kick;
    MeshInstance3D _armL, _armR, _handL, _handR;
    Tween _tween;
    public bool Inspecting;
    float _inspectEnd;
    Vector3 _kickPos, _kickVel, _kickRot, _kickRotVel;
    Vector2 _sway;
    float _bobT;
    Node3D _leftTarget;
    Color _sleeve = new(0.25f, 0.3f, 0.22f);
    static readonly RandomNumberGenerator Rng = new();
    float Now => (float)(Time.GetTicksMsec() / 1000.0);

    public override void _Ready()
    {
        _anim = new Node3D { Name = "Anim" };
        AddChild(_anim);
        _kick = new Node3D { Name = "Kick" };
        _anim.AddChild(_kick);
        var sleeve = Mats.Std(_sleeve, 0.85f);
        var glove = Mats.Std(new Color(0.08f, 0.08f, 0.08f), 0.8f);
        _armL = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.07f, 1f) }, MaterialOverride = sleeve };
        _armR = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.075f, 0.075f, 1f) }, MaterialOverride = sleeve };
        _handL = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.04f, Height = 0.07f }, MaterialOverride = glove };
        _handR = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.042f, Height = 0.075f }, MaterialOverride = glove };
        foreach (var m in new[] { _armL, _armR, _handL, _handR })
        {
            m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            m.Layers = Layers.VisViewModel;
            _kick.AddChild(m);
        }
        // fill light that only touches the viewmodel, so guns never render pitch black in dark rooms
        AddChild(new OmniLight3D { Position = new Vector3(0.25f, 0.35f, 0.15f), LightEnergy = 0.55f, OmniRange = 1.6f, LightCullMask = Layers.VisViewModel, ShadowEnabled = false });
        AddChild(new OmniLight3D { Position = new Vector3(-0.35f, 0.05f, -0.4f), LightEnergy = 0.25f, OmniRange = 1.4f, LightColor = new Color(0.75f, 0.85f, 1f), LightCullMask = Layers.VisViewModel, ShadowEnabled = false });
    }

    public void SetSleeve(Color c)
    {
        _sleeve = c;
        if (_armL != null) { var m = Mats.Std(c, 0.85f); _armL.MaterialOverride = m; _armR.MaterialOverride = m; }
    }

    public void SetWeapon(WeaponState w)
    {
        _tween?.Kill();
        Model?.QueueFree();
        Weapon = w;
        Inspecting = false;
        _anim.Position = Vector3.Zero; _anim.Rotation = Vector3.Zero;
        if (w == null) return;
        Model = ModelFactory.BuildWeapon(w.Def.Id, w.Config, w.Skin, true);
        _kick.AddChild(Model);
        ModelFactory.SetLayerRecursive(Model, Layers.VisViewModel);
        ModelFactory.SetShadowRecursive(Model, GeometryInstance3D.ShadowCastingSetting.Off);
        if (Model.Flashlight != null) { Model.Flashlight.Layers = 1; Model.Flashlight.LightCullMask = 0xFFFFFFFF; }
        _leftTarget = Model.LeftHand;
        PlayDraw();
    }

    public Vector3 MuzzlePos => Model?.Muzzle?.GlobalPosition ?? GlobalPosition;

    Vector3 HipPos => Weapon == null ? Vector3.Zero : Weapon.Def.Class switch
    {
        WeaponClass.Knife => new Vector3(0.16f, -0.17f, -0.3f),
        WeaponClass.Pistol or WeaponClass.HandCannon => new Vector3(0.13f, -0.13f, -0.32f),
        WeaponClass.MachinePistol => new Vector3(0.13f, -0.13f, -0.3f),
        _ => new Vector3(0.16f, -0.14f, -0.24f)
    };

    Vector3 AdsPos
    {
        get
        {
            if (Model == null || Weapon == null) return Vector3.Zero;
            float z = Weapon.Def.Class switch
            {
                WeaponClass.Pistol or WeaponClass.HandCannon => -0.3f,
                WeaponClass.MachinePistol => -0.22f,
                _ => -0.17f + (Model.SightSocket?.Position.Z ?? 0) * 0.3f
            };
            if (Weapon.Sight is "acog15" or "prism15") z += 0.03f;
            return new Vector3(0, -Model.AimHeight, z);
        }
    }

    public void Tick(float delta, float adsT, Vector2 mouseDelta, float moveSpeed, bool sprinting, bool onFloor, float lean)
    {
        if (Model == null) return;
        // sway
        _sway = _sway.Lerp(new Vector2(-mouseDelta.X, mouseDelta.Y) * 0.0006f * (1 - adsT * 0.8f), delta * 10f);
        _sway = _sway.Clamp(new Vector2(-0.04f, -0.04f), new Vector2(0.04f, 0.04f));
        // bob
        if (onFloor && moveSpeed > 0.5f) _bobT += delta * moveSpeed * (sprinting ? 1.7f : 2.2f);
        float bobAmt = (sprinting ? 0.02f : 0.008f) * Mathf.Clamp(moveSpeed / 4f, 0, 1.5f) * (1 - adsT * 0.85f);
        var bob = new Vector3(Mathf.Sin(_bobT) * bobAmt, -Mathf.Abs(Mathf.Cos(_bobT)) * bobAmt, 0);
        // springs
        _kickVel += (-_kickPos * 220f - _kickVel * 22f) * delta;
        _kickPos += _kickVel * delta;
        _kickRotVel += (-_kickRot * 220f - _kickRotVel * 20f) * delta;
        _kickRot += _kickRotVel * delta;

        var basePos = HipPos.Lerp(AdsPos, adsT);
        var sprintRot = sprinting && !(Weapon?.IsMelee ?? false) ? new Vector3(-18, 38, 10) : Vector3.Zero;
        Position = Position.Lerp(basePos + bob + new Vector3(_sway.X, _sway.Y, 0) + (sprinting ? new Vector3(-0.04f, -0.03f, 0.03f) : Vector3.Zero), Mathf.Min(1, delta * 18f));
        RotationDegrees = RotationDegrees.Lerp(sprintRot + new Vector3(_sway.Y * 200, _sway.X * 200, lean * -6), Mathf.Min(1, delta * 10f));
        _kick.Position = _kickPos;
        _kick.RotationDegrees = _kickRot;

        if (Inspecting && Now > _inspectEnd) Inspecting = false;
        UpdateArms();
    }

    void UpdateArms()
    {
        if (Model == null) return;
        bool knife = Weapon?.IsMelee ?? false;
        var shoulderR = _kick.ToGlobal(new Vector3(0.22f, -0.32f, 0.25f) - _kick.Position);
        var shoulderL = _kick.ToGlobal(new Vector3(-0.28f, -0.34f, 0.15f) - _kick.Position);
        var handR = Model.GlobalTransform * new Vector3(0, -0.04f, 0.02f);
        Node3D lt = _leftTarget != null && GodotObject.IsInstanceValid(_leftTarget) ? _leftTarget : Model.LeftHand;
        var handL = lt != null ? lt.GlobalPosition : handR;
        PlaceArm(_armR, _handR, shoulderR, handR);
        if (knife) { _armL.Visible = false; _handL.Visible = false; }
        else { _armL.Visible = true; _handL.Visible = true; PlaceArm(_armL, _handL, shoulderL, handL); }
    }

    static void PlaceArm(MeshInstance3D arm, MeshInstance3D hand, Vector3 from, Vector3 to)
    {
        var d = to - from;
        float len = d.Length();
        if (len < 0.01f) return;
        var mid = from + d * 0.5f;
        arm.GlobalPosition = mid;
        arm.LookAt(to, Mathf.Abs(d.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up);
        arm.Scale = new Vector3(1, 1, len);
        hand.GlobalPosition = to;
    }

    // ------------------------------------------------------------------ animations
    Tween NewTween()
    {
        _tween?.Kill();
        if (Model != null)
            foreach (var name in new[] { "Mag", "Slide", "Bolt", "Pump", "Barrels", "Blade", "HandleA", "HandleB", "Hammer", "Trigger" })
                Model.ResetPart(name);
        if (Model?.Part("Mag") is Node3D mag && Weapon is { IsShotgun: true }) mag.Visible = false;
        else if (Model?.Part("Mag") is Node3D m2) m2.Visible = true;
        _leftTarget = Model?.LeftHand;
        _tween = CreateTween();
        return _tween;
    }

    bool TryClip(string name)
    {
        if (Model != null && Model.HasAnim(name)) { Model.Anim.Stop(); Model.Anim.Play(name); return true; }
        return false;
    }

    public void PlayDraw()
    {
        Inspecting = false;
        if (TryClip("draw")) return;
        var t = NewTween();
        _anim.Position = new Vector3(0, -0.25f, 0.05f);
        _anim.RotationDegrees = new Vector3(-55, 10, 0);
        float dur = Weapon.IsMelee ? 0.35f : (Weapon.IsPistolLike ? 0.4f : 0.6f);
        t.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        t.TweenProperty(_anim, "position", Vector3.Zero, dur);
        t.Parallel().TweenProperty(_anim, "rotation_degrees", Vector3.Zero, dur);
        if (Weapon.Def.Id == "knife_butterfly") ButterflyFlip(t, 1);
        else if (!Weapon.IsMelee && Model.Part(Weapon.IsPistolLike ? "Slide" : "Bolt") is Node3D s)
        {
            var rest = s.Position;
            t.TweenProperty(s, "position", rest + new Vector3(0, 0, 0.035f), 0.08f);
            t.TweenProperty(s, "position", rest, 0.06f);
        }
    }

    public void PlayFire(float recoil)
    {
        Inspecting = false;
        if (Weapon == null) return;
        _kickVel += new Vector3(Rng.RandfRange(-0.05f, 0.05f), 0.08f, 0.9f) * Mathf.Clamp(recoil, 0.3f, 3f) * 0.5f;
        _kickRotVel += new Vector3(30f * Mathf.Clamp(recoil, 0.3f, 4f), Rng.RandfRange(-10, 10), Rng.RandfRange(-8, 8));
        if (TryClip("fire")) return;
        if (Model.Part("Slide") is Node3D slide)
        {
            var rest = Model.Rest["Slide"].Origin;
            var t = CreateTween();
            t.TweenProperty(slide, "position", rest + new Vector3(0, 0, 0.03f), 0.03f);
            t.TweenProperty(slide, "position", rest, 0.05f);
        }
        if (Model.Part("Bolt") is Node3D bolt)
        {
            var rest = Model.Rest["Bolt"].Origin;
            var t = CreateTween();
            t.TweenProperty(bolt, "position", rest + new Vector3(0, 0, 0.025f), 0.025f);
            t.TweenProperty(bolt, "position", rest, 0.03f);
        }
        if (Model.Part("Hammer") is Node3D hammer && Model.Rest.ContainsKey("Hammer"))
        {
            var t = CreateTween();
            t.TweenProperty(hammer, "rotation_degrees", new Vector3(-50, 0, 0), 0.03f);
            t.TweenProperty(hammer, "rotation_degrees", Model.Rest["Hammer"].Basis.GetEuler() * 57.3f, 0.06f);
        }
        if (Weapon.Def.Id == "pump" && Model.Part("Pump") is Node3D pump)
        {
            var rest = Model.Rest["Pump"].Origin;
            var t = CreateTween();
            t.TweenInterval(0.18f);
            t.TweenProperty(pump, "position", rest + new Vector3(0, 0, 0.09f), 0.12f);
            t.TweenCallback(Callable.From(() => SoundBank.Play2D("pump", -6)));
            t.TweenProperty(pump, "position", rest, 0.12f);
            t.Parallel().TweenProperty(_anim, "rotation_degrees", new Vector3(4, 0, 6), 0.12f);
            t.TweenProperty(_anim, "rotation_degrees", Vector3.Zero, 0.15f);
            Fx.ShellEject(Model.Eject, true);
        }
        else if (!Weapon.IsShotgun) Fx.ShellEject(Model.Eject, false);
        if (!Weapon.HidesFlash) Fx.MuzzleFlash(Model.Muzzle, Weapon.IsShotgun || Weapon.Def.Id == "deagle");
    }

    public void PlayMelee(bool alt)
    {
        Inspecting = false;
        if (TryClip("slash")) return;
        var t = NewTween();
        float s = alt ? -1 : 1;
        t.TweenProperty(_anim, "rotation_degrees", new Vector3(10, 45 * s, 40 * s), 0.07f);
        t.Parallel().TweenProperty(_anim, "position", new Vector3(0.05f * s, 0.05f, 0.02f), 0.07f);
        t.TweenProperty(_anim, "rotation_degrees", new Vector3(-15, -55 * s, -35 * s), 0.12f).SetTrans(Tween.TransitionType.Expo);
        t.Parallel().TweenProperty(_anim, "position", new Vector3(-0.12f * s, -0.02f, -0.12f), 0.12f);
        t.TweenProperty(_anim, "rotation_degrees", Vector3.Zero, 0.25f);
        t.Parallel().TweenProperty(_anim, "position", Vector3.Zero, 0.25f);
    }

    public void PlayReload(float dur, bool empty)
    {
        Inspecting = false;
        if (TryClip(empty ? "reload_empty" : "reload") || TryClip("reload")) return;
        var t = NewTween();
        var w = Weapon;
        t.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        t.TweenProperty(_anim, "rotation_degrees", new Vector3(-8, 18, 28), dur * 0.15f);
        t.Parallel().TweenProperty(_anim, "position", new Vector3(-0.02f, -0.02f, 0.03f), dur * 0.15f);

        if (w.Def.Id == "sawedoff" && Model.Part("Barrels") is Node3D barrels && Model.Part("Mag") is Node3D shell)
        {
            t.TweenProperty(barrels, "rotation_degrees", new Vector3(-40, 0, 0), dur * 0.15f);
            t.TweenCallback(Callable.From(() => { _leftTarget = shell; shell.Visible = true; shell.Position = new Vector3(0, -0.15f, 0.1f); }));
            for (int i = 0; i < 2; i++)
            {
                t.TweenProperty(shell, "position", new Vector3(0.016f * (i * 2 - 1), 0.04f, -0.02f), dur * 0.18f);
                t.TweenCallback(Callable.From(() => { shell.Position = new Vector3(0, -0.15f, 0.1f); SoundBank.Play2D("mag_in", -10, 1.3f); }));
            }
            t.TweenCallback(Callable.From(() => { shell.Visible = false; _leftTarget = Model.LeftHand; }));
            t.TweenProperty(barrels, "rotation_degrees", Vector3.Zero, dur * 0.1f);
        }
        else if (w.IsShotgun && Model.Part("Mag") is Node3D sh)
        {
            int n = Mathf.Clamp(w.Def.MagSize - w.Mag, 1, 5);
            float each = dur * 0.6f / n;
            t.TweenCallback(Callable.From(() => { _leftTarget = sh; sh.Visible = true; }));
            for (int i = 0; i < n; i++)
            {
                t.TweenCallback(Callable.From(() => sh.Position = new Vector3(0.02f, -0.12f, -0.05f)));
                t.TweenProperty(sh, "position", Model.Rest["Mag"].Origin, each * 0.8f);
                t.TweenCallback(Callable.From(() => SoundBank.Play2D("mag_in", -10, 1.4f)));
                t.TweenInterval(each * 0.2f);
            }
            t.TweenCallback(Callable.From(() => { sh.Visible = false; _leftTarget = Model.LeftHand; }));
            if (empty && Model.Part("Pump") is Node3D pump)
            {
                var rest = Model.Rest["Pump"].Origin;
                t.TweenProperty(pump, "position", rest + new Vector3(0, 0, 0.09f), dur * 0.06f);
                t.TweenProperty(pump, "position", rest, dur * 0.06f);
            }
        }
        else if (Model.Part("Mag") is Node3D mag)
        {
            var rest = Model.Rest["Mag"].Origin;
            bool topMag = w.Def.Id == "p90";
            var outPos = rest + (topMag ? new Vector3(0, 0.12f, 0.1f) : new Vector3(0.02f, -0.25f, 0.05f));
            t.TweenProperty(mag, "position", outPos, dur * 0.15f).SetEase(Tween.EaseType.In);
            t.TweenCallback(Callable.From(() => { mag.Visible = false; _leftTarget = null; }));
            t.TweenInterval(dur * 0.18f);
            t.TweenCallback(Callable.From(() => { mag.Visible = true; mag.Position = outPos; _leftTarget = mag; }));
            t.TweenProperty(mag, "position", rest + (topMag ? new Vector3(0, 0.02f, 0) : new Vector3(0, -0.02f, 0)), dur * 0.2f).SetEase(Tween.EaseType.Out);
            t.TweenProperty(mag, "position", rest, dur * 0.05f);
            t.TweenCallback(Callable.From(() => { _leftTarget = Model.LeftHand; SoundBank.Play2D("mag_in", -8); }));
            if (empty)
            {
                var part = Model.Part(w.IsPistolLike ? "Slide" : "Bolt");
                if (part != null)
                {
                    var r2 = part.Position;
                    t.TweenProperty(part, "position", r2 + new Vector3(0, 0, 0.04f), dur * 0.06f);
                    t.TweenCallback(Callable.From(() => SoundBank.Play2D("bolt", -8)));
                    t.TweenProperty(part, "position", r2, dur * 0.04f);
                }
            }
        }
        t.TweenProperty(_anim, "rotation_degrees", Vector3.Zero, dur * 0.12f);
        t.Parallel().TweenProperty(_anim, "position", Vector3.Zero, dur * 0.12f);
    }

    /// <summary>Normal inspect (9/10), rare inspect (1/10). Spamming inspect on a knife does tricks.</summary>
    public void PlayInspect()
    {
        if (Weapon == null) return;
        if (Weapon.IsMelee && Inspecting)
        {
            KnifeTrick();
            return;
        }
        bool rare = Rng.Randf() < 0.1f;
        Inspecting = true;
        if (TryClip(rare ? "inspect_rare" : "inspect")) { _inspectEnd = Now + 3f; return; }
        var t = NewTween();
        t.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        float total;
        if (rare)
        {
            if (Weapon.IsPistolLike || Weapon.Def.Class == WeaponClass.MachinePistol)
            {
                // gunslinger twirl
                t.TweenProperty(_anim, "position", new Vector3(-0.05f, 0.03f, -0.02f), 0.25f);
                t.TweenProperty(_anim, "rotation_degrees", new Vector3(0, 0, -720), 0.9f).SetTrans(Tween.TransitionType.Quad);
                t.TweenProperty(_anim, "rotation_degrees", new Vector3(20, -30, -20), 0.3f);
                t.TweenInterval(0.4f);
                total = 2.3f;
            }
            else if (Weapon.IsMelee)
            {
                t.TweenProperty(_anim, "position", new Vector3(0, 0.3f, -0.05f), 0.35f).SetEase(Tween.EaseType.Out);
                t.Parallel().TweenProperty(_anim, "rotation_degrees", new Vector3(-720, 0, 0), 0.7f).SetTrans(Tween.TransitionType.Linear);
                t.TweenProperty(_anim, "position", Vector3.Zero, 0.35f).SetEase(Tween.EaseType.In);
                total = 1.6f;
            }
            else
            {
                // toss and catch
                t.TweenProperty(_anim, "position", new Vector3(-0.05f, 0.35f, -0.1f), 0.4f).SetEase(Tween.EaseType.Out);
                t.Parallel().TweenProperty(_anim, "rotation_degrees", new Vector3(0, 360, 20), 0.8f).SetTrans(Tween.TransitionType.Linear);
                t.TweenProperty(_anim, "position", new Vector3(-0.02f, -0.03f, 0), 0.35f).SetEase(Tween.EaseType.In);
                t.TweenCallback(Callable.From(() => SoundBank.Play2D("draw", -6)));
                t.TweenProperty(_anim, "rotation_degrees", new Vector3(10, -40, -30), 0.35f);
                t.TweenInterval(0.6f);
                total = 3f;
            }
        }
        else
        {
            t.TweenProperty(_anim, "rotation_degrees", new Vector3(12, -38, -42), 0.5f);
            t.Parallel().TweenProperty(_anim, "position", new Vector3(-0.1f, 0.05f, 0.04f), 0.5f);
            t.TweenInterval(0.9f);
            t.TweenProperty(_anim, "rotation_degrees", new Vector3(-5, 35, 25), 0.6f);
            t.Parallel().TweenProperty(_anim, "position", new Vector3(-0.04f, 0.02f, 0.02f), 0.6f);
            if (!Weapon.IsMelee && Model.Part("Mag") is Node3D mag && !Weapon.IsShotgun)
            {
                var rest = Model.Rest["Mag"].Origin;
                t.TweenProperty(mag, "position", rest + new Vector3(0, -0.05f, 0), 0.25f);
                t.TweenInterval(0.3f);
                t.TweenProperty(mag, "position", rest, 0.2f);
            }
            else t.TweenInterval(0.75f);
            total = 3.2f;
        }
        t.TweenProperty(_anim, "rotation_degrees", Vector3.Zero, 0.4f);
        t.Parallel().TweenProperty(_anim, "position", Vector3.Zero, 0.4f);
        _inspectEnd = Now + total + 0.4f;
    }

    void KnifeTrick()
    {
        if (TryClip("inspect_spam")) { _inspectEnd = Now + 1.2f; return; }
        var t = NewTween();
        Inspecting = true;
        switch (Weapon.Def.Id)
        {
            case "knife_butterfly":
                ButterflyFlip(t, 2);
                t.TweenProperty(_anim, "rotation_degrees", new Vector3(0, 0, -360), 0.35f).AsRelative();
                break;
            case "knife_karambit":
                t.TweenProperty(_anim, "position", new Vector3(0, 0.05f, -0.05f), 0.1f);
                t.TweenProperty(_anim, "rotation_degrees", new Vector3(0, 0, 1080), 0.7f).AsRelative().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                break;
            default:
                t.TweenProperty(_anim, "position", new Vector3(0, 0.22f, -0.05f), 0.25f).SetEase(Tween.EaseType.Out);
                t.Parallel().TweenProperty(_anim, "rotation_degrees", new Vector3(-360, 180, 0), 0.5f).AsRelative();
                t.TweenProperty(_anim, "position", Vector3.Zero, 0.25f).SetEase(Tween.EaseType.In);
                break;
        }
        t.TweenCallback(Callable.From(() => SoundBank.Play2D("knife_flip", -6, Rng.RandfRange(0.9f, 1.1f))));
        t.TweenProperty(_anim, "rotation_degrees", Vector3.Zero, 0.15f);
        t.Parallel().TweenProperty(_anim, "position", Vector3.Zero, 0.15f);
        _inspectEnd = Now + 1.4f;
    }

    void ButterflyFlip(Tween t, int flips)
    {
        if (Model.Part("HandleA") is not Node3D a || Model.Part("HandleB") is not Node3D b) return;
        for (int i = 0; i < flips; i++)
        {
            t.TweenProperty(a, "rotation_degrees", new Vector3(0, 180, 0), 0.12f);
            t.Parallel().TweenProperty(b, "rotation_degrees", new Vector3(0, -180, 0), 0.16f);
            t.TweenCallback(Callable.From(() => SoundBank.Play2D("knife_flip", -10, 1.2f)));
            t.TweenProperty(a, "rotation_degrees", Vector3.Zero, 0.12f);
            t.Parallel().TweenProperty(b, "rotation_degrees", Vector3.Zero, 0.16f);
        }
    }
}
