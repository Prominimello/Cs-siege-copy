using Godot;

namespace BreachProtocol;

public static class Combat
{
    static readonly RandomNumberGenerator Rng = new();

    public static Vector3 Spread(Vector3 dir, float degrees)
    {
        if (degrees <= 0.001f) return dir;
        var up = Mathf.Abs(dir.Y) > 0.98f ? Vector3.Right : Vector3.Up;
        var right = dir.Cross(up).Normalized();
        var realUp = right.Cross(dir).Normalized();
        float r = Mathf.Tan(Mathf.DegToRad(degrees)) * Mathf.Sqrt(Rng.Randf());
        float a = Rng.Randf() * Mathf.Tau;
        return (dir + right * Mathf.Cos(a) * r + realUp * Mathf.Sin(a) * r).Normalized();
    }

    public static string SurfaceOf(GodotObject c) => c switch
    {
        Destructible d => d.Surface,
        Node n when n.HasMeta("surface") => (string)n.GetMeta("surface"),
        _ => "concrete"
    };

    /// <summary>Hitscan bullet with wood penetration.</summary>
    public static void FireRay(Actor shooter, WeaponState w, Vector3 origin, Vector3 dir, bool primaryPellet)
    {
        var space = shooter.GetWorld3D().DirectSpaceState;
        var exclude = new Godot.Collections.Array<Rid>(shooter.ExcludeRids);
        var from = origin;
        float dmgMul = 1f;
        Vector3 end = origin + dir * 250f;
        Vector3 lastPos = end;
        var type = w.IsShotgun ? DmgType.Pellet : DmgType.Bullet;
        for (int pen = 0; pen < 3; pen++)
        {
            var q = PhysicsRayQueryParameters3D.Create(from, end, Layers.Shootable, exclude);
            q.CollideWithAreas = true;
            q.CollideWithBodies = true;
            var hit = space.IntersectRay(q);
            if (hit.Count == 0) { lastPos = end; break; }
            var col = (GodotObject)hit["collider"];
            var pos = (Vector3)hit["position"];
            var nrm = (Vector3)hit["normal"];
            lastPos = pos;
            float dist = origin.DistanceTo(pos);
            float dmg = w.DamageAt(dist) * dmgMul;

            if (col is Area3D area && area.HasMeta("actor"))
            {
                var victim = area.GetMeta("actor").As<Actor>();
                if (victim != null && victim.Alive)
                {
                    var part = (BodyPart)(int)area.GetMeta("part");
                    victim.TakeDamage(dmg, part, shooter, pos, dir, type, w.Def.Id, dist);
                    if (shooter.IsPlayer) Profile.D.Stats.ShotsHit++;
                    SoundBank.Play3D(part == BodyPart.Head ? "headshot" : "impact_flesh", pos, -4, Rng.RandfRange(0.9f, 1.1f), 25);
                }
                break;
            }
            if (col is Area3D harea && harea.HasMeta("hostage"))
            {
                harea.GetMeta("hostage").As<Hostage>()?.TakeDamage(dmg, shooter);
                Fx.Blood(pos, dir, 0.8f);
                break;
            }
            if (col is GadgetBody gb)
            {
                gb.Damage(dmg, shooter);
                Fx.Impact(pos, nrm, "metal");
                break;
            }
            if (col is Destructible d)
            {
                bool stop = d.Damage(dmg, type, pos, dir, w.Def.DestructionPower);
                Fx.Impact(pos, nrm, d.Surface);
                if (GodotObject.IsInstanceValid(d) && d.IsInsideTree()) Fx.BulletHole(pos, nrm, d);
                if (primaryPellet) SoundBank.Play3D(d.Surface == "metal" ? "impact_metal" : "impact_wood", pos, -8, Rng.RandfRange(0.9f, 1.1f), 25);
                if (stop || d.Type == Destructible.Kind.Plate || (d.Cell != null && d.Cell.Reinforced)) break;
                exclude.Add(d.GetRid());
                from = pos + dir * 0.02f;
                dmgMul *= 0.6f;
                continue;
            }
            // solid world
            var surface = SurfaceOf(col);
            Fx.Impact(pos, nrm, surface);
            Fx.BulletHole(pos, nrm);
            if (primaryPellet) SoundBank.Play3D(surface == "metal" ? "impact_metal" : "impact_concrete", pos, -10, Rng.RandfRange(0.9f, 1.1f), 25);
            break;
        }
        if (primaryPellet && (!shooter.IsPlayer || Rng.Randf() < 0.5f))
        {
            var muzzle = shooter.IsPlayer ? (shooter as PlayerController)?.ViewMuzzle ?? origin : shooter.HeldModel?.Muzzle?.GlobalPosition ?? origin;
            if (Rng.Randf() < 0.4f) Fx.Tracer(muzzle, lastPos);
        }
        shooter.Match?.BulletWhiz(shooter, origin, lastPos);
    }

