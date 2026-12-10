using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>Main menu shell: header with tabs (Play, Operators, Shop, Stats, Settings) + credits.</summary>
public partial class MainMenu : Control
{
    Control _content;
    Label _credits;
    readonly string[] _tabs = { "PLAY", "OPERATORS", "SHOP", "STATS", "SETTINGS" };
    readonly Button[] _tabButtons = new Button[5];
    public static MainMenu I;
    int _tab;

    public override void _Ready()
    {
        I = this;
        Ui.Full(this);
        Ui.FitViewport(this);
        var bg = Ui.Full(new ColorRect { Color = Ui.Bg });
        AddChild(bg);
        AddChild(Ui.Full(new MenuBackdrop()));

        var root = Ui.Full(Ui.V(0));
        AddChild(root);
        var header = Ui.P(new Color(0.05f, 0.06f, 0.08f, 0.95f), 0, 0, null, 14);
        root.AddChild(header);
        var hb = Ui.H(14);
        header.AddChild(hb);
        var logo = Ui.L("BREACH//PROTOCOL", 26, Ui.Accent);
        hb.AddChild(logo);
        hb.AddChild(Ui.Spacer(20));
        for (int i = 0; i < _tabs.Length; i++)
        {
            int idx = i;
            var b = Ui.B(_tabs[i], () => ShowTab(idx), 18, new Color(0, 0, 0, 0), new Vector2(Boot.IsMobile ? 130 : 150, 44));
            _tabButtons[i] = b;
            hb.AddChild(b);
        }
        hb.AddChild(Ui.Spacer(0, 0, true));
        _credits = Ui.L("", 20, Ui.Accent);
        hb.AddChild(_credits);
        if (!Boot.IsMobile) hb.AddChild(Ui.B("QUIT", () => { Profile.Save(); GetTree().Quit(); }, 16, new Color(0.25f, 0.08f, 0.08f)));
        else hb.AddChild(Ui.B("EXIT", () => { Profile.Save(); GetTree().Quit(); }, 16, new Color(0.25f, 0.08f, 0.08f)));

        _content = new MarginContainer();
        _content.AddThemeConstantOverride("margin_left", 24);
        _content.AddThemeConstantOverride("margin_right", 24);
        _content.AddThemeConstantOverride("margin_top", 16);
        _content.AddThemeConstantOverride("margin_bottom", 16);
        _content.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(_content);
        ShowTab(0);
        SoundBank.I?.PlayMusic("music_menu");
    }


    public override void _Process(double delta) => _credits.Text = $"◈ {Profile.D.Credits:N0} INGRAM";

    public void ShowTab(int i)
    {
        _tab = i;
        Ui.Clear(_content);
        for (int k = 0; k < _tabButtons.Length; k++)
            _tabButtons[k].AddThemeColorOverride("font_color", k == i ? Ui.Accent : Ui.Text);
        Control tab = i switch
        {
            0 => new PlayTab(),
            1 => new OperatorsTab(),
            2 => new ShopTab(),
            3 => new StatsTab(),
            _ => new SettingsTab(),
        };
        tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tab.SizeFlagsVertical = SizeFlags.ExpandFill;
        _content.AddChild(tab);
    }

    /// <summary>Replace the current tab content with a sub screen (gunsmith etc).</summary>
    public void Push(Control c)
    {
        Ui.Clear(_content);
        c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        c.SizeFlagsVertical = SizeFlags.ExpandFill;
        _content.AddChild(c);
    }
}

/// <summary>Animated subtle backdrop lines.</summary>
public partial class MenuBackdrop : Control
{
    float _t;
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Process(double delta) { _t += (float)delta; QueueRedraw(); }
    public override void _Draw()
    {
        var s = Size;
        for (int i = 0; i < 14; i++)
        {
            float y = (i * 97 + _t * 12) % (s.Y + 200) - 100;
            DrawLine(new Vector2(0, y), new Vector2(s.X, y + 180), new Color(1, 0.65f, 0.1f, 0.025f), 2);
        }
        DrawRect(new Rect2(0, s.Y - 4, s.X, 4), new Color(Ui.Accent, 0.3f));
    }
}

