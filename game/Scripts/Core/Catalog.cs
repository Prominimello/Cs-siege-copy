using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>
/// All game content lives here as plain data. Add a gun / skin / charm / case / operator by adding an entry.
/// Models are looked up by Id (see README "Asset swapping").
/// </summary>
public static class Catalog
{
    public static readonly Dictionary<string, WeaponDef> Weapons = new();
    public static readonly Dictionary<string, AttachmentDef> Attachments = new();
    public static readonly Dictionary<string, GadgetDef> Gadgets = new();
    public static readonly List<OperatorDef> Operators = new();
    public static readonly Dictionary<string, SkinStyle> Styles = new();
    public static readonly Dictionary<string, SkinItem> Skins = new();
    public static readonly Dictionary<string, CharmDef> Charms = new();
    public static readonly Dictionary<string, CaseDef> Cases = new();
    public static readonly Dictionary<string, string> KnifeNames = new()
    {
        { "knife_default", "Field Knife" },
        { "knife_hunting", "Hunting Knife" },
        { "knife_karambit", "Karambit" },
        { "knife_butterfly", "Butterfly Knife" },
    };
    public static readonly string[] KnifeStyles = { "fade", "doppler", "marble_fade", "tiger_tooth", "crimson_web", "slaughter", "inferno", "nebula", "night_ops" };
    public const int OperatorSlotsPerSide = 15;

    public static readonly Dictionary<Rarity, Color> RarityColors = new()
    {
        { Rarity.Unlock, new Color(0.62f, 0.68f, 0.72f) },
        { Rarity.Common, new Color(0.55f, 0.72f, 0.85f) },
        { Rarity.Rare, new Color(0.25f, 0.45f, 1f) },
        { Rarity.Elite, new Color(0.62f, 0.25f, 0.95f) },
        { Rarity.Legendary, new Color(0.95f, 0.3f, 0.2f) },
        { Rarity.Knife, new Color(1f, 0.82f, 0.2f) },
    };

    static bool _built;

    public static void Build()
    {
        if (_built) return;
        _built = true;
        BuildAttachments();
        BuildWeapons();
        BuildGadgets();
        BuildOperators();
        BuildStyles();
        BuildSkinsAndCases();
        BuildCharms();
    }

    static void A(string id, string name, AttachType t, string desc, float rv = 1, float rh = 1, float spread = 1, float ads = 1, float dmg = 1, float range = 1, float zoom = 1, bool hidesFlash = false, bool quiet = false, bool laser = false, bool light = false)
    {
        Attachments[id] = new AttachmentDef { Id = id, Name = name, Type = t, Desc = desc, RecoilV = rv, RecoilH = rh, Spread = spread, AdsTime = ads, Damage = dmg, Range = range, Zoom = zoom, HidesFlash = hidesFlash, Quiet = quiet, Laser = laser, Flashlight = light };
    }

    static void BuildAttachments()
    {
        // Sights: 3 normal (1x) + 2 magnified (1.5x)
        A("reddot", "Red Dot", AttachType.Sight, "Clean 1x dot. Fast target acquisition.", zoom: 1.25f, ads: 0.97f);
        A("holo", "Holographic", AttachType.Sight, "1x circle-dot reticle. Wide view.", zoom: 1.25f, ads: 1.0f, spread: 0.97f);
        A("reflex", "Mini Reflex", AttachType.Sight, "Tiny 1x reflex. Fastest ADS.", zoom: 1.2f, ads: 0.92f);
        A("acog15", "Combat 1.5x", AttachType.Sight, "1.5x magnified optic. Slower ADS, more stable.", zoom: 1.5f, ads: 1.14f, rv: 0.96f);
        A("prism15", "Prism 1.5x", AttachType.Sight, "Compact 1.5x prism with etched reticle.", zoom: 1.5f, ads: 1.1f, spread: 0.92f);
        // Barrels
        A("suppressor", "Suppressor", AttachType.Barrel, "Hides muzzle flash and sound. Slight damage and range loss.", dmg: 0.92f, range: 0.85f, hidesFlash: true, quiet: true, rv: 0.97f);
        A("flashhider", "Flash Hider", AttachType.Barrel, "Hides muzzle flash, small vertical recoil reduction.", rv: 0.93f, hidesFlash: true);
        A("compensator", "Compensator", AttachType.Barrel, "Strong vertical recoil reduction, more horizontal kick.", rv: 0.8f, rh: 1.1f);
        A("muzzlebrake", "Muzzle Brake", AttachType.Barrel, "Tames horizontal recoil. Loud.", rh: 0.68f, rv: 0.96f);
        // Grips
        A("vertical", "Vertical Grip", AttachType.Grip, "Reduces vertical recoil.", rv: 0.82f);
        A("angled", "Angled Grip", AttachType.Grip, "Faster aim down sights.", ads: 0.82f, rv: 0.94f);
        A("stubby", "Stubby Grip", AttachType.Grip, "Reduces horizontal recoil and hipfire spread.", rh: 0.78f, spread: 0.9f);
        // Rails
        A("flashlight", "Tactical Light", AttachType.Rail, "Lights up dark corners.", light: true);
        A("laser", "Laser Sight", AttachType.Rail, "Tighter hipfire spread.", spread: 0.7f, laser: true);
    }

