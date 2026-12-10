using Godot;
using System.Linq;

namespace BreachProtocol;

public struct BotOrder
{
    public Vector3 Goal;        // where to go
    public bool Hold;           // stop at goal and watch
    public bool Interact;       // hold interact once at goal
    public Vector3? Look;       // where to watch while holding
    public float Tolerance;     // how close counts as "arrived"
    public bool Urgent;         // sprint / ignore investigating noises
    public bool Walk;           // move slowly and quietly (clearing rooms, approaching a site)
}

/// <summary>
/// Default AI used for every non-player combatant. Works for any team size or mode:
/// the MatchController hands out orders (BotOrder), the brain handles perception, aiming, movement and fighting.
/// </summary>
public partial class BotBrain : Actor
{
    public NavigationAgent3D Agent;
    public Actor Target;
    float _reactUntil;
    Vector3 _lastKnown;
    float _lastSeen = -100;
    float _perceiveTimer, _repathTimer, _strafeTimer, _stuckTimer, _decideTimer;
    float _strafeDir = 1;
    Vector3 _stuckRef;
    bool _aimHead;
    Vector3 _aimNoise;
    float _crouchUntil;
    public BotOrder Order;
    Vector3 _investigate;
    float _investigateUntil;
    Destructible _breakTarget;
    float _gadgetCooldown;
    bool _usedObjectiveGadget;
    public bool Frozen;
    public static string DebugName;
    Vector3 _currentGoal;
    float _aggression = 0.5f, _obstacleTimer;
    bool _chase;

    // difficulty
    float _reaction = 0.45f, _turnSpeed = 300, _accuracy = 2.5f, _headChance = 0.25f;

