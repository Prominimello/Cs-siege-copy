using Godot;

namespace BreachProtocol;

/// <summary>Runtime state of one carried weapon (ammo + attachment-modified stats).</summary>
public class WeaponState
{
    public WeaponDef Def;
    public WeaponConfig Config;
    public InvItem Skin;
    public int Mag, Reserve;
    public float RecoilV, RecoilH, HipSpread, AdsSpread, AdsTime, Zoom, DamageMul = 1, RangeMul = 1;
    public bool Quiet, HidesFlash, HasLaser, HasLight;
    public float NextFire;
    public string Sight = "none";

    public bool IsMelee => Def.Slot == Slot.Melee;
    public bool IsShotgun => Def.Class == WeaponClass.Shotgun;
    public bool IsPistolLike => Def.Class is WeaponClass.Pistol or WeaponClass.HandCannon;

    public WeaponState(string weaponId, WeaponConfig cfg, InvItem skin)
    {
        Def = Catalog.Weapon(weaponId);
        Config = cfg ?? new WeaponConfig();
        Skin = skin;
        Mag = Def.MagSize;
        Reserve = Def.MagSize * Def.ReserveMags;
        Recalc();
    }

    public void Recalc()
    {
        RecoilV = Def.RecoilV; RecoilH = Def.RecoilH; HipSpread = Def.HipSpread; AdsSpread = Def.AdsSpread; AdsTime = Def.AdsTime;
        Zoom = Def.BaseZoom; DamageMul = 1; RangeMul = 1; Quiet = false; HidesFlash = false; HasLaser = false; HasLight = false;
        Sight = "none";
        if (IsMelee) return;
        foreach (AttachType t in System.Enum.GetValues(typeof(AttachType)))
        {
            var id = Config.Get(t);
            if (id == "none" || !Def.Allowed.Contains(id) || !Catalog.Attachments.TryGetValue(id, out var a)) continue;
            RecoilV *= a.RecoilV; RecoilH *= a.RecoilH; HipSpread *= a.Spread; AdsSpread *= Mathf.Lerp(1, a.Spread, 0.5f);
            AdsTime *= a.AdsTime; DamageMul *= a.Damage; RangeMul *= a.Range;
            if (t == AttachType.Sight) { Zoom = a.Zoom; Sight = id; }
            Quiet |= a.Quiet; HidesFlash |= a.HidesFlash; HasLaser |= a.Laser; HasLight |= a.Flashlight;
        }
    }

    public float FireInterval => 60f / Mathf.Max(1, Def.Rpm);

    public float DamageAt(float dist)
    {
        float fs = Def.FalloffStart * RangeMul, fe = Def.FalloffEnd * RangeMul;
        float t = Mathf.Clamp((dist - fs) / Mathf.Max(0.1f, fe - fs), 0, 1);
        return Def.Damage * DamageMul * Mathf.Lerp(1f, Def.MinDamageMul, t);
    }

    // per-gun file (assets/sounds/shot_<id>[_suppressed].ogg) wins over the per-class synth
    public string ShotSound => Quiet
        ? (SoundBank.HasFile($"shot_{Def.Id}_suppressed") ? $"shot_{Def.Id}_suppressed" : "shot_suppressed")
        : SoundBank.HasFile($"shot_{Def.Id}") ? $"shot_{Def.Id}" : ClassShotSound;

    string ClassShotSound => Def.Class switch
    {
        WeaponClass.Shotgun => "shot_shotgun",
        WeaponClass.SMG or WeaponClass.MachinePistol => "shot_smg",
        WeaponClass.Pistol => "shot_pistol",
        WeaponClass.HandCannon or WeaponClass.Marksman => "shot_heavy",
        _ => "shot_rifle"
    };

    /// <summary>Stat summary 0..1 for UI bars.</summary>
    public (float dmg, float rof, float control, float handling, float range) Bars()
    {
        float dmg = Mathf.Clamp(Def.Damage * Def.Pellets * DamageMul / 150f, 0, 1);
        float rof = Mathf.Clamp(Def.Rpm / 1100f, 0, 1);
        float control = Mathf.Clamp(1f - (RecoilV * 0.6f + RecoilH * 0.4f) / 3f, 0.02f, 1);
        float handling = Mathf.Clamp(1f - AdsTime / 0.4f + 0.2f, 0.05f, 1);
        float range = Mathf.Clamp(Def.FalloffEnd * RangeMul / 70f, 0.05f, 1);
        return (dmg, rof, control, handling, range);
    }
}
