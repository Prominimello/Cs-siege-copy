using Godot;
using System;

namespace BreachProtocol;

/// <summary>Tiny helper library so all UI is built in code with a consistent look.</summary>
public static class Ui
{
    public static readonly Color Bg = new("0b0e13");
    public static readonly Color Panel = new(0.09f, 0.11f, 0.14f, 0.92f);
    public static readonly Color Panel2 = new(0.13f, 0.16f, 0.2f, 0.95f);
    public static readonly Color Accent = new("f0a020");
    public static readonly Color Accent2 = new("2fa8ff");
    public static readonly Color Text = new("e8eaed");
    public static readonly Color Dim = new("8b949e");
    public static readonly Color Good = new("3fd46b");
    public static readonly Color Bad = new("ff4d4d");
    public static readonly Color AttackCol = new("f0a020");
    public static readonly Color DefenseCol = new("2fa8ff");

    public static float Scale => Boot.IsMobile ? 1.35f : 1f;

    public static StyleBoxFlat Box(Color c, int radius = 6, int border = 0, Color? borderColor = null, int pad = 8)
    {
        var s = new StyleBoxFlat { BgColor = c };
        s.SetCornerRadiusAll(radius);
        if (border > 0) { s.SetBorderWidthAll(border); s.BorderColor = borderColor ?? Accent; }
        s.ContentMarginLeft = s.ContentMarginRight = pad;
        s.ContentMarginTop = s.ContentMarginBottom = pad * 0.6f;
        return s;
    }

