using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>
/// Main menu shell: live 3D backdrop, header with animated tab bar (Play, Operators, Shop, Stats, Settings),
/// player card and credits. Tabs slide/fade in.
/// </summary>
public partial class MainMenu : Control
{
    Control _content;
    Label _credits, _level;
    readonly string[] _tabs = { "PLAY", "OPERATORS", "SHOP", "STATS", "SETTINGS" };
    readonly Button[] _tabButtons = new Button[5];
    ColorRect _underline;
    MenuScene _scene;
    ColorRect _shade;
    public static MainMenu I;
    int _tab = -1;

    public override void _Ready()
    {
        I = this;
        Ui.Full(this);
        Ui.FitViewport(this);
        AddChild(Ui.Full(new ColorRect { Color = Ui.Bg }));
        _scene = Ui.Full(new MenuScene());
        AddChild(_scene);
        // readability: darken towards the edges, more on the left where most UI sits
        var grad = new Gradient();
        grad.SetColor(0, new Color(0.02f, 0.03f, 0.04f, 0.92f));
        grad.SetColor(1, new Color(0.02f, 0.03f, 0.04f, 0.25f));
        grad.AddPoint(0.55f, new Color(0.02f, 0.03f, 0.04f, 0.55f));
        AddChild(Ui.Full(new TextureRect { Texture = new GradientTexture2D { Gradient = grad, Width = 256, Height = 8 }, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore }));
        _shade = Ui.Full(new ColorRect { Color = new Color(0.03f, 0.04f, 0.05f, 0f), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_shade);
        AddChild(Ui.Full(new MenuBackdrop()));

        var root = Ui.Full(Ui.V(0));
        AddChild(root);
        // ---- header
        var header = Ui.P(new Color(0.03f, 0.04f, 0.06f, 0.82f), 0, 0, null, 14);
        root.AddChild(header);
        var hb = Ui.H(6);
        header.AddChild(hb);
        var logoBox = Ui.V(-6);
        var logo = Ui.L("BREACH//PROTOCOL", 28, Ui.Accent);
        logo.AddThemeConstantOverride("outline_size", 0);
        logoBox.AddChild(logo);
        logoBox.AddChild(Ui.L("TACTICAL  OPERATIONS", 11, Ui.Dim));
        hb.AddChild(logoBox);
        hb.AddChild(Ui.Spacer(26));
        var tabsHolder = new Control { CustomMinimumSize = new Vector2(0, 50) * Ui.Scale };
        var tabRow = Ui.H(2);
        tabsHolder.AddChild(tabRow);
        for (int i = 0; i < _tabs.Length; i++)
        {
            int idx = i;
            var b = Ui.Flat(_tabs[i], () => ShowTab(idx), 18, new Vector2(Boot.IsMobile ? 128 : 146, 50));
            _tabButtons[i] = b;
            tabRow.AddChild(b);
        }
        tabRow.Resized += () => tabsHolder.CustomMinimumSize = new Vector2(tabRow.Size.X, 50 * Ui.Scale);
        _underline = new ColorRect { Color = Ui.Accent, Size = new Vector2(60, 3), MouseFilter = MouseFilterEnum.Ignore };
        tabsHolder.AddChild(_underline);
        hb.AddChild(tabsHolder);
        hb.AddChild(Ui.Spacer(0, 0, true));
        // player card
        var card = Ui.P(new Color(1, 1, 1, 0.04f), 6, 1, new Color(1, 1, 1, 0.08f), 10);
        var cardRow = Ui.H(10);
        card.AddChild(cardRow);
        cardRow.AddChild(IconRect.Make(Profile.D.EquippedAttacker, "op", Ui.AttackCol, 34));
        var cardText = Ui.V(-4);
        cardRow.AddChild(cardText);
        _level = Ui.L("", 13, Ui.Dim);
        cardText.AddChild(Ui.L("OPERATOR", 15));
        cardText.AddChild(_level);
        hb.AddChild(card);
        var cred = Ui.P(new Color(Ui.Accent, 0.12f), 16, 1, new Color(Ui.Accent, 0.5f), 12);
        _credits = Ui.L("", 18, Ui.Accent);
        cred.AddChild(_credits);
        hb.AddChild(cred);
        hb.AddChild(Ui.Spacer(6));
        hb.AddChild(Ui.B(Boot.IsMobile ? "EXIT" : "QUIT", () => { Profile.Save(); Main.SafeQuit(GetTree()); }, 15, new Color(0.25f, 0.08f, 0.08f), new Vector2(84, 46)));
        var line = new ColorRect { Color = new Color(1, 1, 1, 0.06f), CustomMinimumSize = new Vector2(0, 1) };
        root.AddChild(line);

        _content = new MarginContainer();
        _content.AddThemeConstantOverride("margin_left", 28);
        _content.AddThemeConstantOverride("margin_right", 28);
        _content.AddThemeConstantOverride("margin_top", 18);
        _content.AddThemeConstantOverride("margin_bottom", 18);
        _content.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(_content);
        CallDeferred(MethodName.ShowTab, 0);
        SoundBank.I?.PlayMusic("music_menu");
    }

    public override void _Process(double delta)
    {
        _credits.Text = $"◈ {Profile.D.Credits:N0}";
        var st = Profile.D.Stats;
        int xp = st.Kills * 10 + st.Wins * 50 + st.Matches * 20;
        _level.Text = $"LEVEL {1 + xp / 300}  ·  {st.Wins}W {st.Losses}L";
        // underline follows the active tab
        if (_tab >= 0 && _tabButtons[_tab] != null)
        {
            var b = _tabButtons[_tab];
            var want = new Vector2(b.Position.X + 18, b.Size.Y - 4);
            float wantW = b.Size.X - 36;
            float k = Mathf.Min(1, (float)delta * 14);
            _underline.Position = _underline.Position.Lerp(want, k);
            _underline.Size = new Vector2(Mathf.Lerp(_underline.Size.X, wantW, k), 3);
        }
    }

    public void ShowTab(int i)
    {
        bool changed = i != _tab;
        _tab = i;
        Ui.Clear(_content);
        for (int k = 0; k < _tabButtons.Length; k++)
            _tabButtons[k].AddThemeColorOverride("font_color", k == i ? Colors.White : Ui.Dim);
        Control tab = i switch
        {
            0 => new PlayTab(),
            1 => new OperatorsTab(),
            2 => new ShopTab(),
            3 => new StatsTab(),
            _ => new SettingsTab(),
        };
        // the 3D scene is the star on the play tab; dimmed behind busier tabs
        var tw = CreateTween();
        tw.TweenProperty(_shade, "color:a", i == 0 ? 0f : 0.55f, 0.35f);
        if (i != 0) _scene.Focus = 0;
        Present(tab, changed);
    }

    void Present(Control c, bool animate)
    {
        c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        c.SizeFlagsVertical = SizeFlags.ExpandFill;
        _content.AddChild(c);
        if (!animate) return;
        c.Modulate = new Color(1, 1, 1, 0);
        var tw = c.CreateTween().SetParallel();
        tw.TweenProperty(c, "modulate:a", 1f, 0.28f).SetEase(Tween.EaseType.Out);
        // containers own position, so slide a visual offset via a short delayed fade of children instead
        int n = 0;
        foreach (var ch in c.GetChildren())
        {
            if (ch is not Control cc) continue;
            cc.Modulate = new Color(1, 1, 1, 0);
            tw.TweenProperty(cc, "modulate:a", 1f, 0.3f).SetDelay(0.05f + n * 0.06f);
            n++;
        }
    }

    public void SetSceneFocus(float f) { if (_scene != null) _scene.Focus = f; }

    /// <summary>Replace the current tab content with a sub screen (gunsmith etc).</summary>
    public void Push(Control c)
    {
        Ui.Clear(_content);
        Present(c, true);
    }
}

/// <summary>Subtle animated scanlines + accent edge over the backdrop.</summary>
public partial class MenuBackdrop : Control
{
    float _t;
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Process(double delta) { _t += (float)delta; QueueRedraw(); }
    public override void _Draw()
    {
        var s = Size;
        for (int i = 0; i < 10; i++)
        {
            float y = (i * 131 + _t * 10) % (s.Y + 200) - 100;
            DrawLine(new Vector2(0, y), new Vector2(s.X, y + 220), new Color(1, 0.65f, 0.1f, 0.018f), 2);
        }
        float sweep = (_t * 0.12f) % 1f;
        DrawRect(new Rect2(0, s.Y - 3, s.X, 3), new Color(Ui.Accent, 0.18f));
        DrawRect(new Rect2(s.X * sweep - 120, s.Y - 3, 240, 3), new Color(Ui.Accent, 0.55f));
    }
}

/// <summary>Draws a map's ground-floor layout (and faint upper floor) from its .txt file: used as a thumbnail.</summary>
public partial class MapThumb : Control
{
    public string MapId;
    List<string[]> _floors;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _floors = new List<string[]>();
        var path = $"res://Maps/{MapId}.txt";
        if (!FileAccess.FileExists(path)) return;
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        var cur = new List<string>();
        foreach (var line in f.GetAsText().Replace("\r", "").Split('\n'))
        {
            if (line.StartsWith("=")) { _floors.Add(cur.ToArray()); cur = new List<string>(); }
            else cur.Add(line);
        }
        _floors.Add(cur.ToArray());
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.04f, 0.05f, 0.07f, 0.9f));
        if (_floors == null || _floors.Count == 0) return;
        int h = _floors.Max(fl => fl.Length), w = _floors.SelectMany(fl => fl).DefaultIfEmpty("").Max(r => r.Length);
        if (w == 0 || h == 0) return;
        float s = Mathf.Min(Size.X / w, Size.Y / h);
        var off = (Size - new Vector2(w, h) * s) / 2;
        for (int fi = _floors.Count - 1; fi >= 0; fi--)
        {
            var rows = _floors[fi];
            float a = fi == 0 ? 1f : 0.35f;
            var shift = new Vector2(fi * s * 0.6f, -fi * s * 0.6f);
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                {
                    char ch = rows[y][x];
                    Color? c = ch switch
                    {
                        '#' or 'R' => new Color(0.78f, 0.8f, 0.84f, 0.9f * a),
                        'W' => new Color(0.75f, 0.52f, 0.3f, 0.9f * a),
                        'w' or 'G' => new Color(0.45f, 0.7f, 0.95f, 0.8f * a),
                        'A' => new Color(Ui.AttackCol, 0.55f * a),
                        'B' => new Color(Ui.DefenseCol, 0.55f * a),
                        '~' => new Color(0.15f, 0.35f, 0.5f, 0.7f),
                        'K' => new Color(0.6f, 0.3f, 0.2f, 0.8f),
                        't' => new Color(0.25f, 0.45f, 0.2f, 0.8f),
                        'a' => new Color(Ui.AttackCol, 0.9f),
                        '.' or 'd' or 'H' or 'P' or 'T' or 'S' or 'U' or 'k' or 'b' or 'L' => fi == 0 ? new Color(1, 1, 1, 0.07f) : null,
                        _ => null
                    };
                    if (c.HasValue) DrawRect(new Rect2(off + shift + new Vector2(x, y) * s, new Vector2(s + 0.3f, s + 0.3f)), c.Value);
                }
        }
    }
}

