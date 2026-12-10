using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

public static class MatchConfig
{
    public static GameMode Mode = GameMode.Bomb;
    public static string Map = "harbor";
    public static Side PlayerSide = Side.Attack;
    public static int TeamSize = 5;           // set to 100 for 100v100, everything else is AI
    public static bool Spectate;              // all-AI match (mobile build always uses this)
    public static int RoundsToWin = 4;
    public static float PrepTime = 30f, PointPrepTime = 15f, RoundTime = 180f, BombTime = 45f, PlantTime = 4f, DefuseTime = 7f;
    public static int PointLimit = 150;
    public static float PointTimeLimit = 360f, GunGameTimeLimit = 600f;
}

public class MatchResult
{
    public bool Won, Draw;
    public int Kills, Deaths, Assists, Headshots, Credits;
    public string Summary;
}

/// <summary>Runs one match: map, teams, rounds, objectives, scoring, respawns.</summary>
public partial class MatchController : Node3D
{
    public static MatchController Current;
    public enum Phase { Prep, Live, PostPlant, RoundEnd, MatchEnd }

    public MapInfo Map;
    public readonly List<Actor> Actors = new();
    public PlayerController Player;
    public Node3D World, GadgetRoot, FxRoot, ActorRoot;
    public Hud Hud;
    public SpectatorCam Spec;
    public Hostage Hostage;
    public BombItem Bomb;
    public bool FriendlyFire => false;
    public GameMode Mode => MatchConfig.Mode;
    public bool RoundBased => Mode is GameMode.Bomb or GameMode.Hostage;
    public bool Ffa => Mode == GameMode.GunGame;

    public Phase State;
    public float PhaseTime, MatchTime;
    public int Round;
    public readonly int[] TeamScore = new int[2];
    public readonly Side[] TeamSide = { Side.Attack, Side.Defense };
    public float BombTimer;
    public int TargetSite;
    public string LastRoundReason = "";
    public int LastRoundWinnerTeam = -1;
    public List<string> GunLadder = new();
    public MatchResult Result;
    public bool InPrep => State == Phase.Prep;
    float _pointTick;
    readonly List<(Vector3 pos, float r, float end)> _smokes = new();
    readonly List<(Actor a, float at)> _respawns = new();
    readonly Dictionary<Actor, Vector3> _anchors = new();
    readonly Dictionary<Actor, float> _pushAt = new();
    readonly Dictionary<Actor, Vector3> _staging = new();   // round time (remaining) at which each attacker leaves staging
    readonly Dictionary<Actor, float> _anchorTime = new();
    static readonly RandomNumberGenerator Rng = new();
    float Now => (float)(Time.GetTicksMsec() / 1000.0);

    static readonly string[] BotNames = { "Ghost", "Viper", "Raven", "Bishop", "Hex", "Nomad", "Atlas", "Kestrel", "Saber", "Onyx", "Talon", "Rook", "Cipher", "Jinx", "Echo", "Frost", "Wolf", "Mako", "Blitz", "Rogue", "Specter", "Tango", "Dagger", "Brick" };