// =====================================================================================
public partial class PlayTab : HBoxContainer
{
    VBoxContainer _maps, _options;
    Label _desc;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 20);
        MatchConfig.Mode = (GameMode)Profile.D.LastMode;
        // modes
        var modes = Ui.V(10);
        modes.CustomMinimumSize = new Vector2(360, 0) * Ui.Scale;
        AddChild(modes);
        modes.AddChild(Ui.L("GAME MODE", 16, Ui.Dim));
        foreach (var (m, name, d) in new[]
        {
            (GameMode.Bomb, "BOMB", "Attack plants, defense defuses. Two sites close together. Plant must START before the clock hits zero; defusers need enough time left on the bomb."),
            (GameMode.Hostage, "HOSTAGE", "One room holds the hostage (changes every round). Attack must grab them and get them out to an extraction zone. Defense stops them."),
            (GameMode.Point, "CAPTURE POINT", "Team deathmatch with respawns. Only one team in the zone = points every 2 seconds, more players = more points. Contested = nobody scores."),
            (GameMode.GunGame, "GUN GAME", "Free for all. Every kill gives you the next gun. Same path for everyone, new path each match, final weapon is always the knife."),
        })
        {
            var b = Ui.B(name, () => { MatchConfig.Mode = m; Profile.D.LastMode = (int)m; Profile.Save(); MainMenu.I?.ShowTab(0); }, 22, MatchConfig.Mode == m ? Ui.Accent.Darkened(0.5f) : null, new Vector2(340, 64));
            modes.AddChild(b);
            if (MatchConfig.Mode == m) _desc = Ui.L(d, 15, Ui.Dim);
        }
        _desc ??= Ui.L("", 15, Ui.Dim);
        _desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _desc.CustomMinimumSize = new Vector2(340, 120) * Ui.Scale;
        modes.AddChild(_desc);

        var mid = Ui.V(10);
        mid.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(mid);
        mid.AddChild(Ui.L("MAP", 16, Ui.Dim));
        _maps = Ui.V(8);
        mid.AddChild(_maps);

        _options = Ui.V(10);
        _options.CustomMinimumSize = new Vector2(380, 0) * Ui.Scale;
        AddChild(_options);
        if (MapBuilder.Themes.ContainsKey(Profile.D.LastMap)) MatchConfig.Map = Profile.D.LastMap;
        RefreshMaps();
    }

    void RefreshMaps()
    {
        Ui.Clear(_maps);
        var maps = MapBuilder.MapsFor(MatchConfig.Mode).ToList();
        if (!maps.Any(t => t.Id == MatchConfig.Map)) MatchConfig.Map = maps[0].Id;
        foreach (var t in maps)
        {
            var row = Ui.B($"{t.Name.ToUpper()}\n{t.Desc}", () => { MatchConfig.Map = t.Id; Profile.D.LastMap = t.Id; RefreshMaps(); }, 18,
                MatchConfig.Map == t.Id ? Ui.Accent.Darkened(0.55f) : null, new Vector2(400, 78));
            row.Alignment = HorizontalAlignment.Left;
            _maps.AddChild(row);
        }
        RefreshOptions();
    }

    void RefreshOptions()
    {
        Ui.Clear(_options);
        var s = Profile.D.Settings;
        _options.AddChild(Ui.L("MATCH SETTINGS", 16, Ui.Dim));
        bool teams = MatchConfig.Mode != GameMode.GunGame;
        if (teams && !Boot.IsMobile)
        {
            _options.AddChild(Ui.L("Your side", 14, Ui.Dim));
            var sides = Ui.H(8);
            sides.AddChild(Ui.B("ATTACK", () => { MatchConfig.PlayerSide = Side.Attack; RefreshOptions(); }, 16, MatchConfig.PlayerSide == Side.Attack ? Ui.AttackCol.Darkened(0.5f) : null, new Vector2(180, 46)));
            sides.AddChild(Ui.B("DEFENSE", () => { MatchConfig.PlayerSide = Side.Defense; RefreshOptions(); }, 16, MatchConfig.PlayerSide == Side.Defense ? Ui.DefenseCol.Darkened(0.5f) : null, new Vector2(180, 46)));
            _options.AddChild(sides);
        }
        var sizeLbl = Ui.L(teams ? $"Players per team: {MatchConfig.TeamSize}" : $"Players: {MatchConfig.TeamSize * 2}", 14, Ui.Dim);
        _options.AddChild(sizeLbl);
        _options.AddChild(Ui.Slider(1, Boot.IsMobile ? 6 : 16, 1, MatchConfig.TeamSize, v => { MatchConfig.TeamSize = (int)v; sizeLbl.Text = teams ? $"Players per team: {MatchConfig.TeamSize}" : $"Players: {MatchConfig.TeamSize * 2}"; }));
        _options.AddChild(Ui.L("Bot difficulty", 14, Ui.Dim));
        var diff = Ui.H(6);
        string[] dn = { "EASY", "NORMAL", "HARD", "ELITE" };
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            diff.AddChild(Ui.B(dn[i], () => { s.BotDifficulty = k; Profile.Save(); RefreshOptions(); }, 14, s.BotDifficulty == i ? Ui.Accent.Darkened(0.5f) : null, new Vector2(88, 40)));
        }
        _options.AddChild(diff);
        if (!Boot.IsMobile)
        {
            var spec = new CheckButton { Text = "Spectate (AI only match)", ButtonPressed = MatchConfig.Spectate, FocusMode = FocusModeEnum.None };
            spec.AddThemeFontSizeOverride("font_size", (int)(16 * Ui.Scale));
            spec.Toggled += v => MatchConfig.Spectate = v;
            _options.AddChild(spec);
        }
        else _options.AddChild(Ui.L("Mobile: matches are AI vs AI to watch.\nUse ◀ ▶ to switch players, ❚❚ to pause or leave.", 14, Ui.Dim));
        _options.AddChild(Ui.Spacer(0, 20));
        _options.AddChild(Ui.B(Boot.IsMobile ? "WATCH MATCH" : "DEPLOY", () => { Profile.Save(); Main.I.StartMatch(); }, 28, Ui.Accent.Darkened(0.35f), new Vector2(360, 80)));
        _options.AddChild(Ui.L("WASD move · Shift sprint · C crouch · Z prone · Q/E lean\nRMB aim · R reload · T inspect · F interact · V melee\n1/2/3 weapons · G/B gadgets · Tab scores · Esc pause", 13, Ui.Dim));
    }
}

