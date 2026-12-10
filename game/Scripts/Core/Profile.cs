using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace BreachProtocol;

public class SettingsData
{
    public float Sensitivity = 1.0f;        // hipfire, roughly cm/360 agnostic multiplier
    public float AdsSensitivity = 0.8f;     // multiplier applied while aiming
    public float Fov = 85f;
    public bool InvertY = false;
    public float Master = 0.8f, Sfx = 0.9f, Music = 0.5f, Voice = 0.8f;
    public int Preset = 2;                  // 0 low 1 medium 2 high 3 ultra 4 custom
    public int Shadows = 2;                 // 0 off 1 low 2 med 3 high
    public bool Ssao = true, Ssr = false, Glow = true, Sdfgi = false, Ssil = false, VolumetricFog = true;
    public int Msaa = 1;                    // 0 off 1 2x 2 4x 3 8x
    public bool Fxaa = true;
    public float RenderScale = 1f;
    public int FpsLimit = 0;                // 0 unlimited
    public bool VSync = true, Fullscreen = false, ShowFps = true;
    public bool Gore = true;
    public int BotDifficulty = 1;           // 0 easy 1 normal 2 hard 3 elite
    public bool ToggleCrouch = false, ToggleAds = false;
}

public class StatsData
{
    public int Matches, Wins, Losses, Kills, Deaths, Assists, Headshots, RoundsWon, RoundsPlayed;
    public int CasesOpened, KnivesUnboxed, CreditsEarned, ShotsFired, ShotsHit;
    public Dictionary<string, int> ModeWins = new();
    public Dictionary<string, int> WeaponKills = new();
}

public class ProfileData
{
    public int Version = 1;
    public int Credits = 1500;
    public List<InvItem> Inventory = new();
    public List<string> Charms = new();
    public Dictionary<string, WeaponConfig> WeaponConfigs = new();
    public Dictionary<string, OperatorLoadout> Loadouts = new();
    public string EquippedAttacker = "vanguard", EquippedDefender = "bulwark";
    public string KnifeUid = "";            // inventory uid of equipped knife ("" = default field knife)
    public StatsData Stats = new();
    public SettingsData Settings = new();
    public string LastMap = "harbor";
    public int LastMode = 0;
    public int LastSide = 0;
}

/// <summary>Persistent player profile (credits, inventory, loadouts, stats, settings) saved to user://profile.json</summary>
public static class Profile
{
    public static ProfileData D = new();
    const string PathFile = "user://profile.json";
    static readonly JsonSerializerOptions Opts = new() { IncludeFields = true, WriteIndented = true };

    public static void Load()
    {
        try
        {
            if (FileAccess.FileExists(PathFile))
            {
                using var f = FileAccess.Open(PathFile, FileAccess.ModeFlags.Read);
                var txt = f.GetAsText();
                var d = JsonSerializer.Deserialize<ProfileData>(txt, Opts);
                if (d != null) D = d;
            }
        }
        catch (System.Exception e) { GD.PrintErr("Profile load failed: " + e.Message); D = new ProfileData(); }
        D.Settings ??= new SettingsData();
        D.Stats ??= new StatsData();
    }

    public static void Save()
    {
        try
        {
            using var f = FileAccess.Open(PathFile, FileAccess.ModeFlags.Write);
            f.StoreString(JsonSerializer.Serialize(D, Opts));
        }
        catch (System.Exception e) { GD.PrintErr("Profile save failed: " + e.Message); }
    }

    public static WeaponConfig Config(string weaponId)
    {
        if (!D.WeaponConfigs.TryGetValue(weaponId, out var c))
        {
            c = new WeaponConfig();
            D.WeaponConfigs[weaponId] = c;
        }
        // sanitize against attachments that aren't allowed (data could change between versions)
        var w = Catalog.Weapon(weaponId);
        foreach (AttachType t in System.Enum.GetValues(typeof(AttachType)))
        {
            var v = c.Get(t);
            if (v != "none" && !w.Allowed.Contains(v)) c.Set(t, "none");
        }
        return c;
    }

    public static OperatorLoadout Loadout(string opId)
    {
        if (!D.Loadouts.TryGetValue(opId, out var l))
        {
            l = new OperatorLoadout();
            D.Loadouts[opId] = l;
        }
        return l;
    }

    public static InvItem Item(string uid) => string.IsNullOrEmpty(uid) ? null : D.Inventory.FirstOrDefault(i => i.Uid == uid);

    public static bool OwnsUnlock(string skinItemId) => D.Inventory.Any(i => i.ItemId == skinItemId);

    public static InvItem SkinFor(string weaponId) => Item(Config(weaponId).SkinUid);

    public static InvItem EquippedKnife() => Item(D.KnifeUid);

    public static string EquippedKnifeWeaponId()
    {
        var k = EquippedKnife();
        return k == null ? "knife_default" : k.ItemId.Split(':')[1];
    }

    public static InvItem AddItem(string itemId, int seed = 0)
    {
        var it = new InvItem { Uid = System.Guid.NewGuid().ToString("N")[..12], ItemId = itemId, Seed = seed, Time = (long)Time.GetUnixTimeFromSystem() };
        D.Inventory.Add(it);
        return it;
    }

    public static bool Spend(int amount)
    {
        if (D.Credits < amount) return false;
        D.Credits -= amount;
        Save();
        return true;
    }
}
