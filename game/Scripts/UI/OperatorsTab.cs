using Godot;
using System.Collections.Generic;
using System.Linq;

namespace BreachProtocol;

/// <summary>Pick side → operator slot → see avatar + loadout; arrows cycle weapons/gadgets; click a weapon to open the gunsmith.</summary>
public partial class OperatorsTab : HBoxContainer
{
    public static Side CurrentSide = Side.Attack;
    public static string SelectedOp;
    VBoxContainer _left, _right;
    ItemViewer _viewer;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 18);
        _left = Ui.V(10);
        _left.CustomMinimumSize = new Vector2(440, 0) * Ui.Scale;
        AddChild(_left);
        _viewer = new ItemViewer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(360, 400) };
        AddChild(_viewer);
        _right = Ui.V(8);
        _right.CustomMinimumSize = new Vector2(430, 0) * Ui.Scale;
        AddChild(_right);
        BuildLeft();
        SelectedOp ??= CurrentSide == Side.Attack ? Profile.D.EquippedAttacker : Profile.D.EquippedDefender;
        if (Catalog.Op(SelectedOp).Side != CurrentSide) SelectedOp = Catalog.DefaultOp(CurrentSide).Id;
        ShowOperator(SelectedOp);
    }

    void BuildLeft()
    {
        Ui.Clear(_left);
        var sides = Ui.H(8);
        sides.AddChild(Ui.B("ATTACK", () => { CurrentSide = Side.Attack; SelectedOp = Profile.D.EquippedAttacker; BuildLeft(); ShowOperator(SelectedOp); }, 18, CurrentSide == Side.Attack ? Ui.AttackCol.Darkened(0.5f) : null, new Vector2(210, 50)));
        sides.AddChild(Ui.B("DEFENSE", () => { CurrentSide = Side.Defense; SelectedOp = Profile.D.EquippedDefender; BuildLeft(); ShowOperator(SelectedOp); }, 18, CurrentSide == Side.Defense ? Ui.DefenseCol.Darkened(0.5f) : null, new Vector2(210, 50)));
        _left.AddChild(sides);
        _left.AddChild(Ui.L($"{CurrentSide.ToString().ToUpper()} OPERATORS", 16, Ui.Dim));
        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        _left.AddChild(grid);
        var ops = Catalog.Operators.Where(o => o.Side == CurrentSide).ToList();
        for (int i = 0; i < Catalog.OperatorSlotsPerSide; i++)
        {
            var slot = new Button { CustomMinimumSize = new Vector2(80, 80) * Ui.Scale, FocusMode = FocusModeEnum.None };
            var col = CurrentSide == Side.Attack ? Ui.AttackCol : Ui.DefenseCol;
            if (i < ops.Count)
            {
                var op = ops[i];
                bool sel = op.Id == SelectedOp;
                slot.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Panel2, 8, sel ? 2 : 1, sel ? Ui.Accent : new Color(1, 1, 1, 0.1f), 4));
                slot.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Panel2.Lightened(0.1f), 8, 2, Ui.Accent, 4));
                var icon = IconRect.Make(op.Codename, "op", col, 66);
                icon.Position = new Vector2(7, 7) * Ui.Scale;
                slot.AddChild(icon);
                slot.TooltipText = op.Name;
                slot.Pressed += () => { SoundBank.Play2D("ui_click", -6); SelectedOp = op.Id; BuildLeft(); ShowOperator(op.Id); };
            }
            else
            {
                slot.Disabled = true;
                slot.AddThemeStyleboxOverride("disabled", Ui.Box(new Color(0.07f, 0.08f, 0.1f, 0.9f), 8, 1, new Color(1, 1, 1, 0.05f), 4));
                var icon = IconRect.Make("locked", "lock", col, 66);
                icon.Position = new Vector2(7, 7) * Ui.Scale;
                slot.AddChild(icon);
                slot.TooltipText = "Coming soon";
            }
            grid.AddChild(slot);
        }
        _left.AddChild(Ui.L("Empty slots are reserved for future operators (15 per side).", 13, Ui.Dim));
    }

    void ShowOperator(string opId)
    {
        var op = Catalog.Op(opId);
        if (op.Side == Side.Attack) Profile.D.EquippedAttacker = op.Id; else Profile.D.EquippedDefender = op.Id;
        var lo = Profile.Loadout(op.Id);
        string prim = op.Primaries[Mathf.Clamp(lo.Primary, 0, op.Primaries.Length - 1)];
        _viewer.ShowOperator(op, prim, Profile.Config(prim), Profile.SkinFor(prim));

        Ui.Clear(_right);
        _right.AddChild(Ui.L(op.Name, 34, CurrentSide == Side.Attack ? Ui.AttackCol : Ui.DefenseCol));
        var bio = Ui.L(op.Bio, 14, Ui.Dim);
        bio.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _right.AddChild(bio);
        _right.AddChild(Ui.Spacer(0, 6));

        AddCycler("PRIMARY", op.Primaries.Select(id => Catalog.Weapon(id).Name).ToArray(), lo.Primary, v => { lo.Primary = v; Profile.Save(); ShowOperator(op.Id); }, () => OpenGunsmith(op, op.Primaries[lo.Primary]));
        AddCycler("SECONDARY", op.Secondaries.Select(id => Catalog.Weapon(id).Name).ToArray(), lo.Secondary, v => { lo.Secondary = v; Profile.Save(); ShowOperator(op.Id); }, () => OpenGunsmith(op, op.Secondaries[lo.Secondary]));
        var gadgetNames = op.Gadgets.Select(id => Catalog.Gadgets[id].Name).ToArray();
        AddCycler("GADGET 1", gadgetNames, lo.Gadget1, v => { if (v == lo.Gadget2) v = (v + 1) % 4; lo.Gadget1 = v; Profile.Save(); ShowOperator(op.Id); }, () => _viewer.ShowGadget(op.Gadgets[lo.Gadget1]), op.Gadgets[lo.Gadget1]);
        AddCycler("GADGET 2", gadgetNames, lo.Gadget2, v => { if (v == lo.Gadget1) v = (v + 1) % 4; lo.Gadget2 = v; Profile.Save(); ShowOperator(op.Id); }, () => _viewer.ShowGadget(op.Gadgets[lo.Gadget2]), op.Gadgets[lo.Gadget2]);

        // knife (shared by all operators)
        var knives = new List<InvItem> { null };
        knives.AddRange(Profile.D.Inventory.Where(i => i.ItemId.StartsWith("knife:")));
        int ki = Mathf.Max(0, knives.FindIndex(k => (k?.Uid ?? "") == Profile.D.KnifeUid));
        AddCycler("KNIFE", knives.Select(k => k == null ? "Field Knife" : Catalog.DisplayName(k)).ToArray(), ki, v => { Profile.D.KnifeUid = knives[v]?.Uid ?? ""; Profile.Save(); ShowOperator(op.Id); },
            () => _viewer.ShowWeapon(Profile.EquippedKnifeWeaponId(), null, Profile.EquippedKnife()));

        _right.AddChild(Ui.Spacer(0, 8));
        _right.AddChild(Ui.L("Click a weapon name to customize it. Drag the preview to rotate.", 13, Ui.Dim));
    }

    void AddCycler(string label, string[] names, int index, System.Action<int> set, System.Action onClick, string gadgetIcon = null)
    {
        var p = Ui.P(Ui.Panel, 8, 1, new Color(1, 1, 1, 0.06f), 10);
        var v = Ui.V(4);
        p.AddChild(v);
        v.AddChild(Ui.L(label, 13, Ui.Dim));
        var h = Ui.H(6);
        v.AddChild(h);
        index = Mathf.Clamp(index, 0, names.Length - 1);
        h.AddChild(Ui.B("◀", () => set((index - 1 + names.Length) % names.Length), 18, null, new Vector2(46, 44)));
        if (gadgetIcon != null) h.AddChild(IconRect.Make(gadgetIcon, "gadget", Catalog.Gadgets[gadgetIcon].Color, 40));
        var name = Ui.B(names[index], onClick, 18, Ui.Panel2, new Vector2(240, 44));
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        h.AddChild(name);
        h.AddChild(Ui.B("▶", () => set((index + 1) % names.Length), 18, null, new Vector2(46, 44)));
        _right.AddChild(p);
    }

    void OpenGunsmith(OperatorDef op, string weaponId) => MainMenu.I.Push(new Gunsmith { WeaponId = weaponId, BackTo = 1 });
}

