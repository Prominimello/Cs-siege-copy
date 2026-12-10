using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>
/// Firing range: every weapon, dummies at 5–45 m (one strafes), wood/reinforced/window/door test walls.
/// Works on mobile too (first-person touch controls: look, fire, ADS, reload, inspect, swap).
/// </summary>
public partial class TestRange : Node3D
{
    public static TestRange I;
    public PlayerController Player;
    public MapInfo Map;
    public RangeHud Hud;
    Node3D _world, _fx;
    readonly List<RangeDummy> _dummies = new();
    public readonly List<string> AllGuns = new();
    public int GunIndex;
    public static string Dev;   // dev/test scripts: pose, ads, fire, inspect, crouch

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Pausable;
        SoundBank.I?.StopMusic();
        _world = new Node3D { Name = "World" };
        AddChild(_world);
        _fx = new Node3D { Name = "Fx" };
        _world.AddChild(_fx);
        Fx.Reset(_fx);
        Map = MapBuilder.Build("range", _world);

        AllGuns.AddRange(Catalog.Weapons.Values.Where(w => w.Slot != Slot.Melee).OrderBy(w => w.Slot).ThenBy(w => w.Name).Select(w => w.Id));

        // player
        var op = Catalog.DefaultOp(Side.Attack);
        Player = new PlayerController();
        Player.Setup(op, 0, Side.Attack, "You", true);
        AddChild(Player);
        var lo = Profile.Loadout(op.Id);
        Player.GiveLoadout(op.Primaries[Mathf.Clamp(lo.Primary, 0, op.Primaries.Length - 1)], op.Secondaries[Mathf.Clamp(lo.Secondary, 0, op.Secondaries.Length - 1)],
            Profile.EquippedKnifeWeaponId(), null, null, true);
        var spawn = Map.AttackSpawns.Count > 0 ? Map.AttackSpawns[0] : Vector3.Zero;
        Player.Revive(spawn + Vector3.Up * 0.1f, 0);
        Player.GiveLoadout(Player.Weapons[0]?.Def.Id, Player.Weapons[1]?.Def.Id, Profile.EquippedKnifeWeaponId(), null, null, true);
        GunIndex = Mathf.Max(0, AllGuns.IndexOf(Player.Weapons[0]?.Def.Id ?? AllGuns[0]));

        Hud = new RangeHud { Range = this };
        AddChild(Hud);
        Player.Hud = Hud;