    static readonly string[] AllSights = { "reddot", "holo", "reflex", "acog15", "prism15" };
    static readonly string[] OneX = { "reddot", "holo", "reflex" };
    static readonly string[] AllBarrels = { "suppressor", "flashhider", "compensator", "muzzlebrake" };
    static readonly string[] AllGrips = { "vertical", "angled", "stubby" };
    static readonly string[] AllRails = { "flashlight", "laser" };

    static WeaponDef W(string id, string name, WeaponClass c, Slot s, string desc, params string[][] allowed)
    {
        var w = new WeaponDef { Id = id, Name = name, Class = c, Slot = s, Desc = desc };
        foreach (var arr in allowed) foreach (var a in arr) w.Allowed.Add(a);
        Weapons[id] = w;
        return w;
    }

    static void BuildWeapons()
    {
        // ---------- Attack primaries ----------
        var m4 = W("m4", "M4A1", WeaponClass.Rifle, Slot.Primary, "Reliable 5.56 carbine. Does everything well.", AllSights, AllBarrels, AllGrips, AllRails);
        m4.Damage = 34; m4.Rpm = 790; m4.MagSize = 30; m4.RecoilV = 0.55f; m4.RecoilH = 0.28f; m4.ReloadTime = 2.4f; m4.HipSpread = 2.6f; m4.MoveMul = 0.93f;

        var p90 = W("p90", "P90", WeaponClass.SMG, Slot.Primary, "Bullpup PDW with a 50 round top-loaded magazine.", AllSights, new[] { "suppressor", "flashhider", "compensator" }, AllRails);
        p90.Damage = 23; p90.Rpm = 950; p90.MagSize = 50; p90.RecoilV = 0.32f; p90.RecoilH = 0.3f; p90.ReloadTime = 2.9f; p90.HipSpread = 1.8f; p90.MoveMul = 1.0f; p90.FalloffStart = 15; p90.FalloffEnd = 30; p90.AdsTime = 0.18f;

        var vx = W("vx12", "VX-12 Marksman", WeaponClass.Marksman, Slot.Primary, "High power semi-auto battle rifle. Hits like a truck, kicks like one too.", AllSights, AllBarrels, new[] { "vertical", "angled" }, AllRails);
        vx.Damage = 64; vx.Rpm = 380; vx.MagSize = 15; vx.Auto = false; vx.RecoilV = 1.7f; vx.RecoilH = 0.45f; vx.ReloadTime = 2.7f; vx.HipSpread = 3.4f; vx.AdsSpread = 0.05f; vx.FalloffStart = 40; vx.FalloffEnd = 70; vx.MinDamageMul = 0.8f; vx.MoveMul = 0.88f; vx.AdsTime = 0.28f; vx.DestructionPower = 1.6f; vx.BaseZoom = 1.2f;

        // ---------- Attack secondaries ----------
        var m1911 = W("m1911", "1911", WeaponClass.Pistol, Slot.Secondary, "Classic .45 single stack. Heavy hitter, small mag.", new[] { "reflex" }, new[] { "suppressor", "compensator" }, AllRails);
        m1911.Damage = 52; m1911.Rpm = 320; m1911.MagSize = 8; m1911.Auto = false; m1911.RecoilV = 1.4f; m1911.RecoilH = 0.3f; m1911.ReloadTime = 1.8f; m1911.HipSpread = 2.0f; m1911.FalloffStart = 15; m1911.FalloffEnd = 30; m1911.ReserveMags = 5; m1911.AdsTime = 0.15f; m1911.MoveMul = 1.05f;

        var glock = W("glock", "Glock 17", WeaponClass.Pistol, Slot.Secondary, "17 rounds of 9mm. Fast follow-ups.", new[] { "reflex", "reddot" }, new[] { "suppressor", "flashhider", "compensator" }, AllRails);
        glock.Damage = 30; glock.Rpm = 420; glock.MagSize = 17; glock.Auto = false; glock.RecoilV = 0.85f; glock.RecoilH = 0.3f; glock.ReloadTime = 1.7f; glock.HipSpread = 1.8f; glock.FalloffStart = 15; glock.FalloffEnd = 28; glock.ReserveMags = 4; glock.AdsTime = 0.14f; glock.MoveMul = 1.05f;

        var mac = W("mac10", "MAC-10", WeaponClass.MachinePistol, Slot.Secondary, "Machine pistol. Bullet hose for close quarters.", new[] { "reddot", "reflex" }, new[] { "suppressor" }, new[] { "vertical", "stubby" }, new[] { "laser" });
        mac.Damage = 21; mac.Rpm = 1100; mac.MagSize = 30; mac.RecoilV = 0.45f; mac.RecoilH = 0.45f; mac.ReloadTime = 2.1f; mac.HipSpread = 2.0f; mac.FalloffStart = 10; mac.FalloffEnd = 22; mac.MinDamageMul = 0.55f; mac.MoveMul = 1.03f; mac.AdsTime = 0.16f;

        // ---------- Defense primaries ----------
        var ak = W("ak47", "AK-47", WeaponClass.Rifle, Slot.Primary, "7.62 workhorse. High damage, wild recoil.", AllSights, AllBarrels, AllGrips, AllRails);
        ak.Damage = 41; ak.Rpm = 640; ak.MagSize = 30; ak.RecoilV = 0.78f; ak.RecoilH = 0.42f; ak.ReloadTime = 2.6f; ak.HipSpread = 2.9f; ak.MoveMul = 0.92f; ak.DestructionPower = 1.2f;

        var pump = W("pump", "SG-12 Pump", WeaponClass.Shotgun, Slot.Primary, "12 gauge pump. Opens walls and heads.", OneX, AllRails);
        pump.Damage = 19; pump.Pellets = 8; pump.Rpm = 75; pump.MagSize = 7; pump.Auto = false; pump.RecoilV = 4.5f; pump.RecoilH = 1f; pump.ReloadTime = 3.2f; pump.HipSpread = 4.5f; pump.AdsSpread = 3.2f; pump.FalloffStart = 6; pump.FalloffEnd = 16; pump.MinDamageMul = 0.25f; pump.ReserveMags = 4; pump.DestructionPower = 3.5f; pump.MoveMul = 0.95f;

        var mp5 = W("mp5", "MP5", WeaponClass.SMG, Slot.Primary, "Smooth 9mm SMG. Very controllable.", AllSights, new[] { "suppressor", "flashhider", "compensator" }, AllGrips, AllRails);
        mp5.Damage = 27; mp5.Rpm = 800; mp5.MagSize = 30; mp5.RecoilV = 0.3f; mp5.RecoilH = 0.22f; mp5.ReloadTime = 2.3f; mp5.HipSpread = 1.9f; mp5.FalloffStart = 15; mp5.FalloffEnd = 30; mp5.MoveMul = 1.0f; mp5.AdsTime = 0.18f;

        // ---------- Defense secondaries (+ glock shared) ----------
        var deagle = W("deagle", "Desert Eagle", WeaponClass.HandCannon, Slot.Secondary, ".50 AE hand cannon.", new[] { "reflex", "reddot" }, new[] { "compensator", "muzzlebrake" }, new[] { "laser" });
        deagle.Damage = 72; deagle.Rpm = 170; deagle.MagSize = 7; deagle.Auto = false; deagle.RecoilV = 3.2f; deagle.RecoilH = 0.8f; deagle.ReloadTime = 2.1f; deagle.HipSpread = 2.8f; deagle.FalloffStart = 20; deagle.FalloffEnd = 40; deagle.ReserveMags = 4; deagle.AdsTime = 0.18f; deagle.DestructionPower = 1.4f;

        var sawn = W("sawedoff", "Sawed-Off", WeaponClass.Shotgun, Slot.Secondary, "Two barrels, zero manners.", new[] { "laser" });
        sawn.Damage = 18; sawn.Pellets = 10; sawn.Rpm = 300; sawn.MagSize = 2; sawn.Auto = false; sawn.RecoilV = 6f; sawn.RecoilH = 1.5f; sawn.ReloadTime = 2.4f; sawn.HipSpread = 6.5f; sawn.AdsSpread = 5.5f; sawn.FalloffStart = 4; sawn.FalloffEnd = 10; sawn.MinDamageMul = 0.2f; sawn.ReserveMags = 8; sawn.DestructionPower = 4f;

        // ---------- Melee ----------
        foreach (var k in KnifeNames)
        {
            var kn = W(k.Key, k.Value, WeaponClass.Knife, Slot.Melee, "Melee. Two slashes, or one to the head.");
            kn.Damage = 55; kn.Rpm = 110; kn.MagSize = 0; kn.Auto = true; kn.MoveMul = 1.1f; kn.RecoilV = 0; kn.RecoilH = 0;
        }
    }