// =====================================================================================
public partial class StatsTab : ScrollContainer
{
    public override void _Ready()
    {
        var s = Profile.D.Stats;
        var v = Ui.V(14);
        v.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(v);
        v.AddChild(Ui.L("CAREER", 28, Ui.Accent));
        var grid = new GridContainer { Columns = Boot.IsMobile ? 3 : 4 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 16);
        v.AddChild(grid);
        float kd = s.Deaths == 0 ? s.Kills : (float)s.Kills / s.Deaths;
        float wl = s.Matches == 0 ? 0 : (float)s.Wins / s.Matches * 100;
        float acc = s.ShotsFired == 0 ? 0 : (float)s.ShotsHit / s.ShotsFired * 100;
        float hs = s.Kills == 0 ? 0 : (float)s.Headshots / s.Kills * 100;
        void Card(string label, string value, Color? c = null)
        {
            var p = Ui.P(Ui.Panel, 8, 1, new Color(1, 1, 1, 0.06f), 16);
            p.CustomMinimumSize = new Vector2(250, 100) * Ui.Scale;
            var vv = Ui.V(4);
            p.AddChild(vv);
            vv.AddChild(Ui.L(label, 14, Ui.Dim));
            vv.AddChild(Ui.L(value, 32, c ?? Colors.White));
            grid.AddChild(p);
        }
        Card("MATCHES", s.Matches.ToString());
        Card("WINS / LOSSES", $"{s.Wins} / {s.Losses}");
        Card("WIN RATE", $"{wl:0}%", Ui.Good);
        Card("K/D", $"{kd:0.00}", Ui.Accent);
        Card("KILLS", s.Kills.ToString());
        Card("DEATHS", s.Deaths.ToString());
        Card("ASSISTS", s.Assists.ToString());
        Card("HEADSHOT %", $"{hs:0}%");
        Card("ACCURACY", $"{acc:0.0}%");
        Card("ROUNDS WON", $"{s.RoundsWon} / {s.RoundsPlayed}");
        Card("CREDITS EARNED", $"{s.CreditsEarned:N0}", Ui.Accent);
        Card("CASES OPENED", $"{s.CasesOpened}  (★ {s.KnivesUnboxed})");
        v.AddChild(Ui.L("WINS BY MODE", 18, Ui.Dim));
        var mh = Ui.H(20);
        foreach (GameMode m in System.Enum.GetValues(typeof(GameMode)))
            mh.AddChild(Ui.L($"{m}: {s.ModeWins.GetValueOrDefault(m.ToString())}", 18));
        v.AddChild(mh);
        v.AddChild(Ui.L("TOP WEAPONS", 18, Ui.Dim));
        foreach (var kv in s.WeaponKills.OrderByDescending(k => k.Value).Take(6))
            v.AddChild(Ui.L($"{Catalog.Weapon(kv.Key).Name} — {kv.Value} kills", 16));
        if (s.WeaponKills.Count == 0) v.AddChild(Ui.L("Play a match to see weapon stats.", 15, Ui.Dim));
    }
}