        // dummies down range, facing the firing line
        float lineZ = Map.CellPos(0, 36).Z;
        var lanes = new[] { (5f, -10f), (10f, -5f), (15f, 0f), (25f, 5f), (35f, 9f), (45f, -2f), (20f, -12f) };
        foreach (var (dist, x) in lanes)
            AddDummy(new Vector3(x, 0.1f, lineZ - dist), false);
        AddDummy(new Vector3(0, 0.1f, lineZ - 12), true);
        // dummies behind the breach wall in the annex
        AddDummy(Map.CellPos(28, 25) + Vector3.Up * 0.1f, false);
        if (Dev != null) RunDev();
    }

    void RunDev()
    {
        var t = GetTree();
        TouchInput.Active = true;
        switch (Dev)
        {
            case "pose":
            case "crouch":
                var d = _dummies[0];
                Player.GlobalPosition = d.GlobalPosition + new Vector3(1.2f, 0, 2.6f);
                Player.Yaw = Mathf.Atan2(1.2f, 2.6f); Player.Pitch = -0.1f;
                if (Dev == "crouch") foreach (var x in _dummies) x.DevCrouch = true;
                break;
            case "ragdoll":
                Player.GlobalPosition = _dummies[0].GlobalPosition + new Vector3(2.5f, 0, 3.5f);
                Player.Yaw = Mathf.Atan2(2.5f, 3.5f); Player.Pitch = -0.45f;
                t.CreateTimer(1.5f).Timeout += () =>
                {
                    foreach (var x in _dummies) x.Die(Player, BodyPart.Torso, DmgType.Bullet, new Vector3(0.3f, 0, -1), "m4", 10, false);
                };
                t.CreateTimer(5.2f).Timeout += () =>
                {
                    foreach (var x in _dummies)
                    {
                        var r = x.Corpse;
                        if (r == null || !IsInstanceValid(r)) { GD.Print("RAGDOLL missing"); continue; }
                        string o = "";
                        foreach (var (a, b, knee) in new[] { ("LegL", "ShinL", true), ("LegR", "ShinR", true), ("ArmL", "ForearmL", false), ("ArmR", "ForearmR", false) })
                        {
                            var A = r.Parts[a].GlobalBasis; var B = r.Parts[b].GlobalBasis;
                            float bend = Mathf.RadToDeg((-A.Y).AngleTo(-B.Y));
                            float side = (-B.Y).Dot(A.Z);
                            bool ok = bend < 8 || (knee ? side > 0 : side < 0);
                            o += $"{b}:{bend:0}{(ok ? "ok" : "WRONG")} ";
                        }
                        GD.Print($"RAGDOLL core={r.Center} {o}");
                    }
                };
                break;
            case "ads": t.CreateTimer(2.5f).Timeout += () => TouchInput.Press("ads"); break;
            case "inspect": t.CreateTimer(2.5f).Timeout += () => TouchInput.Tap("inspect"); break;
            case "fire":
                Player.Yaw = 0.35f; Player.Pitch = 0.02f;
                t.CreateTimer(2.5f).Timeout += () => TouchInput.Press("fire");
                break;
        }
    }

    void AddDummy(Vector3 pos, bool strafer)
    {
        var d = new RangeDummy { Strafer = strafer, Home = pos };
        d.Setup(Catalog.DefaultOp(Side.Defense), 1, Side.Defense, $"Dummy {_dummies.Count + 1}", false, _dummies.Count % 4);
        AddChild(d);
        d.GiveLoadout(new[] { "ak47", "mp5", "pump" }[_dummies.Count % 3], "glock", "knife_default", null, null, false);
        d.Revive(pos, Mathf.Pi);
        _dummies.Add(d);
    }

    public override void _ExitTree()
    {
        if (I == this) I = null;
        TouchInput.Active = false;
        TouchInput.Reset();
        MapBuilder.ClearEvents();
        Ragdoll.ClearAll();
    }

    public override void _PhysicsProcess(double delta)
    {
        // infinite reserve ammo on the range
        foreach (var w in Player.Weapons) if (w != null && !w.IsMelee) w.Reserve = w.Def.MagSize * w.Def.ReserveMags;
        if (!Player.Alive) Player.Revive(Map.AttackSpawns[0] + Vector3.Up * 0.1f, 0);
    }

    /// <summary>Equip any gun from the catalog in the right slot, with the player's attachments and skin.</summary>
    public void Equip(string id)
    {
        var def = Catalog.Weapon(id);
        GunIndex = AllGuns.IndexOf(id);
        string prim = Player.Weapons[0]?.Def.Id, sec = Player.Weapons[1]?.Def.Id;
        if (def.Slot == Slot.Primary) prim = id; else sec = id;
        Player.GiveLoadout(prim, sec, Profile.EquippedKnifeWeaponId(), null, null, true);
        Player.SwitchTo(def.Slot == Slot.Primary ? 0 : 1);
        if (def.Slot != Slot.Primary) { Player.Slot = 1; Player.OnWeaponChanged(); }
    }

    public void CycleGun(int dir)
    {
        GunIndex = ((GunIndex + dir) % AllGuns.Count + AllGuns.Count) % AllGuns.Count;
        Equip(AllGuns[GunIndex]);
    }

    public void ResetTargets()
    {
        foreach (var d in _dummies) d.Revive(d.Home, Mathf.Pi);
        foreach (var w in Map.WallCells) { }
    }

    public void ReportHit(RangeDummy d, float dmg, BodyPart part, bool kill, Vector3 point)
    {
        float dist = Player.GlobalPosition.DistanceTo(d.GlobalPosition);
        Hud?.DamageNumber(point, part == BodyPart.Head ? "HEADSHOT" : $"{Mathf.RoundToInt(dmg)}", part == BodyPart.Head || kill);
        Hud?.SetLastHit($"{(Player.Cur?.Def.Name ?? "")}  ·  {part}  ·  {Mathf.RoundToInt(dmg)} dmg  ·  {dist:0.0} m{(kill ? "  ·  KILL" : "")}");
    }
}

/// <summary>Range target: a real operator body (hitboxes, gore, ragdoll) that never shoots and respawns.</summary>
public partial class RangeDummy : Actor
{
    public bool Strafer;
    public Vector3 Home;
    public bool DevCrouch;
    float _respawnAt = -1, _t;

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        UpdateTimers(dt);
        if (!Alive)
        {
            if (_respawnAt > 0 && Time > _respawnAt) { _respawnAt = -1; Revive(Home, Mathf.Pi); }
            return;
        }
        _t += dt;
        var wish = Vector3.Zero;
        if (Strafer)
        {
            float target = Home.X + Mathf.Sin(_t * 0.6f) * 6f;
            wish = new Vector3(Mathf.Clamp(target - GlobalPosition.X, -1, 1), 0, 0);
        }
        Yaw = Mathf.Pi; Pitch = 0; Rotation = new Vector3(0, Yaw, 0);
        ApplyMovement(DevCrouch ? new Vector3(0.3f, 0, 0) : wish, false, false, DevCrouch ? StanceKind.Crouch : StanceKind.Stand, dt);
        AnimateBody(dt);
    }

    public override void TakeDamage(float dmg, BodyPart part, Actor attacker, Vector3 point, Vector3 dir, DmgType type, string weaponId, float dist)
    {
        if (!Alive) return;
        float before = Health;
        base.TakeDamage(dmg, part, attacker, point, dir, type, weaponId, dist);
        float dealt = Mathf.Min(before, before - Health);
        if (part == BodyPart.Head && type is DmgType.Bullet or DmgType.Pellet) dealt = before;
        TestRange.I?.ReportHit(this, dealt, part, !Alive, point);
        if (!Alive) _respawnAt = Time + 4f;
    }
}