    static void G(string id, string name, Side s, int count, Color c, string desc) =>
        Gadgets[id] = new GadgetDef { Id = id, Name = name, Side = s, Count = count, Color = c, Desc = desc };

    static void BuildGadgets()
    {
        G("flash", "Flashbang", Side.Attack, 2, new Color(0.9f, 0.9f, 0.85f), "Blinds anyone looking at it.");
        G("breach", "Breach Charge", Side.Attack, 2, new Color(0.85f, 0.55f, 0.15f), "Stick to wood walls, barricades or reinforcements and detonate. Reinforced walls need 2.");
        G("claymore", "Claymore", Side.Attack, 1, new Color(0.35f, 0.42f, 0.25f), "Laser tripped directional mine.");
        G("smoke", "Smoke Grenade", Side.Attack, 2, new Color(0.6f, 0.6f, 0.6f), "Thick smoke screen for 12 seconds.");
        G("barbwire", "Barbed Wire", Side.Defense, 2, new Color(0.55f, 0.55f, 0.5f), "Slows and damages anyone walking through.");
        G("flash_d", "Flashbang", Side.Defense, 2, new Color(0.9f, 0.9f, 0.85f), "Blinds anyone looking at it.");
        G("incendiary", "Incinerator", Side.Defense, 1, new Color(0.95f, 0.35f, 0.1f), "Bursts into a pool of fire for 7 seconds.");
        G("tripwire", "Trip Wire", Side.Defense, 2, new Color(0.7f, 0.2f, 0.2f), "Wire between two points, explodes when crossed.");
    }

