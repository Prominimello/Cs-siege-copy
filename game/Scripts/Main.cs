using System.Linq;
using Godot;

namespace BreachProtocol;

/// <summary>Root scene: swaps between the main menu and a match.</summary>
public partial class Main : Node
{
    public static bool Verbose, QuitOnEnd;
    public static Main I;
    Node _current;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        GetTree().AutoAcceptQuit = true;
        var args = OS.GetCmdlineUserArgs();
        // developer shortcuts: -- --match=bomb --map=harbor --spectate
        foreach (var a in args)
        {
            if (a.StartsWith("--match="))
            {
                MatchConfig.Mode = a[8..] switch { "hostage" => GameMode.Hostage, "point" => GameMode.Point, "gungame" => GameMode.GunGame, _ => GameMode.Bomb };
                MatchConfig.Map = MatchConfig.Mode == GameMode.GunGame ? "airport" : "harbor";
            }
            if (a.StartsWith("--map=")) MatchConfig.Map = a[6..];
            if (a == "--spectate") MatchConfig.Spectate = true;
            if (a == "--defense") MatchConfig.PlayerSide = Side.Defense;
        }
        if (System.Array.Exists(args, a => a == "--touch")) RangeHud.ForceTouch = true;
        foreach (var a in args) if (a.StartsWith("--rangedev=")) TestRange.Dev = a[11..];
        foreach (var a in args) if (a.StartsWith("--debugbot=")) BotBrain.DebugName = a[11..];
        foreach (var a in args) if (a.StartsWith("--specview=")) SpectatorCam.StartView = (SpectatorCam.View)int.Parse(a[11..]);
        if (System.Array.Exists(args, a => a == "--range")) CallDeferred(MethodName.StartRange);
        else if (System.Array.Exists(args, a => a.StartsWith("--match="))) CallDeferred(MethodName.StartMatch);
        else CallDeferred(MethodName.ShowMenu);
        // automated screenshots for testing: --shot=/path/prefix --shot-times=3,8,15 --tab=2
        string shot = null; var times = new System.Collections.Generic.List<float>();
        foreach (var a in args)
        {
            if (a == "--verbose") Verbose = true;
            if (a == "--quit-on-end") QuitOnEnd = true;
            if (a.StartsWith("--rounds=")) MatchConfig.RoundsToWin = int.Parse(a[9..]);
            if (a.StartsWith("--shot=")) shot = a[7..];
            if (a.StartsWith("--shot-times=")) foreach (var t in a[13..].Split(',')) times.Add(float.Parse(t, System.Globalization.CultureInfo.InvariantCulture));
            if (a.StartsWith("--tab=")) { int tab = int.Parse(a[6..]); GetTree().CreateTimer(0.5f).Timeout += () => MainMenu.I?.ShowTab(tab); }
            if (a.StartsWith("--gunsmith=")) { string wid = a[11..]; GetTree().CreateTimer(0.6f).Timeout += () => MainMenu.I?.Push(new Gunsmith { WeaponId = wid, BackTo = 1 }); }
            if (a.StartsWith("--case=")) { string cid = a[7..]; GetTree().CreateTimer(0.6f).Timeout += () => { var c = Catalog.Cases[cid]; var rng = new RandomNumberGenerator(); rng.Randomize(); AddChild(new CaseOpening { Case = c, Result = Catalog.RollCase(c, rng) }); }; }
            if (a.StartsWith("--timescale=")) Engine.TimeScale = double.Parse(a[12..], System.Globalization.CultureInfo.InvariantCulture);
        }
        if (shot != null)
        {
            for (int i = 0; i < times.Count; i++)
            {
                int k = i;
                var timer = GetTree().CreateTimer(times[i], true, false, true);
                timer.Timeout += () =>
                {
                    GetViewport().GetTexture().GetImage().SavePng($"{shot}_{k}.png");
                    GD.Print($"SHOT {shot}_{k}.png vp={GetViewport().GetVisibleRect().Size} menu={MainMenu.I?.Size} win={DisplayServer.WindowGetSize()}");
                    if (k == times.Count - 1) SafeQuit(GetTree());
                };
            }
        }
    }

    void Swap(Node n)
    {
        GetTree().Paused = false;
        if (_current != null && IsInstanceValid(_current)) _current.QueueFree();
        _current = n;
        AddChild(n);
    }

    public void ShowMenu()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Engine.TimeScale = 1;
        Swap(new MainMenu());
    }

    public void StartRange()
    {
        Engine.TimeScale = 1;
        Swap(new TestRange { Name = "Range" });
    }

    public void StartMatch()
    {
        if (Boot.IsMobile) MatchConfig.Spectate = true;
        Swap(new MatchController { Name = "Match" });
    }

    /// <summary>Free the running scene, let C# finalisers settle for a couple of frames, then quit (avoids a shutdown race).</summary>
    public static async void SafeQuit(SceneTree tree)
    {
        Ragdoll.ClearAll();
        foreach (var c in tree.Root.GetChildren()) if (c is not Main) c.QueueFree();
        if (I != null) foreach (var c in I.GetChildren()) c.QueueFree();
        for (int i = 0; i < 3; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        System.GC.Collect(); System.GC.WaitForPendingFinalizers();
        tree.Quit();
    }
}