    public override void _Ready()
    {
        Agent = new NavigationAgent3D { PathDesiredDistance = 0.7f, TargetDesiredDistance = 0.9f, PathMaxDistance = 3f, Radius = 0.4f, Height = 1.8f, AvoidanceEnabled = false };
        AddChild(Agent);
        int d = Profile.D.Settings.BotDifficulty;
        _reaction = new[] { 0.75f, 0.45f, 0.28f, 0.17f }[d];
        _turnSpeed = new[] { 170f, 290f, 450f, 700f }[d];
        _accuracy = new[] { 4.5f, 2.6f, 1.5f, 0.8f }[d];
        _headChance = new[] { 0.08f, 0.22f, 0.4f, 0.6f }[d];
        _stuckRef = GlobalPosition;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        UpdateTimers(dt);
        if (!Alive || Match == null) return;
        if (Match.State == MatchController.Phase.MatchEnd) { ApplyMovement(Vector3.Zero, false, false, Stance, dt); return; }
        float now = Time;

        _perceiveTimer -= dt;
        if (_perceiveTimer <= 0) { _perceiveTimer = 0.12f + Rng.Randf() * 0.06f; Perceive(); }

        _decideTimer -= dt;
        if (_decideTimer <= 0) { _decideTimer = 0.4f; Order = Match.GetOrder(this); }

        bool canSeeTarget = Target != null && Target.Alive && now - _lastSeen < 0.15f;
        bool engaged = canSeeTarget && now >= _reactUntil && !IsBlind && !Match.InPrep;

        // ---------------- choose where to go
        Vector3 goal = Order.Goal;
        bool hold = Order.Hold;
        if (!Order.Urgent)
        {
            // only aggressive bots (or ones with no position to hold) chase a contact they lost sight of
            if (Target != null && !canSeeTarget && _chase && now - _lastSeen < 5f && _lastKnown.DistanceTo(GlobalPosition) < 25f) { goal = _lastKnown; hold = false; }
            else if (now < _investigateUntil) { goal = _investigate; hold = false; }
        }
        if (Frozen) hold = true;

        Vector3 wish = Vector3.Zero;
        float distToGoal = new Vector2(goal.X - GlobalPosition.X, goal.Z - GlobalPosition.Z).Length();
        bool arrived = distToGoal < Mathf.Max(0.9f, Order.Tolerance);
        if (!Frozen && !(hold && arrived) && !Busy)
        {
            _repathTimer -= dt;
            if (_repathTimer <= 0 || _currentGoal.DistanceTo(goal) > 1.5f)
            {
                _repathTimer = 0.6f;
                _currentGoal = goal;
                Agent.TargetPosition = goal;
            }
            if (!Agent.IsNavigationFinished())
            {
                var next = Agent.GetNextPathPosition();
                var d = next - GlobalPosition; d.Y = 0;
                if (d.Length() > 0.05f) wish = d.Normalized();
            }
            else if (!arrived)
            {
                var d = goal - GlobalPosition; d.Y = 0;
                if (d.Length() > 0.2f) wish = d.Normalized();
            }
        }

        // ---------------- clear wooden obstacles in the way (barricades, boards, soft walls)
        _obstacleTimer -= dt;
        if (_obstacleTimer <= 0 && wish.LengthSquared() > 0.1f && !engaged)
        {
            _obstacleTimer = 0.25f;
            CheckObstacle(wish);
        }
        if (_breakTarget != null && GodotObject.IsInstanceValid(_breakTarget) && _breakTarget.Health > 0 && !engaged)
        {
            var flat = _breakTarget.GlobalPosition - GlobalPosition; flat.Y = 0;
            if (flat.Length() < 1.5f) wish = Vector3.Zero;      // stand and hit it
            else wish = flat.Normalized();
        }
        else if (Order.Walk && !engaged) wish *= 0.55f;

        // ---------------- combat movement
        if (engaged)
        {
            _strafeTimer -= dt;
            if (_strafeTimer <= 0)
            {
                _strafeTimer = Rng.RandfRange(0.4f, 1.2f);
                _strafeDir = Rng.Randf() < 0.5f ? -1 : 1;
                if (Rng.Randf() < 0.18f && Profile.D.Settings.BotDifficulty > 0) _crouchUntil = now + Rng.RandfRange(0.8f, 2f);
            }
            var right = GlobalBasis.X;
            float dist = Target.GlobalPosition.DistanceTo(GlobalPosition);
            var keep = Cur != null && Cur.IsMelee ? (Target.GlobalPosition - GlobalPosition).Normalized() : Vector3.Zero;
            wish = Order.Hold && arrived ? right * _strafeDir * 0.4f : (right * _strafeDir * 0.8f + wish * 0.3f + keep);
            if (CarryingHostage != null || Busy) wish = Vector3.Zero;
            if (dist < 3f && Cur != null && !Cur.IsMelee) wish -= (Target.GlobalPosition - GlobalPosition).Normalized() * 0.3f;
        }

        // ---------------- stuck handling (break wood in the way)
        _stuckTimer += dt;
        if (_stuckTimer > 1.2f)
        {
            bool tryingToMove = wish.LengthSquared() > 0.1f && !engaged;
            if (tryingToMove && GlobalPosition.DistanceTo(_stuckRef) < 0.35f) HandleStuck(wish);
            _stuckTimer = 0;
            _stuckRef = GlobalPosition;
        }

        // ---------------- aiming
        Vector3 lookAt;
        if (_breakTarget != null && GodotObject.IsInstanceValid(_breakTarget) && _breakTarget.Health > 0 && !engaged)
            lookAt = _breakTarget.GlobalPosition;
        else if (engaged)
        {
            var aimPoint = _aimHead ? Target.EyePos + Vector3.Down * 0.05f : Target.ChestPos;
            lookAt = aimPoint + _aimNoise;
            _aimNoise = _aimNoise.Lerp(Vector3.Zero, dt * 1.6f);
        }
        else if (canSeeTarget) lookAt = Target.ChestPos;
        else if (Order.Look.HasValue && (arrived || hold)) lookAt = Order.Look.Value;
        else if (Target != null && now - _lastSeen < 4f) lookAt = _lastKnown + Vector3.Up * 1.4f;
        else if (wish.LengthSquared() > 0.01f) lookAt = EyePos + new Vector3(wish.X, 0, wish.Z) * 5f;
        else lookAt = EyePos - GlobalBasis.Z * 5;
        AimTowards(lookAt, dt, engaged ? 1f : 0.6f);
        Rotation = new Vector3(0, Yaw, 0);

        // ---------------- shooting
        Ads = false;
        if (engaged)
        {
            float dist = Target.GlobalPosition.DistanceTo(GlobalPosition);
            var w = Cur;
            if (w != null && w.Mag <= 0 && !w.IsMelee && !Reloading)
            {
                if (dist < 10 && Slot == 0 && Weapons[1] != null && Weapons[1].Mag > 0) SwitchTo(1);
                else StartReload();
            }
            Ads = w != null && !w.IsMelee && !w.IsShotgun && dist > 12;
            var toTarget = ((_aimHead ? Target.EyePos : Target.ChestPos) - EyePos).Normalized();
            float err = Mathf.RadToDeg(AimForward.AngleTo(toTarget));
            float tol = Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(0.35f, dist)) * 1.4f, 1.2f, 10f);
            bool inRange = w == null || !w.IsMelee || dist < 2.2f;
            if (err < tol && inRange && w != null)
            {
                bool auto = w.Def.Auto && !w.IsMelee;
                if (auto && dist > 20 && Bloom > 0.8f) { } // burst control at range
                else
                {
                    var dir = Combat.Spread(AimForward, err * 0.3f + (_accuracy * (Ads ? 0.35f : 0.6f)) * (1 + Mathf.Clamp(dist / 40f, 0, 1)) * 0.5f);
                    if (TryFire(EyePos, dir))
                    {
                        // recoil disturbs the bot's aim; skill reduces it
                        _aimNoise += new Vector3(Rng.RandfRange(-1, 1), Rng.RandfRange(0, 1.2f), Rng.RandfRange(-1, 1)) * w.RecoilV * 0.04f * (4 - Profile.D.Settings.BotDifficulty) * 0.4f;
                    }
                }
            }
            // knife bots charge
            if (w != null && w.IsMelee && dist < 2.2f) TryFire(EyePos, toTarget);
        }
        else if (!Reloading && Cur != null && !Cur.IsMelee && Cur.Mag < Cur.Def.MagSize * 0.35f && Cur.Reserve > 0 && Time - _lastSeen > 2f) StartReload();
        else if (Slot == 1 && Weapons[0] != null && Weapons[0].Mag + Weapons[0].Reserve > 0 && Time - _lastSeen > 2.5f && CarryingHostage == null) SwitchTo(0);

        // break wood: melee when close (3 hits for boards), otherwise shoot it (slower)
        if (_breakTarget != null && GodotObject.IsInstanceValid(_breakTarget) && _breakTarget.Health > 0 && !engaged)
        {
            var toB = (_breakTarget.GlobalPosition - EyePos);
            toB.Y = Mathf.Clamp(toB.Y, -0.6f, 0.3f);
            bool facing = Mathf.RadToDeg(AimForward.AngleTo(toB.Normalized())) < 15;
            if (facing && toB.Length() < 1.9f) QuickMelee(EyePos, AimForward);
            else if (facing && toB.Length() < 3.5f && (Cur?.IsShotgun ?? false)) TryFire(EyePos, AimForward);
        }
        else _breakTarget = null;

        // ---------------- gadgets
        _gadgetCooldown -= dt;
        if (_gadgetCooldown <= 0 && !engaged) ConsiderGadgets(distToGoal);

        // ---------------- interact (plant / defuse / rescue)
        WantsInteract = Order.Interact && arrived && !engaged;

        var stance = now < _crouchUntil ? StanceKind.Crouch : StanceKind.Stand;
        bool sprint = !engaged && Order.Urgent && distToGoal > 6 && Target == null;
        ApplyMovement(Frozen ? Vector3.Zero : wish, sprint, false, stance, dt);
        if (Main.Verbose && DebugName != null && (DisplayName == DebugName || (DebugName == "atk" && Side == Side.Attack)) && (int)(now * 2) != (int)((now - dt) * 2))
        {
            string cols = "";
            for (int i = 0; i < GetSlideCollisionCount(); i++) { var c = GetSlideCollision(i); cols += $" [{(c.GetCollider() as Node)?.Name} n={c.GetNormal().Snapped(Vector3.One * 0.01f)}]"; }
            GD.Print($"DBG {DisplayName} pos={GlobalPosition.Snapped(Vector3.One * 0.01f)} wish={wish.Snapped(Vector3.One * 0.01f)} vel={Velocity.Snapped(Vector3.One * 0.01f)} floor={IsOnFloor()} next={Agent.GetNextPathPosition().Snapped(Vector3.One * 0.01f)}{cols}");
        }
        AnimateBody(dt);
    }

    void AimTowards(Vector3 point, float dt, float speedMul)
    {
        var d = point - EyePos;
        if (d.LengthSquared() < 0.0001f) return;
        float wantYaw = Mathf.Atan2(-d.X, -d.Z);
        float wantPitch = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length());
        if (IsBlind) { wantYaw += Mathf.Sin(Time * 3) * 0.8f; wantPitch = -0.3f; }
        float maxStep = Mathf.DegToRad(_turnSpeed * speedMul) * dt;
        float dy = Mathf.Wrap(wantYaw - Yaw, -Mathf.Pi, Mathf.Pi);
        // ease in when close for natural aim
        float yawStep = Mathf.Clamp(dy, -maxStep, maxStep) * Mathf.Clamp(Mathf.Abs(dy) * 6 + 0.25f, 0.25f, 1f);
        Yaw += yawStep;
        Pitch += Mathf.Clamp(wantPitch - Pitch, -maxStep, maxStep);
        Pitch = Mathf.Clamp(Pitch, -1.4f, 1.4f);
    }

    void Perceive()
    {
        if (IsBlind) { return; }
        var space = GetWorld3D().DirectSpaceState;
        Actor best = null; float bestD = 9999;
        var eye = EyePos;
        var fwd = AimForward;
        foreach (var e in Match.Actors)
        {
            if (!e.Alive || e == this || !Match.AreEnemies(this, e)) continue;
            var target = e.ChestPos;
            float d = eye.DistanceTo(target);
            if (d > 75) continue;
            var dir = (target - eye) / d;
            bool inFov = fwd.Dot(dir) > 0.2f || d < 4f;
            if (!inFov) continue;
            if (Match.SmokeBlocks(eye, target)) continue;
            if (RayBlocked(eye, target, Layers.Solid | Layers.Gadgets))
            {
                // try the head too (peekers)
                if (RayBlocked(eye, e.EyePos, Layers.Solid | Layers.Gadgets)) continue;
            }
            // dark / far / prone targets are harder to notice
            float noticeD = d * (e.Stance == StanceKind.Prone ? 1.8f : 1f);
            if (noticeD < bestD) { bestD = noticeD; best = e; }
        }
        if (best != null)
        {
            if (best != Target || Time - _lastSeen > 1.0f)
            {
                _reactUntil = Time + _reaction * Rng.RandfRange(0.8f, 1.3f) + (fwd.Dot((best.ChestPos - eye).Normalized()) < 0.7f ? 0.15f : 0);
                _aimHead = Rng.Randf() < _headChance;
                _chase = !Order.Hold || Rng.Randf() < _aggression * 0.5f;
                _aimNoise = new Vector3(Rng.RandfRange(-1, 1), Rng.RandfRange(-0.5f, 1), Rng.RandfRange(-1, 1)) * _accuracy * 0.12f * Mathf.Clamp(bestD / 15f, 0.4f, 2f);
            }
            Target = best;
            _lastSeen = Time;
            _lastKnown = best.GlobalPosition;
            Match.ShareIntel(this, best);
        }
        else if (Target != null && (!Target.Alive || Time - _lastSeen > 6f)) Target = null;
    }

    /// <summary>Teammate spotted someone; we know roughly where.</summary>
    public void Intel(Actor enemy)
    {
        if (Target == null || !Target.Alive)
        {
            _investigate = enemy.GlobalPosition;
            _investigateUntil = Time + 4f;
        }
    }

    public void HearNoise(Vector3 pos, float loudness)
    {
        if (Target != null && Time - _lastSeen < 3f) return;
        if (pos.DistanceTo(GlobalPosition) > loudness) return;
        if (Order.Hold && Rng.Randf() > _aggression * 0.6f) { _lastKnown = pos; return; }
        _investigate = pos;
        _investigateUntil = Time + Rng.RandfRange(2f, 5f);
    }

    /// <summary>Looks ahead along the path for wood (door barricades, window boards, soft walls) and marks it to break.</summary>
    void CheckObstacle(Vector3 wish)
    {
        if (_breakTarget != null && GodotObject.IsInstanceValid(_breakTarget) && _breakTarget.Health > 0) return;
        var dir = new Vector3(wish.X, 0, wish.Z).Normalized();
        foreach (float h in new[] { 0.6f, 1.25f })
        {
            var from = GlobalPosition + Vector3.Up * h;
            var hit = Probe(from, from + dir * 1.6f);
            if (hit == null) continue;
            if (hit.Cell != null && hit.Cell.Reinforced)
            {
                // attackers blow reinforced walls they need to pass; defenders never break their own reinforcements
                if (Side == Side.Attack && !Match.InPrep)
                {
                    int bi = System.Array.IndexOf(GadgetIds, "breach");
                    if (bi >= 0 && GadgetCounts[bi] > 0) UseGadget(bi, EyePos, (hit.GlobalPosition - EyePos).Normalized());
                }
                return;
            }
            if (hit.Type == Destructible.Kind.Plate) return;
            if (Side == Side.Defense && Match.InPrep) return;     // don't wreck your own setup
            _breakTarget = hit;
            return;
        }
    }

    Destructible Probe(Vector3 from, Vector3 to)
    {
        var q = PhysicsRayQueryParameters3D.Create(from, to, Layers.Solid, ExcludeRids);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count == 0) return null;
        return hit["collider"].As<GodotObject>() is Destructible d && d.Health > 0 ? d : null;
    }

    void HandleStuck(Vector3 wish)
    {
        var space = GetWorld3D().DirectSpaceState;
        var from = GlobalPosition + Vector3.Up * 1.0f;
        var q = PhysicsRayQueryParameters3D.Create(from, from + wish.Normalized() * 1.8f, Layers.Solid, ExcludeRids);
        var hit = space.IntersectRay(q);
        if (hit.Count > 0 && hit["collider"].As<GodotObject>() is Destructible d)
        {
            if (d.Cell != null && d.Cell.Reinforced)
            {
                int bi = System.Array.IndexOf(GadgetIds, "breach");
                if (bi >= 0 && GadgetCounts[bi] > 0) UseGadget(bi, EyePos, (d.GlobalPosition - EyePos).Normalized());
                Agent.TargetPosition = GlobalPosition + new Vector3(Rng.RandfRange(-3, 3), 0, Rng.RandfRange(-3, 3));
            }
            else _breakTarget = d;
            return;
        }
        // random nudge + repath
        Velocity += new Vector3(Rng.RandfRange(-3, 3), 0, Rng.RandfRange(-3, 3));
        _repathTimer = 0;
    }

    void ConsiderGadgets(float distToGoal)
    {
        _gadgetCooldown = Rng.RandfRange(2f, 4f);
        for (int i = 0; i < 2; i++)
        {
            if (GadgetCounts[i] <= 0) continue;
            var id = GadgetIds[i];
            switch (id)
            {
                case "barbwire":
                case "tripwire":
                    // defenders set traps near doorways around their objective during setup
                    if (Side == Side.Defense && Match.InPrep)
                    {
                        var door = Match.Map.DoorPoints.OrderBy(p => p.DistanceTo(GlobalPosition)).FirstOrDefault();
                        if (door != default && door.DistanceTo(GlobalPosition) < 3.5f)
                        {
                            var dir = (door - EyePos); dir.Y = 0;
                            UseGadget(i, EyePos, dir.Normalized());
                        }
                    }
                    break;
                case "claymore":
                    if (Side == Side.Attack && !Match.InPrep && distToGoal < 8 && Rng.Randf() < 0.3f) UseGadget(i, EyePos, -AimForward);
                    break;
                case "flash":
                case "flash_d":
                case "smoke":
                case "incendiary":
                    if (!_usedObjectiveGadget && !Match.InPrep && distToGoal < 12 && distToGoal > 4 && Rng.Randf() < 0.35f)
                    {
                        var dir = (Order.Goal + Vector3.Up * 1.5f - EyePos).Normalized();
                        var space = GetWorld3D().DirectSpaceState;
                        if (!RayBlocked(EyePos, EyePos + dir * 4f, Layers.Solid))
                        {
                            UseGadget(i, EyePos, (dir + Vector3.Up * 0.15f).Normalized());
                            _usedObjectiveGadget = true;
                        }
                    }
                    else if (Target != null && Time - _lastSeen < 2f && id == "incendiary" && Rng.Randf() < 0.3f)
                        UseGadget(i, EyePos, ((_lastKnown - EyePos).Normalized() + Vector3.Up * 0.2f).Normalized());
                    break;
            }
        }
    }

    public override void Revive(Vector3 pos, float yaw)
    {
        base.Revive(pos, yaw);
        Target = null; _lastSeen = -100; _investigateUntil = 0; _breakTarget = null; _usedObjectiveGadget = false;
        _aggression = Rng.RandfRange(0.15f, 0.85f);
        _stuckRef = pos; _decideTimer = 0;
        if (Agent != null) Agent.TargetPosition = pos;
    }

    protected override void OnDamaged(float dmg, Actor attacker, Vector3 dir)
    {
        if (attacker != null && attacker != this && (Target == null || Time - _lastSeen > 1f))
        {
            // turn towards whoever shot us
            _investigate = attacker.GlobalPosition;
            _investigateUntil = Time + 3f;
            var back = -dir; back.Y = 0;
            Yaw = Mathf.LerpAngle(Yaw, Mathf.Atan2(-back.X, -back.Z), 0.5f);
        }
    }
}