    static void BuildOperators()
    {
        Operators.Add(new OperatorDef
        {
            Id = "vanguard", Name = "VANGUARD", Codename = "VNG", Side = Side.Attack,
            Bio = "Generic assault operator. Breaches, clears, extracts.",
            Primaries = new[] { "m4", "p90", "vx12" }, Secondaries = new[] { "m1911", "glock", "mac10" },
            Gadgets = new[] { "flash", "breach", "claymore", "smoke" },
            Primary = new Color(0.25f, 0.3f, 0.22f), Accent = new Color(0.95f, 0.6f, 0.15f)
        });
        Operators.Add(new OperatorDef
        {
            Id = "bulwark", Name = "BULWARK", Codename = "BLW", Side = Side.Defense,
            Bio = "Generic defensive operator. Holds the line, denies the push.",
            Primaries = new[] { "ak47", "pump", "mp5" }, Secondaries = new[] { "glock", "deagle", "sawedoff" },
            Gadgets = new[] { "barbwire", "flash_d", "incendiary", "tripwire" },
            Primary = new Color(0.18f, 0.22f, 0.3f), Accent = new Color(0.25f, 0.7f, 0.95f)
        });
    }

    static void S(string id, string name, int pattern, Color a, Color b, Color c, float scale = 4, float metal = 0.2f, float rough = 0.6f, float anim = 0, float emission = 0)
    {
        Styles[id] = new SkinStyle { Id = id, Name = name, Pattern = pattern, A = a, B = b, C = c, Scale = scale, Metal = metal, Rough = rough, Anim = anim, Emission = emission };
    }

