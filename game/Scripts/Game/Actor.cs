using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>
/// Base class for every combatant (the local player and every AI). Owns the body, hitboxes, health,
/// gore, inventory, firing, reloading and movement physics. Subclasses only decide *what* to do.
/// </summary>
public partial class Actor : CharacterBody3D
{
    public enum StanceKind { Stand, Crouch, Prone }

    // ---------------------------------------------------------------- identity
    public int Team;
    public Side Side;
    public string DisplayName = "Operator";
    public OperatorDef Op;
    public bool IsPlayer;
    public MatchController Match;
    public int Variant;

    // ---------------------------------------------------------------- stats
    public float Health = 100;
    public bool Alive = true;
    public int Kills, Deaths, Assists, Headshots, Score;
    public int GunGameLevel;
    public readonly Dictionary<Actor, float> DamageFrom = new();

    // ---------------------------------------------------------------- body
    public Node3D Body, Hips, Torso, Head, ArmL, ArmR, LegL, LegR, ForearmL, ForearmR, ShinL, ShinR, WeaponPivot;
    public WeaponModel HeldModel;
    protected CollisionShape3D Capsule;
    protected readonly List<Area3D> Hitboxes = new();
    public Godot.Collections.Array<Rid> ExcludeRids = new();
    PhysicsRayQueryParameters3D _rayQ;
    /// <summary>Reusable line-of-sight ray (excludes this actor). Avoids allocating a query object per call.</summary>
    public bool RayBlocked(Vector3 from, Vector3 to, uint mask)
    {
        _rayQ ??= new PhysicsRayQueryParameters3D();
        _rayQ.From = from; _rayQ.To = to; _rayQ.CollisionMask = mask; _rayQ.Exclude = ExcludeRids;
        return GetWorld3D().DirectSpaceState.IntersectRay(_rayQ).Count > 0;
    }
    public Ragdoll Corpse;

    // ---------------------------------------------------------------- inventory
    public readonly WeaponState[] Weapons = new WeaponState[3];
    public int Slot;
    public WeaponState Cur => Weapons[Mathf.Clamp(Slot, 0, 2)] ?? Weapons[2];
    public readonly string[] GadgetIds = { "", "" };
    public readonly int[] GadgetCounts = { 0, 0 };
    public int ReinforcementsLeft = 2;

    // ---------------------------------------------------------------- state
    public StanceKind Stance = StanceKind.Stand;
    public float Lean;           // -1 left .. 1 right (smoothed)
    public float LeanTarget;
    public bool Ads;
    public float AdsT;           // 0..1
    public float Yaw, Pitch;     // radians
    public bool Sprinting;
    public bool Reloading;
    public float ReloadEnd, SwitchEnd;
    public float SlowMul = 1f, SlowUntil;
    public float FlashUntil, FlashStrength;
    public bool CarryingBomb;
    public Hostage CarryingHostage;
    public float RecoilPitch, RecoilYaw, Bloom;
    public bool WantsInteract;
    public float InteractProgress;
    public string InteractLabel = "";
    public bool Busy;            // planting / defusing / reinforcing locks movement
    public float LastHurtSound;
    public float StepAccum;
    public float Time => (float)(Godot.Time.GetTicksMsec() / 1000.0);
    protected float _walkCycle;
    public Vector3 LastDamageDir;
    public float LastDamageTime = -10;

    protected static readonly RandomNumberGenerator Rng = new();

    public float EyeHeight => Stance switch { StanceKind.Crouch => 1.12f, StanceKind.Prone => 0.42f, _ => 1.62f };
    public float CapsuleHeight => Stance switch { StanceKind.Crouch => 1.25f, StanceKind.Prone => 0.6f, _ => 1.8f };

    public Vector3 AimForward
    {
        get
        {
            var b = Basis.FromEuler(new Vector3(Pitch, Yaw, 0));
            return -b.Z;
        }
    }

    public Vector3 LeanOffset => GlobalBasis.X * Lean * 0.38f + Vector3.Down * Mathf.Abs(Lean) * 0.06f;
    public Vector3 EyePos => GlobalPosition + Vector3.Up * EyeHeight + LeanOffset;
    public Vector3 ChestPos => GlobalPosition + Vector3.Up * (Stance == StanceKind.Prone ? 0.3f : EyeHeight - 0.35f);
    public bool IsBlind => Time < FlashUntil;