/// <summary>COD style weapon editor: sights / barrel / grip / rail / skin / charm with live preview and stat bars.</summary>
public partial class Gunsmith : HBoxContainer
{
    public string WeaponId;
    public int BackTo = 1;
    ItemViewer _viewer;
    VBoxContainer _cats, _options, _stats;
    string _cat = "Sight";
    WeaponConfig Cfg => Profile.Config(WeaponId);

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 16);
        _cats = Ui.V(8);
        _cats.CustomMinimumSize = new Vector2(220, 0) * Ui.Scale;
        AddChild(_cats);
        _options = Ui.V(6);
        _options.CustomMinimumSize = new Vector2(330, 0) * Ui.Scale;
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(340, 0) * Ui.Scale, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(_options);
        AddChild(scroll);
        var rightCol = Ui.V(8);
        rightCol.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(rightCol);
        _viewer = new ItemViewer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(400, 320) };
        rightCol.AddChild(_viewer);
        _stats = Ui.V(4);
        rightCol.AddChild(_stats);
        Refresh();
    }

    void Refresh()
    {
        var def = Catalog.Weapon(WeaponId);
        Ui.Clear(_cats);
        _cats.AddChild(Ui.B("◀ BACK", () => MainMenu.I.ShowTab(BackTo), 16, new Color(0.2f, 0.1f, 0.1f), new Vector2(200, 44)));
        _cats.AddChild(Ui.L(def.Name.ToUpper(), 24, Ui.Accent));
        foreach (var t in new[] { AttachType.Sight, AttachType.Barrel, AttachType.Grip, AttachType.Rail })
        {
            // attachments that make no sense for this weapon are simply not shown
            if (!Catalog.AttachmentsFor(def, t).Any()) continue;
            var cur = Cfg.Get(t);
            var label = $"{t.ToString().ToUpper()}\n{(cur == "none" ? "None" : Catalog.Attachments[cur].Name)}";
            var key = t.ToString();
            _cats.AddChild(Ui.B(label, () => { _cat = key; Refresh(); }, 15, _cat == key ? Ui.Accent.Darkened(0.55f) : null, new Vector2(200, 60)));
        }
        var skin = Profile.SkinFor(WeaponId);
        _cats.AddChild(Ui.B($"SKIN\n{(skin == null ? "Factory" : Catalog.StyleFor(skin).Name)}", () => { _cat = "Skin"; Refresh(); }, 15, _cat == "Skin" ? Ui.Accent.Darkened(0.55f) : null, new Vector2(200, 60)));
        _cats.AddChild(Ui.B($"CHARM\n{(string.IsNullOrEmpty(Cfg.Charm) ? "None" : Catalog.Charms[Cfg.Charm].Name)}", () => { _cat = "Charm"; Refresh(); }, 15, _cat == "Charm" ? Ui.Accent.Darkened(0.55f) : null, new Vector2(200, 60)));

        Ui.Clear(_options);
        if (_cat is "Sight" or "Barrel" or "Grip" or "Rail")
        {
            var t = System.Enum.Parse<AttachType>(_cat);
            if (!Catalog.AttachmentsFor(def, t).Any()) { _cat = "Skin"; Refresh(); return; }
            _options.AddChild(Ui.L(_cat.ToUpper(), 18, Ui.Dim));
            AddOption("None", "No attachment", Cfg.Get(t) == "none", () => { Cfg.Set(t, "none"); Save(); });
            foreach (var a in Catalog.AttachmentsFor(def, t))
                AddOption(a.Name, a.Desc + EffectText(a), Cfg.Get(t) == a.Id, () => { Cfg.Set(t, a.Id); Save(); });
        }
        else if (_cat == "Skin")
        {
            _options.AddChild(Ui.L("SKINS", 18, Ui.Dim));
            AddOption("Factory", "Default finish", string.IsNullOrEmpty(Cfg.SkinUid), () => { Cfg.SkinUid = ""; Save(); });
            foreach (var si in Catalog.Skins.Values.Where(s => s.WeaponId == WeaponId).OrderBy(s => s.Rarity))
            {
                var owned = Profile.D.Inventory.Where(i => i.ItemId == si.Id).ToList();
                var style = Catalog.Styles[si.StyleId];
                var rc = Catalog.RarityColors[si.Rarity];
                if (owned.Count > 0)
                {
                    foreach (var it in owned)
                        AddOption($"{style.Name}", $"{Ui.RarityName(si.Rarity)}{(style.Animated ? " · animated" : "")}", Cfg.SkinUid == it.Uid, () => { Cfg.SkinUid = it.Uid; Save(); }, rc, () => _viewer.ShowWeapon(WeaponId, Cfg, it));
                }
                else if (si.Rarity == Rarity.Unlock)
                {
                    AddOption($"{style.Name}  — ◈ {si.Price}", "Unlock with Ingram credits", false, () =>
                    {
                        if (Profile.Spend(si.Price))
                        {
                            var it = Profile.AddItem(si.Id);
                            Cfg.SkinUid = it.Uid;
                            SoundBank.Play2D("purchase");
                            Save();
                        }
                        else SoundBank.Play2D("ui_back");
                    }, rc, () => _viewer.ShowWeapon(WeaponId, Cfg, new InvItem { ItemId = si.Id }));
                }
                else
                {
                    AddOption($"🔒 {style.Name}", $"{Ui.RarityName(si.Rarity)} · found in {Catalog.Cases[si.CaseId].Name}", false, () => _viewer.ShowWeapon(WeaponId, Cfg, new InvItem { ItemId = si.Id }), rc.Darkened(0.3f));
                }
            }
        }
        else
        {
            _options.AddChild(Ui.L("CHARMS", 18, Ui.Dim));
            AddOption("None", "", string.IsNullOrEmpty(Cfg.Charm), () => { Cfg.Charm = ""; Save(); });
            foreach (var c in Catalog.Charms.Values)
            {
                bool own = Profile.D.Charms.Contains(c.Id);
                AddOption(own ? c.Name : $"{c.Name}  — ◈ {c.Price}", own ? "Owned" : "Buy to equip", Cfg.Charm == c.Id, () =>
                {
                    if (!own)
                    {
                        if (!Profile.Spend(c.Price)) { SoundBank.Play2D("ui_back"); return; }
                        Profile.D.Charms.Add(c.Id);
                        SoundBank.Play2D("purchase");
                    }
                    Cfg.Charm = c.Id; Save();
                });
            }
        }
        _viewer.ShowWeapon(WeaponId, Cfg, Profile.SkinFor(WeaponId));
        RefreshStats();
    }

    static string EffectText(AttachmentDef a)
    {
        var parts = new List<string>();
        void P(string n, float v, bool lowerIsBetter = true) { if (Mathf.Abs(v - 1) > 0.005f) parts.Add($"{n} {(v < 1 ? "-" : "+")}{Mathf.Abs(v - 1) * 100:0}%"); }
        P("V.recoil", a.RecoilV); P("H.recoil", a.RecoilH); P("Spread", a.Spread); P("ADS time", a.AdsTime); P("Damage", a.Damage); P("Range", a.Range);
        if (a.Zoom > 1) parts.Add($"{a.Zoom:0.0#}x");
        return parts.Count > 0 ? "\n" + string.Join("  ", parts) : "";
    }

    void AddOption(string name, string desc, bool selected, System.Action pick, Color? color = null, System.Action preview = null)
    {
        var b = Ui.B($"{name}\n{desc}", () => { pick(); preview?.Invoke(); }, 15, selected ? Ui.Accent.Darkened(0.55f) : null, new Vector2(320, 64));
        b.Alignment = HorizontalAlignment.Left;
        if (color.HasValue) b.AddThemeColorOverride("font_color", color.Value);
        b.MouseEntered += () => preview?.Invoke();
        _options.AddChild(b);
    }

    void Save()
    {
        Profile.Save();
        Refresh();
    }

    void RefreshStats()
    {
        Ui.Clear(_stats);
        var ws = new WeaponState(WeaponId, Cfg, null);
        var baseWs = new WeaponState(WeaponId, new WeaponConfig(), null);
        var (d, r, c, h, rg) = ws.Bars();
        var (d0, r0, c0, h0, rg0) = baseWs.Bars();
        void Row(string n, float v, float v0)
        {
            var row = Ui.H(10);
            var lbl = Ui.L(n, 14, Ui.Dim);
            lbl.CustomMinimumSize = new Vector2(110, 22);
            row.AddChild(lbl);
            var col = v > v0 + 0.01f ? Ui.Good : v < v0 - 0.01f ? Ui.Bad : Ui.Text;
            row.AddChild(Ui.Bar(v, col, 300, 10));
            _stats.AddChild(row);
        }
        Row("DAMAGE", d, d0); Row("FIRE RATE", r, r0); Row("CONTROL", c, c0); Row("HANDLING", h, h0); Row("RANGE", rg, rg0);
        _stats.AddChild(Ui.L($"Mag {ws.Def.MagSize} · {ws.Def.Rpm:0} RPM · {ws.Def.Damage:0}{(ws.Def.Pellets > 1 ? $"x{ws.Def.Pellets}" : "")} dmg · Zoom {ws.Zoom:0.0#}x", 14, Ui.Dim));
    }
}