    static Color H(string hex) => new Color(hex);

    static void BuildStyles()
    {
        // pattern ids: 0 solid, 1 camo, 2 stripes, 3 hex/carbon, 4 fade, 5 doppler, 6 animated flow, 7 marble, 8 animated circuit, 9 pixel camo, 10 animated fire, 11 gem
        S("default", "Factory", 0, H("2b2d30"), H("1d1e20"), H("111111"), metal: 0.55f, rough: 0.45f);
        // Unlockables (shared across all guns)
        S("desert", "Desert Tan", 1, H("b59b72"), H("8d7550"), H("cdb894"), 3f);
        S("woodland", "Woodland", 1, H("4a5a32"), H("2e3421"), H("6b5a3a"), 3.5f);
        S("urban_digital", "Urban Digital", 9, H("8a8f96"), H("4d5258"), H("2b2f33"), 10f);
        // Common
        S("slate", "Slate", 0, H("3b4654"), H("2b333d"), H("1a1f25"), metal: 0.3f, rough: 0.5f);
        S("olive_drab", "Olive Drab", 0, H("4f5734"), H("3a4027"), H("22261a"), rough: 0.75f);
        S("sandstorm", "Sandstorm", 1, H("c9a86a"), H("a27f48"), H("e4cfa0"), 5f);
        S("arctic", "Arctic", 1, H("e8edf2"), H("aab6c2"), H("6e7c8a"), 4f);
        S("gunmetal", "Gunmetal", 0, H("50555c"), H("2d3035"), H("000000"), metal: 0.85f, rough: 0.3f);
        S("rust", "Oxidized", 7, H("8c4a28"), H("4d2a18"), H("b8733e"), 3f, 0.4f, 0.8f);
        // Rare
        S("tiger", "Tiger Strike", 2, H("e88a1a"), H("1a1208"), H("f7c15a"), 6f, 0.3f, 0.5f);
        S("carbon", "Carbon Weave", 3, H("1c1c1e"), H("303034"), H("0a0a0a"), 18f, 0.5f, 0.35f);
        S("crimson_web", "Crimson Web", 2, H("8c0f14"), H("120203"), H("d2242c"), 9f, 0.4f, 0.45f);
        S("cobalt_fade", "Cobalt Fade", 4, H("1d4ed8"), H("38bdf8"), H("0b1a4a"), 1f, 0.7f, 0.25f);
        S("night_ops", "Night Ops", 9, H("1b2230"), H("0c1018"), H("2d3a50"), 12f, 0.2f, 0.7f);
        // Elite
        S("doppler", "Doppler", 5, H("b4285a"), H("3a1a7a"), H("101018"), 3f, 0.95f, 0.15f);
        S("marble_fade", "Marble Fade", 7, H("e83a2a"), H("f2d13a"), H("3a5af0"), 2.5f, 0.9f, 0.18f);
        S("emerald", "Emerald", 11, H("0a7a3a"), H("3cf08a"), H("021a0a"), 4f, 0.95f, 0.1f);
        S("sapphire_hex", "Sapphire Hex", 3, H("1840c8"), H("6aa8ff"), H("061030"), 10f, 0.9f, 0.15f);
        S("fade", "Fade", 4, H("ff3d8b"), H("ffd23d"), H("7a3dff"), 1f, 0.95f, 0.15f);
        S("tiger_tooth", "Tiger Tooth", 2, H("f5a623"), H("a65b00"), H("ffd57a"), 14f, 1f, 0.12f);
        S("slaughter", "Slaughter", 7, H("c81e1e"), H("f2a0a0"), H("5a0808"), 3f, 0.9f, 0.15f);
        // Legendary (animated)
        S("nebula", "Nebula Flow", 6, H("6b2cf5"), H("22d3ee"), H("0b0420"), 3f, 0.6f, 0.25f, anim: 0.35f, emission: 1.6f);
        S("inferno", "Inferno", 10, H("ff5a00"), H("ffd000"), H("200400"), 3f, 0.3f, 0.5f, anim: 0.9f, emission: 2.2f);
        S("neon_pulse", "Neon Pulse", 8, H("00ffa3"), H("ff00d4"), H("05060a"), 8f, 0.5f, 0.3f, anim: 1.2f, emission: 2.5f);
        S("aurora", "Aurora", 6, H("2cf59e"), H("b42cf5"), H("020a12"), 2f, 0.7f, 0.2f, anim: 0.25f, emission: 1.4f);
        S("plasma", "Plasma Storm", 8, H("38bdf8"), H("f0f9ff"), H("030712"), 5f, 0.6f, 0.2f, anim: 2.0f, emission: 3f);
    }

