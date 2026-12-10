using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

public class MapTheme
{
    public string Id, Name, Desc;
    public GameMode[] Modes;
    public string Sky = "day";
    public Color WallTint, WallBand, FloorTint, FloorTint2, GroundTint, GroundTint2, CeilingTint;
    public int FloorKind = 1, GroundKind = 3, WallKind = 5;
    public Color LightColor = new(1f, 0.9f, 0.75f);
}

public class MapInfo
{
    public MapTheme Theme;
    public float Cell = 1.3f;
    public int W, H;
    public string[] Rows;
    public readonly List<Vector3> AttackSpawns = new(), DefenseSpawns = new(), FfaSpawns = new(), HostageSpots = new(), PointCells = new(), Interior = new();
    public readonly List<Vector3>[] Sites = { new(), new() };
    public Vector3[] SiteCenters = new Vector3[2];
    public Vector3 PointCenter;
    public readonly List<Vector3> Extractions = new();
    public readonly List<Vector3> DoorPoints = new();
    public readonly List<WallCell> WallCells = new();
    public NavigationRegion3D Nav;
    public Aabb Bounds;

    public Vector3 CellPos(int x, int y) => new((x - W / 2f + 0.5f) * Cell, 0, (y - H / 2f + 0.5f) * Cell);
    public Vector2I ToCell(Vector3 p) => new(Mathf.FloorToInt(p.X / Cell + W / 2f), Mathf.FloorToInt(p.Z / Cell + H / 2f));
    public char At(int x, int y) => x < 0 || y < 0 || y >= H || x >= W ? ' ' : Rows[y][x];

    public int SiteAt(Vector3 p)
    {
        var c = ToCell(p);
        char ch = At(c.X, c.Y);
        if (p.Y > 2.5f) return -1;
        return ch == 'A' ? 0 : ch == 'B' ? 1 : -1;
    }

    public bool InPoint(Vector3 p)
    {
        var c = ToCell(p);
        return At(c.X, c.Y) == 'P' && p.Y < 2.5f;
    }

    public bool InExtraction(Vector3 p) => Extractions.Any(e => new Vector2(e.X - p.X, e.Z - p.Z).Length() < 4.5f);
}

/// <summary>Builds a playable level from an ASCII layout in res://Maps/&lt;id&gt;.txt (see README for the legend).</summary>
public static class MapBuilder
{
    public const float WallH = 3.2f, Thick = 0.3f;
    static readonly RandomNumberGenerator Rng = new();

    public static readonly Dictionary<string, MapTheme> Themes = new()
    {
        ["harbor"] = new MapTheme
        {
            Id = "harbor", Name = "Harbor House", Desc = "Waterfront safehouse. Sunny afternoon.", Modes = new[] { GameMode.Bomb, GameMode.Hostage, GameMode.Point }, Sky = "day",
            WallTint = new Color("d8cdb6"), WallBand = new Color("7d6a55"), FloorTint = new Color("8a5a32"), FloorTint2 = new Color("b07a48"), GroundTint = new Color("4f6b2e"), GroundTint2 = new Color("6e7f3d"), CeilingTint = new Color("e8e4dc"), FloorKind = 1, GroundKind = 3
        },
        ["lodge"] = new MapTheme
        {
            Id = "lodge", Name = "Ridge Lodge", Desc = "Mountain cabin in the snow at sunset.", Modes = new[] { GameMode.Bomb, GameMode.Hostage, GameMode.Point }, Sky = "sunset",
            WallTint = new Color("9a6a42"), WallBand = new Color("5a3a22"), FloorTint = new Color("5e3b22"), FloorTint2 = new Color("7d5234"), GroundTint = new Color("e8eef5"), GroundTint2 = new Color("c4d0de"), CeilingTint = new Color("6b4a30"), FloorKind = 1, GroundKind = 8, WallKind = 1, LightColor = new Color(1f, 0.78f, 0.5f)
        },
        ["office"] = new MapTheme
        {
            Id = "office", Name = "Night Office", Desc = "Corporate floor after hours.", Modes = new[] { GameMode.Bomb, GameMode.Hostage, GameMode.Point }, Sky = "night",
            WallTint = new Color("c9d2da"), WallBand = new Color("4a5560"), FloorTint = new Color("4a5566"), FloorTint2 = new Color("3a4454"), GroundTint = new Color("2c2e31"), GroundTint2 = new Color("3a3c40"), CeilingTint = new Color("dfe4e8"), FloorKind = 7, GroundKind = 4, LightColor = new Color(0.85f, 0.92f, 1f)
        },
        ["villa"] = new MapTheme
        {
            Id = "villa", Name = "Villa Sol", Desc = "Mediterranean villa on an overcast morning.", Modes = new[] { GameMode.Bomb, GameMode.Hostage, GameMode.Point }, Sky = "overcast",
            WallTint = new Color("e2b48a"), WallBand = new Color("9a5b3a"), FloorTint = new Color("c9b89a"), FloorTint2 = new Color("a8432e"), GroundTint = new Color("7a6a48"), GroundTint2 = new Color("5d6b38"), CeilingTint = new Color("f0e6d6"), FloorKind = 2, GroundKind = 3
        },
        ["paintball"] = new MapTheme
        {
            Id = "paintball", Name = "Paintball Park", Desc = "Inflatable bunkers. Gun Game only.", Modes = new[] { GameMode.GunGame }, Sky = "day",
            WallTint = new Color("e8e8e8"), WallBand = new Color("2a7ad8"), FloorTint = new Color("9a9a9a"), FloorTint2 = new Color("7a7a7a"), GroundTint = new Color("4f8a2e"), GroundTint2 = new Color("6ea03d"), CeilingTint = new Color("ffffff"), FloorKind = 0, GroundKind = 3
        },
        ["airport"] = new MapTheme
        {
            Id = "airport", Name = "Terminal 4", Desc = "Airport departures hall. Gun Game only.", Modes = new[] { GameMode.GunGame }, Sky = "overcast",
            WallTint = new Color("d9dde2"), WallBand = new Color("2d3a4a"), FloorTint = new Color("e4e6e8"), FloorTint2 = new Color("c4c8cc"), GroundTint = new Color("35373a"), GroundTint2 = new Color("45474b"), CeilingTint = new Color("f4f6f8"), FloorKind = 2, GroundKind = 4, LightColor = new Color(0.95f, 0.97f, 1f)
        },
    };

