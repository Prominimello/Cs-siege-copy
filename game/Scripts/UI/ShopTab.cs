using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

public partial class ShopTab : HBoxContainer
{
    static string _sub = "CASES";
    VBoxContainer _left;
    VBoxContainer _info;
    ItemViewer _viewer;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 18);
        var leftWrap = Ui.V(10);
        leftWrap.CustomMinimumSize = new Vector2(640, 0) * Ui.Scale;
        AddChild(leftWrap);
        var subs = Ui.H(8);
        foreach (var s in new[] { "CASES", "UNLOCKS", "CHARMS", "INVENTORY" })
            subs.AddChild(Ui.B(s, () => { _sub = s; MainMenu.I.ShowTab(2); }, 16, _sub == s ? Ui.Accent.Darkened(0.5f) : null, new Vector2(150, 44)));
        leftWrap.AddChild(subs);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        leftWrap.AddChild(scroll);
        _left = Ui.V(10);
        _left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(_left);

        var right = Ui.V(8);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(right);
        _viewer = new ItemViewer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(400, 360) };
        right.AddChild(_viewer);
        _info = Ui.V(6);
        right.AddChild(_info);

        switch (_sub)
        {
            case "CASES": BuildCases(); break;
            case "UNLOCKS": BuildUnlocks(); break;
            case "CHARMS": BuildCharms(); break;
            default: BuildInventory(); break;
        }
    }

    void Info(string title, string sub, Color c, params Control[] extra)
    {
        Ui.Clear(_info);
        _info.AddChild(Ui.L(title, 24, c));
        var s = Ui.L(sub, 14, Ui.Dim);
        s.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _info.AddChild(s);
        var h = Ui.H(8);
        foreach (var e in extra) h.AddChild(e);
        _info.AddChild(h);
    }

    // ------------------------------------------------------------------ cases
    void BuildCases()
    {
        _left.AddChild(Ui.L("Odds: Common 50% · Rare 25% · Elite 16% · Legendary 8% · ★ Knife 1%  (every open is independent)", 13, Ui.Dim));
        foreach (var c in Catalog.Cases.Values)
        {
            var p = Ui.P(Ui.Panel, 8, 1, c.Color.Lightened(0.3f), 14);
            var h = Ui.H(14);
            p.AddChild(h);
            var sw = new ColorRect { Color = c.Color, CustomMinimumSize = new Vector2(70, 70) * Ui.Scale };
            h.AddChild(sw);
            var v = Ui.V(2);
            v.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            h.AddChild(v);
            v.AddChild(Ui.L(c.Name.ToUpper(), 22, Colors.White));
            v.AddChild(Ui.L(c.Desc, 13, Ui.Dim));
            v.AddChild(Ui.L($"◈ {c.Price}", 18, Ui.Accent));
            var bv = Ui.V(6);
            h.AddChild(bv);
            bv.AddChild(Ui.B("OPEN", () => Open(c), 18, Ui.Accent.Darkened(0.4f), new Vector2(150, 44)));
            bv.AddChild(Ui.B("CONTENTS", () => ShowContents(c), 14, null, new Vector2(150, 36)));
            _left.AddChild(p);
        }
        _viewer.ShowCase(Catalog.Cases.Values.First());
        Info("CASES", "Earn Ingram credits by playing matches. Better K/D/A and wins pay more.", Ui.Accent);
    }

    void ShowContents(CaseDef c)
    {
        Ui.Clear(_left);
        _left.AddChild(Ui.B("◀ BACK TO CASES", () => MainMenu.I.ShowTab(2), 15, new Color(0.2f, 0.1f, 0.1f), new Vector2(240, 40)));
        _left.AddChild(Ui.L(c.Name.ToUpper() + " — CONTENTS", 22, Ui.Accent));
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        _left.AddChild(grid);
        foreach (var id in c.Items.OrderByDescending(i => Catalog.Skins[i].Rarity))
        {
            var si = Catalog.Skins[id];
            var it = new InvItem { ItemId = id, Seed = 7 };
            grid.AddChild(Card(Catalog.DisplayName(it), Catalog.RarityColors[si.Rarity], () => { _viewer.ShowItem(it); Info(Catalog.DisplayName(it), Ui.RarityName(si.Rarity) + (Catalog.Styles[si.StyleId].Animated ? " · animated finish" : ""), Catalog.RarityColors[si.Rarity]); }));
        }
        foreach (var st in Catalog.KnifeStyles)
        {
            var it = new InvItem { ItemId = $"knife:{c.KnifeId}:{st}", Seed = st == "doppler" ? 9 : 0 };
            grid.AddChild(Card(Catalog.DisplayName(it), Catalog.RarityColors[Rarity.Knife], () => { _viewer.ShowItem(it); Info(Catalog.DisplayName(it), "★ Rare special item (1%). Dopplers roll a random phase: Ruby, Sapphire, Black Pearl or Phase 1-4.", Catalog.RarityColors[Rarity.Knife]); }));
        }
    }

    Control Card(string name, Color c, System.Action onClick, float w = 200)
    {
        var b = new Button { CustomMinimumSize = new Vector2(w, 70) * Ui.Scale, FocusMode = FocusModeEnum.None, ClipText = true };
        b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Panel2, 6, 0, null, 6));
        b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Panel2.Lightened(0.1f), 6, 1, c, 6));
        b.AddThemeStyleboxOverride("pressed", Ui.Box(Ui.Panel2.Darkened(0.1f), 6, 2, c, 6));
        var bar = new ColorRect { Color = c, Size = new Vector2(w, 5) * Ui.Scale, Position = new Vector2(0, 65) * Ui.Scale, MouseFilter = MouseFilterEnum.Ignore };
        b.AddChild(bar);
        var l = Ui.L(name, 13, Colors.White);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.Position = new Vector2(8, 4);
        l.Size = new Vector2(w - 16, 58) * Ui.Scale;
        l.MouseFilter = MouseFilterEnum.Ignore;
        b.AddChild(l);
        b.Pressed += () => { SoundBank.Play2D("ui_click", -6); onClick(); };
        return b;
    }

    void Open(CaseDef c)
    {
        if (!Profile.Spend(c.Price))
        {
            SoundBank.Play2D("ui_back");
            Info("NOT ENOUGH CREDITS", $"You need ◈ {c.Price}. Play matches to earn more.", Ui.Bad);
            return;
        }
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        var item = Catalog.RollCase(c, rng);
        Profile.D.Inventory.Add(item);
        Profile.D.Stats.CasesOpened++;
        if (item.ItemId.StartsWith("knife:")) Profile.D.Stats.KnivesUnboxed++;
        Profile.Save();
        var overlay = new CaseOpening { Case = c, Result = item };
        GetTree().Root.GetNode<Node>("Main").AddChild(overlay);
    }

    // ------------------------------------------------------------------ unlocks
    void BuildUnlocks()
    {
        _left.AddChild(Ui.L("Standard finishes — buy once, equip in the gunsmith.", 13, Ui.Dim));
        foreach (var w in Catalog.Weapons.Values.Where(w => w.Slot != Slot.Melee))
        {
            _left.AddChild(Ui.L(w.Name.ToUpper(), 16, Ui.Text));
            var h = Ui.H(8);
            foreach (var si in Catalog.Skins.Values.Where(s => s.WeaponId == w.Id && s.Rarity == Rarity.Unlock))
            {
                bool own = Profile.OwnsUnlock(si.Id);
                var st = Catalog.Styles[si.StyleId];
                h.AddChild(Card($"{st.Name}\n{(own ? "OWNED" : $"◈ {si.Price}")}", own ? Ui.Good : Catalog.RarityColors[Rarity.Unlock], () =>
                {
                    var preview = new InvItem { ItemId = si.Id };
                    _viewer.ShowWeapon(w.Id, null, preview);
                    var buy = Ui.B(own ? "OWNED" : $"BUY ◈ {si.Price}", () =>
                    {
                        if (own) return;
                        if (Profile.Spend(si.Price)) { Profile.AddItem(si.Id); Profile.Save(); SoundBank.Play2D("purchase"); MainMenu.I.ShowTab(2); }
                        else SoundBank.Play2D("ui_back");
                    }, 16, Ui.Accent.Darkened(0.4f), new Vector2(200, 44));
                    buy.Disabled = own;
                    Info($"{w.Name} | {st.Name}", "Standard unlockable finish.", Ui.Text, buy);
                }, 200));
            }
            _left.AddChild(h);
        }
        _viewer.ShowWeapon("m4", null, new InvItem { ItemId = "m4:woodland" });
    }

    // ------------------------------------------------------------------ charms
    void BuildCharms()
    {
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        _left.AddChild(grid);
        foreach (var c in Catalog.Charms.Values)
        {
            bool own = Profile.D.Charms.Contains(c.Id);
            grid.AddChild(Card($"{c.Name}\n{(own ? "OWNED" : $"◈ {c.Price}")}", own ? Ui.Good : c.Color, () =>
            {
                _viewer.ShowCharm(c.Id);
                var buy = Ui.B(own ? "OWNED" : $"BUY ◈ {c.Price}", () =>
                {
                    if (own) return;
                    if (Profile.Spend(c.Price)) { Profile.D.Charms.Add(c.Id); Profile.Save(); SoundBank.Play2D("purchase"); MainMenu.I.ShowTab(2); }
                    else SoundBank.Play2D("ui_back");
                }, 16, Ui.Accent.Darkened(0.4f), new Vector2(200, 44));
                buy.Disabled = own;
                Info(c.Name, "Weapon charm. Equip in the gunsmith (Operators → click a weapon → Charm).", c.Color, buy);
            }));
        }
        _viewer.ShowCharm(Catalog.Charms.Keys.First());
    }

    // ------------------------------------------------------------------ inventory
    void BuildInventory()
    {
        var items = Profile.D.Inventory.OrderByDescending(i => Catalog.RarityOf(i)).ThenByDescending(i => i.Time).ToList();
        _left.AddChild(Ui.L($"{items.Count} items", 14, Ui.Dim));
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        _left.AddChild(grid);
        foreach (var it in items)
        {
            var r = Catalog.RarityOf(it);
            grid.AddChild(Card(Catalog.DisplayName(it), Catalog.RarityColors[r], () => Select(it)));
        }
        if (items.Count > 0) Select(items[0]);
        else
        {
            _viewer.ShowCase(Catalog.Cases.Values.First());
            Info("EMPTY", "Open cases or buy unlocks to fill your inventory.", Ui.Dim);
        }
    }

    void Select(InvItem it)
    {
        _viewer.ShowItem(it);
        var r = Catalog.RarityOf(it);
        Button equip;
        if (it.ItemId.StartsWith("knife:"))
        {
            bool eq = Profile.D.KnifeUid == it.Uid;
            equip = Ui.B(eq ? "EQUIPPED" : "EQUIP KNIFE", () => { Profile.D.KnifeUid = it.Uid; Profile.Save(); Select(it); }, 16, Ui.Accent.Darkened(0.4f), new Vector2(200, 44));
        }
        else
        {
            var si = Catalog.Skins[it.ItemId];
            bool eq = Profile.Config(si.WeaponId).SkinUid == it.Uid;
            equip = Ui.B(eq ? "EQUIPPED" : "EQUIP", () => { Profile.Config(si.WeaponId).SkinUid = it.Uid; Profile.Save(); Select(it); }, 16, Ui.Accent.Darkened(0.4f), new Vector2(200, 44));
        }
        Info(Catalog.DisplayName(it), $"{Ui.RarityName(r)} · wear {it.Wear:0.000} · pattern #{Mathf.Abs(it.Seed)}", Catalog.RarityColors[r], equip);
    }
}