// =====================================================================================
public partial class PlayTab : HBoxContainer
{
    VBoxContainer _modes, _maps, _options;
    Label _desc;
    static readonly (GameMode m, string name, string tag, string desc)[] Modes =
    {
        (GameMode.Bomb, "BOMB", "5v5 · ROUNDS · NO RESPAWN", "Attack plants, defense defuses. Two sites close together. The plant must START before the clock hits zero; defusers need enough time left on the bomb."),
        (GameMode.Hostage, "HOSTAGE", "5v5 · ROUNDS · NO RESPAWN", "One room holds the hostage (it changes every round). Attack must grab them and get them out to an extraction zone. Defense stops them."),
        (GameMode.Point, "CAPTURE POINT", "TEAM DEATHMATCH · RESPAWNS", "Respawns on. Only one team in the zone = points every 2 seconds, more players = more points. Contested = nobody scores."),
        (GameMode.GunGame, "GUN GAME", "FREE FOR ALL · RESPAWNS", "Every kill gives you the next gun. Same path for everyone, new path each match, the final weapon is always the knife."),
    };

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 22);
        MatchConfig.Mode = (GameMode)Profile.D.LastMode;
        // ---- modes
        var left = Ui.V(10);
        left.CustomMinimumSize = new Vector2(330, 0) * Ui.Scale;
        AddChild(left);
        left.AddChild(Ui.Header("GAME MODE"));
        _modes = Ui.V(8);
        left.AddChild(_modes);
        _desc = Ui.L("", 14, Ui.Dim);
        _desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _desc.CustomMinimumSize = new Vector2(320, 90) * Ui.Scale;
        left.AddChild(_desc);
        left.AddChild(Ui.Spacer(0, 0, true));
        // test range: works on desktop and mobile (touch controls)
        var range = Ui.Card("TEST RANGE", "Try every gun · aim, shoot, inspect" + (Boot.IsMobile ? " · touch controls" : ""), false, Ui.Good, () => Main.I.StartRange(), new Vector2(320, 70));
        left.AddChild(range);

        // ---- maps
        var mid = Ui.V(10);
        mid.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(mid);
        mid.AddChild(Ui.Header("MAP"));
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        mid.AddChild(scroll);
        _maps = Ui.V(10);
        _maps.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(_maps);

        // ---- options
        var optPanel = Ui.P(new Color(0.05f, 0.06f, 0.08f, 0.78f), 10, 1, new Color(1, 1, 1, 0.06f), 18);
        optPanel.CustomMinimumSize = new Vector2(390, 0) * Ui.Scale;
        AddChild(optPanel);
        _options = Ui.V(10);
        optPanel.AddChild(_options);
        if (MapBuilder.Themes.ContainsKey(Profile.D.LastMap)) MatchConfig.Map = Profile.D.LastMap;
        RefreshModes();
    }

    void RefreshModes()
    {
        Ui.Clear(_modes);
        foreach (var (m, name, tag, d) in Modes)
        {
            bool sel = MatchConfig.Mode == m;
            _modes.AddChild(Ui.Card(name, tag, sel, Ui.Accent, () => { MatchConfig.Mode = m; Profile.D.LastMode = (int)m; Profile.Save(); RefreshModes(); }, new Vector2(320, 66)));
            if (sel) _desc.Text = d;
        }
        RefreshMaps();
    }

    void RefreshMaps()
    {
        Ui.Clear(_maps);
        var maps = MapBuilder.MapsFor(MatchConfig.Mode).ToList();
        if (!maps.Any(t => t.Id == MatchConfig.Map)) MatchConfig.Map = maps[0].Id;
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        _maps.AddChild(grid);
        foreach (var t in maps)
        {
            bool sel = MatchConfig.Map == t.Id;
            var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(250, 210) * Ui.Scale, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var c = sel ? new Color(Ui.Accent, 0.16f) : new Color(0.07f, 0.08f, 0.1f, 0.85f);
            b.AddThemeStyleboxOverride("normal", Ui.Box(c, 8, sel ? 2 : 1, sel ? Ui.Accent : new Color(1, 1, 1, 0.07f), 10));
            b.AddThemeStyleboxOverride("hover", Ui.Box(c.Lightened(0.08f), 8, 2, Ui.Accent, 10));
            b.AddThemeStyleboxOverride("pressed", Ui.Box(c.Darkened(0.1f), 8, 2, Ui.Accent, 10));
            var v = Ui.V(4);
            v.MouseFilter = MouseFilterEnum.Ignore;
            Ui.Full(v);
            v.OffsetLeft = v.OffsetTop = 10; v.OffsetRight = v.OffsetBottom = -10;
            b.AddChild(v);
            var thumb = new MapThumb { MapId = t.Id, CustomMinimumSize = new Vector2(0, 120) * Ui.Scale, SizeFlagsVertical = SizeFlags.ExpandFill };
            v.AddChild(thumb);
            var name = Ui.L(t.Name.ToUpper(), 18, sel ? Ui.Accent : Colors.White); name.MouseFilter = MouseFilterEnum.Ignore;
            v.AddChild(name);
            int floors = 1;
            if (FileAccess.FileExists($"res://Maps/{t.Id}.txt")) { using var f = FileAccess.Open($"res://Maps/{t.Id}.txt", FileAccess.ModeFlags.Read); floors = 1 + f.GetAsText().Split('\n').Count(l => l.StartsWith("=")); }
            var desc = Ui.L($"{t.Desc}  ·  {(floors > 1 ? floors + " FLOORS" : "1 FLOOR")}", 12, Ui.Dim); desc.MouseFilter = MouseFilterEnum.Ignore;
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            v.AddChild(desc);
            b.Pressed += () => { SoundBank.Play2D("ui_click", -6); MatchConfig.Map = t.Id; Profile.D.LastMap = t.Id; RefreshMaps(); };
            Ui.Hoverable(b);
            grid.AddChild(b);
        }
        RefreshOptions();
    }

    void RefreshOptions()
    {
        Ui.Clear(_options);
        var s = Profile.D.Settings;
        _options.AddChild(Ui.Header("MATCH SETTINGS"));
        bool teams = MatchConfig.Mode != GameMode.GunGame;
        if (teams && !Boot.IsMobile)
        {
            _options.AddChild(Ui.L("Your side", 14, Ui.Dim));
            var sides = Ui.H(8);
            sides.AddChild(Ui.B("ATTACK", () => { MatchConfig.PlayerSide = Side.Attack; RefreshOptions(); }, 16, MatchConfig.PlayerSide == Side.Attack ? Ui.AttackCol.Darkened(0.5f) : null, new Vector2(170, 46)));
            sides.AddChild(Ui.B("DEFENSE", () => { MatchConfig.PlayerSide = Side.Defense; RefreshOptions(); }, 16, MatchConfig.PlayerSide == Side.Defense ? Ui.DefenseCol.Darkened(0.5f) : null, new Vector2(170, 46)));
            _options.AddChild(sides);
            MainMenu.I?.SetSceneFocus(MatchConfig.PlayerSide == Side.Attack ? -1 : 1);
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
            diff.AddChild(Ui.B(dn[i], () => { s.BotDifficulty = k; Profile.Save(); RefreshOptions(); }, 14, s.BotDifficulty == i ? Ui.Accent.Darkened(0.5f) : null, new Vector2(82, 40)));
        }
        _options.AddChild(diff);
        if (!Boot.IsMobile)
        {
            var spec = new CheckButton { Text = "Spectate (AI only match)", ButtonPressed = MatchConfig.Spectate, FocusMode = FocusModeEnum.None };
            spec.AddThemeFontSizeOverride("font_size", (int)(16 * Ui.Scale));
            spec.Toggled += v => MatchConfig.Spectate = v;
            _options.AddChild(spec);
        }
        else _options.AddChild(Ui.L("Matches on mobile are AI vs AI to watch.\n◀ ▶ switch players · CAM changes view · ❚❚ pause/leave", 13, Ui.Dim));
        _options.AddChild(Ui.Spacer(0, 0, true));
        var theme = MapBuilder.Themes[MatchConfig.Map];
        _options.AddChild(Ui.L($"{Modes.First(x => x.m == MatchConfig.Mode).name}  ·  {theme.Name.ToUpper()}", 15, Ui.Accent));
        var deploy = Ui.B(Boot.IsMobile ? "▶  WATCH MATCH" : "▶  DEPLOY", () => { Profile.Save(); Main.I.StartMatch(); }, 28, Ui.Accent.Darkened(0.3f), new Vector2(350, 78));
        Ui.Pulse(deploy);
        _options.AddChild(deploy);
        if (!Boot.IsMobile)
            _options.AddChild(Ui.L("WASD move · Shift sprint · C crouch · Z prone · Q/E lean\nRMB aim · R reload · T inspect · F interact · V melee\n1/2/3 weapons · G/B gadgets · Tab scores · Esc pause", 12, Ui.Dim));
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