    public static bool Melee(Actor attacker, Vector3 origin, Vector3 dir, float dmg, string weaponId)
    {
        var space = attacker.GetWorld3D().DirectSpaceState;
        // a few rays in a small fan so melee is forgiving
        foreach (var off in new[] { 0f, -8f, 8f })
        {
            var d = dir.Rotated(Vector3.Up, Mathf.DegToRad(off));
            var q = PhysicsRayQueryParameters3D.Create(origin, origin + d * 2.0f, Layers.Shootable, attacker.ExcludeRids);
            q.CollideWithAreas = true;
            var hit = space.IntersectRay(q);
            if (hit.Count == 0) continue;
            var col = (GodotObject)hit["collider"];
            var pos = (Vector3)hit["position"];
            var nrm = (Vector3)hit["normal"];
            if (col is Area3D area && area.HasMeta("actor"))
            {
                var victim = area.GetMeta("actor").As<Actor>();
                if (victim == null || !victim.Alive) continue;
                var part = (BodyPart)(int)area.GetMeta("part");
                // backstab = kill
                bool back = victim.GlobalBasis.Z.Dot(-d) < -0.5f;
                victim.TakeDamage(back ? 200 : dmg, part, attacker, pos, d, DmgType.Melee, weaponId, 1);
                SoundBank.Play3D("knife_hit", pos, 0, Rng.RandfRange(0.9f, 1.1f), 25);
                return true;
            }
            if (col is Destructible des)
            {
                des.Damage(dmg, DmgType.Melee, pos, d);
                SoundBank.Play3D("impact_wood", pos, 0, 0.8f, 25);
                Fx.Impact(pos, nrm, des.Surface);
                return true;
            }
            if (col is GadgetBody gb) { gb.Damage(dmg, attacker); return true; }
            if (col is Area3D ha && ha.HasMeta("hostage")) continue;
            Fx.Impact(pos, nrm, SurfaceOf(col));
            SoundBank.Play3D("impact_concrete", pos, -4, 1.3f, 20);
            return true;
        }
        return false;
    }

    /// <summary>Radial explosion: damages actors (with line of sight check through wood), destroys wood, flings debris.</summary>
    public static void Explode(Actor owner, Vector3 pos, float radius, float maxDamage, string weaponId, bool breach = false, Vector3? facing = null)
    {
        Fx.Explosion(pos, radius);
        var root = Fx.Root;
        if (root == null) return;
        var space = root.GetWorld3D().DirectSpaceState;
        // wood
        var q = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = breach ? 1.5f : radius * 0.55f },
            Transform = new Transform3D(Basis.Identity, pos),
            CollisionMask = Layers.Destructible | Layers.Gadgets,
            CollideWithAreas = false
        };
        foreach (var r in space.IntersectShape(q, 32))
        {
            var c = (GodotObject)r["collider"];
            if (c is Destructible d && GodotObject.IsInstanceValid(d))
                d.Damage(maxDamage * 4, DmgType.Explosion, pos, (d.GlobalPosition - pos).Normalized());
            else if (c is GadgetBody g) g.Damage(999, owner);
        }
        // actors
        var match = owner?.Match ?? MatchController.Current;
        if (match != null)
        {
            foreach (var a in match.Actors)
            {
                if (!a.Alive) continue;
                var target = a.ChestPos;
                float dist = target.DistanceTo(pos);
                if (dist > radius) continue;
                if (facing.HasValue && (target - pos).Normalized().Dot(facing.Value) < 0.2f) continue;
                var los = space.IntersectRay(PhysicsRayQueryParameters3D.Create(pos + Vector3.Up * 0.1f, target, Layers.World));
                float mul = los.Count > 0 ? 0.35f : 1f;
                float dmg = maxDamage * mul * Mathf.Clamp(1 - dist / radius, 0, 1) * 1.15f;
                if (dmg < 2) continue;
                var dir = (target - pos).Normalized();
                a.TakeDamage(dmg, BodyPart.Torso, owner, target, dir, DmgType.Explosion, weaponId, dist);
                a.Velocity += dir * 4f * (1 - dist / radius);
            }
            match.Hostage?.ExplosionNear(pos, radius, maxDamage, owner);
        }
        var floor = space.IntersectRay(PhysicsRayQueryParameters3D.Create(pos + Vector3.Up * 0.3f, pos + Vector3.Down * 1.5f, Layers.World));
        if (floor.Count > 0) Fx.Scorch((Vector3)floor["position"], (Vector3)floor["normal"], 2.2f);
    }
}