/// <summary>CS style reel that scrolls and lands on the rolled item, then reveals it in 3D.</summary>
public partial class CaseOpening : Control
{
    public CaseDef Case;
    public InvItem Result;
    Control _strip;
    const float CardW = 170, Gap = 6;
    const int Count = 60, WinIndex = 52;
    int _lastTick = -1;
    float _startX;
    bool _done;

    public override void _Ready()
    {
        Ui.Full(this);
        Ui.FitViewport(this);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(Ui.Full(new ColorRect { Color = new Color(0, 0, 0, 0.85f) }));
        var title = Ui.L($"OPENING {Case.Name.ToUpper()}", 30, Ui.Accent, HorizontalAlignment.Center);
        title.SetAnchorsPreset(LayoutPreset.CenterTop);
        title.Position = new Vector2(-400, 80);
        title.CustomMinimumSize = new Vector2(800, 0);
        AddChild(title);

        var clip = new Control { ClipContents = true };
        clip.SetAnchorsPreset(LayoutPreset.Center);
        clip.Position = new Vector2(-600, -70);
        clip.Size = new Vector2(1200, 140);
        AddChild(clip);
        _strip = new Control();
        clip.AddChild(_strip);
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        for (int i = 0; i < Count; i++)
        {
            var it = i == WinIndex ? Result : Catalog.RollCase(Case, rng);
            var r = Catalog.RarityOf(it);
            var card = new ColorRect { Color = new Color(0.12f, 0.14f, 0.18f), Size = new Vector2(CardW, 130), Position = new Vector2(i * (CardW + Gap), 5) };
            card.AddChild(new ColorRect { Color = Catalog.RarityColors[r], Size = new Vector2(CardW, 8), Position = new Vector2(0, 122) });
            var grad = new ColorRect { Color = new Color(Catalog.RarityColors[r], 0.15f), Size = new Vector2(CardW, 122) };
            card.AddChild(grad);
            string nm = r == Rarity.Knife && i != WinIndex ? "★ ???" : Catalog.DisplayName(it);
            var l = Ui.L(nm, 14, Colors.White);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.Position = new Vector2(8, 30);
            l.Size = new Vector2(CardW - 16, 80);
            card.AddChild(l);
            _strip.AddChild(card);
        }
        var marker = new ColorRect { Color = Ui.Accent, Size = new Vector2(4, 150) };
        marker.SetAnchorsPreset(LayoutPreset.Center);
        marker.Position = new Vector2(-2, -75);
        AddChild(marker);

        _startX = 0;
        float targetX = -(WinIndex * (CardW + Gap) + CardW * (0.15f + rng.Randf() * 0.7f)) + 600;
        var tw = CreateTween();
        tw.TweenProperty(_strip, "position:x", targetX, 6.5f).SetTrans(Tween.TransitionType.Quint).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(Reveal));
        var skip = Ui.B("SKIP", () => { tw.Kill(); _strip.Position = new Vector2(targetX, 0); Reveal(); }, 14, null, new Vector2(120, 40));
        skip.SetAnchorsPreset(LayoutPreset.CenterBottom);
        skip.Position = new Vector2(-60, -100);
        AddChild(skip);
    }

    public override void _Process(double delta)
    {
        if (_done || _strip == null) return;
        int idx = (int)((-_strip.Position.X + 600) / (CardW + Gap));
        if (idx != _lastTick) { _lastTick = idx; SoundBank.Play2D("case_tick", -8, 1f + idx * 0.004f); }
    }

    void Reveal()
    {
        if (_done) return;
        _done = true;
        var r = Catalog.RarityOf(Result);
        SoundBank.Play2D(r switch { Rarity.Knife => "reveal_knife", Rarity.Legendary => "reveal_legendary", Rarity.Elite => "reveal_elite", Rarity.Rare => "reveal_rare", _ => "reveal_common" });
        foreach (var c in GetChildren()) if (c is not ColorRect) c.QueueFree();
        var center = Ui.Full(new CenterContainer());
        AddChild(center);
        var p = Ui.P(Ui.Panel, 12, 3, Catalog.RarityColors[r], 24);
        center.AddChild(p);
        var v = Ui.V(10);
        p.AddChild(v);
        v.AddChild(Ui.L(Ui.RarityName(r).ToUpper(), 20, Catalog.RarityColors[r], HorizontalAlignment.Center));
        v.AddChild(Ui.L(Catalog.DisplayName(Result), 32, Colors.White, HorizontalAlignment.Center));
        var viewer = new ItemViewer { CustomMinimumSize = new Vector2(700, 380) };
        v.AddChild(viewer);
        viewer.ShowItem(Result);
        var h = Ui.H(10);
        h.Alignment = BoxContainer.AlignmentMode.Center;
        h.AddChild(Ui.B("EQUIP", () =>
        {
            if (Result.ItemId.StartsWith("knife:")) Profile.D.KnifeUid = Result.Uid;
            else Profile.Config(Catalog.Skins[Result.ItemId].WeaponId).SkinUid = Result.Uid;
            Profile.Save();
            Close();
        }, 18, Ui.Accent.Darkened(0.4f), new Vector2(200, 50)));
        h.AddChild(Ui.B("OPEN ANOTHER", () =>
        {
            Close();
            if (Profile.Spend(Case.Price))
            {
                var rng = new RandomNumberGenerator(); rng.Randomize();
                var item = Catalog.RollCase(Case, rng);
                Profile.D.Inventory.Add(item);
                Profile.D.Stats.CasesOpened++;
                if (item.ItemId.StartsWith("knife:")) Profile.D.Stats.KnivesUnboxed++;
                Profile.Save();
                GetTree().Root.GetNode<Node>("Main").AddChild(new CaseOpening { Case = Case, Result = item });
            }
        }, 18, null, new Vector2(220, 50)));
        h.AddChild(Ui.B("CLOSE", Close, 18, null, new Vector2(160, 50)));
        v.AddChild(h);
    }

    void Close()
    {
        QueueFree();
        MainMenu.I?.ShowTab(2);
    }
}
