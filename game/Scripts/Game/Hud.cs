using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

public partial class Hud : CanvasLayer, IPlayerHud
{
    public MatchController Match;
    Control _root;
    Label _timer, _score, _mode, _health, _ammo, _weapon, _gadgets, _prompt, _toast, _fps, _bannerTitle, _bannerSub, _spec, _objective;
    ColorRect _healthBar, _flash, _vignette, _progressFill;
    Control _progress, _banner, _scoreboard, _pause, _endScreen, _specBar;
    Label _progressLabel;
    VBoxContainer _killfeed, _feed, _scoreList;
    Crosshair _cross;
    DamageIndicator _dmg;
    Minimap _minimap;
    float _bannerUntil, _toastUntil;
    float Now => (float)(Time.GetTicksMsec() / 1000.0);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 10;
        _root = Ui.Full(new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        AddChild(_root);

        _flash = Ui.Full(new ColorRect { Color = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
        _vignette = Ui.Full(new ColorRect { Color = new Color(0.6f, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
        _root.AddChild(_vignette);

        _cross = new Crosshair { Hud = this };
        _root.AddChild(Ui.Full(_cross));
        _dmg = new DamageIndicator();
        _root.AddChild(Ui.Full(_dmg));

        // top center: timer & score
        var top = Ui.V(2);
        top.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        top.Position = new Vector2(-150, 10);
        top.CustomMinimumSize = new Vector2(300, 0);
        _root.AddChild(top);
        _score = Ui.L("0  -  0", 26, Ui.Text, HorizontalAlignment.Center);
        _timer = Ui.L("0:00", 30, Colors.White, HorizontalAlignment.Center);
        _mode = Ui.L("", 14, Ui.Dim, HorizontalAlignment.Center);
        top.AddChild(_score); top.AddChild(_timer); top.AddChild(_mode);
        foreach (var l in new[] { _score, _timer, _mode }) l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        _objective = Ui.L("", 16, Ui.Accent, HorizontalAlignment.Center);
        _objective.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _objective.Position = new Vector2(-300, 110);
        _objective.CustomMinimumSize = new Vector2(600, 0);
        _root.AddChild(_objective);

        // bottom left: health
        var hp = Ui.P(new Color(0, 0, 0, 0.45f), 6);
        hp.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        hp.Position = new Vector2(20, -90);
        var hpv = Ui.V(4);
        hp.AddChild(hpv);
        _health = Ui.L("100", 34, Colors.White);
        hpv.AddChild(_health);
        var bar = new ColorRect { Color = new Color(1, 1, 1, 0.12f), CustomMinimumSize = new Vector2(220, 8) };
        _healthBar = new ColorRect { Color = Ui.Text, Size = new Vector2(220, 8) };
        bar.AddChild(_healthBar);
        hpv.AddChild(bar);
        _root.AddChild(hp);

        // bottom right: ammo
        var am = Ui.P(new Color(0, 0, 0, 0.45f), 6);
        am.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        am.GrowHorizontal = Control.GrowDirection.Begin; am.GrowVertical = Control.GrowDirection.Begin;
        am.OffsetLeft = -360; am.OffsetRight = -20; am.OffsetTop = -150; am.OffsetBottom = -20;
        var amv = Ui.V(2);
        am.AddChild(amv);
        _weapon = Ui.L("", 16, Ui.Dim, HorizontalAlignment.Right);
        _ammo = Ui.L("", 34, Colors.White, HorizontalAlignment.Right);
        _gadgets = Ui.L("", 14, Ui.Accent, HorizontalAlignment.Right);
        amv.AddChild(_weapon); amv.AddChild(_ammo); amv.AddChild(_gadgets);
        _root.AddChild(am);

        // killfeed top right
        _killfeed = Ui.V(4);
        _killfeed.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _killfeed.Position = new Vector2(-440, 14);
        _killfeed.CustomMinimumSize = new Vector2(420, 0);
        _root.AddChild(_killfeed);

        // feed bottom center-left
        _feed = Ui.V(2);
        _feed.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _feed.Position = new Vector2(20, -260);
        _root.AddChild(_feed);

        // minimap
        _minimap = new Minimap { Match = Match };
        _minimap.Position = new Vector2(14, 14);
        _minimap.Size = new Vector2(200, 200);
        _root.AddChild(_minimap);

        // prompt & progress
        _prompt = Ui.L("", 18, Colors.White, HorizontalAlignment.Center);
        _prompt.SetAnchorsPreset(Control.LayoutPreset.Center);
        _prompt.Position = new Vector2(-300, 80);
        _prompt.CustomMinimumSize = new Vector2(600, 0);
        _root.AddChild(_prompt);
        _progress = new Control();
        _progress.SetAnchorsPreset(Control.LayoutPreset.Center);
        _progress.Position = new Vector2(-150, 120);
        _progress.CustomMinimumSize = new Vector2(300, 30);
        var pbg = new ColorRect { Color = new Color(0, 0, 0, 0.6f), Size = new Vector2(300, 12), Position = new Vector2(0, 22) };
        _progressFill = new ColorRect { Color = Ui.Accent, Size = new Vector2(0, 12), Position = new Vector2(0, 22) };
        _progressLabel = Ui.L("", 16, Colors.White, HorizontalAlignment.Center);
        _progressLabel.Size = new Vector2(300, 20);
        _progress.AddChild(pbg); _progress.AddChild(_progressFill); _progress.AddChild(_progressLabel);
        _root.AddChild(_progress);

        _toast = Ui.L("", 18, Ui.Accent, HorizontalAlignment.Center);
        _toast.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _toast.Position = new Vector2(-400, -170);
        _toast.CustomMinimumSize = new Vector2(800, 0);
        _root.AddChild(_toast);

        // banner
        _banner = Ui.V(4);
        _banner.SetAnchorsPreset(Control.LayoutPreset.Center);
        _banner.Position = new Vector2(-450, -190);
        _banner.CustomMinimumSize = new Vector2(900, 0);
        _bannerTitle = Ui.L("", 46, Colors.White, HorizontalAlignment.Center);
        _bannerSub = Ui.L("", 20, Ui.Text, HorizontalAlignment.Center);
        _banner.AddChild(_bannerTitle); _banner.AddChild(_bannerSub);
        _root.AddChild(_banner);

        _fps = Ui.L("", 12, Ui.Dim);
        _fps.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _fps.Position = new Vector2(-70, 0);
        _root.AddChild(_fps);

        _root.AddChild(_flash);

        BuildScoreboard();
        BuildPause();
        BuildSpectatorBar();
    }

    // ------------------------------------------------------------------ per frame
    public override void _Process(double delta)
    {
        if (Match == null) return;
        var p = Match.Player;
        bool spectating = Match.Spec != null;
        var view = spectating ? Match.Spec.Target : p;

        // top
        if (Match.Ffa)
        {
            var leader = Match.Actors.OrderByDescending(a => a.GunGameLevel).ThenByDescending(a => a.Kills).FirstOrDefault();
            int mine = view?.GunGameLevel ?? 0;
            _score.Text = $"LEVEL {mine + 1}/{Match.GunLadder.Count}   ·   LEADER {leader?.DisplayName} {(leader?.GunGameLevel ?? 0) + 1}";
            _mode.Text = "GUN GAME — " + (view != null ? Catalog.Weapon(Match.GunLadder[Mathf.Clamp(view.GunGameLevel, 0, Match.GunLadder.Count - 1)]).Name : "");
        }
        else if (Match.Mode == GameMode.Point)
        {
            var occ = Match.PointOccupancy();
            _score.Text = $"[color]{Match.TeamScore[0]}  -  {Match.TeamScore[1]}".Replace("[color]", "");
            string state = occ[0] > 0 && occ[1] > 0 ? "CONTESTED" : occ[0] > 0 ? $"YOUR TEAM SCORING x{occ[0]}" : occ[1] > 0 ? $"ENEMY SCORING x{occ[1]}" : "POINT EMPTY";
            _mode.Text = $"CAPTURE — first to {MatchConfig.PointLimit}  ·  {state}";
        }
        else
        {
            var s0 = Match.TeamSide[0] == Side.Attack ? "ATK" : "DEF";
            var s1 = Match.TeamSide[1] == Side.Attack ? "ATK" : "DEF";
            _score.Text = $"{s0} {Match.TeamScore[0]}  -  {Match.TeamScore[1]} {s1}";
            int alive0 = Match.Actors.Count(a => a.Alive && a.Team == 0), alive1 = Match.Actors.Count(a => a.Alive && a.Team == 1);
            _mode.Text = $"{Match.Mode.ToString().ToUpper()}  ·  ROUND {Match.Round}  ·  {alive0} v {alive1}";
        }
        _timer.Text = Match.State switch
        {
            MatchController.Phase.Prep => "PREP " + Match.TimerText(),
            MatchController.Phase.PostPlant => "BOMB " + Match.TimerText(),
            _ => Match.TimerText()
        };
        _timer.AddThemeColorOverride("font_color", Match.State == MatchController.Phase.PostPlant ? Ui.Bad : (Match.State == MatchController.Phase.Live && Match.PhaseTime <= 0 ? Ui.Bad : Colors.White));

        // objective hint
        _objective.Text = ObjectiveText(view);

        // vitals
        if (view != null)
        {
            _health.Text = $"{Mathf.CeilToInt(Mathf.Max(0, view.Health))}";
            _healthBar.Size = new Vector2(220 * Mathf.Clamp(view.Health / 100f, 0, 1), 8);
            _healthBar.Color = view.Health < 30 ? Ui.Bad : Ui.Text;
            var w = view.Cur;
            if (w != null)
            {
                _weapon.Text = (w.Skin != null ? Catalog.DisplayName(w.Skin) : w.Def.Name) + (view.Reloading ? "  — RELOADING" : "");
                _ammo.Text = w.IsMelee ? "—" : $"{w.Mag} / {w.Reserve}";
                _ammo.AddThemeColorOverride("font_color", !w.IsMelee && w.Mag <= w.Def.MagSize * 0.25f ? Ui.Bad : Colors.White);
            }
            var g = new List<string>();
            for (int i = 0; i < 2; i++)
                if (!string.IsNullOrEmpty(view.GadgetIds[i]) && Catalog.Gadgets.TryGetValue(view.GadgetIds[i], out var gd))
                    g.Add($"[{(i == 0 ? "G" : "B")}] {gd.Name} x{view.GadgetCounts[i]}");
            if (view.CarryingBomb) g.Add("BOMB");
            if (view.CarryingHostage != null) g.Add("HOSTAGE");
            _gadgets.Text = string.Join("\n", g);
        }

        // interact progress
        if (view != null && view.InteractProgress > 0)
        {
            _progress.Visible = true;
            _progressFill.Size = new Vector2(300 * Mathf.Clamp(view.InteractProgress, 0, 1), 12);
            _progressLabel.Text = view.InteractLabel;
        }
        else _progress.Visible = false;
        _prompt.Text = view == p && p != null && p.Alive ? PromptText(p) : "";

        // flash & health vignette
        float flashA = 0;
        if (view != null && view.IsBlind)
        {
            float left = view.FlashUntil - Now;
            flashA = Mathf.Clamp(left / 1.5f, 0, 1) * Mathf.Clamp(view.FlashStrength * 1.2f, 0, 1);
        }
        _flash.Color = new Color(1, 1, 1, flashA);
        _vignette.Color = new Color(0.55f, 0, 0, view != null && view.Alive ? Mathf.Clamp((45 - view.Health) / 90f, 0, 0.35f) : 0);

        // banner & toast
        _banner.Visible = Now < _bannerUntil;
        _banner.Modulate = new Color(1, 1, 1, Mathf.Clamp((_bannerUntil - Now) * 2, 0, 1));
        _toast.Visible = Now < _toastUntil;

        foreach (Control c in _killfeed.GetChildren())
            if ((float)c.GetMeta("t") < Now - 6) c.QueueFree();
        foreach (Control c in _feed.GetChildren())
            if ((float)c.GetMeta("t") < Now - 6) c.QueueFree();

        _fps.Visible = Profile.D.Settings.ShowFps;
        _fps.Text = $"{Engine.GetFramesPerSecond()} FPS";
        _cross.Visible = view == p && p != null && p.Alive && !spectating;
        _cross.QueueRedraw();
        _dmg.QueueRedraw();
        _minimap.Match = Match;
        _minimap.QueueRedraw();

        // scoreboard
        bool showScores = Input.IsActionPressed("scoreboard") || Match.State == MatchController.Phase.RoundEnd;
        _scoreboard.Visible = showScores && !_pause.Visible && (_endScreen == null || !_endScreen.Visible);
        if (_scoreboard.Visible) RefreshScoreboard();

        // spectator bar
        _specBar.Visible = spectating && (_endScreen == null || !_endScreen.Visible);
        if (spectating && Match.Spec.Target != null) _spec.Text = Match.Spec.FreeCam ? "FREE CAM  ·  WASD + right mouse" : $"{SpectatorCam.ViewNames[(int)Match.Spec.Mode]}  ·  {Match.Spec.Target.DisplayName}  ({Match.Spec.Target.Side})";
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("pause"))
        {
            if (_endScreen != null && _endScreen.Visible) return;
            SetPaused(!_pause.Visible);
            GetViewport().SetInputAsHandled();
        }
    }

    string ObjectiveText(Actor v)
    {
        if (v == null || Match.State == MatchController.Phase.MatchEnd) return "";
        switch (Match.Mode)
        {
            case GameMode.Bomb:
                if (Match.State == MatchController.Phase.Prep && Match.Mode == GameMode.Point) return "GET READY — the zone opens when prep ends";
                if (Match.State == MatchController.Phase.Prep) return v.Side == Side.Defense ? "PREPARE — reinforce walls (hold F) and set traps" : "PREPARE — wait for the action phase";
                if (Match.State == MatchController.Phase.PostPlant) return v.Side == Side.Defense ? "DEFUSE THE BOMB!" : "DEFEND THE BOMB";
                if (v.CarryingBomb) return "You have the bomb — plant at A or B (hold F)";
                if (Match.Bomb != null && Match.Bomb.Carrier == null && v.Side == Side.Attack) return "Bomb dropped — pick it up";
                if (Match.PhaseTime <= 0) return "OVERTIME — plant in progress";
                return v.Side == Side.Attack ? "Escort the bomb to a site" : "Protect sites A and B";
            case GameMode.Hostage:
                if (Match.Hostage == null) return "";
                if (Match.Hostage.Carrier == v) return "Get the hostage to an EXTRACT zone";
                if (Match.Hostage.Carrier != null) return v.Side == Side.Attack ? "Escort the hostage out" : "STOP THE EXTRACTION";
                return v.Side == Side.Attack ? "Find and secure the hostage (hold F)" : "Protect the hostage";
            case GameMode.Point: return "Hold the point — only one team scores at a time";
            default: return "Get a kill to upgrade your weapon";
        }
    }

    string PromptText(PlayerController p)
    {
        if (Match.Mode == GameMode.Bomb && Match.Bomb != null)
        {
            if (p.CarryingBomb && Match.Map.SiteAt(p.GlobalPosition) >= 0 && Match.State == MatchController.Phase.Live && p.InteractProgress <= 0) return "Hold [F] to plant";
            if (Match.State == MatchController.Phase.PostPlant && p.Side == Side.Defense && p.GlobalPosition.DistanceTo(Match.Bomb.GlobalPosition) < 1.8f && p.InteractProgress <= 0) return "Hold [F] to defuse";
        }
        if (Match.Mode == GameMode.Hostage && Match.Hostage != null && Match.Hostage.Carrier == null && p.Side == Side.Attack && p.GlobalPosition.DistanceTo(Match.Hostage.GlobalPosition) < 1.8f && p.InteractProgress <= 0) return "Hold [F] to secure the hostage";
        if (p.Side == Side.Defense && Match.RoundBased && p.ReinforcementsLeft > 0 && p.InteractProgress <= 0)
        {
            var from = p.EyePos;
            var hit = p.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + p.AimForward * 2.2f, Layers.Solid, p.ExcludeRids));
            if (hit.Count > 0 && hit["collider"].As<GodotObject>() is Destructible d && d.Cell != null && !d.Cell.Reinforced && d.Cell.Panels.Count == 3) return $"Hold [F] to reinforce ({p.ReinforcementsLeft} left)";
        }
        return "";
    }

    // ------------------------------------------------------------------ events
    public void Banner(string title, string sub, float dur, Color? color = null)
    {
        if (_bannerTitle == null) { CallDeferred(MethodName.BannerDeferred, title, sub, dur); return; }
        _bannerTitle.Text = title;
        _bannerTitle.AddThemeColorOverride("font_color", color ?? Colors.White);
        _bannerSub.Text = sub;
        _bannerUntil = Now + dur;
    }

    void BannerDeferred(string title, string sub, float dur) => Banner(title, sub, dur);

    public void Toast(string text)
    {
        if (_toast == null) return;
        _toast.Text = text;
        _toastUntil = Now + 3f;
    }

    public void Feed(string text)
    {
        if (_feed == null) return;
        var l = Ui.L(text, 14, Ui.Text);
        l.SetMeta("t", Now);
        _feed.AddChild(l);
        while (_feed.GetChildCount() > 6) { var old = _feed.GetChild(0); _feed.RemoveChild(old); old.QueueFree(); }
    }

    public void KillFeed(Actor killer, Actor victim, string weapon, bool headshot)
    {
        if (_killfeed == null) return;
        var row = Ui.P(new Color(0, 0, 0, 0.55f), 4, killer != null && killer.IsPlayer ? 1 : 0, Ui.Accent, 8);
        var h = Ui.H(8);
        row.AddChild(h);
        Color Col(Actor a) => a == null ? Ui.Dim : Match.Player != null && !Match.AreEnemies(a, Match.Player) ? Ui.DefenseCol : Ui.Bad;
        if (killer != null && killer != victim) h.AddChild(Ui.L(killer.DisplayName, 15, Col(killer)));
        h.AddChild(Ui.L($"[{weapon}]" + (headshot ? " ✚HS" : ""), 13, Ui.Dim));
        h.AddChild(Ui.L(victim.DisplayName, 15, Col(victim)));
        row.SetMeta("t", Now);
        _killfeed.AddChild(row);
        while (_killfeed.GetChildCount() > 6) { var old = _killfeed.GetChild(0); _killfeed.RemoveChild(old); old.QueueFree(); }
    }

    public void HitMarker(bool kill, bool headshot)
    {
        _cross?.Hit(kill, headshot);
        SoundBank.Play2D("hitmarker", kill ? 0 : -6, kill ? 0.8f : 1.2f);
    }

    public void Damaged(Vector3 dir, float dmg) => _dmg?.Add(dir, dmg, Match.Player);

    // ------------------------------------------------------------------ scoreboard
    void BuildScoreboard()
    {
        var p = Ui.P(new Color(0.04f, 0.05f, 0.07f, 0.9f), 8, 1, new Color(1, 1, 1, 0.1f), 16);
        p.SetAnchorsPreset(Control.LayoutPreset.Center);
        p.Position = new Vector2(-380, -260);
        p.CustomMinimumSize = new Vector2(760, 0);
        _scoreList = Ui.V(4);
        p.AddChild(_scoreList);
        _scoreboard = p;
        _scoreboard.Visible = false;
        _root.AddChild(p);
    }

    void RefreshScoreboard()
    {
        Ui.Clear(_scoreList);
        var header = Ui.H(10);
        header.AddChild(Fixed(Ui.L("OPERATOR", 14, Ui.Dim), 300));
        foreach (var h in new[] { "K", "D", "A", "HS", Match.Ffa ? "LVL" : "HP" }) header.AddChild(Fixed(Ui.L(h, 14, Ui.Dim, HorizontalAlignment.Center), 80));
        _scoreList.AddChild(header);
        var groups = Match.Ffa ? new[] { Match.Actors.OrderByDescending(a => a.GunGameLevel).ThenByDescending(a => a.Kills).ToList() }
            : new[] { Match.Actors.Where(a => a.Team == 0).OrderByDescending(a => a.Kills).ToList(), Match.Actors.Where(a => a.Team == 1).OrderByDescending(a => a.Kills).ToList() };
        int gi = 0;
        foreach (var g in groups)
        {
            if (!Match.Ffa)
            {
                var side = Match.TeamSide[gi];
                _scoreList.AddChild(Ui.L((gi == 0 ? "YOUR TEAM" : "ENEMY TEAM") + $" — {side.ToString().ToUpper()}  ({Match.TeamScore[gi]})", 16, side == Side.Attack ? Ui.AttackCol : Ui.DefenseCol));
            }
            foreach (var a in g.Take(24))
            {
                var r = Ui.H(10);
                var name = Ui.L((a.Alive ? "" : "☠ ") + a.DisplayName, 16, a.IsPlayer ? Ui.Accent : (a.Alive ? Ui.Text : Ui.Dim));
                r.AddChild(Fixed(name, 300));
                foreach (var v in new[] { a.Kills, a.Deaths, a.Assists, a.Headshots, Match.Ffa ? a.GunGameLevel + 1 : Mathf.CeilToInt(Mathf.Max(0, a.Health)) })
                    r.AddChild(Fixed(Ui.L(v.ToString(), 16, Ui.Text, HorizontalAlignment.Center), 80));
                _scoreList.AddChild(r);
            }
            gi++;
        }
        if (Match.State == MatchController.Phase.RoundEnd) _scoreList.AddChild(Ui.L(Match.LastRoundReason, 16, Ui.Accent));
    }

    static Control Fixed(Control c, float w) { c.CustomMinimumSize = new Vector2(w, 0); return c; }

    // ------------------------------------------------------------------ pause
    void BuildPause()
    {
        var bg = Ui.Full(new ColorRect { Color = new Color(0, 0, 0, 0.6f) });
        var center = Ui.Full(new CenterContainer());
        bg.AddChild(center);
        var p = Ui.P(Ui.Panel, 10, 1, Ui.Accent, 24);
        center.AddChild(p);
        var v = Ui.V(12);
        p.AddChild(v);
        v.AddChild(Ui.L("PAUSED", 36, Colors.White, HorizontalAlignment.Center));
        v.AddChild(Ui.B("Resume", () => SetPaused(false), 22, null, new Vector2(320, 54)));
        var s = Profile.D.Settings;
        v.AddChild(Ui.L("Sensitivity", 14, Ui.Dim));
        var sensLbl = Ui.L($"{s.Sensitivity:0.00}", 14);
        var sh = Ui.H(); sh.AddChild(Ui.Slider(0.1f, 5f, 0.05f, s.Sensitivity, x => { s.Sensitivity = x; sensLbl.Text = $"{x:0.00}"; })); sh.AddChild(sensLbl); v.AddChild(sh);
        v.AddChild(Ui.L("ADS Sensitivity", 14, Ui.Dim));
        var adsLbl = Ui.L($"{s.AdsSensitivity:0.00}", 14);
        var ah = Ui.H(); ah.AddChild(Ui.Slider(0.1f, 2f, 0.05f, s.AdsSensitivity, x => { s.AdsSensitivity = x; adsLbl.Text = $"{x:0.00}"; })); ah.AddChild(adsLbl); v.AddChild(ah);
        v.AddChild(Ui.L("Master Volume", 14, Ui.Dim));
        v.AddChild(Ui.Slider(0, 1, 0.01f, s.Master, x => { s.Master = x; SoundBank.ApplyVolumes(); }));
        v.AddChild(Ui.L("FOV", 14, Ui.Dim));
        v.AddChild(Ui.Slider(60, 110, 1, s.Fov, x => s.Fov = x));
        v.AddChild(Ui.B("Leave Match", () => { SetPaused(false); Profile.Save(); Main.I?.ShowMenu(); }, 18, new Color(0.35f, 0.1f, 0.1f), new Vector2(320, 48)));
        _pause = bg;
        _pause.Visible = false;
        AddChild(_pause);
    }

    public void SetPaused(bool paused)
    {
        _pause.Visible = paused;
        GetTree().Paused = paused;
        if (!paused) Profile.Save();
        bool needMouse = paused || Match.Player == null || MatchConfig.Spectate || (_endScreen != null && _endScreen.Visible);
        Input.MouseMode = needMouse ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
    }

    // ------------------------------------------------------------------ spectator
    void BuildSpectatorBar()
    {
        var sb = Ui.H(10);
        _specBar = sb;
        sb.Alignment = BoxContainer.AlignmentMode.Center;
        _specBar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _specBar.Position = new Vector2(-420, -80);
        _specBar.CustomMinimumSize = new Vector2(840, 60);
        _specBar.AddChild(Ui.B("◀", () => Match.Spec?.Cycle(-1), 26, null, new Vector2(70, 56)));
        _spec = Ui.L("", 20, Colors.White, HorizontalAlignment.Center);
        _spec.CustomMinimumSize = new Vector2(380, 0);
        _specBar.AddChild(_spec);
        _specBar.AddChild(Ui.B("▶", () => Match.Spec?.Cycle(1), 26, null, new Vector2(70, 56)));
        _specBar.AddChild(Ui.B("CAM", () => Match.Spec?.NextView(), 18, null, new Vector2(90, 56)));
        _specBar.AddChild(Ui.B("❚❚", () => SetPaused(true), 22, new Color(0.3f, 0.2f, 0.1f), new Vector2(70, 56)));
        _specBar.Visible = false;
        _root.AddChild(_specBar);
        _specBar.MouseFilter = Control.MouseFilterEnum.Pass;
        _root.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    // ------------------------------------------------------------------ end screen
    public void ShowMatchEnd(MatchResult r)
    {
        _endScreen?.QueueFree();
        var bg = Ui.Full(new ColorRect { Color = new Color(0, 0, 0, 0.75f) });
        var center = Ui.Full(new CenterContainer());
        bg.AddChild(center);
        var p = Ui.P(Ui.Panel, 12, 2, r.Won ? Ui.Good : Ui.Bad, 30);
        center.AddChild(p);
        var v = Ui.V(10);
        p.AddChild(v);
        string title = MatchConfig.Spectate || Match.Player == null ? "MATCH OVER" : r.Won ? "VICTORY" : r.Draw ? "DRAW" : "DEFEAT";
        v.AddChild(Ui.L(title, 54, r.Won ? Ui.Good : (r.Draw ? Ui.Accent : Ui.Bad), HorizontalAlignment.Center));
        v.AddChild(Ui.L(r.Summary, 22, Ui.Text, HorizontalAlignment.Center));
        if (Match.Player != null && !MatchConfig.Spectate)
        {
            v.AddChild(Ui.L($"Kills {r.Kills}   Deaths {r.Deaths}   Assists {r.Assists}   Headshots {r.Headshots}", 20, Ui.Text, HorizontalAlignment.Center));
            v.AddChild(Ui.L($"+{r.Credits} INGRAM CREDITS", 28, Ui.Accent, HorizontalAlignment.Center));
            v.AddChild(Ui.L($"Balance: {Profile.D.Credits}", 16, Ui.Dim, HorizontalAlignment.Center));
        }
        v.AddChild(Ui.B("Return to Menu", () => { GetTree().Paused = false; Main.I?.ShowMenu(); }, 22, Ui.Accent.Darkened(0.4f), new Vector2(360, 60)));
        _endScreen = bg;
        AddChild(bg);
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }
}

public partial class Crosshair : Control
{
    public Hud Hud;
    public PlayerController PlayerOverride;
    float _hitUntil; bool _kill, _hs;
    float Now => (float)(Time.GetTicksMsec() / 1000.0);
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public void Hit(bool kill, bool hs) { _hitUntil = Now + (kill ? 0.35f : 0.18f); _kill = kill; _hs = hs; }

    public override void _Draw()
    {
        var p = PlayerOverride ?? Hud?.Match?.Player;
        var c = Size / 2;
        if (p == null) return;
        var w = p.Cur;
        if (w != null && p.AdsT < 0.6f)
        {
            float spread = (w.IsMelee ? 1.5f : Mathf.Lerp(w.HipSpread, w.AdsSpread, p.AdsT)) + p.Bloom;
            spread *= 1 + Mathf.Clamp(new Vector2(p.Velocity.X, p.Velocity.Z).Length() / 4f, 0, 1.2f);
            float gap = 4 + spread * 6;
            var col = new Color(1, 1, 1, 0.9f * (1 - p.AdsT));
            float len = 9;
            DrawLine(c + new Vector2(gap, 0), c + new Vector2(gap + len, 0), col, 2);
            DrawLine(c - new Vector2(gap, 0), c - new Vector2(gap + len, 0), col, 2);
            DrawLine(c + new Vector2(0, gap), c + new Vector2(0, gap + len), col, 2);
            DrawLine(c - new Vector2(0, gap), c - new Vector2(0, gap + len), col, 2);
            DrawCircle(c, 1.4f, col);
        }
        else if (w != null && w.Sight == "none" && !w.IsMelee)
        {
            DrawCircle(c, 1.5f, new Color(1, 1, 1, 0.5f));
        }
        if (Now < _hitUntil)
        {
            var col = _kill ? new Color(1, 0.2f, 0.2f) : (_hs ? new Color(1, 0.8f, 0.2f) : Colors.White);
            float s = _kill ? 12 : 9;
            DrawLine(c + new Vector2(-s, -s), c + new Vector2(-s / 2.5f, -s / 2.5f), col, 2);
            DrawLine(c + new Vector2(s, -s), c + new Vector2(s / 2.5f, -s / 2.5f), col, 2);
            DrawLine(c + new Vector2(-s, s), c + new Vector2(-s / 2.5f, s / 2.5f), col, 2);
            DrawLine(c + new Vector2(s, s), c + new Vector2(s / 2.5f, s / 2.5f), col, 2);
        }
    }
}

public partial class DamageIndicator : Control
{
    readonly List<(Vector3 dir, float until, float dmg)> _hits = new();
    PlayerController _p;
    float Now => (float)(Time.GetTicksMsec() / 1000.0);
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public void Add(Vector3 dir, float dmg, PlayerController p) { _p = p; _hits.Add((dir, Now + 1.2f, dmg)); }

    public override void _Draw()
    {
        _hits.RemoveAll(h => h.until < Now);
        if (_p == null || !GodotObject.IsInstanceValid(_p)) return;
        var c = Size / 2;
        foreach (var (dir, until, dmg) in _hits)
        {
            var from = -dir;
            float ang = Mathf.Atan2(from.X, from.Z) - _p.Yaw;
            // screen angle: 0 = up
            float a = -ang + Mathf.Pi;
            float alpha = Mathf.Clamp((until - Now) / 1.2f, 0, 1);
            var center = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * 120;
            DrawArc(c, 120, a - Mathf.Pi / 2 - 0.3f, a - Mathf.Pi / 2 + 0.3f, 12, new Color(1, 0.15f, 0.1f, alpha * 0.85f), 6);
        }
    }
}

public partial class Minimap : Control
{
    public MatchController Match;
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        if (Match?.Map == null) return;
        var m = Match.Map;
        float s = Mathf.Min(Size.X / m.W, Size.Y / m.H);
        var off = new Vector2((Size.X - m.W * s) / 2, (Size.Y - m.H * s) / 2);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.45f));
        var viewer = Match.Spec?.Target ?? Match.Player;
        int floor = viewer != null ? m.FloorOf(viewer.GlobalPosition) : 0;
        for (int y = 0; y < m.H; y++)
            for (int x = 0; x < m.W; x++)
            {
                char ch = m.At(floor, x, y);
                if (ch is '^' or 'v' or '<' or '>' or 'o') { DrawRect(new Rect2(off + new Vector2(x, y) * s, new Vector2(s, s)), new Color(1f, 0.85f, 0.3f, 0.35f)); continue; }
                if (ch == ',') { DrawRect(new Rect2(off + new Vector2(x, y) * s, new Vector2(s, s)), new Color(1, 1, 1, 0.12f)); continue; }
                Color? col = ch switch
                {
                    '#' => new Color(0.75f, 0.75f, 0.78f, 0.8f), 'W' => new Color(0.65f, 0.45f, 0.25f, 0.9f), 'R' => new Color(0.5f, 0.55f, 0.65f, 0.9f),
                    'w' => new Color(0.5f, 0.7f, 0.9f, 0.8f), 'A' => new Color(1f, 0.55f, 0.1f, 0.35f), 'B' => new Color(0.2f, 0.6f, 1f, 0.35f),
                    'P' => new Color(1, 1, 1, 0.25f), '.' or 'H' or 'd' or 'T' or 'S' or 'D' or '/' => new Color(1, 1, 1, 0.06f), _ => null
                };
                if (col.HasValue) DrawRect(new Rect2(off + new Vector2(x, y) * s, new Vector2(s, s)), col.Value);
            }
        if (m.FloorCount > 1) DrawString(ThemeDB.FallbackFont, new Vector2(6, Size.Y - 6), floor == 0 ? "GROUND FLOOR" : $"FLOOR {floor + 1}", HorizontalAlignment.Left, -1, 12, new Color(1, 1, 1, 0.75f));
        Vector2 ToMap(Vector3 p) { var c = m.ToCell(p); var fx = p.X / m.Cell + m.W / 2f; var fz = p.Z / m.Cell + m.H / 2f; return off + new Vector2(fx, fz) * s; }
        var me = Match.Spec?.Target ?? Match.Player;
        foreach (var a in Match.Actors)
        {
            if (!a.Alive) continue;
            bool friendly = me != null && !Match.AreEnemies(a, me);
            if (!friendly && Match.Player != null && !MatchConfig.Spectate) continue;
            var col = a == me ? Colors.White : (a.Side == Side.Attack ? Ui.AttackCol : Ui.DefenseCol);
            if (m.FloorOf(a.GlobalPosition) != floor) col.A = 0.35f;   // other floors are faded
            var pt = ToMap(a.GlobalPosition);
            DrawCircle(pt, a == me ? 4 : 3, col);
            var f = a.AimForward;
            DrawLine(pt, pt + new Vector2(f.X, f.Z) * 9, col, 1.5f);
        }
        if (Match.Bomb != null && (Match.Bomb.Carrier == null || (me != null && me.Side == Side.Attack))) DrawCircle(ToMap(Match.Bomb.GlobalPosition), 4, Ui.Bad);
        if (Match.Hostage != null) DrawCircle(ToMap(Match.Hostage.GlobalPosition), 4, Ui.Good);
    }
}