    public static Label L(string text, int size = 18, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", (int)(size * Scale));
        l.AddThemeColorOverride("font_color", color ?? Text);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.6f));
        l.AddThemeConstantOverride("shadow_offset_y", 2);
        return l;
    }

    public static Button B(string text, Action onPressed, int size = 18, Color? color = null, Vector2? min = null)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", (int)(size * Scale));
        var c = color ?? Panel2;
        b.AddThemeStyleboxOverride("normal", Box(c, 6, 1, new Color(1, 1, 1, 0.08f), 14));
        b.AddThemeStyleboxOverride("hover", Box(c.Lightened(0.12f), 6, 1, Accent, 14));
        b.AddThemeStyleboxOverride("pressed", Box(c.Darkened(0.2f), 6, 2, Accent, 14));
        b.AddThemeStyleboxOverride("disabled", Box(c.Darkened(0.4f), 6, 0, null, 14));
        b.AddThemeColorOverride("font_color", Text);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        if (min.HasValue) b.CustomMinimumSize = min.Value * Scale;
        b.Pressed += () => { SoundBank.Play2D("ui_click", -6); onPressed?.Invoke(); };
        Hoverable(b);
        return b;
    }

    /// <summary>Small scale-up on hover + hover sound.</summary>
    public static void Hoverable(Control b, float amount = 1.035f)
    {
        b.Resized += () => b.PivotOffset = b.Size / 2;
        Tween tw = null;
        void To(float s) { tw?.Kill(); tw = b.CreateTween(); tw.TweenProperty(b, "scale", Vector2.One * s, 0.12f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out); }
        b.MouseEntered += () => { SoundBank.Play2D("ui_hover", -14); To(amount); };
        b.MouseExited += () => To(1f);
    }

    /// <summary>Slow glow pulse for the main call-to-action.</summary>
    public static void Pulse(Control c)
    {
        var tw = c.CreateTween().SetLoops();
        tw.TweenProperty(c, "self_modulate", new Color(1.25f, 1.15f, 1f), 0.9f).SetTrans(Tween.TransitionType.Sine);
        tw.TweenProperty(c, "self_modulate", Colors.White, 0.9f).SetTrans(Tween.TransitionType.Sine);
    }

    /// <summary>Text-only button (menu tabs).</summary>
    public static Button Flat(string text, Action onPressed, int size, Vector2 min)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, Flat = true, CustomMinimumSize = min * Scale };
        b.AddThemeFontSizeOverride("font_size", (int)(size * Scale));
        var clear = new StyleBoxEmpty();
        foreach (var st in new[] { "normal", "hover", "pressed", "focus" }) b.AddThemeStyleboxOverride(st, clear);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_pressed_color", Accent);
        b.Pressed += () => { SoundBank.Play2D("ui_click", -6); onPressed?.Invoke(); };
        b.MouseEntered += () => SoundBank.Play2D("ui_hover", -14);
        return b;
    }

    /// <summary>Section header: small caps label with an accent tick.</summary>
    public static Control Header(string text)
    {
        var h = H(8);
        h.AddChild(new ColorRect { Color = Accent, CustomMinimumSize = new Vector2(3, 16) * Scale, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        h.AddChild(L(text, 15, Dim));
        return h;
    }

    /// <summary>Selectable card: title + subtitle, accent bar on the left when selected.</summary>
    public static Button Card(string title, string sub, bool selected, Color accent, Action onPressed, Vector2 min)
    {
        var b = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = min * Scale };
        var c = selected ? new Color(accent, 0.16f) : new Color(0.07f, 0.08f, 0.1f, 0.82f);
        StyleBoxFlat Sb(Color col, int bw)
        {
            var sb = Box(col, 6, bw, selected ? accent : new Color(1, 1, 1, 0.07f), 16);
            sb.BorderWidthLeft = selected ? 5 : Math.Max(1, bw);
            if (selected) sb.BorderColor = accent;
            return sb;
        }
        b.AddThemeStyleboxOverride("normal", Sb(c, 1));
        b.AddThemeStyleboxOverride("hover", Sb(c.Lightened(0.08f), 1));
        b.AddThemeStyleboxOverride("pressed", Sb(c.Darkened(0.1f), 2));
        var v = V(0);
        v.MouseFilter = Control.MouseFilterEnum.Ignore;
        Full(v);
        v.OffsetLeft = 18; v.OffsetTop = 8; v.OffsetRight = -10; v.OffsetBottom = -8;
        v.Alignment = BoxContainer.AlignmentMode.Center;
        var t = L(title, 19, selected ? Colors.White : Text); t.MouseFilter = Control.MouseFilterEnum.Ignore;
        var s2 = L(sub, 12, selected ? accent : Dim); s2.MouseFilter = Control.MouseFilterEnum.Ignore;
        v.AddChild(t); v.AddChild(s2);
        b.AddChild(v);
        b.Pressed += () => { SoundBank.Play2D("ui_click", -6); onPressed?.Invoke(); };
        Hoverable(b, 1.02f);
        return b;
    }

    public static PanelContainer P(Color? c = null, int radius = 8, int border = 0, Color? borderColor = null, int pad = 12)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Box(c ?? Panel, radius, border, borderColor, pad));
        return p;
    }

    public static VBoxContainer V(int sep = 8) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", sep); return v; }
    public static HBoxContainer H(int sep = 8) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", sep); return h; }

    public static Control Spacer(float w = 0, float h = 0, bool expand = false)
    {
        var c = new Control { CustomMinimumSize = new Vector2(w, h) };
        if (expand) { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; c.SizeFlagsVertical = Control.SizeFlags.ExpandFill; }
        return c;
    }

    public static HSlider Slider(float min, float max, float step, float value, Action<float> changed)
    {
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(260 * Scale, 28 * Scale), FocusMode = Control.FocusModeEnum.None };
        s.ValueChanged += v => changed((float)v);
        return s;
    }

    public static Control Bar(float value, Color c, float w = 160, float h = 8)
    {
        var bg = new ColorRect { Color = new Color(1, 1, 1, 0.08f), CustomMinimumSize = new Vector2(w, h) * Scale };
        var fg = new ColorRect { Color = c, Size = new Vector2(w * Mathf.Clamp(value, 0, 1), h) * Scale };
        bg.AddChild(fg);
        return bg;
    }

    /// <summary>For a Control whose parent is not a Control (e.g. added straight under Main): keep it sized to the viewport.</summary>
    public static void FitViewport(Control c)
    {
        var vp = c.GetViewport();
        if (vp == null) return;
        void Fit() { if (GodotObject.IsInstanceValid(c) && c.IsInsideTree()) { c.Position = Vector2.Zero; c.Size = c.GetViewportRect().Size; } }
        Fit();
        vp.SizeChanged += Fit;
        c.TreeExiting += () => { if (GodotObject.IsInstanceValid(vp)) vp.SizeChanged -= Fit; };
    }

    public static T Full<T>(T c) where T : Control
    {
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return c;
    }

    public static void Clear(Node n)
    {
        foreach (var c in n.GetChildren()) c.QueueFree();
    }

    public static string RarityName(Rarity r) => r switch
    {
        Rarity.Unlock => "Standard", Rarity.Common => "Common", Rarity.Rare => "Rare", Rarity.Elite => "Elite", Rarity.Legendary => "Legendary", _ => "★ Knife"
    };
}

/// <summary>Draws a simple procedural icon (operators, gadgets, weapons) so every option has an icon until real art exists.
/// Drop res://assets/icons/&lt;id&gt;.png to replace any of them.</summary>
public partial class IconRect : Control
{
    public string Id = "";
    public Color Col = Ui.Accent;
    public string Kind = "op"; // op, gadget, weapon, lock
    Texture2D _tex;

