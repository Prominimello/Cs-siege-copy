using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>Range HUD: crosshair, ammo, damage numbers, last-hit readout, weapon picker, touch controls on mobile.</summary>
public partial class RangeHud : CanvasLayer, IPlayerHud
{
    public TestRange Range;
    Control _root;
    Crosshair _cross;
    Label _weapon, _ammo, _lastHit, _help;
    PanelContainer _picker, _pause;
    TouchControls _touch;
    readonly List<(Label l, Vector3 world, float born)> _numbers = new();
    float Now => (float)(Time.GetTicksMsec() / 1000.0);
    public static bool ForceTouch;
    bool UseTouch => Boot.IsMobile || ForceTouch;

    public override void _Ready()
    {
        Layer = 5;
        _root = Ui.Full(new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        AddChild(_root);
        Ui.FitViewport(_root);
        _cross = new Crosshair { PlayerOverride = Range.Player };
        _root.AddChild(Ui.Full(_cross));

        var title = Ui.L("TEST RANGE", 26, Ui.Accent);
        title.Position = new Vector2(24, 16);
        _root.AddChild(title);
        _help = Ui.L(UseTouch ? "Drag right side to aim · FIRE · ADS · R reload · ⟳ inspect · ⇄ swap" :
            "Tab: weapon list · [ / ] next gun · 1/2/3 slots · RMB aim · R reload · T inspect · V melee · Esc menu", 14, Ui.Dim);
        _help.Position = new Vector2(24, 52);
        _root.AddChild(_help);

        _lastHit = Ui.L("Shoot a dummy", 18, Colors.White, HorizontalAlignment.Center);
        _lastHit.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _lastHit.OffsetLeft = -400; _lastHit.OffsetRight = 400; _lastHit.OffsetTop = 18;
        _root.AddChild(_lastHit);

        var am = Ui.P(new Color(0, 0, 0, 0.45f), 6);
        am.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        am.GrowHorizontal = Control.GrowDirection.Begin; am.GrowVertical = Control.GrowDirection.Begin;
        am.OffsetLeft = -360; am.OffsetRight = -20; am.OffsetTop = -110; am.OffsetBottom = -20;
        if (UseTouch) { am.SetAnchorsPreset(Control.LayoutPreset.TopRight); am.OffsetLeft = -360; am.OffsetRight = -20; am.OffsetTop = 90; am.OffsetBottom = 180; }
        var amv = Ui.V(2);
        am.AddChild(amv);
        _weapon = Ui.L("", 16, Ui.Dim, HorizontalAlignment.Right);
        _ammo = Ui.L("", 32, Colors.White, HorizontalAlignment.Right);
        amv.AddChild(_weapon); amv.AddChild(_ammo);
        _root.AddChild(am);

        // top-right buttons (work with mouse and touch)
        var bar = Ui.H(8);
        bar.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        bar.GrowHorizontal = Control.GrowDirection.Begin;
        bar.OffsetLeft = -620; bar.OffsetRight = -16; bar.OffsetTop = 16; bar.OffsetBottom = 70;
        bar.Alignment = BoxContainer.AlignmentMode.End;
        bar.AddChild(Ui.B("◀", () => Range.CycleGun(-1), 20, null, new Vector2(56, 52)));
        bar.AddChild(Ui.B("WEAPONS", TogglePicker, 18, null, new Vector2(140, 52)));
        bar.AddChild(Ui.B("▶", () => Range.CycleGun(1), 20, null, new Vector2(56, 52)));
        bar.AddChild(Ui.B("RESET", Range.ResetTargets, 18, null, new Vector2(110, 52)));
        bar.AddChild(Ui.B("EXIT", Exit, 18, new Color(0.35f, 0.1f, 0.1f), new Vector2(100, 52)));
        _root.AddChild(bar);

        BuildPicker();
        BuildPause();

        if (UseTouch)
        {
            TouchInput.Active = true;
            _touch = new TouchControls();
            _root.AddChild(Ui.Full(_touch));
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    void BuildPicker()
    {
        _picker = Ui.P(new Color(0.06f, 0.07f, 0.09f, 0.96f), 10, 2, Ui.Accent, 16);
        _picker.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _picker.OffsetLeft = -430; _picker.OffsetRight = 430; _picker.OffsetTop = -300; _picker.OffsetBottom = 300;
        var v = Ui.V(10);
        _picker.AddChild(v);
        v.AddChild(Ui.L("CHOOSE A WEAPON", 24, Ui.Accent));
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 10);
        foreach (var id in Range.AllGuns)
        {
            var def = Catalog.Weapon(id);
            string wid = id;
            grid.AddChild(Ui.B($"{def.Name}\n{def.Class}", () => { Range.Equip(wid); TogglePicker(); }, 17, null, new Vector2(264, 70)));
        }
        v.AddChild(grid);
        v.AddChild(Ui.B("CLOSE", TogglePicker, 18, null, new Vector2(200, 48)));
        _picker.Visible = false;
        _root.AddChild(_picker);
    }

    void BuildPause()
    {
        _pause = Ui.P(new Color(0.06f, 0.07f, 0.09f, 0.96f), 10, 2, Ui.Accent, 20);
        _pause.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _pause.OffsetLeft = -200; _pause.OffsetRight = 200; _pause.OffsetTop = -140; _pause.OffsetBottom = 140;
        var v = Ui.V(12);
        _pause.AddChild(v);
        v.AddChild(Ui.L("PAUSED", 26, Ui.Accent, HorizontalAlignment.Center));
        v.AddChild(Ui.B("RESUME", () => SetPause(false), 20, null, new Vector2(320, 52)));
        v.AddChild(Ui.B("EXIT RANGE", Exit, 20, new Color(0.35f, 0.1f, 0.1f), new Vector2(320, 52)));
        _pause.Visible = false;
        _root.AddChild(_pause);
    }

    void Exit()
    {
        TouchInput.Active = false;
        TouchInput.Reset();
        Main.I?.ShowMenu();
    }

    void TogglePicker()
    {
        _picker.Visible = !_picker.Visible;
        UpdateMouse();
    }

    void SetPause(bool p)
    {
        _pause.Visible = p;
        UpdateMouse();
    }

    void UpdateMouse()
    {
        bool menu = _picker.Visible || _pause.Visible;
        if (_touch != null) { _touch.Visible = !menu; return; }
        Input.MouseMode = menu ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        Range.Player.InputEnabled = !menu;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("pause")) { if (_picker.Visible) TogglePicker(); else SetPause(!_pause.Visible); }
        if (e.IsActionPressed("scoreboard")) TogglePicker();
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (k.Keycode is Key.Bracketright or Key.Pagedown) Range.CycleGun(1);
            if (k.Keycode is Key.Bracketleft or Key.Pageup) Range.CycleGun(-1);
        }
        // click back into the game
        if (_touch == null && e is InputEventMouseButton mb && mb.Pressed && !_picker.Visible && !_pause.Visible && Input.MouseMode != Input.MouseModeEnum.Captured)
            Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void _Process(double delta)
    {
        var p = Range.Player;
        var w = p.Cur;
        if (w != null)
        {
            _weapon.Text = (w.Skin != null ? Catalog.DisplayName(w.Skin) : w.Def.Name) + (p.Reloading ? "  — RELOADING" : "");
            _ammo.Text = w.IsMelee ? "—" : $"{w.Mag} / ∞";
        }
        _cross.Visible = p.Alive && !_picker.Visible;
        _cross.QueueRedraw();
        var cam = GetViewport().GetCamera3D();
        for (int i = _numbers.Count - 1; i >= 0; i--)
        {
            var (l, world, born) = _numbers[i];
            float age = Now - born;
            if (age > 1.1f || !GodotObject.IsInstanceValid(l)) { if (GodotObject.IsInstanceValid(l)) l.QueueFree(); _numbers.RemoveAt(i); continue; }
            if (cam == null || cam.IsPositionBehind(world)) { l.Visible = false; continue; }
            l.Visible = true;
            var sp = cam.UnprojectPosition(world + Vector3.Up * age * 0.5f);
            l.Position = sp - l.Size / 2;
            l.Modulate = new Color(1, 1, 1, 1 - age / 1.1f);
        }
    }

    public void DamageNumber(Vector3 world, string text, bool big)
    {
        var l = Ui.L(text, big ? 26 : 20, big ? new Color(1, 0.35f, 0.25f) : Colors.White, HorizontalAlignment.Center);
        l.AddThemeConstantOverride("outline_size", 6);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        _root.AddChild(l);
        _numbers.Add((l, world, Now));
    }

    public void SetLastHit(string t) => _lastHit.Text = t;
    public void Damaged(Vector3 dir, float dmg) { }
    public void HitMarker(bool kill, bool headshot) => _cross.Hit(kill, headshot);
}