// =====================================================================================
public partial class SettingsTab : ScrollContainer
{
    VBoxContainer _v;
    public override void _Ready() => Build();

    void Build()
    {
        foreach (var c in GetChildren()) c.QueueFree();
        _v = Ui.V(10);
        _v.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(_v);
        var s = Profile.D.Settings;
        var cols = Ui.H(40);
        _v.AddChild(cols);
        var left = Ui.V(8); var right = Ui.V(8);
        left.CustomMinimumSize = new Vector2(520, 0) * Ui.Scale; right.CustomMinimumSize = new Vector2(520, 0) * Ui.Scale;
        cols.AddChild(left); cols.AddChild(right);

        void Header(VBoxContainer col, string t) { col.AddChild(Ui.Spacer(0, 8)); col.AddChild(Ui.L(t, 20, Ui.Accent)); }
        void Slide(VBoxContainer col, string label, float min, float max, float step, float val, System.Action<float> set, string fmt = "0.00")
        {
            var lbl = Ui.L($"{label}: {val.ToString(fmt)}", 15, Ui.Text);
            col.AddChild(lbl);
            col.AddChild(Ui.Slider(min, max, step, val, x => { set(x); lbl.Text = $"{label}: {x.ToString(fmt)}"; Profile.Save(); }));
        }
        void Toggle(VBoxContainer col, string label, bool val, System.Action<bool> set)
        {
            var c = new CheckButton { Text = label, ButtonPressed = val, FocusMode = FocusModeEnum.None };
            c.AddThemeFontSizeOverride("font_size", (int)(15 * Ui.Scale));
            c.Toggled += x => { set(x); Profile.Save(); };
            col.AddChild(c);
        }

        Header(left, "CONTROLS");
        Slide(left, "Mouse sensitivity", 0.1f, 5f, 0.05f, s.Sensitivity, x => s.Sensitivity = x);
        Slide(left, "ADS sensitivity multiplier", 0.1f, 2f, 0.05f, s.AdsSensitivity, x => s.AdsSensitivity = x);
        Slide(left, "Field of view", 60, 110, 1, s.Fov, x => s.Fov = x, "0");
        Toggle(left, "Invert Y", s.InvertY, x => s.InvertY = x);
        Toggle(left, "Toggle crouch", s.ToggleCrouch, x => s.ToggleCrouch = x);
        Toggle(left, "Toggle aim", s.ToggleAds, x => s.ToggleAds = x);

        Header(left, "AUDIO");
        Slide(left, "Master", 0, 1, 0.01f, s.Master, x => { s.Master = x; SoundBank.ApplyVolumes(); });
        Slide(left, "Effects", 0, 1, 0.01f, s.Sfx, x => { s.Sfx = x; SoundBank.ApplyVolumes(); });
        Slide(left, "Voices / grunts", 0, 1, 0.01f, s.Voice, x => { s.Voice = x; SoundBank.ApplyVolumes(); });
        Slide(left, "Music", 0, 1, 0.01f, s.Music, x => { s.Music = x; SoundBank.ApplyVolumes(); });

        Header(left, "GAMEPLAY");
        Toggle(left, "Gore (dismemberment, heavy blood)", s.Gore, x => s.Gore = x);

        Header(right, "GRAPHICS PRESET");
        var presets = Ui.H(6);
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            presets.AddChild(Ui.B(Graphics.PresetNames[i], () => { Graphics.ApplyPreset(s, k); Graphics.ApplyDisplay(); Profile.Save(); Build(); }, 15, s.Preset == i ? Ui.Accent.Darkened(0.5f) : null, new Vector2(110, 44)));
        }
        right.AddChild(presets);
        right.AddChild(Ui.L(s.Preset == 4 ? "Custom" : "Preset: " + Graphics.PresetNames[s.Preset], 13, Ui.Dim));
        void Custom() { s.Preset = 4; Graphics.ApplyDisplay(); }
        right.AddChild(Ui.L("Shadows", 15));
        var sh = Ui.H(6);
        string[] sq = { "OFF", "LOW", "MED", "HIGH" };
        for (int i = 0; i < 4; i++) { int k = i; sh.AddChild(Ui.B(sq[i], () => { s.Shadows = k; Custom(); Profile.Save(); Build(); }, 14, s.Shadows == i ? Ui.Accent.Darkened(0.5f) : null, new Vector2(90, 40))); }
        right.AddChild(sh);
        right.AddChild(Ui.L("Anti-aliasing (MSAA)", 15));
        var aa = Ui.H(6);
        string[] aq = { "OFF", "2X", "4X", "8X" };
        for (int i = 0; i < 4; i++) { int k = i; aa.AddChild(Ui.B(aq[i], () => { s.Msaa = k; Custom(); Profile.Save(); Build(); }, 14, s.Msaa == i ? Ui.Accent.Darkened(0.5f) : null, new Vector2(90, 40))); }
        right.AddChild(aa);
        Toggle(right, "FXAA", s.Fxaa, x => { s.Fxaa = x; Custom(); });
        Toggle(right, "Ambient occlusion (SSAO)", s.Ssao, x => { s.Ssao = x; Custom(); });
        Toggle(right, "Screen space reflections", s.Ssr, x => { s.Ssr = x; Custom(); });
        Toggle(right, "Global illumination (SDFGI)", s.Sdfgi, x => { s.Sdfgi = x; Custom(); });
        Toggle(right, "Indirect lighting (SSIL)", s.Ssil, x => { s.Ssil = x; Custom(); });
        Toggle(right, "Bloom / glow", s.Glow, x => { s.Glow = x; Custom(); });
        Toggle(right, "Volumetric fog", s.VolumetricFog, x => { s.VolumetricFog = x; Custom(); });
        Slide(right, "Render scale", 0.5f, 1f, 0.05f, s.RenderScale, x => { s.RenderScale = x; Custom(); });
        Slide(right, "FPS limit (0 = unlimited)", 0, 240, 10, s.FpsLimit, x => { s.FpsLimit = (int)x; Graphics.ApplyDisplay(); }, "0");
        if (!Boot.IsMobile)
        {
            Toggle(right, "V-Sync", s.VSync, x => { s.VSync = x; Graphics.ApplyDisplay(); });
            Toggle(right, "Fullscreen", s.Fullscreen, x => { s.Fullscreen = x; Graphics.ApplyDisplay(); });
        }
        Toggle(right, "Show FPS", s.ShowFps, x => s.ShowFps = x);
        right.AddChild(Ui.Spacer(0, 10));
        right.AddChild(Ui.B("Reset profile (credits, inventory, stats)", () =>
        {
            var keep = Profile.D.Settings;
            Profile.D = new ProfileData { Settings = keep };
            Profile.Save();
            MainMenu.I?.ShowTab(4);
        }, 14, new Color(0.3f, 0.08f, 0.08f)));
    }
}
