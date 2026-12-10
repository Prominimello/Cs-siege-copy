using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>
/// Multi-touch first-person controls: floating move stick (left), drag-to-look (right half),
/// FIRE (drag on it also aims), ADS toggle, reload, inspect, weapon swap, crouch, jump.
/// Writes into TouchInput; PlayerController reads it.
/// </summary>
public partial class TouchControls : Control
{
    class Btn { public string Id, Label; public Vector2 C; public float R; public bool Toggle, Hold; public int Finger = -1; }
    readonly List<Btn> _btns = new();
    int _stickFinger = -1, _lookFinger = -1;
    Vector2 _stickOrigin, _stickPos;
    const float StickR = 110;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Add("fire", "FIRE", 1415, 640, 82, hold: true);
        Add("fire", "FIRE", 270, 420, 52, hold: true);
        Add("ads", "ADS", 1255, 745, 56, toggle: true);
        Add("reload", "R", 1530, 495, 44);
        Add("next_weapon", "⇄", 1408, 470, 42);
        Add("inspect", "⟳", 1275, 595, 40);
        Add("crouch", "▼", 1110, 815, 44, toggle: true);
        Add("jump", "▲", 1545, 800, 40);
    }

    void Add(string id, string label, float x, float y, float r, bool toggle = false, bool hold = false) =>
        _btns.Add(new Btn { Id = id, Label = label, C = new Vector2(x, y), R = r, Toggle = toggle, Hold = hold });

    // canvas is 1600x900 (stretch mode canvas_items), touches arrive in the same space
    Btn HitButton(Vector2 p)
    {
        foreach (var b in _btns) if (p.DistanceTo(b.C) <= b.R + 10) return b;
        return null;
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventScreenTouch t)
        {
            var p = GetCanvasTransform().AffineInverse() * t.Position;
            if (t.Pressed)
            {
                if (p.Y < 90) return; // leave the top bar for the UI buttons
                var b = HitButton(p);
                if (b != null)
                {
                    b.Finger = t.Index;
                    if (b.Toggle) TouchInput.Toggle(b.Id);
                    else if (b.Hold) TouchInput.Press(b.Id);
                    else TouchInput.Tap(b.Id);
                    if (b.Id == "jump") TouchInput.Tap("jump");
                }
                else if (p.X < Size.X * 0.4f && _stickFinger < 0) { _stickFinger = t.Index; _stickOrigin = p; _stickPos = p; }
                else if (_lookFinger < 0) _lookFinger = t.Index;
                GetViewport().SetInputAsHandled();
            }
            else
            {
                foreach (var b in _btns)
                    if (b.Finger == t.Index) { b.Finger = -1; if (b.Hold) TouchInput.Release(b.Id); }
                if (t.Index == _stickFinger) { _stickFinger = -1; TouchInput.Move = Vector2.Zero; TouchInput.Release("sprint"); TouchInput.Release("move_forward"); }
                if (t.Index == _lookFinger) _lookFinger = -1;
            }
            QueueRedraw();
        }
        else if (e is InputEventScreenDrag d)
        {
            var p = GetCanvasTransform().AffineInverse() * d.Position;
            var rel = d.Relative / GetCanvasTransform().Scale;
            if (d.Index == _stickFinger)
            {
                _stickPos = p;
                var off = (p - _stickOrigin) / StickR;
                if (off.Length() > 1) off = off.Normalized();
                TouchInput.Move = off;
                if (off.Y < -0.5f) TouchInput.Press("move_forward"); else TouchInput.Release("move_forward");
                if (off.Y < -0.95f) TouchInput.Press("sprint"); else TouchInput.Release("sprint");
            }
            else if (d.Index == _lookFinger) TouchInput.AddLook(rel);
            else foreach (var b in _btns) if (b.Finger == d.Index && b.Id == "fire") TouchInput.AddLook(rel);
            GetViewport().SetInputAsHandled();
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        foreach (var b in _btns)
        {
            bool on = b.Finger >= 0 || (b.Toggle && TouchInput.IsPressed(b.Id));
            DrawCircle(b.C, b.R, new Color(0, 0, 0, on ? 0.55f : 0.35f));
            DrawArc(b.C, b.R, 0, Mathf.Tau, 48, on ? Ui.Accent : new Color(1, 1, 1, 0.55f), 3, true);
            int fs = b.R > 60 ? 26 : 20;
            var sz = font.GetStringSize(b.Label, HorizontalAlignment.Center, -1, fs);
            DrawString(font, b.C + new Vector2(-sz.X / 2, sz.Y / 3), b.Label, HorizontalAlignment.Center, -1, fs, on ? Ui.Accent : Colors.White);
        }
        // move stick
        var origin = _stickFinger >= 0 ? _stickOrigin : new Vector2(200, 690);
        DrawCircle(origin, StickR, new Color(0, 0, 0, 0.25f));
        DrawArc(origin, StickR, 0, Mathf.Tau, 48, new Color(1, 1, 1, 0.35f), 2, true);
        var knob = _stickFinger >= 0 ? origin + (_stickPos - origin).LimitLength(StickR) : origin;
        DrawCircle(knob, 42, new Color(1, 1, 1, 0.35f));
    }
}