    static void Unlock(string weapon, string style, int price)
    {
        var id = $"{weapon}:{style}";
        Skins[id] = new SkinItem { Id = id, WeaponId = weapon, StyleId = style, Rarity = Rarity.Unlock, Price = price };
    }

    static void Spin(CaseDef c, string weapon, string common, string rare, string elite, string legendary)
    {
        void add(string style, Rarity r)
        {
            var id = $"{weapon}:{style}";
            Skins[id] = new SkinItem { Id = id, WeaponId = weapon, StyleId = style, Rarity = r, CaseId = c.Id };
            c.Items.Add(id);
        }
        add(common, Rarity.Common); add(rare, Rarity.Rare); add(elite, Rarity.Elite); add(legendary, Rarity.Legendary);
    }

    static void BuildSkinsAndCases()
    {
        foreach (var w in Weapons.Values.Where(w => w.Slot != Slot.Melee))
        {
            Unlock(w.Id, "desert", 150);
            Unlock(w.Id, "woodland", 250);
            Unlock(w.Id, "urban_digital", 400);
        }
        var field = new CaseDef { Id = "case_field", Name = "Field Case", Price = 250, KnifeId = "knife_hunting", Color = H("6b7b3a"), Desc = "Budget case. Rare special item: Hunting Knife." };
        var op = new CaseDef { Id = "case_operator", Name = "Operator Case", Price = 550, KnifeId = "knife_karambit", Color = H("2b5fb8"), Desc = "Mid tier case. Rare special item: Karambit." };
        var ice = new CaseDef { Id = "case_blackice", Name = "Black Ice Case", Price = 950, KnifeId = "knife_butterfly", Color = H("16181f"), Desc = "Premium case. Rare special item: Butterfly Knife." };
        Cases[field.Id] = field; Cases[op.Id] = op; Cases[ice.Id] = ice;

        Spin(field, "glock", "slate", "tiger", "doppler", "neon_pulse");
        Spin(field, "mp5", "olive_drab", "carbon", "marble_fade", "nebula");
        Spin(field, "pump", "sandstorm", "crimson_web", "emerald", "inferno");
        Spin(field, "m1911", "gunmetal", "cobalt_fade", "doppler", "aurora");

        Spin(op, "p90", "arctic", "tiger", "sapphire_hex", "plasma");
        Spin(op, "mac10", "rust", "night_ops", "fade", "neon_pulse");
        Spin(op, "sawedoff", "olive_drab", "crimson_web", "slaughter", "inferno");
        Spin(op, "deagle", "gunmetal", "carbon", "doppler", "nebula");

        Spin(ice, "m4", "slate", "cobalt_fade", "marble_fade", "aurora");
        Spin(ice, "ak47", "rust", "tiger", "emerald", "inferno");
        Spin(ice, "vx12", "arctic", "night_ops", "fade", "plasma");
    }

    static void BuildCharms()
    {
        void C(string id, string name, int price, int shape, Color c) => Charms[id] = new CharmDef { Id = id, Name = name, Price = price, Shape = shape, Color = c };
        C("charm_die", "Lucky Die", 100, 0, H("f2f2f2"));
        C("charm_skull", "Bone Skull", 150, 1, H("e8e0c8"));
        C("charm_star", "Gold Star", 200, 2, H("ffc51a"));
        C("charm_duck", "Rubber Duck", 120, 3, H("ffd21a"));
        C("charm_heart", "Heart", 100, 4, H("e8283a"));
        C("charm_crown", "Crown", 300, 5, H("f0b400"));
    }

    // ---------------- helpers ----------------
    public static WeaponDef Weapon(string id) => Weapons.TryGetValue(id, out var w) ? w : Weapons["m4"];
    public static OperatorDef Op(string id) => Operators.FirstOrDefault(o => o.Id == id) ?? Operators[0];
    public static OperatorDef DefaultOp(Side s) => Operators.First(o => o.Side == s);