    // ================================================================ setup
    public void Setup(OperatorDef op, int team, Side side, string name, bool isPlayer, int variant = 0)
    {
        Op = op; Team = team; Side = side; DisplayName = name; IsPlayer = isPlayer; Variant = variant;
        Name = (isPlayer ? "Player_" : "Bot_") + name.Replace(" ", "_");
        CollisionLayer = Layers.Actors;
        CollisionMask = Layers.World | Layers.Destructible | Layers.Actors;
        FloorMaxAngle = Mathf.DegToRad(50);
        FloorSnapLength = 0.3f;
        SafeMargin = 0.02f;
        Capsule = new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0) };
        AddChild(Capsule);
        BuildBody();
    }

    protected void BuildBody()
    {
        if (Body != null && GodotObject.IsInstanceValid(Body) && Body.GetParent() == this) Body.QueueFree();
        Hitboxes.Clear();
        Body = ModelFactory.BuildOperator(Op, !IsPlayer, Variant);
        AddChild(Body);
        Hips = F("Hips"); Torso = F("Torso"); Head = F("Head");
        ArmL = F("ArmL"); ArmR = F("ArmR"); LegL = F("LegL"); LegR = F("LegR");
        ForearmL = F("ForearmL"); ForearmR = F("ForearmR"); ShinL = F("ShinL"); ShinR = F("ShinR");
        WeaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.16f, 0.36f, -0.22f) };
        Torso?.AddChild(WeaponPivot);

        AddHitbox(Head, BodyPart.Head, new SphereShape3D { Radius = 0.15f }, new Vector3(0, 0.15f, 0));
        AddHitbox(Torso, BodyPart.Torso, new BoxShape3D { Size = new Vector3(0.46f, 0.58f, 0.3f) }, new Vector3(0, 0.26f, 0));
        AddHitbox(Hips, BodyPart.Torso, new BoxShape3D { Size = new Vector3(0.36f, 0.24f, 0.24f) }, Vector3.Zero);
        AddHitbox(ArmL, BodyPart.ArmL, new CapsuleShape3D { Radius = 0.075f, Height = 0.36f }, new Vector3(0, -0.14f, 0));
        AddHitbox(ArmR, BodyPart.ArmR, new CapsuleShape3D { Radius = 0.075f, Height = 0.36f }, new Vector3(0, -0.14f, 0));
        AddHitbox(ForearmL, BodyPart.ArmL, new CapsuleShape3D { Radius = 0.065f, Height = 0.36f }, new Vector3(0, -0.14f, 0));
        AddHitbox(ForearmR, BodyPart.ArmR, new CapsuleShape3D { Radius = 0.065f, Height = 0.36f }, new Vector3(0, -0.14f, 0));
        AddHitbox(LegL, BodyPart.LegL, new CapsuleShape3D { Radius = 0.1f, Height = 0.5f }, new Vector3(0, -0.21f, 0));
        AddHitbox(LegR, BodyPart.LegR, new CapsuleShape3D { Radius = 0.1f, Height = 0.5f }, new Vector3(0, -0.21f, 0));
        AddHitbox(ShinL, BodyPart.LegL, new CapsuleShape3D { Radius = 0.08f, Height = 0.5f }, new Vector3(0, -0.22f, 0));
        AddHitbox(ShinR, BodyPart.LegR, new CapsuleShape3D { Radius = 0.08f, Height = 0.5f }, new Vector3(0, -0.22f, 0));

        ExcludeRids = new Godot.Collections.Array<Rid> { GetRid() };
        foreach (var h in Hitboxes) ExcludeRids.Add(h.GetRid());

        if (IsPlayer) ModelFactory.SetLayerRecursive(Body, Layers.VisOwnBody);
    }

    Node3D F(string n) => Body.FindChild(n, true, false) as Node3D;

    void AddHitbox(Node3D parent, BodyPart part, Shape3D shape, Vector3 offset)
    {
        if (parent == null) return;
        var a = new Area3D { Name = "Hitbox_" + part, CollisionLayer = Layers.Hitboxes, CollisionMask = 0, Monitoring = false, Monitorable = true };
        a.AddChild(new CollisionShape3D { Shape = shape, Position = offset });
        a.SetMeta("actor", this);
        a.SetMeta("part", (int)part);
        parent.AddChild(a);
        Hitboxes.Add(a);
    }

    public void GiveLoadout(string primary, string secondary, string knife, string g1, string g2, bool useProfileCosmetics)
    {
        WeaponConfig Cfg(string id) => useProfileCosmetics ? Profile.Config(id) : RandomConfig(id);
        InvItem Skin(string id) => useProfileCosmetics ? Profile.SkinFor(id) : null;
        Weapons[0] = primary != null ? new WeaponState(primary, Cfg(primary), Skin(primary)) : null;
        Weapons[1] = secondary != null ? new WeaponState(secondary, Cfg(secondary), Skin(secondary)) : null;
        Weapons[2] = new WeaponState(knife ?? "knife_default", new WeaponConfig(), useProfileCosmetics ? Profile.EquippedKnife() : null);
        GadgetIds[0] = g1 ?? ""; GadgetIds[1] = g2 ?? "";
        GadgetCounts[0] = Catalog.Gadgets.TryGetValue(GadgetIds[0], out var a) ? a.Count : 0;
        GadgetCounts[1] = Catalog.Gadgets.TryGetValue(GadgetIds[1], out var b) ? b.Count : 0;
        if (g1 == g2 && GadgetCounts[1] > 0) { GadgetCounts[0] += GadgetCounts[1]; GadgetCounts[1] = 0; }
        Slot = Weapons[0] != null ? 0 : (Weapons[1] != null ? 1 : 2);
        OnWeaponChanged();
    }

    static WeaponConfig RandomConfig(string id)
    {
        var w = Catalog.Weapon(id);
        var c = new WeaponConfig();
        foreach (AttachType t in System.Enum.GetValues(typeof(AttachType)))
        {
            var opts = Catalog.AttachmentsFor(w, t).ToList();
            if (opts.Count > 0 && Rng.Randf() < 0.75f) c.Set(t, opts[Rng.RandiRange(0, opts.Count - 1)].Id);
        }
        return c;
    }

    /// <summary>Rebuilds the third-person held weapon.</summary>
    public virtual void OnWeaponChanged()
    {
        if (HeldModel != null && GodotObject.IsInstanceValid(HeldModel)) HeldModel.QueueFree();
        HeldModel = null;
        var w = Cur;
        if (w == null || WeaponPivot == null) return;
        HeldModel = ModelFactory.BuildWeapon(w.Def.Id, w.Config, w.Skin, true);
        WeaponPivot.AddChild(HeldModel);
        if (HeldModel.Flashlight != null) HeldModel.Flashlight.Visible = true;
        if (IsPlayer) ModelFactory.SetLayerRecursive(HeldModel, Layers.VisOwnBody);
        Reloading = false;
        SwitchEnd = Time + (w.IsMelee ? 0.35f : (w.IsPistolLike ? 0.45f : 0.65f));
        AdsT = 0;
        SoundBank.Play3D(w.IsMelee ? "knife_draw" : "draw", GlobalPosition + Vector3.Up, -8, 1, 15);
    }

    public void SwitchTo(int slot)
    {
        if (slot < 0 || slot > 2 || Weapons[slot] == null || slot == Slot || Busy) return;
        if (CarryingHostage != null && slot == 0) return; // hostage carriers only use secondary
        Slot = slot;
        OnWeaponChanged();
    }

    // ================================================================ movement
    protected void ApplyMovement(Vector3 wishDir, bool sprint, bool jump, StanceKind wantStance, float delta)
    {
        if (!Alive) return;
        // stance changes (check headroom when standing up)
        if (wantStance != Stance) TrySetStance(wantStance);

        float speed = Stance switch { StanceKind.Crouch => 2.3f, StanceKind.Prone => 0.95f, _ => 4.3f };
        Sprinting = sprint && Stance == StanceKind.Stand && !Ads && wishDir.Length() > 0.1f && !Busy && CarryingHostage == null;
        if (Sprinting) speed = 6.2f;
        if (Cur != null) speed *= Cur.Def.MoveMul;
        if (AdsT > 0.5f) speed *= 0.62f;
        if (CarryingHostage != null) speed *= 0.72f;
        if (CarryingBomb) speed *= 0.97f;
        if (Time < SlowUntil) speed *= SlowMul;
        if (Busy) speed = 0;

        var v = Velocity;
        var horiz = new Vector3(v.X, 0, v.Z);
        var target = wishDir.Normalized() * speed * Mathf.Min(1, wishDir.Length());
        float accel = IsOnFloor() ? (target.Length() > horiz.Length() ? 40f : 30f) : 6f;
        horiz = horiz.MoveToward(target, accel * delta);
        v.X = horiz.X; v.Z = horiz.Z;
        if (!IsOnFloor()) v.Y -= 15.5f * delta;
        else if (jump && Stance == StanceKind.Stand && !Busy)
        {
            v.Y = 5.4f;
            if (IsPlayer && Rng.Randf() < 0.3f) SoundBank.Play3D("grunt_jump", EyePos, -10, Rng.RandfRange(0.9f, 1.1f), 15, null, "Voice");
        }
        bool wasAir = !IsOnFloor();
        float fallSpeed = v.Y;
        Velocity = v;
        MoveAndSlide();
        if (wasAir && IsOnFloor() && fallSpeed < -6f) SoundBank.Play3D("land", GlobalPosition, -6, 1, 25);

        // footsteps
        if (IsOnFloor())
        {
            float hs = new Vector2(Velocity.X, Velocity.Z).Length();
            StepAccum += hs * delta;
            float stride = Sprinting ? 2.6f : 2.0f;
            if (StepAccum > stride && hs > 0.8f)
            {
                StepAccum = 0;
                float vol = Stance == StanceKind.Stand ? (Sprinting ? -4f : -10f) : -22f;
                SoundBank.Play3D("footstep", GlobalPosition, vol, Rng.RandfRange(0.85f, 1.15f), Sprinting ? 35 : 22);
                if (Match != null && Stance == StanceKind.Stand) Match.Noise(this, GlobalPosition, Sprinting ? 18 : 10);
            }
        }
    }

    public bool TrySetStance(StanceKind s)
    {
        if (s == Stance) return true;
        float newH = s switch { StanceKind.Crouch => 1.25f, StanceKind.Prone => 0.6f, _ => 1.8f };
        if (newH > CapsuleHeight)
        {
            // headroom check
            var space = GetWorld3D().DirectSpaceState;
            var q = new PhysicsShapeQueryParameters3D
            {
                Shape = new CapsuleShape3D { Radius = 0.3f, Height = newH },
                Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * (newH / 2 + 0.05f)),
                CollisionMask = Layers.Solid,
                Exclude = new Godot.Collections.Array<Rid> { GetRid() }
            };
            if (space.IntersectShape(q, 1).Count > 0) return false;
        }
        Stance = s;
        var cap = (CapsuleShape3D)Capsule.Shape;
        cap.Height = Mathf.Max(newH, cap.Radius * 2 + 0.01f);
        cap.Radius = s == StanceKind.Prone ? 0.28f : 0.32f;
        Capsule.Position = new Vector3(0, newH / 2, 0);
        return true;
    }

    // ================================================================ procedural body animation
    protected void AnimateBody(float delta)
    {
        if (Body == null || !Alive) return;
        float hs = new Vector2(Velocity.X, Velocity.Z).Length();
        _walkCycle += delta * hs * (Sprinting ? 2.0f : 2.6f);
        float swing = Mathf.Sin(_walkCycle) * Mathf.Clamp(hs / 4f, 0, 1.2f);

        // local velocity to decide forward/back stepping
        var localV = GlobalBasis.Inverse() * Velocity;
        float dirSign = localV.Z > 0.3f ? -1 : 1;

        // Bones hang down -Y; a positive X rotation swings a limb FORWARD (-Z), negative swings it back.
        // Knees therefore bend with a NEGATIVE shin rotation (foot goes behind the knee).
        float hipsY = 0.95f, hipsPitch = 0, thighBase = 0, shinBase = 0;
        if (Stance == StanceKind.Crouch) { hipsY = 0.6f; thighBase = 78; shinBase = -98; }
        if (Stance == StanceKind.Prone) { hipsY = 0.2f; hipsPitch = -85; }
        Hips.Position = Hips.Position.Lerp(new Vector3(0, hipsY, Stance == StanceKind.Prone ? 0.45f : 0), delta * 10);
        var hr = Hips.RotationDegrees;
        hr.X = Mathf.Lerp(hr.X, hipsPitch, delta * 10);
        Hips.RotationDegrees = hr;

        float legAmp = Stance == StanceKind.Prone ? 8 : (Stance == StanceKind.Crouch ? 18 : 30);
        float sL = swing * dirSign, sR = -swing * dirSign;
        LegL.RotationDegrees = new Vector3(thighBase + sL * legAmp, 0, 0);
        LegR.RotationDegrees = new Vector3(thighBase + sR * legAmp, 0, 0);
        // the knee folds most while the leg swings back through the stride
        float bend = Stance == StanceKind.Prone ? 10 : 45;
        ShinL.RotationDegrees = new Vector3(shinBase - Mathf.Max(0, -sL) * bend - Mathf.Abs(swing) * 6, 0, 0);
        ShinR.RotationDegrees = new Vector3(shinBase - Mathf.Max(0, -sR) * bend - Mathf.Abs(swing) * 6, 0, 0);

        // torso: pitch follows aim (prone compensates), lean rolls
        float aimPitchDeg = Mathf.RadToDeg(Pitch);
        float torsoPitch = Stance == StanceKind.Prone ? 75 + aimPitchDeg * 0.5f : aimPitchDeg * 0.35f;
        Torso.RotationDegrees = new Vector3(torsoPitch, 0, -Lean * 22);
        Head.RotationDegrees = new Vector3(Stance == StanceKind.Prone ? aimPitchDeg * 0.3f : aimPitchDeg * 0.4f, 0, 0);

        bool melee = Cur?.IsMelee ?? false;
        if (WeaponPivot != null)
        {
            float wp = Stance == StanceKind.Prone ? -torsoPitch + aimPitchDeg : aimPitchDeg - torsoPitch;
            WeaponPivot.RotationDegrees = Sprinting ? new Vector3(-25, 35, 0) : new Vector3(wp, 0, 0);
            WeaponPivot.Position = melee ? new Vector3(0.24f, 0.18f, -0.32f) : (Sprinting ? new Vector3(0.08f, 0.26f, -0.26f) : new Vector3(0.12f, 0.36f, -0.3f));
        }
        if (HeldModel != null) HeldModel.RotationDegrees = Reloading ? new Vector3(18, 0, 28) : Vector3.Zero;

        // arms: hands always solve onto the weapon (two-bone IK) so nothing ever flails backwards
        if (HeldModel != null && GodotObject.IsInstanceValid(HeldModel) && HeldModel.IsInsideTree())
        {
            if (melee)
            {
                RigIK.HoldOneHand(ArmR, ForearmR, HeldModel, Body, true);
                ArmL.RotationDegrees = new Vector3(15 + swing * 20, 0, -10);
                ForearmL.RotationDegrees = new Vector3(35, 0, 0);
            }
            else RigIK.HoldWeapon(ArmL, ForearmL, ArmR, ForearmR, HeldModel, Body);
        }
        else
        {
            ArmR.RotationDegrees = new Vector3(-swing * 20, 0, 8); ForearmR.RotationDegrees = new Vector3(15, 0, 0);
            ArmL.RotationDegrees = new Vector3(swing * 20, 0, -8); ForearmL.RotationDegrees = new Vector3(15, 0, 0);
        }
    }

    // ================================================================ firing
    /// <summary>Returns true if a shot/attack happened.</summary>
    public bool TryFire(Vector3 origin, Vector3 dir)
    {
        var w = Cur;
        if (!Alive || w == null || Busy) return false;
        float now = Time;
        if (Reloading || now < SwitchEnd || now < w.NextFire || Sprinting) return false;
        if (w.IsMelee) { MeleeAttack(origin, dir); return true; }
        if (w.Mag <= 0)
        {
            w.NextFire = now + 0.25f;
            SoundBank.Play3D("dry_fire", origin, -6, 1, 10);
            if (w.Reserve > 0) StartReload();
            return false;
        }
        w.Mag--;
        w.NextFire = now + w.FireInterval;
        float moveFactor = Mathf.Clamp(new Vector2(Velocity.X, Velocity.Z).Length() / 4f, 0, 1.5f);
        float stanceMul = Stance switch { StanceKind.Crouch => 0.8f, StanceKind.Prone => 0.6f, _ => 1f };
        float spread = Mathf.Lerp(w.HipSpread, w.AdsSpread, AdsT) * stanceMul * (1 + moveFactor * (AdsT > 0.5f ? 0.6f : 1.2f)) + Bloom;
        if (!IsOnFloor()) spread += 4f;
        if (w.HasLaser && AdsT < 0.5f) spread *= 0.85f;
        for (int i = 0; i < w.Def.Pellets; i++)
        {
            var d = Combat.Spread(dir, w.IsShotgun ? Mathf.Max(spread, w.HipSpread * 0.7f) : spread);
            Combat.FireRay(this, w, origin, d, i == 0);
        }
        float recoilMul = (AdsT > 0.5f ? 0.85f : 1f) * stanceMul;
        RecoilPitch += w.RecoilV * recoilMul;
        RecoilYaw += Rng.RandfRange(-w.RecoilH, w.RecoilH) * recoilMul;
        Bloom = Mathf.Min(Bloom + (w.Def.Auto ? 0.25f : 0.5f), 4f);
        var muzzlePos = HeldModel?.Muzzle?.GlobalPosition ?? origin;
        SoundBank.Play3D(w.ShotSound, muzzlePos, w.Quiet ? -6 : 2, Rng.RandfRange(0.94f, 1.06f), w.Quiet ? 25 : 140);
        if (!w.HidesFlash && !IsPlayer) Fx.MuzzleFlash(HeldModel?.Muzzle, w.IsShotgun);
        Match?.Noise(this, origin, w.Quiet ? 12 : 60);
        OnFired(w);
        if (IsPlayer) Profile.D.Stats.ShotsFired++;
        return true;
    }

    protected virtual void OnFired(WeaponState w) { }

    /// <summary>Quick knife swing without switching weapons (V). Used by players and bots.</summary>
    public bool QuickMelee(Vector3 origin, Vector3 dir)
    {
        var k = Weapons.Length > 2 ? Weapons[2] : null;
        if (!Alive || k == null || Busy || Reloading || Time < k.NextFire || Time < SwitchEnd) return false;
        k.NextFire = Time + 0.7f;
        SoundBank.Play3D("knife_swing", origin, -4, Rng.RandfRange(0.9f, 1.1f), 20);
        bool hit = Combat.Melee(this, origin, dir, k.Def.Damage, k.Def.Id);
        OnQuickMelee(hit);
        return true;
    }

    protected virtual void OnQuickMelee(bool hit) { }
    protected virtual void OnMelee(bool hit) { }

    void MeleeAttack(Vector3 origin, Vector3 dir)
    {
        var w = Cur;
        w.NextFire = Time + w.FireInterval;
        SoundBank.Play3D("knife_swing", origin, -4, Rng.RandfRange(0.9f, 1.1f), 20);
        bool hit = Combat.Melee(this, origin, dir, w.Def.Damage, w.Def.Id);
        OnMelee(hit);
    }

    public void StartReload()
    {
        var w = Cur;
        if (w == null || w.IsMelee || Reloading || w.Mag >= w.Def.MagSize || w.Reserve <= 0 || Busy) return;
        Reloading = true;
        Ads = false;
        float t = w.Def.ReloadTime * (w.Mag == 0 ? 1.15f : 1f);
        ReloadEnd = Time + t;
        OnReloadStart(w, t);
        SoundBank.Play3D("mag_out", GlobalPosition + Vector3.Up * 1.3f, -6, 1, 18);
        if (!IsPlayer && Rng.Randf() < 0.3f) Match?.Callout(this, "Reloading!");
    }

    protected virtual void OnReloadStart(WeaponState w, float duration) { }

    protected void UpdateTimers(float delta)
    {
        var w = Cur;
        if (Reloading && w != null && Time >= ReloadEnd)
        {
            Reloading = false;
            int need = w.Def.MagSize - w.Mag;
            int take = Mathf.Min(need, w.Reserve);
            w.Mag += take; w.Reserve -= take;
            SoundBank.Play3D(w.IsShotgun ? "pump" : "mag_in", GlobalPosition + Vector3.Up * 1.3f, -6, 1, 18);
        }
        // recoil recovery
        RecoilPitch = Mathf.MoveToward(RecoilPitch, 0, delta * (6f + RecoilPitch * 4f));
        RecoilYaw = Mathf.MoveToward(RecoilYaw, 0, delta * 5f);
        Bloom = Mathf.MoveToward(Bloom, 0, delta * 3.5f);
        Lean = Mathf.MoveToward(Lean, LeanTarget, delta * 6f);
        float adsSpeed = 1f / Mathf.Max(0.08f, w?.AdsTime ?? 0.2f);
        AdsT = Mathf.MoveToward(AdsT, Ads && !Reloading && !Sprinting && Time > SwitchEnd ? 1 : 0, delta * adsSpeed);
        if (HeldModel?.Flashlight != null) HeldModel.Flashlight.Visible = Alive;
    }

    // ================================================================ gadgets
    public bool UseGadget(int idx, Vector3 origin, Vector3 dir)
    {
        if (!Alive || idx < 0 || idx > 1 || GadgetCounts[idx] <= 0 || Busy) return false;
        if (Gadgets.Use(this, GadgetIds[idx], origin, dir))
        {
            GadgetCounts[idx]--;
            return true;
        }
        return false;
    }

    // ================================================================ damage & death
    public virtual void TakeDamage(float dmg, BodyPart part, Actor attacker, Vector3 point, Vector3 dir, DmgType type, string weaponId, float dist)
    {
        if (!Alive) return;
        if (Match != null && Match.InPrep) return;   // nobody can be hurt during prep
        if (Match != null && attacker != null && attacker != this && attacker.Team == Team && !Match.FriendlyFire) return;
        bool headshot = part == BodyPart.Head && type != DmgType.Explosion && type != DmgType.Fire;
        if (headshot) dmg = 999; // headshots are always a one tap
        else if (type is DmgType.Bullet or DmgType.Pellet or DmgType.Melee)
            dmg *= part switch { BodyPart.Torso => 1f, _ => 0.75f };
        Health -= dmg;
        LastDamageDir = dir;
        LastDamageTime = Time;
        if (attacker != null && attacker != this)
        {
            DamageFrom.TryGetValue(attacker, out var prev);
            DamageFrom[attacker] = prev + dmg;
        }
        if (type != DmgType.Fire)
        {
            Fx.Blood(point, -dir * 0.3f + dir, type == DmgType.Pellet ? 0.6f : 1f);
            // blood on the wall behind
            var space = GetWorld3D().DirectSpaceState;
            var q = PhysicsRayQueryParameters3D.Create(point, point + dir * 3f, Layers.Solid);
            var hit = space.IntersectRay(q);
            if (hit.Count > 0) Fx.BloodSplat((Vector3)hit["position"], (Vector3)hit["normal"], type == DmgType.Explosion ? 1.4f : 0.5f);
            // wound on the body part
            var partNode = PartNode(part);
            if (partNode != null && Fx.Gore) Fx.BloodSplat(point, -dir, 0.12f, partNode);
        }
        if (Health > 0 && Time - LastHurtSound > 0.4f)
        {
            LastHurtSound = Time;
            SoundBank.Play3D(Rng.Randf() < 0.5f ? "grunt_hurt" : "grunt_hurt2", EyePos, -2, Rng.RandfRange(0.85f, 1.15f), 30, null, "Voice");
        }
        OnDamaged(dmg, attacker, dir);
        if (attacker != null && attacker.IsPlayer && attacker != this) (attacker as PlayerController)?.HitMarker(Health <= 0, headshot);
        if (Health <= 0) Die(attacker, part, type, dir, weaponId, dist, headshot);
    }

    protected virtual void OnDamaged(float dmg, Actor attacker, Vector3 dir) { }

    public Node3D PartNode(BodyPart p) => p switch
    {
        BodyPart.Head => Head, BodyPart.Torso => Torso, BodyPart.ArmL => ArmL, BodyPart.ArmR => ArmR, BodyPart.LegL => LegL, _ => LegR
    };

    public virtual void Die(Actor killer, BodyPart part, DmgType type, Vector3 dir, string weaponId, float dist, bool headshot)
    {
        if (!Alive) return;
        Alive = false;
        Health = 0;
        Deaths++;
        Reloading = false; Busy = false;
        SoundBank.Play3D("grunt_death", EyePos, 0, Rng.RandfRange(0.85f, 1.1f), 40, null, "Voice");
        if (headshot) SoundBank.Play3D("headshot", EyePos, 2, 1, 40);
        if (killer != null && killer != this)
        {
            killer.Kills++;
            if (headshot) killer.Headshots++;
        }
        foreach (var kv in DamageFrom)
            if (kv.Key != killer && kv.Key != this && kv.Value >= 20 && GodotObject.IsInstanceValid(kv.Key)) kv.Key.Assists++;
        DamageFrom.Clear();
        if (CarryingHostage != null) { CarryingHostage.Drop(GlobalPosition); CarryingHostage = null; }

        // ----- gore
        var wdef = weaponId != null && Catalog.Weapons.ContainsKey(weaponId) ? Catalog.Weapons[weaponId] : null;
        bool heavy = wdef != null && (wdef.Id == "deagle" || wdef.Id == "vx12");
        if (Fx.Gore)
        {
            bool headGib = (headshot && type == DmgType.Pellet && dist < 7f) || (headshot && heavy && dist < 3.5f) || (type == DmgType.Explosion && dist < 2.2f && Rng.Randf() < 0.6f);
            if (headGib) DestroyHead(dir);
            if (type == DmgType.Explosion)
            {
                int limbs = dist < 2f ? 2 : (dist < 3.5f ? 1 : 0);
                var options = new List<BodyPart> { BodyPart.ArmL, BodyPart.ArmR, BodyPart.LegL, BodyPart.LegR };
                for (int i = 0; i < limbs && options.Count > 0; i++)
                {
                    var p = options[Rng.RandiRange(0, options.Count - 1)];
                    options.Remove(p);
                    Dismember(p, dir + Vector3.Up);
                }
            }
            else if (type == DmgType.Pellet && dist < 3.2f && part != BodyPart.Head && part != BodyPart.Torso)
                Dismember(part, dir);
        }

        Ragdoll(dir, type == DmgType.Explosion ? 9f : (type == DmgType.Pellet ? 5f : 2.5f), part);
        Match?.OnKilled(this, killer, weaponId, headshot);
        OnDeath();
    }

    protected virtual void OnDeath() { }

    void DestroyHead(Vector3 dir)
    {
        if (Head == null) return;
        var gp = Head.GlobalPosition + Vector3.Up * 0.15f;
        foreach (var n in new[] { "HeadMesh", "Visor", "Mask" })
            if (Head.FindChild(n, false, false) is Node3D m) m.Visible = false;
        if (Head.FindChild("Helmet", false, false) is MeshInstance3D helm && helm.Visible)
        {
            helm.Visible = false;
            var rb = Fx.Debris(gp + Vector3.Up * 0.05f, new Vector3(0.24f, 0.12f, 0.26f), helm.MaterialOverride, dir * 4 + Vector3.Up * 4, 8f);
        }
        var flesh = Mats.Std(new Color(0.45f, 0.03f, 0.03f), 0.45f);
        var dark = Mats.Std(new Color(0.25f, 0.01f, 0.01f), 0.5f);
        for (int i = 0; i < 7; i++)
            Fx.Debris(gp + new Vector3(Rng.RandfRange(-0.08f, 0.08f), Rng.RandfRange(-0.05f, 0.08f), Rng.RandfRange(-0.08f, 0.08f)),
                new Vector3(Rng.RandfRange(0.03f, 0.07f), Rng.RandfRange(0.03f, 0.06f), Rng.RandfRange(0.03f, 0.07f)), i % 2 == 0 ? flesh : dark,
                dir * Rng.RandfRange(2, 6) + new Vector3(Rng.RandfRange(-2, 2), Rng.RandfRange(1, 3), Rng.RandfRange(-2, 2)), 5f);
        Fx.Blood(gp, dir, 2.5f);
        Fx.Blood(gp, Vector3.Up, 1.2f);
        // stump
        ModelFactory.Sph(Head, "Stump", 0.07f, new Vector3(0, 0.07f, 0), dark, new Vector3(1, 0.5f, 1));
        var space = GetWorld3D().DirectSpaceState;
        for (int i = 0; i < 3; i++)
        {
            var d2 = (dir + new Vector3(Rng.RandfRange(-0.4f, 0.4f), Rng.RandfRange(-0.3f, 0.3f), Rng.RandfRange(-0.4f, 0.4f))).Normalized();
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(gp, gp + d2 * 4f, Layers.Solid));
            if (hit.Count > 0) Fx.BloodSplat((Vector3)hit["position"], (Vector3)hit["normal"], 1.0f);
        }
    }

    void Dismember(BodyPart part, Vector3 dir)
    {
        var limb = PartNode(part);
        if (limb == null || !GodotObject.IsInstanceValid(limb) || limb.GetParent() == null || part == BodyPart.Head || part == BodyPart.Torso) return;
        var gt = limb.GlobalTransform;
        var parent = limb.GetParent() as Node3D;
        // strip hitboxes from the limb
        foreach (var a in limb.FindChildren("Hitbox_*", "Area3D", true, false)) a.QueueFree();
        var rb = new RigidBody3D { CollisionLayer = Layers.Debris, CollisionMask = Layers.World | Layers.Destructible, Mass = 6 };
        Fx.Root.AddChild(rb);
        rb.GlobalTransform = gt;
        limb.GetParent().RemoveChild(limb);
        rb.AddChild(limb);
        limb.Transform = Transform3D.Identity;
        rb.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.08f, Height = 0.75f }, Position = new Vector3(0, -0.35f, 0) });
        rb.ApplyImpulse(dir.Normalized() * 30 + Vector3.Up * 15);
        rb.AngularVelocity = new Vector3(Rng.RandfRange(-10, 10), Rng.RandfRange(-10, 10), Rng.RandfRange(-10, 10));
        var dark = Mats.Std(new Color(0.3f, 0.01f, 0.01f), 0.5f);
        ModelFactory.Sph(limb, "LimbStump", 0.07f, Vector3.Zero, dark);
        if (parent != null) ModelFactory.Sph(parent, "Stump_" + part, 0.075f, limb.Transform.Origin == Vector3.Zero ? gt.Origin - parent.GlobalPosition : Vector3.Zero, dark);
        Fx.Blood(gt.Origin, dir, 1.8f);
        Fx.Track(rb, 25f);
    }

    void Ragdoll(Vector3 dir, float force, BodyPart part)
    {
        foreach (var h in Hitboxes) if (GodotObject.IsInstanceValid(h)) h.QueueFree();
        Hitboxes.Clear();
        Capsule.Disabled = true;
        CollisionLayer = 0;
        if (Body == null || Fx.Root == null) return;
        var flat = new Vector3(dir.X, 0, dir.Z).Normalized();
        if (flat.LengthSquared() < 0.01f) flat = -GlobalBasis.Z;
        // the gun drops as its own physics prop
        if (WeaponPivot != null && HeldModel != null && GodotObject.IsInstanceValid(HeldModel))
        {
            var hm = HeldModel; HeldModel = null;
            var wg = hm.GlobalTransform;
            var wrb = new RigidBody3D { CollisionLayer = Layers.Debris, CollisionMask = Layers.World, Mass = 3 };
            Fx.Root.AddChild(wrb);
            wrb.GlobalTransform = wg;
            hm.GetParent().RemoveChild(hm);
            wrb.AddChild(hm);
            hm.Transform = Transform3D.Identity;
            wrb.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.06f, 0.12f, 0.5f) } });
            wrb.LinearVelocity = Velocity;
            wrb.ApplyImpulse(flat * 4 + Vector3.Up * 2);
            Fx.Track(wrb, global::BreachProtocol.Ragdoll.Lifetime + 2f);
            if (IsPlayer) ModelFactory.SetLayerRecursive(hm, Layers.VisWorld);
        }
        if (IsPlayer) ModelFactory.SetLayerRecursive(Body, Layers.VisWorld);
        var body = Body;
        RemoveChild(body);
        Fx.Root.AddChild(body);
        body.GlobalTransform = GlobalTransform * body.Transform;
        // the body was just reparented: bone poses are preserved because GlobalTransform was restored above
        Corpse = global::BreachProtocol.Ragdoll.Create(body, Velocity, flat + Vector3.Up * 0.15f, force, part, PartNode(part));
        Body = null; Hips = Torso = Head = ArmL = ArmR = LegL = LegR = ForearmL = ForearmR = ShinL = ShinR = WeaponPivot = null;
        // blood pool after the body settles
        var corpse = Corpse;
        GetTree().CreateTimer(1.6f).Timeout += () =>
        {
            if (corpse == null || !GodotObject.IsInstanceValid(corpse) || Fx.Root == null) return;
            var space = corpse.GetWorld3D().DirectSpaceState;
            var p = corpse.Center + Vector3.Up * 0.3f;
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(p, p + Vector3.Down * 3, Layers.World));
            if (hit.Count > 0) Fx.BloodSplat((Vector3)hit["position"], Vector3.Up, 1.6f);
        };
    }

    public void ClearCorpse()
    {
        if (Corpse != null && GodotObject.IsInstanceValid(Corpse)) Corpse.QueueFree();
        Corpse = null;
    }

    /// <summary>Respawn / new round: fresh body + full health at transform.</summary>
    public virtual void Revive(Vector3 pos, float yaw)
    {
        ClearCorpse();
        Alive = true;
        Health = 100;
        Capsule.Disabled = false;
        CollisionLayer = Layers.Actors;
        Velocity = Vector3.Zero;
        Stance = StanceKind.Stand;
        TrySetStance(StanceKind.Stand);
        var cap = (CapsuleShape3D)Capsule.Shape; cap.Height = 1.8f; cap.Radius = 0.32f; Capsule.Position = new Vector3(0, 0.9f, 0);
        GlobalPosition = pos;
        Yaw = yaw; Pitch = 0; Rotation = new Vector3(0, yaw, 0);
        Lean = LeanTarget = 0; Ads = false; AdsT = 0; Reloading = false; Busy = false;
        CarryingBomb = false; CarryingHostage = null; FlashUntil = 0; SlowUntil = 0; InteractProgress = 0;
        ReinforcementsLeft = 2;
        DamageFrom.Clear();
        BuildBody();
        OnWeaponChanged();
        Visible = true;
    }

    public void RefillAmmo()
    {
        foreach (var w in Weapons) if (w != null) { w.Mag = w.Def.MagSize; w.Reserve = w.Def.MagSize * w.Def.ReserveMags; }
    }

    public void Flash(float strength)
    {
        float dur = 1.2f + 3.8f * strength;
        if (Time + dur > FlashUntil) { FlashUntil = Time + dur; FlashStrength = strength; }
    }
}
