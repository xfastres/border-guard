using Godot;
using Mode = Godot.DisplayServer.WindowMode;

public partial class Game
{
    static readonly string[] Names = ["空阵", "引雷塔", "照影台", "熔火炉"];
    static readonly string[] Info = ["重击引雷，连击 2 / 3 敌", "命中时复制一次范围斩", "点燃目标，每三击爆破"];
    static readonly (string title, string text)[] Cards = [
        ("雷引","普攻也能引雷"),("镜中剑","影斩威力从 58% 到 115%"),("燎原","熔炉两击即可爆破"),
        ("踏雪","闪避末端爆发，缩短冷却"),("长生","每次斩妖恢复 6 点气血"),
        ("天罚","万剑冷却缩短至 4 秒"),("寸长","普攻、重击范围 +1"),("斩决","对残血敌人增伤 60%")];
    Art[] choices = [];
    int queued;
    Vector2I oldSize, oldPosition;
    Mode lastFull = Mode.Fullscreen;
    readonly ConfigFile file = new();
    string Profile => SwordReview ? "user://sword16.cfg" : Testing ? testPath : "user://pass.cfg";
    T Ui<T>(string name) where T : Node => hud.GetNode<T>("%" + name);
    Label Text(string name) => Ui<Label>(name);
    Button Btn(string name) => Ui<Button>(name);