    public static IEnumerable<MapTheme> MapsFor(GameMode m) => Themes.Values.Where(t => t.Modes.Contains(m));

    static ShaderMaterial WorldMat(int kind, Color a, Color b, float scale = 1f, string texName = null)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/world.gdshader") };
        m.SetShaderParameter("kind", kind);
        m.SetShaderParameter("tint", a);
        m.SetShaderParameter("tint2", b);
        m.SetShaderParameter("scale", scale);
        if (texName != null && ResourceLoader.Exists($"res://assets/textures/{texName}.png"))
        {
            m.SetShaderParameter("use_tex", true);
            m.SetShaderParameter("tex", GD.Load<Texture2D>($"res://assets/textures/{texName}.png"));
        }
        return m;
    }

    static bool Wallish(char c) => c is '#' or 'W' or 'R' or 'w' or 'D' or '/';
    static bool Covered(char c) => c is '.' or 'A' or 'B' or 'H' or 'P' or 'd' or 'T' or 'S' or '#' or 'W' or 'R' or 'w' or 'D' or '/';
    static bool InteriorFloor(char c) => c is '.' or 'A' or 'B' or 'H' or 'P' or 'd' or 'T' or 'S' or 'D' or '/' or 'W' or 'R' or 'w';

    // ======================================================================
    public static MapInfo Build(string id, Node3D parent)
    {
        var theme = Themes.TryGetValue(id, out var th) ? th : Themes["harbor"];
        var info = new MapInfo { Theme = theme };
        Rng.Seed = (ulong)id.GetHashCode();
        string text = "";
        var path = $"res://Maps/{id}.txt";
        if (FileAccess.FileExists(path)) { using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read); text = f.GetAsText(); }
        var rows = text.Replace("\r", "").Split('\n').ToList();
        while (rows.Count > 0 && rows[^1].Trim().Length == 0 && rows.Count > 1 && rows[^2].Trim().Length == 0) rows.RemoveAt(rows.Count - 1);
        int w = rows.Max(r => r.Length);
        info.Rows = rows.Select(r => r.PadRight(w)).ToArray();
        info.W = w; info.H = info.Rows.Length;
        float C = info.Cell;

        BuildEnvironment(theme, parent);

        var nav = new NavigationRegion3D { Name = "Nav" };
        var nm = new NavigationMesh
        {
            AgentRadius = 0.25f, AgentHeight = 1.75f, AgentMaxClimb = 0.25f, AgentMaxSlope = 40, CellSize = 0.25f, CellHeight = 0.25f,
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders, GeometryCollisionMask = Layers.World,
        };
        nav.NavigationMesh = nm;
        parent.AddChild(nav);
        info.Nav = nav;

        var wallMat = WorldMat(theme.WallKind, theme.WallTint, theme.WallBand, theme.WallKind == 1 ? 0.8f : 1f, $"{id}_wall");
        var floorMat = WorldMat(theme.FloorKind, theme.FloorTint, theme.FloorTint2, theme.FloorKind == 2 ? 1f : 0.8f, $"{id}_floor");
        var ceilMat = WorldMat(9, theme.CeilingTint, theme.CeilingTint, 1, $"{id}_ceiling");
        var groundMat = WorldMat(theme.GroundKind, theme.GroundTint, theme.GroundTint2, 0.5f, $"{id}_ground");
        var woodMat = WorldMat(1, new Color("8a6a45"), new Color("b8946a"), 1.2f, "wood");
        var darkWood = WorldMat(1, new Color("5a3d24"), new Color("7a5532"), 1.2f, "wood_dark");
        var plateMat = Mats.Std(new Color(0.35f, 0.37f, 0.4f), 0.45f, 0.85f);
        var trimMat = Mats.Std(theme.WallBand.Darkened(0.2f), 0.7f);

        var batch = new Batcher();
        // ground
        float gw = (w + 24) * C, gh = (info.H + 24) * C;
        batch.Box(groundMat, new Vector3(0, -0.25f, 0), new Vector3(gw, 0.5f, gh));
        // outer boundary (invisible) + fence visuals
        var bounds = new StaticBody3D { Name = "Bounds", CollisionLayer = Layers.World };
        float bx = (w / 2f + 3) * C, bz = (info.H / 2f + 3) * C;
        foreach (var (p, s) in new[] { (new Vector3(0, 3, -bz), new Vector3(bx * 2, 6, 0.5f)), (new Vector3(0, 3, bz), new Vector3(bx * 2, 6, 0.5f)), (new Vector3(-bx, 3, 0), new Vector3(0.5f, 6, bz * 2)), (new Vector3(bx, 3, 0), new Vector3(0.5f, 6, bz * 2)) })
        {
            bounds.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = s }, Position = p });
            batch.Box(Mats.Std(new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.6f), new Vector3(p.X, 0.9f, p.Z), new Vector3(Mathf.Max(s.X, 0.06f) == 0.5f ? 0.06f : s.X, 1.8f, s.Z == 0.5f ? 0.06f : s.Z));
        }
        nav.AddChild(bounds);
        info.Bounds = new Aabb(new Vector3(-bx, 0, -bz), new Vector3(bx * 2, 6, bz * 2));

        // floors & roofs: merge runs per row
        for (int y = 0; y < info.H; y++)
        {
            int x = 0;
            while (x < w)
            {
                if (!Covered(info.At(x, y))) { x++; continue; }
                int x0 = x;
                while (x < w && Covered(info.At(x, y))) x++;
                var a = info.CellPos(x0, y); var b = info.CellPos(x - 1, y);
                var center = (a + b) / 2;
                float len = (x - x0) * C;
                batch.Box(floorMat, center + new Vector3(0, 0.01f, 0), new Vector3(len, 0.04f, C));
                batch.Box(ceilMat, center + new Vector3(0, WallH + 0.15f, 0), new Vector3(len, 0.3f, C));
            }
        }

        var lightsRoot = new Node3D { Name = "Lights" };
        parent.AddChild(lightsRoot);
        var props = new Node3D { Name = "Props" };
        nav.AddChild(props);

        for (int y = 0; y < info.H; y++)
            for (int x = 0; x < w; x++)
            {
                char ch = info.At(x, y);
                var p = info.CellPos(x, y);
                bool horiz = Wallish(info.At(x - 1, y)) || Wallish(info.At(x + 1, y));
                bool vert = Wallish(info.At(x, y - 1)) || Wallish(info.At(x, y + 1));
                if (ch != '#' && !horiz && !vert) horiz = true;
                if (ch != '#' && horiz && vert) horiz = !(Wallish(info.At(x, y - 1)) && Wallish(info.At(x, y + 1)));
                switch (ch)
                {
                    case '#':
                        batch.Box(wallMat, p + new Vector3(0, WallH / 2, 0), new Vector3(Thick, WallH, Thick));
                        if (Wallish(info.At(x - 1, y))) batch.Box(wallMat, p + new Vector3(-C / 4, WallH / 2, 0), new Vector3(C / 2, WallH, Thick));
                        if (Wallish(info.At(x + 1, y))) batch.Box(wallMat, p + new Vector3(C / 4, WallH / 2, 0), new Vector3(C / 2, WallH, Thick));
                        if (Wallish(info.At(x, y - 1))) batch.Box(wallMat, p + new Vector3(0, WallH / 2, -C / 4), new Vector3(Thick, WallH, C / 2));
                        if (Wallish(info.At(x, y + 1))) batch.Box(wallMat, p + new Vector3(0, WallH / 2, C / 4), new Vector3(Thick, WallH, C / 2));
                        break;
                    case 'w':
                        batch.Box(wallMat, p + new Vector3(0, 0.475f, 0), Oriented(horiz, C, 0.95f));
                        batch.Box(wallMat, p + new Vector3(0, (2.2f + WallH) / 2, 0), Oriented(horiz, C, WallH - 2.2f));
                        batch.Box(trimMat, p + new Vector3(0, 0.97f, 0), Oriented(horiz, C, 0.04f, Thick + 0.06f));
                        AddBarricade(nav, p + new Vector3(0, 0.95f + 0.625f, 0), horiz, C, 1.25f, woodMat, 4);
                        break;
                    case 'D':
                        batch.Box(wallMat, p + new Vector3(0, (2.3f + WallH) / 2, 0), Oriented(horiz, C, WallH - 2.3f));
                        AddBarricade(nav, p + new Vector3(0, 1.15f, 0), horiz, C, 2.3f, woodMat, 5);
                        info.DoorPoints.Add(p);
                        break;
                    case '/':
                        batch.Box(wallMat, p + new Vector3(0, (2.3f + WallH) / 2, 0), Oriented(horiz, C, WallH - 2.3f));
                        info.DoorPoints.Add(p);
                        break;
                    case 'W':
                    case 'R':
                        var cell = AddWoodWall(nav, info, x, y, p, horiz, C, woodMat);
                        if (ch == 'R') cell.Reinforce(plateMat);
                        break;
                    case 'c':
                        AddCrate(props, p, C, darkWood, woodMat);
                        break;
                    case 'C':
                        AddCar(props, p);
                        break;
                    case 't':
                        AddTree(props, p, theme);
                        break;
                    case 'T':
                        AddTable(props, p, darkWood);
                        break;
                    case 'S':
                        AddShelf(props, p, darkWood, horiz);
                        break;
                    case 'I':
                        AddInflatable(props, p);
                        break;
                }
                // markers
                switch (ch)
                {
                    case 'a': info.AttackSpawns.Add(p); break;
                    case 'd': info.DefenseSpawns.Add(p); break;
                    case 'g': info.FfaSpawns.Add(p); break;
                    case 'H': info.HostageSpots.Add(p); break;
                    case 'P': info.PointCells.Add(p); break;
                    case 'A': info.Sites[0].Add(p); break;
                    case 'B': info.Sites[1].Add(p); break;
                }
                if (ch is '.' or 'A' or 'B' or 'H' or 'P' or 'd') info.Interior.Add(p);
                // interior lights on a grid
                if (ch is '.' or 'A' or 'B' or 'H' or 'P' or 'd' && x % 5 == 2 && y % 4 == 2) AddLight(lightsRoot, batch, p, theme);
            }

        // site / point visuals
        for (int s = 0; s < 2; s++)
        {
            if (info.Sites[s].Count == 0) continue;
            var c = info.Sites[s].Aggregate(Vector3.Zero, (acc, v) => acc + v) / info.Sites[s].Count;
            info.SiteCenters[s] = c;
            var col = s == 0 ? new Color(1f, 0.55f, 0.1f) : new Color(0.2f, 0.6f, 1f);
            foreach (var cp in info.Sites[s]) batch.Box(Mats.Std(new Color(col, 0.18f), 0.9f, 0, 0.2f, true), cp + new Vector3(0, 0.035f, 0), new Vector3(C * 0.96f, 0.01f, C * 0.96f));
            var m = Marker.Create(s == 0 ? "A" : "B", col, 2.7f);
            parent.AddChild(m);
            m.Position = c;
        }
        if (info.PointCells.Count > 0)
        {
            info.PointCenter = info.PointCells.Aggregate(Vector3.Zero, (acc, v) => acc + v) / info.PointCells.Count;
            foreach (var cp in info.PointCells) batch.Box(Mats.Std(new Color(1f, 1f, 1f, 0.12f), 0.9f, 0, 0.3f, true), cp + new Vector3(0, 0.035f, 0), new Vector3(C * 0.96f, 0.01f, C * 0.96f));
        }
        // extraction zones = centers of attacker spawn clusters
        foreach (var cluster in Cluster(info.AttackSpawns, 4f))
            info.Extractions.Add(cluster);
        if (info.FfaSpawns.Count == 0) info.FfaSpawns.AddRange(info.AttackSpawns.Concat(info.DefenseSpawns));
        if (info.DefenseSpawns.Count == 0) info.DefenseSpawns.AddRange(info.Interior.Take(6));

        batch.Commit(nav, "Level");
        Destructible.NavDirty += () => ScheduleRebake(nav);
        nav.BakeNavigationMesh(false);
        return info;
    }

    static bool _rebakePending;
    static void ScheduleRebake(NavigationRegion3D nav)
    {
        if (_rebakePending || !GodotObject.IsInstanceValid(nav) || !nav.IsInsideTree()) return;
        _rebakePending = true;
        nav.GetTree().CreateTimer(0.75f).Timeout += () =>
        {
            _rebakePending = false;
            if (GodotObject.IsInstanceValid(nav) && nav.IsInsideTree() && !nav.IsBaking()) nav.BakeNavigationMesh(true);
        };
    }

    public static void ClearEvents()
    {
        Destructible.ClearNavDirty();
        _rebakePending = false;
    }

    static IEnumerable<Vector3> Cluster(List<Vector3> pts, float r)
    {
        var left = new List<Vector3>(pts);
        while (left.Count > 0)
        {
            var seed = left[0];
            var group = left.Where(p => p.DistanceTo(seed) < r).ToList();
            foreach (var g in group) left.Remove(g);
            yield return group.Aggregate(Vector3.Zero, (a, b) => a + b) / group.Count;
        }
    }

    static Vector3 Oriented(bool horiz, float len, float h, float thick = Thick) => horiz ? new Vector3(len, h, thick) : new Vector3(thick, h, len);

    // ---------------------------------------------------------------- pieces
    static void AddBarricade(Node3D parent, Vector3 center, bool horiz, float C, float h, Material wood, int planks)
    {
        var size = new Vector3(C, h, 0.08f);
        var d = Destructible.Create(Destructible.Kind.Barricade, size, wood, 150, false);
        d.Name = "Barricade";
        var vis = new Node3D();
        d.AddChild(vis);
        float ph = h / planks;
        for (int i = 0; i < planks; i++)
        {
            var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(C * 0.98f, ph * 0.78f, 0.05f) }, MaterialOverride = wood };
            mi.Position = new Vector3(0, -h / 2 + ph * (i + 0.5f), 0);
            mi.RotationDegrees = new Vector3(0, 0, Rng.RandfRange(-6, 6));
            vis.AddChild(mi);
        }
        parent.AddChild(d);
        d.Position = center;
        if (!horiz) d.RotationDegrees = new Vector3(0, 90, 0);
    }

    static WallCell AddWoodWall(Node3D parent, MapInfo info, int x, int y, Vector3 p, bool horiz, float C, Material wood)
    {
        var cell = new WallCell { Name = $"WoodWall_{x}_{y}", Width = C, Height = WallH, Horizontal = horiz };
        parent.AddChild(cell);
        cell.Position = p;
        if (!horiz) cell.RotationDegrees = new Vector3(0, 90, 0);
        // inside normal: towards the side with more interior cells
        int s1 = 0, s2 = 0;
        for (int k = 1; k <= 2; k++)
        {
            if (horiz) { if (info.At(x, y - k) is '.' or 'A' or 'B' or 'H' or 'P') s1++; if (info.At(x, y + k) is '.' or 'A' or 'B' or 'H' or 'P') s2++; }
            else { if (info.At(x - k, y) is '.' or 'A' or 'B' or 'H' or 'P') s1++; if (info.At(x + k, y) is '.' or 'A' or 'B' or 'H' or 'P') s2++; }
        }
        cell.InsideNormal = horiz ? new Vector3(0, 0, s1 >= s2 ? -1 : 1) : new Vector3(s1 >= s2 ? -1 : 1, 0, 0);
        float ph = WallH / 3f;
        for (int i = 0; i < 3; i++)
        {
            var size = new Vector3(C, ph, 0.16f);
            var d = Destructible.Create(Destructible.Kind.WallPanel, size, wood, 120, true);
            d.Cell = cell;
            var vis = new Node3D();
            d.AddChild(vis);
            vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = wood });
            vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.08f, ph, 0.18f) }, MaterialOverride = Mats.Std(new Color("4a3420"), 0.8f), Position = new Vector3(-C / 2 + 0.04f, 0, 0) });
            cell.AddChild(d);
            d.Position = new Vector3(0, ph * (i + 0.5f), 0);
            cell.Panels.Add(d);
        }
        info.WallCells.Add(cell);
        return cell;
    }

    static void AddCrate(Node3D parent, Vector3 p, float C, Material dark, Material wood)
    {
        float s = Rng.RandfRange(0.95f, 1.2f);
        var size = new Vector3(s, s, s);
        var d = Destructible.Create(Destructible.Kind.Prop, size, wood, 260, true);
        d.Name = "Crate";
        var vis = new Node3D();
        d.AddChild(vis);
        vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = wood });
        foreach (var e in new[] { new Vector3(1, 1, 0), new Vector3(1, -1, 0), new Vector3(-1, 1, 0), new Vector3(-1, -1, 0) })
            vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.08f, s + 0.02f) }, MaterialOverride = dark, Position = new Vector3(e.X * s / 2, e.Y * s / 2, 0) });
        vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(s * 1.35f, 0.08f, s + 0.02f) }, MaterialOverride = dark, RotationDegrees = new Vector3(0, 0, 45) });
        parent.AddChild(d);
        d.Position = p + new Vector3(0, s / 2, 0);
        d.RotationDegrees = new Vector3(0, Rng.RandfRange(-15, 15), 0);
    }

    static void AddTable(Node3D parent, Vector3 p, Material wood)
    {
        var size = new Vector3(1.4f, 0.8f, 0.8f);
        var d = Destructible.Create(Destructible.Kind.Prop, size, wood, 150, true);
        d.Name = "Table";
        d.GetChild<CollisionShape3D>(0).Position = new Vector3(0, 0.4f, 0);
        var vis = new Node3D();
        d.AddChild(vis);
        vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.4f, 0.06f, 0.8f) }, MaterialOverride = wood, Position = new Vector3(0, 0.77f, 0) });
        foreach (var e in new[] { new Vector3(1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(-1, 0, -1) })
            vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.06f, 0.74f, 0.06f) }, MaterialOverride = wood, Position = new Vector3(e.X * 0.63f, 0.37f, e.Z * 0.33f) });
        // clutter
        vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.35f, 0.05f, 0.25f) }, MaterialOverride = Mats.Std(new Color(0.85f, 0.85f, 0.8f), 0.9f), Position = new Vector3(0.2f, 0.82f, 0), RotationDegrees = new Vector3(0, 20, 0) });
        vis.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.035f, Height = 0.1f }, MaterialOverride = Mats.Std(new Color(0.8f, 0.2f, 0.15f), 0.6f), Position = new Vector3(-0.35f, 0.85f, 0.15f) });
        parent.AddChild(d);
        d.Position = p;
        d.RotationDegrees = new Vector3(0, Rng.RandiRange(0, 1) * 90 + Rng.RandfRange(-8, 8), 0);
    }

    static void AddShelf(Node3D parent, Vector3 p, Material wood, bool horiz)
    {
        var size = new Vector3(1.25f, 2.0f, 0.45f);
        var d = Destructible.Create(Destructible.Kind.Prop, size, wood, 300, true);
        d.Name = "Shelf";
        d.GetChild<CollisionShape3D>(0).Position = new Vector3(0, 1f, 0);
        var vis = new Node3D();
        d.AddChild(vis);
        foreach (var sx in new[] { -0.6f, 0.6f }) vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 2f, 0.45f) }, MaterialOverride = wood, Position = new Vector3(sx, 1f, 0) });
        for (int i = 0; i < 4; i++)
        {
            vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.2f, 0.04f, 0.44f) }, MaterialOverride = wood, Position = new Vector3(0, 0.1f + i * 0.6f, 0) });
            for (int k = 0; k < 3; k++)
                if (Rng.Randf() < 0.7f)
                    vis.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Rng.RandfRange(0.15f, 0.3f), Rng.RandfRange(0.15f, 0.35f), 0.3f) }, MaterialOverride = Mats.Std(Color.FromHsv(Rng.Randf(), 0.4f, 0.6f), 0.8f), Position = new Vector3(-0.4f + k * 0.4f, 0.3f + i * 0.6f, 0) });
        }
        parent.AddChild(d);
        d.Position = p;
        d.RotationDegrees = new Vector3(0, horiz ? 0 : 90, 0);
    }

    static void AddCar(Node3D parent, Vector3 p)
    {
        var body = new StaticBody3D { Name = "Car", CollisionLayer = Layers.World };
        body.SetMeta("surface", "metal");
        var col = new[] { new Color("8a1c1c"), new Color("1c3a8a"), new Color("dddddd"), new Color("222222"), new Color("3a6a3a") }[Rng.RandiRange(0, 4)];
        var paint = Mats.Std(col, 0.25f, 0.6f);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.9f, 1.3f, 4.3f) }, Position = new Vector3(0, 0.75f, 0) });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.9f, 0.7f, 4.3f) }, MaterialOverride = paint, Position = new Vector3(0, 0.65f, 0) });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.7f, 0.6f, 2.2f) }, MaterialOverride = paint, Position = new Vector3(0, 1.3f, -0.2f) });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.72f, 0.45f, 2.0f) }, MaterialOverride = Mats.Std(new Color(0.1f, 0.12f, 0.15f), 0.05f, 0.5f), Position = new Vector3(0, 1.32f, -0.2f) });
        foreach (var e in new[] { new Vector3(1, 0, 1.3f), new Vector3(-1, 0, 1.3f), new Vector3(1, 0, -1.3f), new Vector3(-1, 0, -1.3f) })
        {
            var wh = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.25f }, MaterialOverride = Mats.Std(new Color(0.05f, 0.05f, 0.05f), 0.9f), Position = new Vector3(e.X * 0.85f, 0.35f, e.Z), RotationDegrees = new Vector3(0, 0, 90) };
            body.AddChild(wh);
        }
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.5f, 0.15f, 0.05f) }, MaterialOverride = Mats.Std(new Color(1, 0.95f, 0.8f), 0.2f, 0, 1.5f), Position = new Vector3(0, 0.75f, -2.16f) });
        parent.AddChild(body);
        body.Position = p;
        body.RotationDegrees = new Vector3(0, Rng.RandiRange(0, 3) * 90 + Rng.RandfRange(-10, 10), 0);
    }

    static void AddTree(Node3D parent, Vector3 p, MapTheme theme)
    {
        var body = new StaticBody3D { Name = "Tree", CollisionLayer = Layers.World };
        body.SetMeta("surface", "wood");
        float h = Rng.RandfRange(3.5f, 5.5f);
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.25f, Height = h }, Position = new Vector3(0, h / 2, 0) });
        body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.28f, Height = h }, MaterialOverride = Mats.Std(new Color("4a3424"), 0.95f), Position = new Vector3(0, h / 2, 0) });
        bool snowy = theme.GroundKind == 8;
        var leaf = Mats.Std(snowy ? new Color("2c4a38") : new Color("2f5a24").Lightened(Rng.Randf() * 0.15f), 0.9f);
        if (snowy)
        {
            for (int i = 0; i < 3; i++)
                body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 1.6f - i * 0.4f, Height = 1.8f }, MaterialOverride = leaf, Position = new Vector3(0, h * 0.45f + i * 1.1f, 0) });
        }
        else
        {
            for (int i = 0; i < 4; i++)
                body.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = Rng.RandfRange(1f, 1.6f), Height = Rng.RandfRange(1.8f, 2.6f) }, MaterialOverride = leaf, Position = new Vector3(Rng.RandfRange(-0.7f, 0.7f), h + Rng.RandfRange(-0.6f, 0.5f), Rng.RandfRange(-0.7f, 0.7f)) });
        }
        parent.AddChild(body);
        body.Position = p;
    }

    static void AddInflatable(Node3D parent, Vector3 p)
    {
        var body = new StaticBody3D { Name = "Bunker", CollisionLayer = Layers.World };
        var col = new[] { new Color("e83a3a"), new Color("2a7ad8"), new Color("f2c21a"), new Color("2ab85a"), new Color("e86a1a") }[Rng.RandiRange(0, 4)];
        var m = Mats.Std(col, 0.35f, 0.05f);
        int shape = Rng.RandiRange(0, 2);
        if (shape == 0)
        {
            body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.8f, Height = 2.2f }, Position = new Vector3(0, 1.1f, 0) });
            body.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.8f, Height = 2.4f }, MaterialOverride = m, Position = new Vector3(0, 1.1f, 0) });
        }
        else if (shape == 1)
        {
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.6f, 1.3f, 0.9f) }, Position = new Vector3(0, 0.65f, 0) });
            body.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.6f, Height = 2.8f }, MaterialOverride = m, Position = new Vector3(0, 0.6f, 0), RotationDegrees = new Vector3(0, 0, 90) });
        }
        else
        {
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.4f, 2.4f, 1.4f) }, Position = new Vector3(0, 1.2f, 0) });
            body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.9f, Height = 2.6f, RadialSegments = 4 }, MaterialOverride = m, Position = new Vector3(0, 1.3f, 0) });
        }
        parent.AddChild(body);
        body.Position = p;
        body.RotationDegrees = new Vector3(0, Rng.RandfRange(0, 360), 0);
    }

    static void AddLight(Node3D lights, Batcher batch, Vector3 p, MapTheme theme)
    {
        var l = new OmniLight3D
        {
            LightColor = theme.LightColor, LightEnergy = theme.Sky == "night" ? 1.6f : 0.9f, OmniRange = 7.5f, OmniAttenuation = 1.2f,
            ShadowEnabled = Profile.D.Settings.Shadows >= 3 && !Boot.IsMobile, Position = p + new Vector3(0, WallH - 0.3f, 0)
        };
        lights.AddChild(l);
        batch.Box(Mats.Std(theme.LightColor, 0.3f, 0, 3f), p + new Vector3(0, WallH - 0.03f, 0), new Vector3(0.8f, 0.05f, 0.25f));
    }

    static void BuildEnvironment(MapTheme theme, Node3D parent)
    {
        var sky = new ProceduralSkyMaterial();
        var sun = new DirectionalLight3D { Name = "Sun", ShadowEnabled = true, ShadowBias = 0.03f, ShadowNormalBias = 1.2f };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 6f,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightSkyContribution = 0.6f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            SsaoRadius = 1.2f, SsaoIntensity = 1.6f,
            GlowIntensity = 0.5f, GlowBloom = 0.05f, GlowHdrThreshold = 1.1f,
            FogEnabled = true, FogDensity = 0.004f,
            VolumetricFogDensity = 0.008f, VolumetricFogLength = 40,
            AdjustmentEnabled = true, AdjustmentContrast = 1.08f, AdjustmentSaturation = 1.08f,
            SdfgiUseOcclusion = true,
        };
        switch (theme.Sky)
        {
            case "sunset":
                sky.SkyTopColor = new Color("2b3a6a"); sky.SkyHorizonColor = new Color("f0a060"); sky.GroundHorizonColor = new Color("c08060"); sky.GroundBottomColor = new Color("302020");
                sun.LightColor = new Color(1f, 0.7f, 0.45f); sun.LightEnergy = 1.3f; sun.RotationDegrees = new Vector3(-14, 35, 0);
                env.FogLightColor = new Color("d89070");
                break;
            case "night":
                sky.SkyTopColor = new Color("050812"); sky.SkyHorizonColor = new Color("1a2338"); sky.GroundHorizonColor = new Color("10141c"); sky.GroundBottomColor = new Color("05060a");
                sun.LightColor = new Color(0.55f, 0.65f, 1f); sun.LightEnergy = 0.25f; sun.RotationDegrees = new Vector3(-50, -30, 0);
                env.AmbientLightSkyContribution = 0.35f; env.FogLightColor = new Color("1a2338");
                break;
            case "overcast":
                sky.SkyTopColor = new Color("8a96a4"); sky.SkyHorizonColor = new Color("c4ccd4"); sky.GroundHorizonColor = new Color("9aa0a6"); sky.GroundBottomColor = new Color("404448");
                sun.LightColor = new Color(0.95f, 0.97f, 1f); sun.LightEnergy = 0.7f; sun.RotationDegrees = new Vector3(-60, 20, 0);
                env.FogLightColor = new Color("aab2ba"); env.FogDensity = 0.008f;
                break;
            default:
                sky.SkyTopColor = new Color("3a6ab8"); sky.SkyHorizonColor = new Color("a8c4e0"); sky.GroundHorizonColor = new Color("a0a8b0"); sky.GroundBottomColor = new Color("404850");
                sun.LightColor = new Color(1f, 0.95f, 0.85f); sun.LightEnergy = 1.4f; sun.RotationDegrees = new Vector3(-48, 40, 0);
                env.FogLightColor = new Color("b8cce0");
                break;
        }
        sky.SunAngleMax = 20;
        env.Sky = new Sky { SkyMaterial = sky };
        Graphics.ApplyEnvironment(env, sun);
        var we = new WorldEnvironment { Name = "WorldEnvironment", Environment = env };
        parent.AddChild(we);
        parent.AddChild(sun);
    }

    /// <summary>Merges thousands of boxes into a few meshes + one trimesh collider.</summary>
    class Batcher
    {
        readonly Dictionary<Material, SurfaceTool> _st = new();

        public void Box(Material m, Vector3 c, Vector3 s)
        {
            if (!_st.TryGetValue(m, out var st))
            {
                st = new SurfaceTool();
                st.Begin(Mesh.PrimitiveType.Triangles);
                _st[m] = st;
            }
            var h = s / 2;
            // 6 faces
            Face(st, c, new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(0, 1, 0), h.Z, h.X, h.Y);
            Face(st, c, new Vector3(0, 0, -1), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), h.Z, h.X, h.Y);
            Face(st, c, new Vector3(1, 0, 0), new Vector3(0, 0, -1), new Vector3(0, 1, 0), h.X, h.Z, h.Y);
            Face(st, c, new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 1, 0), h.X, h.Z, h.Y);
            Face(st, c, new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(0, 0, -1), h.Y, h.X, h.Z);
            Face(st, c, new Vector3(0, -1, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1), h.Y, h.X, h.Z);
        }

        static void Face(SurfaceTool st, Vector3 c, Vector3 n, Vector3 u, Vector3 v, float dn, float du, float dv)
        {
            var o = c + n * dn;
            var p0 = o - u * du - v * dv; var p1 = o + u * du - v * dv; var p2 = o + u * du + v * dv; var p3 = o - u * du + v * dv;
            st.SetNormal(n);
            st.SetUV(new Vector2(0, 1)); st.AddVertex(p0);
            st.SetUV(new Vector2(1, 0)); st.AddVertex(p2);
            st.SetUV(new Vector2(1, 1)); st.AddVertex(p1);
            st.SetUV(new Vector2(0, 1)); st.AddVertex(p0);
            st.SetUV(new Vector2(0, 0)); st.AddVertex(p3);
            st.SetUV(new Vector2(1, 0)); st.AddVertex(p2);
        }

        public void Commit(Node3D parent, string name)
        {
            var mesh = new ArrayMesh();
            foreach (var kv in _st)
            {
                kv.Value.SetMaterial(kv.Key);
                kv.Value.Commit(mesh);
            }
            var mi = new MeshInstance3D { Name = name + "Mesh", Mesh = mesh };
            var body = new StaticBody3D { Name = name + "Body", CollisionLayer = Layers.World, CollisionMask = 0 };
            body.SetMeta("surface", "concrete");
            // transparent overlay surfaces (site markers) must not become collision
            var solid = new ArrayMesh();
            foreach (var kv in _st)
            {
                if (kv.Key is StandardMaterial3D sm && sm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled) continue;
                kv.Value.Commit(solid);
            }
            body.AddChild(new CollisionShape3D { Shape = solid.CreateTrimeshShape() });
            body.AddChild(mi);
            parent.AddChild(body);
        }
    }
}
