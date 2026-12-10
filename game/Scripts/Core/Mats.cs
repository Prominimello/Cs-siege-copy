using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>Material cache + skin material builder.</summary>
public static class Mats
{
    static readonly Dictionary<string, Material> _cache = new();
    static Shader _skin;

    public static StandardMaterial3D Std(Color c, float rough = 0.7f, float metal = 0f, float emission = 0f, bool transparent = false, bool unshaded = false)
    {
        var key = $"{c.ToHtml()}_{rough:0.00}_{metal:0.00}_{emission:0.00}_{transparent}_{unshaded}";
        if (_cache.TryGetValue(key, out var m)) return (StandardMaterial3D)m;
        var s = new StandardMaterial3D { AlbedoColor = c, Roughness = rough, Metallic = metal };
        if (emission > 0) { s.EmissionEnabled = true; s.Emission = c; s.EmissionEnergyMultiplier = emission; }
        if (transparent) s.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        if (unshaded) s.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        _cache[key] = s;
        return s;
    }

    public static readonly Color Gunmetal = new(0.11f, 0.115f, 0.12f);
    public static readonly Color Polymer = new(0.07f, 0.07f, 0.075f);
    public static readonly Color Wood = new(0.42f, 0.24f, 0.11f);
    public static StandardMaterial3D Metal => Std(Gunmetal, 0.35f, 0.85f);
    public static StandardMaterial3D Rubber => Std(Polymer, 0.9f);
    public static StandardMaterial3D Glass => Std(new Color(0.4f, 0.6f, 0.7f, 0.25f), 0.05f, 0.2f, 0, true);
    public static StandardMaterial3D RedDot => Std(new Color(1, 0.1f, 0.05f), 0.5f, 0, 6f, false, true);

    public static ShaderMaterial Skin(SkinStyle st, InvItem it = null)
    {
        _skin ??= GD.Load<Shader>("res://Shaders/skin.gdshader");
        var m = new ShaderMaterial { Shader = _skin };
        m.SetShaderParameter("pattern", st.Pattern);
        m.SetShaderParameter("color_a", st.A);
        m.SetShaderParameter("color_b", st.B);
        m.SetShaderParameter("color_c", st.C);
        m.SetShaderParameter("scale", st.Scale);
        m.SetShaderParameter("metal", st.Metal);
        m.SetShaderParameter("rough", st.Rough);
        m.SetShaderParameter("anim", st.Anim);
        m.SetShaderParameter("emission", st.Emission);
        m.SetShaderParameter("seed", (float)(it?.Seed ?? 0));
        m.SetShaderParameter("wear", it?.Wear * 0.6f ?? 0.05f);
        var tex = $"res://assets/skins/{st.Id}.png";
        if (ResourceLoader.Exists(tex))
        {
            m.SetShaderParameter("use_tex", true);
            m.SetShaderParameter("albedo_tex", GD.Load<Texture2D>(tex));
        }
        return m;
    }

    public static ShaderMaterial SkinFor(InvItem it) => Skin(Catalog.StyleFor(it), it);
}
