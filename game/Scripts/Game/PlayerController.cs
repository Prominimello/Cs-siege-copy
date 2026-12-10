using Godot;

namespace BreachProtocol;

/// <summary>The local human player: input, camera, viewmodel.</summary>
public partial class PlayerController : Actor
{
    public Camera3D Cam;
    Node3D _camPivot;
    public ViewModel VM;
    Vector2 _mouseDelta;
    bool _meleeAlt;
    float _stanceToggleCrouch;
    StanceKind _wantStance = StanceKind.Stand;
    bool _adsToggled;
    public IPlayerHud Hud;
    public bool InputEnabled = true;
    public bool Frozen;                 // prep phase lock
    public Vector3 ViewMuzzle => VM?.MuzzlePos ?? EyePos;
    float _baseFov = 85;
    double _time;

    public override void _Ready()
    {
        _camPivot = new Node3D { Name = "CamPivot" };
        AddChild(_camPivot);
        Cam = new Camera3D { Name = "Camera", Current = true, Near = 0.02f, Far = 400f };
        Cam.CullMask = 0xFFFFF & ~Layers.VisOwnBody;
        _camPivot.AddChild(Cam);
        VM = new ViewModel { Name = "ViewModel" };
        Cam.AddChild(VM);
        VM.SetSleeve(Op?.Primary ?? new Color(0.3f, 0.3f, 0.3f));
        if (Cur != null) VM.SetWeapon(Cur);
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void OnWeaponChanged()
    {
        base.OnWeaponChanged();
        if (VM != null && VM.IsInsideTree()) VM.SetWeapon(Cur);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!InputEnabled || !Alive) return;
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            var s = Profile.D.Settings;
            float sens = 0.0022f * s.Sensitivity * Mathf.Lerp(1f, s.AdsSensitivity / Mathf.Max(1f, Cur?.Zoom ?? 1f) * 1.2f, AdsT);
            Yaw -= mm.Relative.X * sens;
            Pitch -= mm.Relative.Y * sens * (s.InvertY ? -1 : 1);
            Pitch = Mathf.Clamp(Pitch, Mathf.DegToRad(-88), Mathf.DegToRad(88));
            _mouseDelta += mm.Relative;
        }
        if (e.IsActionPressed("inspect") && !Reloading && !Ads && !TouchInput.Active) VM?.PlayInspect();
    }

    // input that works for keyboard/mouse and for the on-screen touch controls
    static bool P(string a) => TouchInput.Active ? TouchInput.IsPressed(a) : Input.IsActionPressed(a);
    static bool JP(string a) => TouchInput.Active ? TouchInput.JustPressed(a) : Input.IsActionJustPressed(a);

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += delta;
        UpdateTimers(dt);
        if (!Alive) { UpdateCamera(dt); TouchInput.EndFrame(); return; }
        bool canAct = InputEnabled && (Input.MouseMode == Input.MouseModeEnum.Captured || TouchInput.Active);
        if (TouchInput.Active && canAct)
        {
            var ts = Profile.D.Settings;
            var ld = TouchInput.ConsumeLook();
            float tsens = 0.0042f * ts.Sensitivity * Mathf.Lerp(1f, ts.AdsSensitivity / Mathf.Max(1f, Cur?.Zoom ?? 1f) * 1.2f, AdsT);
            Yaw -= ld.X * tsens;
            Pitch = Mathf.Clamp(Pitch - ld.Y * tsens, Mathf.DegToRad(-88), Mathf.DegToRad(88));
            _mouseDelta += ld * 0.5f;
            if (TouchInput.JustPressed("inspect") && !Reloading && AdsT < 0.1f) VM?.PlayInspect();
            if (TouchInput.JustPressed("next_weapon")) { for (int k = 1; k <= 2; k++) { int sl = (Slot + k) % 3; if (Weapons[sl] != null) { SwitchTo(sl); break; } } }
        }
        var s = Profile.D.Settings;

        // ----- stance
        if (canAct)
        {
            if (s.ToggleCrouch)
            {
                if (JP("crouch")) _wantStance = _wantStance == StanceKind.Crouch ? StanceKind.Stand : StanceKind.Crouch;
            }
            else
            {
                if (P("crouch") && _wantStance != StanceKind.Prone) _wantStance = StanceKind.Crouch;
                else if (!P("crouch") && _wantStance == StanceKind.Crouch) _wantStance = StanceKind.Stand;
            }
            if (JP("prone")) _wantStance = _wantStance == StanceKind.Prone ? StanceKind.Stand : StanceKind.Prone;
            if (JP("jump") && Stance != StanceKind.Stand) _wantStance = StanceKind.Stand;
        }

        // ----- movement
        Vector3 wish = Vector3.Zero;
        if (canAct && !Frozen)
        {
            var input = (TouchInput.Active ? TouchInput.Move : Input.GetVector("move_left", "move_right", "move_forward", "move_back"));
            var basis = Basis.FromEuler(new Vector3(0, Yaw, 0));
            wish = basis * new Vector3(input.X, 0, input.Y);
        }
        Rotation = new Vector3(0, Yaw, 0);
        bool sprint = canAct && P("sprint") && P("move_forward");
        bool jump = canAct && !Frozen && JP("jump");
        ApplyMovement(wish, sprint, jump, _wantStance, dt);
        if (Stance != _wantStance && _wantStance == StanceKind.Stand) TrySetStance(StanceKind.Stand);

        // ----- lean (blocked by walls)
        LeanTarget = 0;
        if (canAct && Stance != StanceKind.Prone)
        {
            if (P("lean_left")) LeanTarget = -1;
            if (P("lean_right")) LeanTarget = 1;
            if (LeanTarget != 0)
            {
                var from = GlobalPosition + Vector3.Up * EyeHeight;
                var to = from + GlobalBasis.X * LeanTarget * 0.55f;
                var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, Layers.Solid, ExcludeRids));
                if (hit.Count > 0) LeanTarget *= Mathf.Clamp(from.DistanceTo((Vector3)hit["position"]) / 0.55f - 0.25f, 0, 1);
            }
        }

        // ----- ads
        if (canAct)
        {
            if (s.ToggleAds) { if (JP("ads")) _adsToggled = !_adsToggled; Ads = _adsToggled; }
            else Ads = P("ads");
            if (Cur?.IsMelee ?? false) Ads = false;
        }
        else Ads = false;

        // ----- weapons
        if (canAct && !Frozen)
        {
            if (JP("slot_1")) SwitchTo(0);
            if (JP("slot_2")) SwitchTo(1);
            if (JP("slot_3")) SwitchTo(2);
            if (JP("reload")) StartReload();
            var w = Cur;
            bool fire = w != null && (w.Def.Auto ? P("fire") : JP("fire"));
            if (fire) TryFire(Cam.GlobalPosition, AimDirection());
            if (JP("melee") && !(Cur?.IsMelee ?? false))
            {
                // quick melee with the knife without switching
                if (QuickMelee(Cam.GlobalPosition, AimDirection())) VM?.PlayMelee(false);
            }
            if (JP("slot_4")) { if (!Gadgets.TryDetonate(this, 0)) UseGadget(0, Cam.GlobalPosition, AimDirection()); }
            if (JP("slot_5")) { if (!Gadgets.TryDetonate(this, 1)) UseGadget(1, Cam.GlobalPosition, AimDirection()); }
        }
        WantsInteract = canAct && P("interact");

        AnimateBody(dt);
        UpdateCamera(dt);
        VM?.Tick(dt, AdsT, _mouseDelta, new Vector2(Velocity.X, Velocity.Z).Length(), Sprinting, IsOnFloor(), Lean);
        _mouseDelta = Vector2.Zero;
        TouchInput.EndFrame();
    }

    public Vector3 AimDirection()
    {
        var b = Basis.FromEuler(new Vector3(Pitch + Mathf.DegToRad(RecoilPitch), Yaw + Mathf.DegToRad(RecoilYaw), 0));
        return -b.Z;
    }

    void UpdateCamera(float dt)
    {
        if (Cam == null) return;
        if (!Alive) return;
        var shake = CameraShake.Sample((float)_time, dt);
        _camPivot.Position = new Vector3(Lean * 0.38f, EyeHeight - Mathf.Abs(Lean) * 0.06f, 0);
        _camPivot.Rotation = new Vector3(Pitch + Mathf.DegToRad(RecoilPitch + shake.X), 0, Mathf.DegToRad(-Lean * 11 + shake.Z));
        Cam.Rotation = new Vector3(0, Mathf.DegToRad(RecoilYaw + shake.Y), 0);
        _baseFov = Profile.D.Settings.Fov;
        float zoom = Mathf.Lerp(1f, Cur?.Zoom ?? 1f, AdsT);
        Cam.Fov = Mathf.Lerp(Cam.Fov, (_baseFov / zoom) + (Sprinting ? 4 : 0), dt * 14f);
    }

    protected override void OnFired(WeaponState w)
    {
        VM?.PlayFire(w.RecoilV);
        CameraShake.Add(w.IsShotgun ? 0.25f : 0.04f);
    }

    protected override void OnMelee(bool hit)
    {
        _meleeAlt = !_meleeAlt;
        VM?.PlayMelee(_meleeAlt);
    }

    protected override void OnReloadStart(WeaponState w, float duration) => VM?.PlayReload(duration, w.Mag == 0);

    protected override void OnDamaged(float dmg, Actor attacker, Vector3 dir)
    {
        Hud?.Damaged(dir, dmg);
        CameraShake.Add(0.15f + dmg / 200f);
    }

    public void HitMarker(bool kill, bool headshot) => Hud?.HitMarker(kill, headshot);

    protected override void OnDeath()
    {
        if (VM != null) VM.Visible = false;
        if (Corpse != null && Cam != null)
        {
            // death cam: stay at eye, look at the corpse for a moment
            var gp = Cam.GlobalTransform;
            Cam.GetParent().RemoveChild(Cam);
            (Match != null ? (Node)Match : Fx.Root).AddChild(Cam);
            Cam.GlobalTransform = gp;
            var tw = Cam.CreateTween();
            tw.TweenProperty(Cam, "global_position", gp.Origin + Vector3.Up * 1.2f - AimForward * 1.5f, 1.2f).SetEase(Tween.EaseType.Out);
            Cam.CallDeferred(Node3D.MethodName.LookAt, Corpse.Center + Vector3.Up * 0.3f);
        }
    }

    public override void Revive(Vector3 pos, float yaw)
    {
        base.Revive(pos, yaw);
        if (Cam != null && Cam.GetParent() != _camPivot)
        {
            Cam.GetParent()?.RemoveChild(Cam);
            _camPivot.AddChild(Cam);
            Cam.Transform = Transform3D.Identity;
        }
        Cam.Current = true;
        if (VM != null) { VM.Visible = true; VM.SetWeapon(Cur); }
        _wantStance = StanceKind.Stand;
    }
}