    public override void _Ready()
    {
        Current = this;
        ProcessMode = ProcessModeEnum.Pausable;
        Rng.Randomize();
        ActorRoot = new Node3D { Name = "Actors" };
        AddChild(ActorRoot);
        Hud = new Hud { Match = this };
        AddChild(Hud);
        SoundBank.I?.StopMusic();

        if (Mode == GameMode.GunGame)
        {
            var guns = Catalog.Weapons.Values.Where(w => w.Slot != Slot.Melee).Select(w => w.Id).OrderBy(_ => Rng.Randf()).ToList();
            GunLadder = guns;
            GunLadder.Add(Profile.EquippedKnifeWeaponId());
        }

        BuildWorld();
        SpawnActors();
        if (Player == null || MatchConfig.Spectate)
        {
            Spec = new SpectatorCam { Match = this };
            AddChild(Spec);
        }
        if (RoundBased) StartRound();
        else StartContinuous();
    }

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
        MapBuilder.ClearEvents();
        Ragdoll.ClearAll();
        Gadgets.ResetRound();
        Engine.TimeScale = 1;
    }

    void BuildWorld()
    {
        World?.QueueFree();
        MapBuilder.ClearEvents();
        World = new Node3D { Name = "World" };
        AddChild(World);
        FxRoot = new Node3D { Name = "Fx" };
        World.AddChild(FxRoot);
        GadgetRoot = new Node3D { Name = "Gadgets" };
        World.AddChild(GadgetRoot);
        Fx.Reset(FxRoot);
        Map = MapBuilder.Build(MatchConfig.Map, World);
    }

    // ================================================================ actors
    void SpawnActors()
    {
        int n = Mathf.Max(1, MatchConfig.TeamSize);
        int nameIdx = Rng.RandiRange(0, BotNames.Length - 1);
        string NextName() => BotNames[nameIdx++ % BotNames.Length] + (nameIdx > BotNames.Length ? $"{nameIdx / BotNames.Length}" : "");
        TeamSide[0] = MatchConfig.PlayerSide;
        TeamSide[1] = MatchConfig.PlayerSide == Side.Attack ? Side.Defense : Side.Attack;

        for (int team = 0; team < 2; team++)
        {
            for (int i = 0; i < n; i++)
            {
                bool isPlayer = team == 0 && i == 0 && !MatchConfig.Spectate;
                Actor a = isPlayer ? new PlayerController() : new BotBrain();
                var side = TeamSide[team];
                a.Setup(Catalog.DefaultOp(side), team, side, isPlayer ? "You" : NextName(), isPlayer, Rng.RandiRange(0, 3));
                a.Match = this;
                if (isPlayer) { Player = (PlayerController)a; Player.Hud = Hud; }
                ActorRoot.AddChild(a);
                Actors.Add(a);
                if (Ffa) a.Team = team * n + i;
            }
        }
        foreach (var a in Actors) Equip(a);
    }

    void Equip(Actor a)
    {
        if (Ffa)
        {
            GiveGunGameWeapon(a);
            return;
        }
        var side = a.Team < TeamSide.Length ? TeamSide[a.Team] : Side.Attack;
        var op = a.IsPlayer ? Catalog.Op(side == Side.Attack ? Profile.D.EquippedAttacker : Profile.D.EquippedDefender) : Catalog.DefaultOp(side);
        if (op.Side != side) op = Catalog.DefaultOp(side);
        if (a.Op != op || a.Side != side)
        {
            a.Op = op; a.Side = side;
        }
        if (a.IsPlayer)
        {
            var lo = Profile.Loadout(op.Id);
            a.GiveLoadout(op.Primaries[Mathf.Clamp(lo.Primary, 0, op.Primaries.Length - 1)], op.Secondaries[Mathf.Clamp(lo.Secondary, 0, op.Secondaries.Length - 1)],
                Profile.EquippedKnifeWeaponId(), op.Gadgets[Mathf.Clamp(lo.Gadget1, 0, 3)], op.Gadgets[Mathf.Clamp(lo.Gadget2, 0, 3)], true);
        }
        else
        {
            int g1 = Rng.RandiRange(0, 3), g2 = (g1 + Rng.RandiRange(1, 3)) % 4;
            a.GiveLoadout(op.Primaries[Rng.RandiRange(0, op.Primaries.Length - 1)], op.Secondaries[Rng.RandiRange(0, op.Secondaries.Length - 1)],
                "knife_default", op.Gadgets[g1], op.Gadgets[g2], false);
        }
    }

    void GiveGunGameWeapon(Actor a)
    {
        var id = GunLadder[Mathf.Clamp(a.GunGameLevel, 0, GunLadder.Count - 1)];
        var def = Catalog.Weapon(id);
        bool isKnife = def.Slot == Slot.Melee;
        string knife = a.IsPlayer ? Profile.EquippedKnifeWeaponId() : "knife_default";
        if (isKnife) a.GiveLoadout(null, null, knife, null, null, a.IsPlayer);
        else if (def.Slot == Slot.Primary) a.GiveLoadout(id, null, knife, null, null, a.IsPlayer);
        else a.GiveLoadout(null, id, knife, null, null, a.IsPlayer);
    }

    readonly Dictionary<int, List<Vector3>> _placedByTeam = new();
    Vector3 SpawnFor(Actor a, int index)
    {
        List<Vector3> pts;
        if (Ffa) pts = Map.FfaSpawns;
        else pts = (a.Team < 2 ? TeamSide[a.Team] : Side.Attack) == Side.Attack ? Map.AttackSpawns : Map.DefenseSpawns;
        if (pts.Count == 0) pts = Map.Interior;
        if (Ffa || (!RoundBased && State == Phase.Live))
        {
            // pick the spawn farthest from enemies
            Vector3 best = pts[0]; float bestScore = -1;
            foreach (var p in pts.OrderBy(_ => Rng.Randf()).Take(12))
            {
                float minD = Actors.Where(o => o.Alive && o != a && AreEnemies(a, o)).Select(o => o.GlobalPosition.DistanceTo(p)).DefaultIfEmpty(100).Min();
                if (minD > bestScore) { bestScore = minD; best = p; }
            }
            return best + new Vector3(Rng.RandfRange(-0.3f, 0.3f), 0.1f, Rng.RandfRange(-0.3f, 0.3f));
        }
        // spread teammates out: pick the spot farthest from teammates already placed this round
        if (!_placedByTeam.TryGetValue(a.Team, out var _placed)) _placedByTeam[a.Team] = _placed = new List<Vector3>();
        if (index == 0) _placed.Clear();
        Vector3 spot = pts[0]; float bestD = -1;
        foreach (var p in pts)
        {
            float d = _placed.Count == 0 ? Rng.Randf() : _placed.Select(q => q.DistanceTo(p)).Min();
            if (d > bestD) { bestD = d; spot = p; }
        }
        if (bestD < 0.9f && _placed.Count > 0) spot += new Vector3(Rng.RandfRange(-0.4f, 0.4f), 0, Rng.RandfRange(-0.4f, 0.4f));
        _placed.Add(spot);
        return spot + new Vector3(0, 0.1f, 0);
    }

    float YawTowards(Vector3 from, Vector3 to)
    {
        var d = to - from;
        return Mathf.Atan2(-d.X, -d.Z);
    }

    public bool AreEnemies(Actor a, Actor b) => a != b && a.Team != b.Team;

    // ================================================================ rounds
    void StartRound()
    {
        Round++;
        if (Round == 4)
        {
            // halftime: swap sides
            (TeamSide[0], TeamSide[1]) = (TeamSide[1], TeamSide[0]);
            Hud?.Banner("SWITCHING SIDES", "", 2.5f);
        }
        if (Round > 1) BuildWorld();
        Gadgets.ResetRound();
        _smokes.Clear();
        _anchors.Clear();
        _pushAt.Clear();
        _staging.Clear();
        Hostage = null; Bomb = null;
        var idx = new int[2];
        foreach (var a in Actors)
        {
            int t = Mathf.Clamp(a.Team, 0, 1);
            var pos = SpawnFor(a, idx[t]++);
            var center = Map.Interior.Count > 0 ? Map.Interior.Aggregate(Vector3.Zero, (s, v) => s + v) / Map.Interior.Count : Vector3.Zero;
            a.Side = TeamSide[t];
            a.Revive(pos, YawTowards(pos, center));
            Equip(a);
            a.Kills += 0;
        }
        TargetSite = Rng.RandiRange(0, 1);
        if (Mode == GameMode.Bomb)
        {
            Bomb = new BombItem { Name = "Bomb" };
            World.AddChild(Bomb);
            var attackers = Actors.Where(a => a.Side == Side.Attack).ToList();
            // the player carries it if they're attacking (so they always have the option)
            var carrier = attackers.FirstOrDefault(a => a.IsPlayer) ?? attackers[Rng.RandiRange(0, attackers.Count - 1)];
            Bomb.Carrier = carrier;
            carrier.CarryingBomb = true;
        }
        else if (Mode == GameMode.Hostage)
        {
            Hostage = new Hostage { Name = "Hostage" };
            World.AddChild(Hostage);
            var spots = Map.HostageSpots.Count > 0 ? Map.HostageSpots : Map.Interior;
            Hostage.GlobalPosition = spots[Rng.RandiRange(0, spots.Count - 1)];
            Hostage.RotationDegrees = new Vector3(0, Rng.RandfRange(0, 360), 0);
            foreach (var e in Map.Extractions)
            {
                var m = Marker.Create("EXTRACT", new Color(0.3f, 1f, 0.4f), 3f);
                World.AddChild(m);
                m.GlobalPosition = e;
                var flare = new OmniLight3D { LightColor = new Color(0.3f, 1f, 0.4f), LightEnergy = 2f, OmniRange = 6f };
                World.AddChild(flare);
                flare.GlobalPosition = e + Vector3.Up * 1.5f;
            }
        }
        State = Phase.Prep;
        PhaseTime = MatchConfig.PrepTime;
        SetFrozen(true);
        var pSide = Player != null ? Player.Side : TeamSide[0];
        string objective = Mode == GameMode.Bomb
            ? (pSide == Side.Attack ? "Plant the bomb on site A or B" : "Defend both bomb sites")
            : (pSide == Side.Attack ? "Find the hostage and extract them" : "Keep the hostage inside");
        Hud?.Banner($"ROUND {Round}", (pSide == Side.Attack ? "ATTACK — " : "DEFENSE — ") + objective, 3.5f);
        Hud?.Feed($"Round {Round} — preparation phase");
    }

    void StartContinuous()
    {
        Round = 1;
        var idx = new int[2];
        foreach (var a in Actors)
        {
            int t = Mathf.Clamp(a.Team, 0, 1);
            if (!Ffa) a.Side = TeamSide[t];
            var pos = SpawnFor(a, Ffa ? Rng.RandiRange(0, 99) : idx[t]++);
            a.Revive(pos, YawTowards(pos, Map.PointCells.Count > 0 ? Map.PointCenter : Vector3.Zero));
            Equip(a);
        }
        if (Mode == GameMode.Point)
        {
            // short preparation: everyone waits in spawn, nobody can be hurt, the zone doesn't score
            State = Phase.Prep;
            PhaseTime = MatchConfig.PointPrepTime;
            SetFrozen(true, true);
            Hud?.Banner("CAPTURE THE POINT", $"Hold the zone alone to score. First to {MatchConfig.PointLimit}.", 3.5f);
            Hud?.Feed("Preparation phase");
            return;
        }
        State = Phase.Live;
        PhaseTime = MatchConfig.GunGameTimeLimit;
        Hud?.Banner("GUN GAME", $"{GunLadder.Count} weapons. Finish with a knife kill.", 3.5f);
    }

    void SetFrozen(bool frozen, bool everyone = false)
    {
        foreach (var a in Actors)
        {
            bool f = frozen && (everyone || a.Side == Side.Attack);
            if (a is PlayerController p) p.Frozen = f;
            if (a is BotBrain b) b.Frozen = f;
        }
    }

    // ================================================================ main loop
    int _navDebug() { var n = World?.GetNodeOrNull<NavigationRegion3D>("Nav") ?? World?.FindChildren("*", "NavigationRegion3D", true, false).OfType<NavigationRegion3D>().FirstOrDefault(); return n?.NavigationMesh?.GetPolygonCount() ?? -1; }
    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        MatchTime += dt;
        if (Main.Verbose && (int)(MatchTime / 10f) != (int)((MatchTime - dt) / 10f))
        {
            GD.Print($"--- t={MatchTime:0} state={State} phase={PhaseTime:0} navPolys={_navDebug()} mem={OS.GetStaticMemoryUsage()/1048576}MB nodes={Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} objs={Performance.GetMonitor(Performance.Monitor.ObjectCount)} gc={System.GC.GetTotalMemory(false)/1048576}MB");
            foreach (var b in Actors.OfType<BotBrain>().Where(b => b.Alive))
                GD.Print($"  {b.DisplayName}(T{b.Team}) pos={b.GlobalPosition.Snapped(Vector3.One * 0.1f)} goal={b.Order.Goal.Snapped(Vector3.One * 0.1f)} hold={b.Order.Hold} navDone={b.Agent.IsNavigationFinished()} reach={b.Agent.IsTargetReachable()} dist={b.Agent.DistanceToTarget():0.0}");
        }
        _smokes.RemoveAll(s => s.end < Now);
        if (State == Phase.MatchEnd) return;
        ProcessRespawns();

        switch (State)
        {
            case Phase.Prep:
                PhaseTime -= dt;
                ProcessInteractions(dt);
                if (PhaseTime <= 0)
                {
                    State = Phase.Live;
                    PhaseTime = Mode == GameMode.Point ? MatchConfig.PointTimeLimit : MatchConfig.RoundTime;
                    SetFrozen(false);
                    Hud?.Banner("ACTION PHASE", "", 1.5f);
                    SoundBank.Play2D("beep", -2, 0.8f);
                }
                break;
            case Phase.Live:
                PhaseTime = Mathf.Max(0, PhaseTime - dt);
                ProcessInteractions(dt);
                if (Mode == GameMode.Point) ProcessPoint(dt);
                CheckEnd();
                break;
            case Phase.PostPlant:
                BombTimer -= dt;
                if (Bomb != null) Bomb.BeepRate = Mathf.Clamp(BombTimer / 45f, 0.08f, 1f);
                ProcessInteractions(dt);
                if (BombTimer <= 0)
                {
                    BombTimer = 0;
                    Combat.Explode(null, Bomb.GlobalPosition + Vector3.Up * 0.3f, 14f, 600, "bomb");
                    CameraShake.Add(1.2f);
                    EndRound(Side.Attack, "The bomb detonated");
                    break;
                }
                CheckEnd();
                break;
            case Phase.RoundEnd:
                PhaseTime -= dt;
                if (PhaseTime <= 0)
                {
                    if (TeamScore.Max() >= MatchConfig.RoundsToWin) EndMatch();
                    else StartRound();
                }
                break;
        }
    }

    int AliveOn(Side s) => Actors.Count(a => a.Alive && a.Side == s);

    void CheckEnd()
    {
        if (!RoundBased)
        {
            if (Mode == GameMode.Point)
            {
                if (TeamScore[0] >= MatchConfig.PointLimit || TeamScore[1] >= MatchConfig.PointLimit || PhaseTime <= 0) EndMatch();
            }
            else if (PhaseTime <= 0) EndMatch();
            return;
        }
        int att = AliveOn(Side.Attack), def = AliveOn(Side.Defense);
        bool planted = State == Phase.PostPlant;
        if (def == 0) { EndRound(Side.Attack, "All defenders eliminated"); return; }
        if (att == 0 && !planted) { EndRound(Side.Defense, "All attackers eliminated"); return; }
        if (State == Phase.Live && PhaseTime <= 0)
        {
            bool planting = Mode == GameMode.Bomb && Actors.Any(a => a.Alive && a.CarryingBomb && a.InteractProgress > 0);
            if (!planting) EndRound(Side.Defense, Mode == GameMode.Bomb ? "Time ran out before the plant" : "Time ran out");
        }
    }

    void EndRound(Side winner, string reason)
    {
        if (State is Phase.RoundEnd or Phase.MatchEnd) return;
        int team = TeamSide[0] == winner ? 0 : 1;
        TeamScore[team]++;
        LastRoundWinnerTeam = team;
        LastRoundReason = reason;
        if (Main.Verbose) GD.Print($"[t={Time.GetTicksMsec()/1000f:0}] ROUND END winner={winner} reason={reason} score={TeamScore[0]}-{TeamScore[1]}");
        State = Phase.RoundEnd;
        PhaseTime = 6f;
        foreach (var a in Actors) { a.Busy = false; a.WantsInteract = false; }
        bool playerWon = team == 0;
        if (Player != null) { Profile.D.Stats.RoundsPlayed++; if (playerWon) Profile.D.Stats.RoundsWon++; }
        SoundBank.Play2D(playerWon || Player == null ? "round_win" : "round_lose", -2);
        Hud?.Banner(playerWon ? "ROUND WON" : "ROUND LOST", reason, 5f, playerWon ? new Color(0.3f, 0.9f, 0.4f) : new Color(1f, 0.3f, 0.25f));
        if (Player == null) Hud?.Banner($"{winner.ToString().ToUpper()} WINS THE ROUND", reason, 5f);
    }

    void EndMatch()
    {
        if (State == Phase.MatchEnd) return;
        State = Phase.MatchEnd;
        if (Main.Verbose) { GD.Print($"MATCH END score={TeamScore[0]}-{TeamScore[1]}"); if (Main.QuitOnEnd) GetTree().CreateTimer(1, true, false, true).Timeout += () => Main.SafeQuit(GetTree()); }
        var r = new MatchResult();
        if (Ffa)
        {
            var winner = Actors.OrderByDescending(a => a.GunGameLevel).ThenByDescending(a => a.Kills).First();
            r.Won = winner.IsPlayer;
            r.Summary = $"{winner.DisplayName} won the Gun Game";
        }
        else
        {
            r.Won = TeamScore[0] > TeamScore[1];
            r.Draw = TeamScore[0] == TeamScore[1];
            r.Summary = $"{TeamScore[0]} - {TeamScore[1]}";
        }
        if (Player != null && !MatchConfig.Spectate)
        {
            var p = Player;
            r.Kills = p.Kills; r.Deaths = p.Deaths; r.Assists = p.Assists; r.Headshots = p.Headshots;
            // credits: better K/D/A and winning pay more
            r.Credits = Mathf.Max(15, 40 + p.Kills * 14 + p.Assists * 5 + p.Headshots * 4 - p.Deaths * 3) + (r.Won ? 120 : (r.Draw ? 50 : 0));
            var s = Profile.D.Stats;
            s.Matches++; if (r.Won) s.Wins++; else if (!r.Draw) s.Losses++;
            s.Kills += p.Kills; s.Deaths += p.Deaths; s.Assists += p.Assists; s.Headshots += p.Headshots;
            s.CreditsEarned += r.Credits;
            if (r.Won) { s.ModeWins.TryGetValue(Mode.ToString(), out var mw); s.ModeWins[Mode.ToString()] = mw + 1; }
            Profile.D.Credits += r.Credits;
            Profile.Save();
        }
        Result = r;
        Engine.TimeScale = 1;
        SoundBank.Play2D(r.Won || Player == null ? "round_win" : "round_lose", 0);
        Hud?.ShowMatchEnd(r);
    }

    // ================================================================ objectives
    void ProcessInteractions(float dt)
    {
        foreach (var a in Actors)
        {
            if (!a.Alive) { a.InteractProgress = 0; continue; }
            bool doing = false;
            if (Mode == GameMode.Bomb && Bomb != null)
            {
                // pick up a dropped bomb
                if (Bomb.Carrier == null && !Bomb.Planted && a.Side == Side.Attack && a.GlobalPosition.DistanceTo(Bomb.GlobalPosition) < 1.3f)
                {
                    Bomb.Carrier = a; a.CarryingBomb = true;
                    if (a.IsPlayer) Hud?.Toast("You picked up the bomb");
                }
                // plant
                if (State == Phase.Live && a.CarryingBomb && a.WantsInteract && Map.SiteAt(a.GlobalPosition) >= 0)
                {
                    doing = true;
                    if (a.InteractProgress == 0) { SoundBank.Play3D("plant", a.GlobalPosition, 0, 1, 30); a.Stance = a.Stance; }
                    a.InteractLabel = "PLANTING";
                    a.InteractProgress += dt / MatchConfig.PlantTime;
                    if (a.InteractProgress >= 1)
                    {
                        a.InteractProgress = 0;
                        a.CarryingBomb = false;
                        Bomb.Carrier = null;
                        Bomb.Planted = true;
                        Bomb.SiteIndex = Map.SiteAt(a.GlobalPosition);
                        Bomb.GlobalPosition = a.GlobalPosition + a.AimForward.Slide(Vector3.Up).Normalized() * 0.4f;
                        State = Phase.PostPlant;
                        BombTimer = MatchConfig.BombTime;
                        Hud?.Banner("BOMB PLANTED", $"Site {(Bomb.SiteIndex == 0 ? "A" : "B")} — {MatchConfig.BombTime:0}s to defuse", 2.5f, new Color(1f, 0.4f, 0.2f));
                        Hud?.Feed($"{a.DisplayName} planted the bomb");
                        SoundBank.Play2D("plant", 0, 0.8f);
                        doing = false;
                    }
                }
                // defuse (must finish before the bomb timer hits zero)
                if (State == Phase.PostPlant && a.Side == Side.Defense && a.WantsInteract && a.GlobalPosition.DistanceTo(Bomb.GlobalPosition) < 1.8f)
                {
                    doing = true;
                    if (a.InteractProgress == 0) SoundBank.Play3D("wire", Bomb.GlobalPosition, 0, 1, 30);
                    a.InteractLabel = "DEFUSING";
                    a.InteractProgress += dt / MatchConfig.DefuseTime;
                    if (a.InteractProgress >= 1)
                    {
                        a.InteractProgress = 0;
                        SoundBank.Play2D("defused", 0);
                        Hud?.Feed($"{a.DisplayName} defused the bomb");
                        EndRound(Side.Defense, "Bomb defused");
                        return;
                    }
                }
            }
            if (Mode == GameMode.Hostage && Hostage != null && !Hostage.Dead)
            {
                if (State == Phase.Live && a.Side == Side.Attack && Hostage.Carrier == null && a.WantsInteract && a.GlobalPosition.DistanceTo(Hostage.GlobalPosition) < 1.8f)
                {
                    doing = true;
                    a.InteractLabel = "SECURING HOSTAGE";
                    a.InteractProgress += dt / 1.5f;
                    if (a.InteractProgress >= 1)
                    {
                        a.InteractProgress = 0;
                        Hostage.Pickup(a);
                        Hud?.Feed($"{a.DisplayName} has the hostage");
                        doing = false;
                    }
                }
                if (Hostage.Carrier == a && Map.InExtraction(a.GlobalPosition))
                {
                    Hostage.Extracted = true;
                    Hostage.Drop(a.GlobalPosition + a.GlobalBasis.Z);
                    EndRound(Side.Attack, "Hostage extracted");
                    return;
                }
            }
            // reinforce wooden walls (defenders, player driven)
            if (!doing && a.Side == Side.Defense && a.WantsInteract && a.ReinforcementsLeft > 0 && RoundBased && State is Phase.Prep or Phase.Live)
            {
                var cell = LookedAtWall(a);
                if (cell != null && !cell.Reinforced && cell.Panels.Count == 3)
                {
                    doing = true;
                    a.InteractLabel = "REINFORCING";
                    a.InteractProgress += dt / 2.5f;
                    if (a.InteractProgress >= 1)
                    {
                        a.InteractProgress = 0;
                        a.ReinforcementsLeft--;
                        cell.Reinforce(Mats.Std(new Color(0.35f, 0.37f, 0.4f), 0.45f, 0.85f));
                        doing = false;
                    }
                }
            }
            if (!doing) { a.InteractProgress = 0; a.Busy = false; }
            else a.Busy = true;
        }
        if (State == Phase.Live && Mode == GameMode.Bomb && PhaseTime <= 0) CheckEnd();
    }

    WallCell LookedAtWall(Actor a)
    {
        var from = a.EyePos;
        var hit = a.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + a.AimForward * 2.2f, Layers.Solid, a.ExcludeRids));
        if (hit.Count == 0) return null;
        return (hit["collider"].As<GodotObject>() as Destructible)?.Cell;
    }

    void ProcessPoint(float dt)
    {
        _pointTick += dt;
        if (_pointTick < 2f) return;
        _pointTick = 0;
        var inside = new int[2];
        foreach (var a in Actors) if (a.Alive && Map.InPoint(a.GlobalPosition)) inside[Mathf.Clamp(a.Team, 0, 1)]++;
        if (inside[0] > 0 && inside[1] == 0) TeamScore[0] += inside[0];
        else if (inside[1] > 0 && inside[0] == 0) TeamScore[1] += inside[1];
    }

    public int[] PointOccupancy()
    {
        var inside = new int[2];
        if (Map == null) return inside;
        foreach (var a in Actors) if (a.Alive && Map.InPoint(a.GlobalPosition)) inside[Mathf.Clamp(a.Team, 0, 1)]++;
        return inside;
    }

    public void OnHostageKilled(Actor by)
    {
        if (!RoundBased || State is Phase.RoundEnd or Phase.MatchEnd) return;
        var loser = by?.Side ?? Side.Attack;
        EndRound(loser == Side.Attack ? Side.Defense : Side.Attack, $"Hostage killed by {(by?.DisplayName ?? "unknown")}");
    }

    // ================================================================ kills & respawns
    public void OnKilled(Actor victim, Actor killer, string weaponId, bool headshot)
    {
        string wname = weaponId != null && Catalog.Weapons.TryGetValue(weaponId, out var wd) ? wd.Name : (weaponId ?? "");
        if (weaponId != null && Catalog.Gadgets.TryGetValue(weaponId, out var gd)) wname = gd.Name;
        if (weaponId == "bomb") wname = "Bomb";
        if (Main.Verbose) GD.Print($"[t={Time.GetTicksMsec()/1000f:0}] KILL {killer?.DisplayName}(T{killer?.Team}) -> {victim?.DisplayName}(T{victim?.Team}) ({wname}{(headshot ? ", HS" : "")})");
        Hud?.KillFeed(killer, victim, wname, headshot);
        if (killer != null && killer.IsPlayer && weaponId != null)
        {
            Profile.D.Stats.WeaponKills.TryGetValue(weaponId, out var wk);
            Profile.D.Stats.WeaponKills[weaponId] = wk + 1;
        }
        if (victim.CarryingBomb && Bomb != null)
        {
            victim.CarryingBomb = false;
            Bomb.Carrier = null;
            var space = GetWorld3D().DirectSpaceState;
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(victim.GlobalPosition + Vector3.Up, victim.GlobalPosition + Vector3.Down * 3, Layers.World));
            Bomb.GlobalPosition = hit.Count > 0 ? (Vector3)hit["position"] : victim.GlobalPosition;
            Hud?.Feed("The bomb was dropped");
        }
        if (!RoundBased)
        {
            _respawns.Add((victim, Now + (Ffa ? 2.5f : 5f)));
            if (Ffa && killer != null && killer != victim && killer.Alive)
            {
                killer.GunGameLevel++;
                if (killer.GunGameLevel >= GunLadder.Count)
                {
                    Hud?.Banner($"{killer.DisplayName.ToUpper()} WINS", "Knife kill on the final level", 4f);
                    EndMatch();
                    return;
                }
                GiveGunGameWeapon(killer);
                if (killer.IsPlayer) Hud?.Toast($"Level {killer.GunGameLevel + 1}/{GunLadder.Count}: {Catalog.Weapon(GunLadder[killer.GunGameLevel]).Name}");
            }
        }
        if (victim.IsPlayer && RoundBased)
        {
            GetTree().CreateTimer(3f).Timeout += () =>
            {
                if (!IsInstanceValid(this) || State == Phase.MatchEnd || Player == null || Player.Alive || Spec != null) return;
                Spec = new SpectatorCam { Match = this, TeamOnly = 0 };
                AddChild(Spec);
            };
        }
    }

    void ProcessRespawns()
    {
        for (int i = _respawns.Count - 1; i >= 0; i--)
        {
            var (a, at) = _respawns[i];
            if (Now < at) continue;
            _respawns.RemoveAt(i);
            if (!IsInstanceValid(a) || a.Alive) continue;
            var pos = SpawnFor(a, Rng.RandiRange(0, 99));
            a.Revive(pos, YawTowards(pos, Map.PointCells.Count > 0 ? Map.PointCenter : Vector3.Zero));
            Equip(a);
            if (a.IsPlayer && Spec != null && !MatchConfig.Spectate) { Spec.QueueFree(); Spec = null; }
        }
        if (RoundBased && Spec != null && Player != null && Player.Alive && !MatchConfig.Spectate)
        {
            Spec.QueueFree(); Spec = null;
            Player.Cam.Current = true;
        }
    }

    // ================================================================ AI support
    public BotOrder GetOrder(BotBrain b)
    {
        var o = new BotOrder { Goal = b.GlobalPosition, Tolerance = 1f };
        if (Map == null) return o;
        switch (Mode)
        {
            case GameMode.Bomb: return BombOrder(b);
            case GameMode.Hostage: return HostageOrder(b);
            case GameMode.Point:
                o.Goal = Anchor(b, () => Map.PointCells[Rng.RandiRange(0, Map.PointCells.Count - 1)], 12f);
                o.Hold = true;
                o.Urgent = b.GlobalPosition.DistanceTo(Map.PointCenter) > 22;
                o.Walk = b.GlobalPosition.DistanceTo(Map.PointCenter) < 12;
                o.Look = NearestDoorLook(o.Goal);
                return o;
            default:
                // gun game: hunt
                var enemy = Actors.Where(a => a.Alive && AreEnemies(a, b)).OrderBy(a => a.GlobalPosition.DistanceTo(b.GlobalPosition)).FirstOrDefault();
                o.Goal = Anchor(b, () => enemy != null && Rng.Randf() < 0.6f ? enemy.GlobalPosition : Map.FfaSpawns[Rng.RandiRange(0, Map.FfaSpawns.Count - 1)], 7f);
                o.Urgent = true;
                return o;
        }
    }

    Vector3 Anchor(Actor b, System.Func<Vector3> pick, float refresh)
    {
        if (!_anchors.TryGetValue(b, out var p) || Now > _anchorTime.GetValueOrDefault(b))
        {
            p = pick();
            _anchors[b] = p;
            _anchorTime[b] = Now + refresh * Rng.RandfRange(0.7f, 1.3f);
        }
        return p;
    }

    static Vector3 Centroid(List<Vector3> pts)
    {
        var c = Vector3.Zero;
        foreach (var p in pts) c += p;
        return pts.Count > 0 ? c / pts.Count : c;
    }

    /// <summary>
    /// Attackers don't rush: after prep each one moves to a staging spot outside the building on the way to the
    /// objective, holds there, and leaves at its own time (an entry fragger goes first, the rest follow in waves).
    /// Losing teammates or the clock running down makes them push earlier.
    /// </summary>
    bool Staging(BotBrain b, Vector3 target, ref BotOrder o)
    {
        if (!_pushAt.TryGetValue(b, out float push))
        {
            int order = _pushAt.Count;
            push = MatchConfig.RoundTime - (order == 0 ? Rng.RandfRange(12, 22) : Rng.RandfRange(25, 65));
            _pushAt[b] = push;
        }
        int lost = Actors.Count(a => a.Side == Side.Attack && !a.Alive);
        if (PhaseTime - lost * 12f <= push)
        {
            if (_staging.Remove(b)) _anchors.Remove(b);
            return false;
        }
        if (!_staging.TryGetValue(b, out var sp)) { sp = StagingPoint(b.GlobalPosition, target); _staging[b] = sp; }
        o.Goal = sp;
        o.Hold = true; o.Walk = true; o.Tolerance = 1.5f;
        o.Look = target + Vector3.Up * 1.4f;
        return true;
    }

    Vector3 StagingPoint(Vector3 from, Vector3 target)
    {
        // furthest point along spawn->objective that is still clear of the building interior
        var best = from;
        for (float t = 0.15f; t <= 0.85f; t += 0.07f)
        {
            var p = from.Lerp(target, t);
            // stay well clear of the walls (and windows) while waiting
            bool near = Map.Interior.Any(i => new Vector2(i.X - p.X, i.Z - p.Z).LengthSquared() < 50f && Mathf.Abs(i.Y - p.Y) < 2f);
            if (near) break;
            best = p;
        }
        best += new Vector3(Rng.RandfRange(-1.5f, 1.5f), 0, Rng.RandfRange(-1.5f, 1.5f));
        var nav = GetWorld3D().NavigationMap;
        return NavigationServer3D.MapGetClosestPoint(nav, best);
    }

    Vector3? NearestDoorLook(Vector3 from)
    {
        if (Map.DoorPoints.Count == 0) return null;
        var d = Map.DoorPoints.OrderBy(p => p.DistanceTo(from)).Skip(Rng.RandiRange(0, 1)).First();
        return d + Vector3.Up * 1.4f;
    }

    BotOrder BombOrder(BotBrain b)
    {
        var o = new BotOrder { Goal = b.GlobalPosition, Tolerance = 0.8f };
        int idx = Actors.IndexOf(b);
        if (b.Side == Side.Attack)
        {
            var site = Map.Sites[TargetSite];
            if (State == Phase.Prep) { o.Hold = true; o.Goal = b.GlobalPosition; return o; }
            if (State == Phase.PostPlant && Bomb != null)
            {
                o.Goal = Anchor(b, () => Bomb.GlobalPosition + new Vector3(Rng.RandfRange(-4, 4), 0, Rng.RandfRange(-4, 4)), 15f);
                o.Hold = true; o.Look = NearestDoorLook(Bomb.GlobalPosition);
                return o;
            }
            if (b.CarryingBomb)
            {
                o.Goal = Anchor(b, () => site[Rng.RandiRange(0, site.Count - 1)], 999f);
                o.Interact = true; o.Hold = true; o.Urgent = PhaseTime < 60;
                return o;
            }
            if (Bomb != null && Bomb.Carrier == null && !Bomb.Planted)
            {
                var nearest = Actors.Where(a => a.Alive && a.Side == Side.Attack).OrderBy(a => a.GlobalPosition.DistanceTo(Bomb.GlobalPosition)).FirstOrDefault();
                if (nearest == b) { o.Goal = Bomb.GlobalPosition; o.Urgent = true; return o; }
            }
            if (Staging(b, Centroid(site), ref o)) return o;
            o.Goal = Anchor(b, () => site[Rng.RandiRange(0, site.Count - 1)] + new Vector3(Rng.RandfRange(-1, 1), 0, Rng.RandfRange(-1, 1)), 20f);
            o.Hold = PhaseTime > 100 && b.GlobalPosition.DistanceTo(o.Goal) < 3;
            o.Urgent = PhaseTime < 45;
            o.Walk = !o.Urgent && b.GlobalPosition.DistanceTo(o.Goal) < 16;
            o.Look = NearestDoorLook(o.Goal);
            return o;
        }
        // defense
        if (State == Phase.PostPlant && Bomb != null)
        {
            o.Goal = Bomb.GlobalPosition; o.Interact = true; o.Hold = true; o.Urgent = true; o.Tolerance = 1.0f;
            return o;
        }
        var mySite = Map.Sites[idx % 2];
        o.Goal = Anchor(b, () => mySite[Rng.RandiRange(0, mySite.Count - 1)] + new Vector3(Rng.RandfRange(-2.5f, 2.5f), 0, Rng.RandfRange(-2.5f, 2.5f)), 25f);
        o.Hold = true;
        o.Look = NearestDoorLook(o.Goal);
        return o;
    }

    BotOrder HostageOrder(BotBrain b)
    {
        var o = new BotOrder { Goal = b.GlobalPosition, Tolerance = 0.8f };
        if (Hostage == null) return o;
        if (b.Side == Side.Attack)
        {
            if (State == Phase.Prep) { o.Hold = true; return o; }
            if (Hostage.Carrier == b)
            {
                o.Goal = Map.Extractions.OrderBy(e => e.DistanceTo(b.GlobalPosition)).First();
                o.Urgent = true;
                return o;
            }
            if (Hostage.Carrier != null)
            {
                o.Goal = Hostage.Carrier.GlobalPosition + new Vector3(Rng.RandfRange(-2, 2), 0, Rng.RandfRange(-2, 2));
                return o;
            }
            var nearest = Actors.Where(a => a.Alive && a.Side == Side.Attack).OrderBy(a => a.GlobalPosition.DistanceTo(Hostage.GlobalPosition)).FirstOrDefault();
            if (Staging(b, Hostage.GlobalPosition, ref o)) return o;
            if (nearest == b || PhaseTime < 60) { o.Goal = Hostage.GlobalPosition; o.Interact = true; o.Hold = true; o.Tolerance = 1.1f; o.Walk = PhaseTime > 60 && b.GlobalPosition.DistanceTo(Hostage.GlobalPosition) < 14; return o; }
            o.Goal = Anchor(b, () => Hostage.GlobalPosition + new Vector3(Rng.RandfRange(-4, 4), 0, Rng.RandfRange(-4, 4)), 15f);
            o.Hold = true; o.Walk = b.GlobalPosition.DistanceTo(o.Goal) < 14; o.Look = NearestDoorLook(o.Goal);
            return o;
        }
        if (Hostage.Carrier != null)
        {
            o.Goal = Hostage.Carrier.GlobalPosition; o.Urgent = true;
            return o;
        }
        o.Goal = Anchor(b, () =>
        {
            var near = Map.Interior.Where(p => p.DistanceTo(Hostage.GlobalPosition) < 7).ToList();
            return near.Count > 0 ? near[Rng.RandiRange(0, near.Count - 1)] : Hostage.GlobalPosition;
        }, 25f);
        o.Hold = true;
        o.Look = NearestDoorLook(o.Goal);
        return o;
    }

    public void Noise(Actor source, Vector3 pos, float loudness)
    {
        foreach (var a in Actors)
            if (a is BotBrain b && b.Alive && AreEnemies(source, b)) b.HearNoise(pos, loudness);
    }

    public void ShareIntel(Actor spotter, Actor enemy)
    {
        foreach (var a in Actors)
            if (a is BotBrain b && b != spotter && b.Alive && !AreEnemies(spotter, b) && b.GlobalPosition.DistanceTo(spotter.GlobalPosition) < 25f && Rng.Randf() < 0.1f) b.Intel(enemy);
    }

    public void BulletWhiz(Actor shooter, Vector3 from, Vector3 to) { }

    public void Callout(Actor a, string text)
    {
        if (Player != null && a != Player && !AreEnemies(a, Player)) Hud?.Feed($"{a.DisplayName}: {text}");
    }

    public void Toast(Actor a, string text)
    {
        if (a != null && a.IsPlayer) Hud?.Toast(text);
    }

    public void AddSmoke(Vector3 pos, float r, float dur) => _smokes.Add((pos, r, Now + dur));

    public bool SmokeBlocks(Vector3 a, Vector3 b)
    {
        foreach (var (pos, r, _) in _smokes)
        {
            var ab = b - a;
            float t = Mathf.Clamp((pos - a).Dot(ab) / Mathf.Max(0.001f, ab.LengthSquared()), 0, 1);
            if ((a + ab * t).DistanceTo(pos) < r * 0.85f) return true;
        }
        return false;
    }

    public string TimerText()
    {
        float t = State == Phase.PostPlant ? BombTimer : PhaseTime;
        int s = Mathf.CeilToInt(Mathf.Max(0, t));
        return $"{s / 60}:{s % 60:00}";
    }
}