    void InitUI()
    {
        GetWindow().MinSize = new(960, 540);
        oldSize = GetWindow().Size;
        oldPosition = GetWindow().Position;
        Btn("Settings").Pressed += Pause;
        Btn("Resume").Pressed += Pause;
        if(FrostRoad)InstallRoadExit();
        else Btn("Exit").Pressed += () => GetTree().Quit();
        Btn("Sound").Pressed += () => { muted = !muted; SaveProfile(); UpdateUI(); };
        Btn("Cycle").Pressed += Cycle;
        Btn("Repair").Pressed += () =>
        {
            if (phase != Phase.Plan || gold < 35 || gate >= GateHealth) return;
            gold -= 35; gate = Math.Min(GateHealth, gate + 100); UpdateUI(); Play(3);
        };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            Btn("Build" + i).Pressed += () => Build((Tower)(index + 1));
            Btn("Draft" + i).Pressed += () => Choose(index);
            Btn("Options" + i).Pressed += () => Display(new[] { Mode.Windowed, Mode.Fullscreen, Mode.ExclusiveFullscreen }[index]);
        }
        Btn("Build3").Pressed += StartWave;
        for (int i = 0; i < 4; i++)
        {
            int bit = new[] { Cut, Crush, Evade, Skill }[i];
            Btn("Act" + i).Pressed += () => QueueBattleCommand(bit);
        }
        Btn("Act4").Pressed += ToggleAuto;
        GetWindow().FocusExited += () => { if (!Testing && !swordTape && !swordVerifying && phase == Phase.Battle && !paused) Pause(); };
    }

    void LoadProfile()
    {
        library.Clear();
        if (file.Load(Profile) != Error.Ok) return;
        lastFull = file.GetValue("settings", "exclusive", false).AsBool() ? Mode.ExclusiveFullscreen : Mode.Fullscreen;
        restored = Math.Clamp(file.GetValue("city", "level", 0).AsInt32(), 0, 3);
        foreach (var k in Enum.GetValues<Tower>().Skip(1))
            if (file.GetValue("city", k.ToString(), false).AsBool()) library.Add(k);
        legacy = (Tower)file.GetValue("city", "active", 0).AsInt32();
        if (!library.Contains(legacy)) legacy = Tower.None;
        auto = file.GetValue("settings", "auto", false).AsBool();
        muted = file.GetValue("settings", "mute", false).AsBool();
        if (!Testing && file.GetValue("settings", "fullscreen", false).AsBool())
            Display(file.GetValue("settings", "exclusive", false).AsBool() ? Mode.ExclusiveFullscreen : Mode.Fullscreen);
    }

    void SaveProfile()
    {
        file.SetValue("city", "level", restored);
        foreach (var k in library) file.SetValue("city", k.ToString(), true);
        file.SetValue("city", "active", (int)legacy);
        file.SetValue("settings", "auto", auto);
        file.SetValue("settings", "mute", muted);
        if (file.Save(Profile) != Error.Ok) Text("Notice").Text = "存档写入失败，请检查存储权限";
    }
    void ToggleAuto() { auto = !auto; SaveProfile(); Refresh(); }
    void Display(Mode mode)
    {
        if (DisplayServer.WindowGetMode() == Mode.Windowed && mode != Mode.Windowed)
        {
            oldSize = GetWindow().Size;
            oldPosition = GetWindow().Position;
        }
        DisplayServer.WindowSetMode(mode);
        if (mode == Mode.Windowed)
        {
            GetWindow().Size = oldSize;
            GetWindow().Position = oldPosition;
        }
        else lastFull = mode;
        file.SetValue("settings", "fullscreen", mode != Mode.Windowed);
        file.SetValue("settings", "exclusive", lastFull == Mode.ExclusiveFullscreen);
        SaveProfile();
        DisplayText(mode);
    }
    void DisplayText(Mode mode)
    {
        string[] modes = ["窗口", "无边框全屏", "独占全屏"];
        for (int i = 0; i < modes.Length; i++)
        {
            var target = new[] { Mode.Windowed, Mode.Fullscreen, Mode.ExclusiveFullscreen }[i];
            Btn("Options" + i).Text = (mode == target ? "◆  " : "") + modes[i];
        }
    }
    void Pause()
    {
        paused = !paused;
        if(SwordReview)ForgetBattleInput();
        else queued = 0;
        UpdateUI();
    }
    void Cycle()
    {
        slot = (slot + 1) % sites.Length;
        UpdateUI();
    }

    public override void _Input(InputEvent input)
    {
        if (swordTape || swordVerifying) return;
        if(SwordReview && input is InputEventMouseButton { ButtonIndex: MouseButton.Left })
            primaryField=false; // Only an unhandled press can re-arm this field gesture.
        if (Testing || input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F11 || key.Keycode == Key.Enter && key.AltPressed)
        {
            Display(DisplayServer.WindowGetMode() == Mode.Windowed ? lastFull : Mode.Windowed);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode == Key.Escape) { Pause(); return; }
        if (paused) return;
        if(SwordReview)
        {
            if(FrostInput(key.Keycode))return;
            if(key.Keycode==Key.B){duel=!duel; ResetSword();return;}
            if(key.Keycode==Key.F2) { simple=!simple; ReviewMessage(simple?"F2    剑影 关":"F2    剑影 开"); return; }
            if(key.Keycode==Key.F3)
            {
                figures=!figures;
                if(FrostRoad && !figures)DismissFigures();
                ReviewMessage(figures?"F3    数字 开":"F3    数字 关");return;
            }
            if(key.Keycode==Key.R || phase==Phase.End && key.Keycode==Key.Enter) {ResetSword();return;}
        }
        if (key.Keycode == Key.T) ToggleAuto();
        if (phase == Phase.Plan)
        {
            if (key.Keycode == Key.Tab) { Cycle(); GetViewport().SetInputAsHandled(); }
            if (key.Keycode == Key.Enter) StartWave();
            if (key.Keycode == Key.B && library.Count > 0 && wave == 0 && gold == BuildPrice + 15)
            {
                legacy = library.OrderBy(x => x).FirstOrDefault(x => x > legacy);
                SaveProfile(); ResetRun();
            }
        }
        int idx = (int)key.Keycode - (int)Key.Key1;
        if (idx >= 0 && idx < 3)
        {
            if (phase == Phase.Plan) Build((Tower)(idx + 1));
            else if (phase == Phase.Draft || phase == Phase.End) Choose(idx);
        }
        if (phase == Phase.Battle)
        {
            int command=key.Keycode switch { Key.Space => Evade, Key.K => Crush, Key.E => Skill, Key.J => Cut, _ => 0 };
            if(FrostRoad && (command==Cut || command==Crush))CaptureBlade(command,WalkAxis());
            else QueueBattleCommand(command);
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (paused || Testing || swordTape || swordVerifying || input is not InputEventMouseButton { Pressed: true } m) return;
        if (phase == Phase.Plan && m.ButtonIndex == MouseButton.Left)
        {
            var point = Ground(m.Position);
            var near = sites.MinBy(s => s.Node.Position.DistanceTo(point))!;
            if (near.Node.Position.DistanceTo(point) < 1.6f) { slot = Array.IndexOf(sites, near); UpdateUI(); }
        }
        if(SwordReview && phase==Phase.Battle)
        {
            SetFieldPress(m.ButtonIndex,m.Position);
            return;
        }
        if (phase == Phase.Battle) queued |= m.ButtonIndex switch { MouseButton.Right => Crush, MouseButton.Left => Cut, _ => 0 };
    }
    void Roll()
    {
        var pool = Enum.GetValues<Art>().Where(a => !arts.Contains(a) &&
            ((int)a >= 3 || sites.Any(s => (int)s.Kind == (int)a + 1))).OrderBy(_ => rng.Next()).ToList();
        var synergy = pool.FindIndex(a => (int)a < 3);
        if (synergy > 0) (pool[0], pool[synergy]) = (pool[synergy], pool[0]);
        choices = pool.Take(3).ToArray();
    }
    void Choose(int index)
    {
        if (paused) return;
        if(DeparturePending){ChooseDeparture(index);return;}
        if(FrostRoad && phase==Phase.Draft){BuyAtCamp(index);return;}
        if(SwordReview && phase==Phase.End){ResetSword();return;}
        if (phase == Phase.Draft && index < choices.Length) { arts.Add(choices[index]); Plan(); }
        else if (phase == Phase.End)
        {
            var kind = (Tower)(index + 1);
            if (!sites.Any(s => s.Kind == kind) && !library.Contains(kind)) return;
            if (won || wave > 0) library.Add(kind);
            if (library.Contains(kind)) legacy = kind;
            SaveProfile(); ResetRun();
        }
    }

    void UpdateUI()
    {
        if(SwordReview){ ReviewUI();return; }
        bool plan = phase == Phase.Plan, end = phase == Phase.End;
        Ui<Control>("Options").Visible = paused;
        Ui<Control>("Draft").Visible = !paused && (end || phase == Phase.Draft);
        Ui<Control>("Build").Visible = plan && !paused;
        Ui<Control>("Right").Visible = plan && !paused;
        Ui<Control>("Fight").Visible = phase == Phase.Battle && !paused;
        if (paused) DisplayText(DisplayServer.WindowGetMode());
        Btn("Sound").Text = muted ? "声音    关" : "声音    开";
        Text("OptionsSub").Text = "F11  /  Alt + Enter    切换窗口与全屏";
        Text("Chapter").Text = Current.General ? "霜关残照" : Current.Title;
        for (int n = 1; n <= 3; n++) GetNode<Node3D>($"Pass/Restore{n}").Visible = n <= restored;
        Text("Money").Text = $"{gold}     关城  {restored}/3";
        Text("Buffs").Text = string.Join("\n", arts.Select(a => "◇  " + Cards[(int)a].title));
        Text("Notice").Text = plan && library.Count > 0 && wave == 0 ? $"留阵  {Names[(int)legacy]}    ·    建造前按 B 切换蓝图" : "";
        for (int i = 0; i < sites.Length; i++)
        {
            var s = sites[i];
            bool selected = plan && i == slot;
            var tower = s.Node.GetNode<Sprite3D>("Tower");
            s.Node.Visible = plan || s.Level > 0;
            tower.Transparency = 0;
            tower.RegionRect = s.Level == 0
                ? new Rect2(selected ? 512 : 0, 514, 512, 510)
                : new Rect2(((int)s.Kind - 1) * 512, 0, 512, 512);
            tower.PixelSize = s.Level == 2 ? .0068f : s.Level == 1 ? .0061f : .0051f;
            tower.Modulate = selected || s.Level == 0 ? Colors.White : new Color(.83f, .89f, .92f);
            s.Node.GetNode<Sprite3D>("Guidon").Visible = selected && s.Level > 0;
        }
        var site = sites[slot];
        int price = site.Level == 0 ? BuildPrice : UpgradePrice;
        Text("BuildTitle").Text = site.Level == 0 ? "择基筑台" : Names[(int)site.Kind] + (site.Level == 1 ? "  ·  可进阶" : "  ·  已满阶");
        Btn("Repair").Disabled = gold < 35 || gate >= GateHealth;
        Btn("Build3").Disabled = !sites.Any(s => s.Level > 0);
        Btn("Build3").Modulate = Btn("Build3").Disabled ? new Color(.7f,.74f,.74f,.83f) : Colors.White;
        Text("HintStart").Text = Btn("Build3").Disabled ? "先建一座阵楼" : "";
        for (int i = 0; i < 3; i++)
        {
            var b = Btn("Build" + i);
            bool same = (int)site.Kind == i + 1;
            Text("Cost" + i).Text = same && site.Level == 2 ? "满阶" : (same ? "进阶 " : "") + price;
            b.TooltipText = Names[i + 1] + " · " + Info[i];
            b.Disabled = site.Level == 2 || (!same && site.Level > 0) || gold < price;
            b.Modulate = b.Disabled ? new Color(.69f,.72f,.72f,.9f) : Colors.White;
            if (phase == Phase.Draft)
            {
                var card = Btn("Draft" + i);
                card.Visible = i < choices.Length;
                if (card.Visible)
                {
                    var art = Cards[(int)choices[i]];
                    Rune(i, (int)choices[i]);
                    card.Text = $"{i + 1}   {art.title}\n\n{art.text}";
                    card.Disabled = false;
                }
            }
            if (end)
            {
                var k = (Tower)(i + 1);
                var item = Btn("Draft" + i);
                item.Visible = true;
                Rune(i, i);
                item.Disabled = !sites.Any(s => s.Kind == k) && !library.Contains(k);
                item.Text = $"{i + 1}   {Names[i + 1]}\n" + (won || wave > 0 || library.Contains(k) ? "留阵再战" : "重新守关");
            }
        }
        if (end)
        {
            Text("DraftTitle").Text = won ? "血月退散   ·   守关大捷" : gate <= 0 ? "关印破碎" : "剑修力竭";
            Text("DraftSub").Text = $"第 {wave + 1} 波   /   斩妖 {kills}   /   阵法联动 {triggers}   /   关城修复 {restored} 阶";
            Text("DraftHint").Text = won || wave > 0 ? "选择一座已建阵楼，永久收录蓝图，下一局携带一座。" : "守过首波即可留阵。选择一项重新开始。";
        }
        if (phase == Phase.Draft)
        {
            Text("DraftTitle").Text = "守 关 秘 法    ·    择 一";
            Text("DraftSub").Text = $"第 {wave} 波告捷    +{Waves[wave - 1].Income} 灵石    ·    下波 {Current.Title}";
            Text("DraftHint").Text = "本局持续生效    /    数字键或点击选择";
        }
        Refresh();
    }

    void Rune(int i, int index)
    {
        var icon = Ui<TextureRect>("Rune" + i);
        ((ShaderMaterial)icon.Material).SetShaderParameter("seal", index);
    }

    void SetCooldown(int action, float ratio)
    {
        if (simulating) return;
        var icon = Btn("Act" + action).GetNode<TextureRect>("Icon");
        ((ShaderMaterial)icon.Material).SetShaderParameter("cooldown", Mathf.Clamp(ratio, 0, 1));
    }

    void Refresh()
    {
        Ui<TextureProgressBar>("Life").Value = 100 * hp / PlayerHealth;
        Ui<TextureProgressBar>("Gate").Value = 100 * gate / GateHealth;
        Text("LifeText").Text = SwordReview ? $"气血   {Math.Max(0,hp):0} / {PlayerHealth:0}" : $"气血   {Math.Max(0, hp):0}";
        if(!SwordReview)Text("GateText").Text = $"关印   {Math.Max(0, gate):0}";
        var boss = foes.Find(f => f.Boss);
        Ui<Control>("Boss").Visible = boss != null;
        if (boss != null) Ui<TextureProgressBar>("BossHealth").Value = boss.Hp * 100 / boss.Max;
        string subtitle = phase == Phase.Battle ? $"余敌  {upcoming.Count + foes.Count}" : "布阵";
        Text("WaveText").Text = $"{wave + 1:00}   /   {Waves.Count:00}     ·     {subtitle}";
        if(SwordReview) ReviewReadout();
        SetCooldown(1, heavyCd / 1.55f);
        SetCooldown(2, dashCd / (arts.Contains(Art.PhaseStep) ? .9f : 1.45f));
        SetCooldown(3,skillCd/(CampaignActive ? bloom.RainCooldown : arts.Contains(Art.Storm) ? 4f : 7f));
        if(CampaignActive && paused)ShowBloomRecap();
        static string CD(float t, string key) => t > 0 ? $"{t:0.0}s" : key;
        if(SnowSlice)ReadSnowSlots();
        else
        {
            Text("Key1").Text = CD(heavyCd, SwordReview ? "右键 / K" : "右键");
            Text("Key2").Text = CD(dashCd, "Space");
            Text("Key3").Text = CD(skillCd, "E");
        }
        Btn("Act4").Text = auto ? "自动  T" : "手动  T";
    }
}
