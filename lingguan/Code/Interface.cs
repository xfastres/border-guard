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
    string Profile => Testing ? testPath : "user://pass.cfg";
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
        Btn("Exit").Pressed += () => GetTree().Quit();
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
            Btn("Act" + i).Pressed += () => queued |= bit;
        }
        Btn("Act4").Pressed += ToggleAuto;
        GetWindow().FocusExited += () => { if (!Testing && phase == Phase.Battle && !paused) Pause(); };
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
        queued = 0;
        UpdateUI();
    }
    void Cycle()
    {
        slot = (slot + 1) % sites.Length;
        UpdateUI();
    }

    public override void _Input(InputEvent input)
    {
        if (Testing || input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F11 || key.Keycode == Key.Enter && key.AltPressed)
        {
            Display(DisplayServer.WindowGetMode() == Mode.Windowed ? lastFull : Mode.Windowed);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode == Key.Escape) { Pause(); return; }
        if (paused) return;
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
        if (phase == Phase.Battle) queued |= key.Keycode switch { Key.Space => Evade, Key.K => Crush, Key.E => Skill, Key.J => Cut, _ => 0 };
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (paused || Testing || input is not InputEventMouseButton { Pressed: true } m) return;
        if (phase == Phase.Plan && m.ButtonIndex == MouseButton.Left)
        {
            var point = Ground(m.Position);
            var near = sites.MinBy(s => s.Node.Position.DistanceTo(point))!;
            if (near.Node.Position.DistanceTo(point) < 1.6f) { slot = Array.IndexOf(sites, near); UpdateUI(); }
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
        bool plan = phase == Phase.Plan, end = phase == Phase.End;
        Ui<Control>("Options").Visible = paused;
        Ui<Control>("Draft").Visible = !paused && (end || phase == Phase.Draft);
        Ui<Control>("Build").Visible = plan && !paused;
        Ui<Control>("Fight").Visible = phase == Phase.Battle && !paused;
        if (paused) DisplayText(DisplayServer.WindowGetMode());
        Btn("Sound").Text = muted ? "声音    关" : "声音    开";
        Text("OptionsSub").Text = "F11  /  Alt + Enter    切换窗口与全屏";
        Text("Chapter").Text = "失 落 灵 关    ·    " + Current.Title;
        for (int n = 1; n <= 3; n++) GetNode<Node3D>($"Pass/Restore{n}").Visible = n <= restored;
        Text("Money").Text = $"灵石  {gold}    ·    关城 {restored}/3";
        Text("Buffs").Text = (phase == Phase.Battle ? "守住青色关印\n优先截杀赤甲妖兵\n" : "") + string.Join("\n", arts.Select(a => "◇  " + Cards[(int)a].title));
        Text("Notice").Text = plan && library.Count > 0 && wave == 0 ? $"留阵  {Names[(int)legacy]}    ·    建造前按 B 切换蓝图" : "";
        for (int i = 0; i < sites.Length; i++)
        {
            var s = sites[i];
            var label = s.Node.GetNode<Label3D>("Name");
            label.Visible = plan;
            label.Text = (plan && slot == i ? "◆ " : "") + (s.Level == 0 ? $"阵位 {i + 1}" : Names[(int)s.Kind] + (s.Level == 2 ? " · 贰" : ""));
            label.Position = new(0, s.Level == 0 ? 1.06f : 3.55f, 0);
            label.Modulate = plan && slot == i ? Colors.White : Hue(s.Kind);
            var tower = s.Node.GetNode<Sprite3D>("Tower");
            tower.Visible = s.Level > 0;
            tower.Transparency = 0;
            tower.RegionRect = s.Kind switch
            {
                Tower.Echo => new Rect2(609, 0, 550, 887),
                Tower.Ember => new Rect2(1180, 0, 551, 887),
                _ => new Rect2(80, 0, 510, 887)
            };
            tower.PixelSize = s.Level == 2 ? .0034f : .0027f;
            var ring = s.Node.GetNode<MeshInstance3D>("Ring");
            ring.Visible = plan || s.Level > 0;
            ring.Scale = Vector3.One * (plan && i == slot ? 1.36f : 1);
            ((ShaderMaterial)ring.MaterialOverride).SetShaderParameter("tint", plan && slot == i ? Cyan : Hue(s.Kind));
            s.Node.GetNode<MeshInstance3D>("Stand").Visible = ring.Visible;
        }
        var site = sites[slot];
        int price = site.Level == 0 ? BuildPrice : UpgradePrice;
        Text("BuildTitle").Text = $"阵位 {slot + 1}    /    " + (site.Level == 0 ? "点击阵位，建造一座阵楼" : site.Level == 1 ? "可进化至二阶，或切换阵位建造" : "已达二阶") + "    ·    靠近阵楼出剑联动，保护下方关印";
        Btn("Repair").Disabled = gold < 35 || gate >= GateHealth;
        Btn("Build3").Disabled = !sites.Any(s => s.Level > 0);
        for (int i = 0; i < 3; i++)
        {
            var b = Btn("Build" + i);
            bool same = (int)site.Kind == i + 1;
            b.Text = $"{i + 1}   {Names[i + 1]}   " + (same && site.Level == 2 ? "已满阶" : (same ? "进化 " : "") + price) + "\n" + Info[i];
            b.Disabled = site.Level == 2 || (!same && site.Level > 0) || gold < price;
            if (phase == Phase.Draft)
            {
                var card = Btn("Draft" + i);
                card.Visible = i < choices.Length;
                if (card.Visible)
                {
                    var art = Cards[(int)choices[i]];
                    card.Text = $"{i + 1}   {art.title}\n{art.text}";
                    card.Disabled = false;
                }
            }
            if (end)
            {
                var k = (Tower)(i + 1);
                var item = Btn("Draft" + i);
                item.Visible = true;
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

    void SetCooldown(int action, float ratio)
    {
        if (simulating) return;
        var icon = Btn("Act" + action).GetNode<TextureRect>("Icon");
        ((ShaderMaterial)icon.Material).SetShaderParameter("cooldown", Mathf.Clamp(ratio, 0, 1));
    }

    void Refresh()
    {
        Ui<ProgressBar>("Life").Value = 100 * hp / PlayerHealth;
        Ui<ProgressBar>("Gate").Value = 100 * gate / GateHealth;
        Text("LifeText").Text = $"气血    {Math.Max(0, hp):0} / {PlayerHealth}";
        Text("GateText").Text = $"关印    {Math.Max(0, gate):0} / {GateHealth}";
        var boss = foes.Find(f => f.Boss);
        Ui<Control>("Boss").Visible = boss != null;
        if (boss != null) Ui<ProgressBar>("BossHealth").Value = boss.Hp * 100 / boss.Max;
        string subtitle = phase == Phase.Battle ? $"余敌  {upcoming.Count + foes.Count}" : "布阵";
        Text("WaveText").Text = $"第  {wave + 1:00} / {Waves.Count:00}  波     ◆     {subtitle}";
        SetCooldown(1, heavyCd / 1.55f);
        SetCooldown(2, dashCd / (arts.Contains(Art.PhaseStep) ? .9f : 1.45f));
        SetCooldown(3, skillCd / (arts.Contains(Art.Storm) ? 4f : 7f));
        static string CD(float t, string key) => t > 0 ? $"{t:0.0}s" : key;
        Btn("Act1").Text = "重击  " + CD(heavyCd, "右键");
        Btn("Act2").Text = "闪避  " + CD(dashCd, "Space");
        Btn("Act3").Text = "万剑  " + CD(skillCd, "E");
        Btn("Act4").Text = auto ? "自动  开  [T]" : "自动  关  [T]";
    }
}