    public static IEnumerable<AttachmentDef> AttachmentsFor(WeaponDef w, AttachType t) =>
        Attachments.Values.Where(a => a.Type == t && w.Allowed.Contains(a.Id));

    public static Rarity RarityOf(InvItem it)
    {
        if (it == null) return Rarity.Unlock;
        if (it.ItemId.StartsWith("knife:")) return Rarity.Knife;
        return Skins.TryGetValue(it.ItemId, out var s) ? s.Rarity : Rarity.Common;
    }

    public static string DisplayName(InvItem it)
    {
        if (it == null) return "Factory";
        if (it.ItemId.StartsWith("knife:"))
        {
            var p = it.ItemId.Split(':');
            var st = Styles[p[2]];
            var nm = st.Name;
            if (p[2] == "doppler") nm += " " + DopplerPhaseName(it.Seed);
            return $"★ {KnifeNames[p[1]]} | {nm}";
        }
        var s = Skins[it.ItemId];
        return $"{Weapons[s.WeaponId].Name} | {Styles[s.StyleId].Name}";
    }

    public static string DopplerPhaseName(int seed)
    {
        int r = Mathf.Abs(seed) % 100;
        if (r < 3) return "(Black Pearl)";
        if (r < 8) return "(Ruby)";
        if (r < 13) return "(Sapphire)";
        return $"(Phase {1 + (r % 4)})";
    }

    /// <summary>Doppler phase colors chosen by seed (CS style).</summary>
    public static (Color a, Color b, Color c) DopplerColors(int seed)
    {
        int r = Mathf.Abs(seed) % 100;
        if (r < 3) return (H("2a1a4a"), H("6b5aa0"), H("05030a"));
        if (r < 8) return (H("d0102a"), H("ff3a50"), H("300008"));
        if (r < 13) return (H("1030e0"), H("40a0ff"), H("020830"));
        return (r % 4) switch
        {
            0 => (H("b4285a"), H("2a1a5a"), H("101018")),
            1 => (H("3a2ac8"), H("c82a8a"), H("08081a")),
            2 => (H("1a8a5a"), H("2a3ac8"), H("041010")),
            _ => (H("2a7ae8"), H("8a2ac8"), H("050a1a")),
        };
    }

    /// <summary>Case roll odds: common 50, rare 25, elite 16, legendary 8, knife 1 (independent each open).</summary>
    public static Rarity RollRarity(RandomNumberGenerator rng)
    {
        int r = rng.RandiRange(1, 100);
        if (r <= 50) return Rarity.Common;
        if (r <= 75) return Rarity.Rare;
        if (r <= 91) return Rarity.Elite;
        if (r <= 99) return Rarity.Legendary;
        return Rarity.Knife;
    }

    public static InvItem RollCase(CaseDef c, RandomNumberGenerator rng)
    {
        var rarity = RollRarity(rng);
        var it = new InvItem { Uid = System.Guid.NewGuid().ToString("N")[..12], Wear = rng.Randf(), Seed = (int)rng.Randi() % 1000, Time = (long)Time.GetUnixTimeFromSystem() };
        if (rarity == Rarity.Knife)
        {
            var style = KnifeStyles[rng.RandiRange(0, KnifeStyles.Length - 1)];
            it.ItemId = $"knife:{c.KnifeId}:{style}";
        }
        else
        {
            var pool = c.Items.Where(i => Skins[i].Rarity == rarity).ToList();
            it.ItemId = pool[rng.RandiRange(0, pool.Count - 1)];
        }
        return it;
    }

    /// <summary>Skin style + resolved colors for an inventory item (handles doppler phases).</summary>
    public static SkinStyle StyleFor(InvItem it)
    {
        if (it == null) return Styles["default"];
        string styleId = it.ItemId.StartsWith("knife:") ? it.ItemId.Split(':')[2] : (Skins.TryGetValue(it.ItemId, out var s) ? s.StyleId : "default");
        var st = Styles[styleId];
        if (styleId == "doppler")
        {
            var (a, b, c) = DopplerColors(it.Seed);
            return new SkinStyle { Id = st.Id, Name = st.Name, Pattern = st.Pattern, A = a, B = b, C = c, Scale = st.Scale, Metal = st.Metal, Rough = st.Rough };
        }
        return st;
    }
}
