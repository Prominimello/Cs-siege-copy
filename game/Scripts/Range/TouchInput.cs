using Godot;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>Anything the local player HUD needs to be told about.</summary>
public interface IPlayerHud
{
    void Damaged(Vector3 dir, float dmg);
    void HitMarker(bool kill, bool headshot);
}

/// <summary>
/// Virtual input state written by the on-screen touch controls and read by PlayerController.
/// When Active, PlayerController ignores the mouse/keyboard actions and uses this instead.
/// </summary>
public static class TouchInput
{
    public static bool Active;
    public static Vector2 Move;
    static Vector2 _look;
    static readonly HashSet<string> Held = new(), Pressed = new();

    public static void Press(string a) { if (Held.Add(a)) Pressed.Add(a); }
    public static void Release(string a) => Held.Remove(a);
    public static void Tap(string a) { Pressed.Add(a); }
    public static void Toggle(string a) { if (Held.Contains(a)) Held.Remove(a); else Press(a); }
    public static bool IsPressed(string a) => Held.Contains(a);
    public static bool JustPressed(string a) => Pressed.Contains(a);
    public static void AddLook(Vector2 d) => _look += d;
    public static Vector2 ConsumeLook() { var l = _look; _look = Vector2.Zero; return l; }
    public static void EndFrame() => Pressed.Clear();
    public static void Reset() { Held.Clear(); Pressed.Clear(); _look = Vector2.Zero; Move = Vector2.Zero; }
}