    public static Control Make(string id, string kind, Color col, float size)
    {
        var path = $"res://assets/icons/{id}.png";
        if (ResourceLoader.Exists(path))
            return new TextureRect { Texture = GD.Load<Texture2D>(path), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(size, size) * Ui.Scale, MouseFilter = MouseFilterEnum.Ignore };
        return new IconRect { Id = id, Kind = kind, Col = col, CustomMinimumSize = new Vector2(size, size) * Ui.Scale, MouseFilter = MouseFilterEnum.Ignore };
    }

    public override void _Draw()
    {
        var s = Size;
        var c = s / 2;
        float r = Mathf.Min(s.X, s.Y) * 0.42f;
        switch (Kind)
        {
            case "lock":
                DrawRect(new Rect2(c.X - r * 0.5f, c.Y - r * 0.1f, r, r * 0.8f), new Color(1, 1, 1, 0.25f));
                DrawArc(c - new Vector2(0, r * 0.1f), r * 0.32f, Mathf.Pi, Mathf.Tau, 12, new Color(1, 1, 1, 0.25f), 3);
                break;
            case "op":
                var pts = new Vector2[6];
                for (int i = 0; i < 6; i++) pts[i] = c + new Vector2(Mathf.Cos(i * Mathf.Tau / 6 + Mathf.Pi / 6), Mathf.Sin(i * Mathf.Tau / 6 + Mathf.Pi / 6)) * r;
                DrawColoredPolygon(pts, Col.Darkened(0.55f));
                DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[4], pts[5], pts[0] }, Col, 3);
                var font = ThemeDB.FallbackFont;
                var txt = Id.Length > 3 ? Id[..3].ToUpper() : Id.ToUpper();
                int fs = (int)(r * 0.7f);
                var ts = font.GetStringSize(txt, HorizontalAlignment.Left, -1, fs);
                DrawString(font, c + new Vector2(-ts.X / 2, ts.Y / 3), txt, HorizontalAlignment.Left, -1, fs, Colors.White);
                break;
            case "gadget":
                DrawCircle(c, r, Col.Darkened(0.6f));
                DrawArc(c, r, 0, Mathf.Tau, 32, Col, 2);
                switch (Id)
                {
                    case "flash": case "flash_d":
                        for (int i = 0; i < 8; i++) { var a = i * Mathf.Tau / 8; DrawLine(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.3f, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.75f, Colors.White, 2); }
                        break;
                    case "breach": DrawRect(new Rect2(c - new Vector2(r * 0.5f, r * 0.35f), new Vector2(r, r * 0.7f)), Col); DrawLine(c + new Vector2(-r * 0.3f, 0), c + new Vector2(r * 0.3f, 0), Colors.Black, 2); break;
                    case "claymore": DrawRect(new Rect2(c - new Vector2(r * 0.55f, r * 0.3f), new Vector2(r * 1.1f, r * 0.5f)), Col.Lightened(0.3f)); DrawLine(c + new Vector2(-r * 0.3f, r * 0.2f), c + new Vector2(-r * 0.45f, r * 0.6f), Colors.White, 2); DrawLine(c + new Vector2(r * 0.3f, r * 0.2f), c + new Vector2(r * 0.45f, r * 0.6f), Colors.White, 2); break;
                    case "smoke": for (int i = 0; i < 3; i++) DrawCircle(c + new Vector2((i - 1) * r * 0.35f, (i % 2) * -r * 0.2f), r * 0.32f, new Color(0.8f, 0.8f, 0.8f)); break;
                    case "barbwire": for (int i = 0; i < 4; i++) DrawArc(c + new Vector2((i - 1.5f) * r * 0.35f, 0), r * 0.25f, 0, Mathf.Tau, 10, Colors.White, 1.5f); break;
                    case "incendiary": DrawCircle(c + new Vector2(0, r * 0.15f), r * 0.4f, new Color(1f, 0.4f, 0.1f)); DrawCircle(c + new Vector2(0, -r * 0.2f), r * 0.22f, new Color(1f, 0.85f, 0.3f)); break;
                    case "tripwire": DrawLine(c + new Vector2(-r * 0.7f, 0), c + new Vector2(r * 0.7f, 0), Colors.White, 1.5f); DrawRect(new Rect2(c + new Vector2(-r * 0.8f, -r * 0.2f), new Vector2(r * 0.2f, r * 0.4f)), Col.Lightened(0.3f)); DrawRect(new Rect2(c + new Vector2(r * 0.6f, -r * 0.2f), new Vector2(r * 0.2f, r * 0.4f)), Col.Lightened(0.3f)); break;
                }
                break;
            default:
                DrawRect(new Rect2(Vector2.Zero, s), Col.Darkened(0.6f));
                break;
        }
    }
}
