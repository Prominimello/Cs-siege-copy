using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

public enum Side { Attack, Defense }
public enum Slot { Primary, Secondary, Melee }
public enum WeaponClass { Rifle, SMG, Shotgun, Marksman, Pistol, MachinePistol, HandCannon, Knife }
public enum AttachType { Sight, Barrel, Grip, Rail }
public enum Rarity { Unlock, Common, Rare, Elite, Legendary, Knife }
public enum GameMode { Bomb, Hostage, GunGame, Point }
public enum BodyPart { Head, Torso, ArmL, ArmR, LegL, LegR }

/// <summary>Physics layers (bit values) used everywhere.</summary>
public static class Layers
{
    public const uint World = 1;        // static level geometry
    public const uint Actors = 2;       // character capsules
    public const uint Hitboxes = 4;     // Area3D hitboxes on body parts
    public const uint Destructible = 8; // breakable wood / barricades
    public const uint Debris = 16;      // flying chunks (only collide with world)
    public const uint Gadgets = 32;     // placed gadgets (wire, claymore...)
    public const uint Shootable = World | Hitboxes | Destructible | Gadgets;
    public const uint Solid = World | Destructible;

    // Visual (render) layers
    public const uint VisWorld = 1;
    public const uint VisOwnBody = 2;   // the local player's own 3rd person body (hidden from own camera)
    public const uint VisViewModel = 4; // first person gun
}

public class AttachmentDef
{
    public string Id, Name;
    public AttachType Type;
    public float RecoilV = 1, RecoilH = 1, Spread = 1, AdsTime = 1, Damage = 1, Range = 1, Zoom = 1;
    public bool HidesFlash, Quiet, Laser, Flashlight;
    public string Desc;
}

public class WeaponDef
{
    public string Id, Name;
    public WeaponClass Class;
    public Slot Slot;
    public float Damage;            // body damage per bullet / pellet
    public float Rpm;               // rounds per minute
    public int MagSize;
    public int ReserveMags = 3;
    public float ReloadTime = 2.4f;
    public float RecoilV = 1f;      // degrees per shot (vertical)
    public float RecoilH = 0.3f;    // degrees per shot (horizontal random)
    public float HipSpread = 2.5f;  // degrees
    public float AdsSpread = 0.15f;
    public float FalloffStart = 25f, FalloffEnd = 45f, MinDamageMul = 0.65f;
    public int Pellets = 1;
    public float MoveMul = 1f;
    public float AdsTime = 0.22f;
    public bool Auto = true;
    public float DestructionPower = 1f;  // multiplier vs wood
    public float BaseZoom = 1.15f;       // iron sights zoom
    public HashSet<string> Allowed = new();
    public string Desc;
    public float Price;                  // unused for now (siege style no economy)
}

public class GadgetDef
{
    public string Id, Name, Desc;
    public Side Side;
    public int Count = 2;
    public Color Color = Colors.White;
}

public class OperatorDef
{
    public string Id, Name, Codename, Bio;
    public Side Side;
    public string[] Primaries, Secondaries, Gadgets;
    public Color Primary, Accent;
    public bool Playable = true;
}

public class SkinStyle
{
    public string Id, Name;
    public int Pattern;          // see skin shader for meaning
    public Color A = Colors.Gray, B = Colors.DarkGray, C = Colors.Black;
    public float Scale = 4f, Metal = 0.2f, Rough = 0.6f, Anim = 0f, Emission = 0f;
    public bool Animated => Anim > 0f;
}

public class SkinItem
{
    public string Id;            // weaponId:styleId
    public string WeaponId, StyleId;
    public Rarity Rarity;
    public int Price;            // for unlock skins
    public string CaseId;        // for spin skins
}

public class CharmDef
{
    public string Id, Name;
    public int Price;
    public int Shape;            // 0 die 1 skull 2 star 3 duck 4 heart 5 crown
    public Color Color;
}

public class CaseDef
{
    public string Id, Name, Desc;
    public int Price;
    public string KnifeId;
    public Color Color;
    public List<string> Items = new(); // skin item ids
}

public class MapDef
{
    public string Id, Name, Desc;
    public string[] Layout;
    public GameMode[] Modes;
    public Color Floor, Wall, Ground, Trim, Accent;
    public string Sky = "day";   // day, sunset, night, overcast, indoor
    public bool Arena;           // gun game style
}

/// <summary>Owned inventory instance (so each opened skin is unique like in CS).</summary>
public class InvItem
{
    public string Uid;
    public string ItemId;      // SkinItem id or knife id "knife:<knifeId>:<style>"
    public float Wear;         // 0..1 (cosmetic)
    public int Seed;           // pattern seed / doppler phase
    public long Time;
}

public class WeaponConfig
{
    public string Sight = "none", Barrel = "none", Grip = "none", Rail = "none";
    public string SkinUid = "";   // inventory uid ("" = default)
    public string Charm = "";

    public string Get(AttachType t) => t switch
    {
        AttachType.Sight => Sight, AttachType.Barrel => Barrel, AttachType.Grip => Grip, _ => Rail
    };
    public void Set(AttachType t, string v)
    {
        switch (t)
        {
            case AttachType.Sight: Sight = v; break;
            case AttachType.Barrel: Barrel = v; break;
            case AttachType.Grip: Grip = v; break;
            default: Rail = v; break;
        }
    }
}

public class OperatorLoadout
{
    public int Primary, Secondary;
    public int Gadget1 = 0, Gadget2 = 1;
}
