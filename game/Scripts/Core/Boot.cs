using Godot;

namespace BreachProtocol;

/// <summary>Autoload: loads data/profile, registers input actions, applies display settings.</summary>
public partial class Boot : Node
{
    public static bool IsMobile => OS.GetName() == "Android" || OS.GetName() == "iOS" || OS.HasFeature("mobile");

    public override void _EnterTree()
    {
        Catalog.Build();
        Profile.Load();
        if (IsMobile && Profile.D.Settings.Preset == 2 && Profile.D.Stats.Matches == 0)
        {
            Profile.D.Settings.Preset = 1;
            Graphics.ApplyPreset(Profile.D.Settings, 1);
        }
        RegisterInputs();
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Graphics.ApplyDisplay();
    }

    static void Key(string action, params Key[] keys)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action);
        foreach (var k in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = k });
    }

    static void Mouse(string action, MouseButton b)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action);
        InputMap.ActionAddEvent(action, new InputEventMouseButton { ButtonIndex = b });
    }

    static void RegisterInputs()
    {
        Key("move_forward", Godot.Key.W); Key("move_back", Godot.Key.S);
        Key("move_left", Godot.Key.A); Key("move_right", Godot.Key.D);
        Key("jump", Godot.Key.Space);
        Key("crouch", Godot.Key.C, Godot.Key.Ctrl);
        Key("prone", Godot.Key.Z);
        Key("sprint", Godot.Key.Shift);
        Key("lean_left", Godot.Key.Q); Key("lean_right", Godot.Key.E);
        Key("reload", Godot.Key.R);
        Key("interact", Godot.Key.F);
        Key("inspect", Godot.Key.T);
        Key("melee", Godot.Key.V);
        Key("slot_1", Godot.Key.Key1); Key("slot_2", Godot.Key.Key2); Key("slot_3", Godot.Key.Key3);
        Key("slot_4", Godot.Key.Key4, Godot.Key.G); Key("slot_5", Godot.Key.Key5, Godot.Key.B);
        Key("scoreboard", Godot.Key.Tab);
        Key("pause", Godot.Key.Escape, Godot.Key.P);
        Key("spec_next", Godot.Key.Right); Key("spec_prev", Godot.Key.Left);
        Mouse("fire", MouseButton.Left);
        Mouse("ads", MouseButton.Right);
        Mouse("spec_next", MouseButton.Left);
    }
}

public static class Graphics
{
    public static readonly string[] PresetNames = { "Low", "Medium", "High", "Ultra", "Custom" };

    public static void ApplyPreset(SettingsData s, int p)
    {
        s.Preset = p;
        switch (p)
        {
            case 0: s.Shadows = 0; s.Ssao = false; s.Ssr = false; s.Glow = false; s.Sdfgi = false; s.Ssil = false; s.VolumetricFog = false; s.Msaa = 0; s.Fxaa = true; s.RenderScale = 0.75f; break;
            case 1: s.Shadows = 1; s.Ssao = false; s.Ssr = false; s.Glow = true; s.Sdfgi = false; s.Ssil = false; s.VolumetricFog = false; s.Msaa = 0; s.Fxaa = true; s.RenderScale = 1f; break;
            case 2: s.Shadows = 2; s.Ssao = true; s.Ssr = false; s.Glow = true; s.Sdfgi = false; s.Ssil = false; s.VolumetricFog = true; s.Msaa = 1; s.Fxaa = true; s.RenderScale = 1f; break;
            case 3: s.Shadows = 3; s.Ssao = true; s.Ssr = true; s.Glow = true; s.Sdfgi = true; s.Ssil = true; s.VolumetricFog = true; s.Msaa = 2; s.Fxaa = false; s.RenderScale = 1f; break;
        }
    }

    public static void ApplyDisplay()
    {
        var s = Profile.D.Settings;
        if (!Boot.IsMobile)
        {
            DisplayServer.WindowSetMode(s.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
            DisplayServer.WindowSetVsyncMode(s.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
        Engine.MaxFps = s.FpsLimit;
        var tree = Engine.GetMainLoop() as SceneTree;
        if (tree == null) return;
        var vp = tree.Root;
        vp.Msaa3D = s.Msaa switch { 0 => Viewport.Msaa.Disabled, 1 => Viewport.Msaa.Msaa2X, 2 => Viewport.Msaa.Msaa4X, _ => Viewport.Msaa.Msaa8X };
        vp.ScreenSpaceAA = s.Fxaa ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        vp.Scaling3DScale = Mathf.Clamp(s.RenderScale, 0.5f, 1f);
        vp.Scaling3DMode = s.RenderScale < 0.99f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        RenderingServer.DirectionalShadowAtlasSetSize(s.Shadows switch { 0 => 512, 1 => 1024, 2 => 2048, _ => 4096 }, true);
    }

    public static void ApplyEnvironment(Environment env, DirectionalLight3D sun)
    {
        var s = Profile.D.Settings;
        bool mobile = Boot.IsMobile;
        env.SsaoEnabled = s.Ssao && !mobile;
        env.SsrEnabled = s.Ssr && !mobile;
        env.GlowEnabled = s.Glow;
        env.SdfgiEnabled = s.Sdfgi && !mobile;
        env.SsilEnabled = s.Ssil && !mobile;
        env.VolumetricFogEnabled = s.VolumetricFog && !mobile;
        if (sun != null)
        {
            sun.ShadowEnabled = s.Shadows > 0;
            sun.DirectionalShadowMaxDistance = s.Shadows switch { 1 => 40, 2 => 70, _ => 110 };
            sun.DirectionalShadowMode = s.Shadows >= 2 ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
        }
    }
}
