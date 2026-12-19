using System;
using System.Linq;
using System.Text;
using Godot;

namespace LingguanInk;

public partial class InkHud
{
    private Button _metaStarterButton = null!;
    private HBoxContainer _metaArchiveRow = null!;
    private PanelContainer _metaArchivePane = null!;
    private Label _metaArchiveText = null!;
    private bool _metaArchiveOpen;
    private InkMetaProfile? _renderedArchive;

    private void BuildMetaStarter(VBoxContainer root)
    {
        _metaStarterButton = Tool(root, $"解锁剑式 · {InkMetaContent.VoltName}\n{InkMetaContent.VoltHint}",
            () => _sim?.ChooseMetaStarter());
        _metaStarterButton.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _metaStarterButton.CustomMinimumSize = new Vector2(0, 58);
        _metaStarterButton.Visible = false;
    }

    private void RefreshMetaStarter(CombatSimulation sim)
    {
        if (_metaStarterButton != null) _metaStarterButton.Visible = sim.CanChooseMetaStarter;
    }

    private void BuildMetaArchive(HBoxContainer heading)
    {
        _metaArchiveRow = new HBoxContainer { Visible = false, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        heading.AddChild(_metaArchiveRow);
        var link = Tool(_metaArchiveRow, "江湖录", () => _metaArchiveOpen = !_metaArchiveOpen);
        link.Name = "JournalCornerLink";
        link.CustomMinimumSize = new Vector2(82, 30);
        link.TooltipText = "图鉴与战绩";
        link.AccessibilityName = "江湖录 · 图鉴与战绩";
        QuietDecisionButton(link);

        // Separate, scrollable panel: the existing three draft choices and pause shortcuts remain accessible.
        _metaArchivePane = new PanelContainer
        {
            Name = "JournalArchivePanel",
            AnchorLeft = 1, AnchorRight = 1, OffsetLeft = -316, OffsetRight = -12,
            OffsetTop = 108, OffsetBottom = 594, Visible = false
        };
        _metaArchivePane.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(.38f,.68f,.75f,.82f), 10));
        AddChild(_metaArchivePane);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 8);
        _metaArchivePane.AddChild(body);
        body.AddChild(MakeLabel("江湖录", 21, new Color(1f,.86f,.60f)));
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        body.AddChild(scroll);
        _metaArchiveText = MakeLabel("", 15, new Color(.83f,.90f,.95f));
        _metaArchiveText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _metaArchiveText.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(_metaArchiveText);
        Tool(body, "合上江湖录", () => _metaArchiveOpen = false);
    }

    private void RefreshMetaArchive()
    {
        if (_metaArchivePane == null) return;
        bool available = _manualPanel.Visible && _sim is { Lab: false } && _journal != null;
        _metaArchiveRow.Visible = available;
        if (!available) _metaArchiveOpen = false;
        _metaArchivePane.Visible = _metaArchiveOpen && available;
        if (!_metaArchivePane.Visible) return;
        var profile = _journal!.Profile;
        if (ReferenceEquals(profile, _renderedArchive)) return;
        _renderedArchive = profile;

        var text = new StringBuilder();
        if (_journal.ReadState is InkMetaReadState.Corrupt or InkMetaReadState.FutureVersion or InkMetaReadState.Unavailable)
            text.AppendLine("当前存档无法读取，未改动原文件。");
        else if (_journal.ReadState == InkMetaReadState.Recovered)
            text.AppendLine("从上次可用备份恢复。");
        text.AppendLine($"正式对局 {profile.Runs} · 通关 {profile.Wins} · 斩妖 {profile.Kills}");
        text.AppendLine();
        text.AppendLine(InkMetaContent.VoltUnlocked(profile)
            ? $"已解锁 · {InkMetaContent.VoltName}（下次开局可选）"
            : $"待解锁 · {InkMetaContent.VoltName}\n{InkMetaContent.UnlockHint}");
        text.AppendLine();
        text.AppendLine(InkMetaRewardPool.VigilArchiveLabel(profile));
        text.AppendLine();
        text.AppendLine(profile.CardsSeen.Count == 0
            ? "剑诀图鉴 · 暂无已习得剑诀" : "剑诀图鉴 · " + string.Join("、", profile.CardsSeen.Select(JournalCardName)));
        text.AppendLine(profile.CombinationsSeen.Count == 0 ? "联动图鉴 · 暂无命中记录"
            : "联动图鉴 · " + string.Join("、", profile.CombinationsSeen.Select(InkRunJournal.CombinationLabel)));
        if (profile.Achievements.Count > 0)
            text.AppendLine("成就 · " + string.Join("、", profile.Achievements.Select(AchievementLabel)));
        text.AppendLine();
        text.AppendLine("最近对局");
        if (profile.History.Count == 0) text.AppendLine("还没有完成的正式对局。");
        foreach (var run in profile.History.Take(5))
        {
            int seconds = (int)Math.Min(run.Seconds, 86400);
            string school = run.StartingSchool is { } id ? InkRunJournal.CardLabel(id) : "未记录剑式";
            text.AppendLine($"{(run.Won ? "胜" : "负")} · {school} · {seconds / 60}:{seconds % 60:00} · 斩 {run.Kills}");
        }
        _metaArchiveText.Text = text.ToString().TrimEnd();
    }

    private static string AchievementLabel(string id) => id switch
    {
        "first-win" => "初渡妖潮", "first-combination" => "剑谱相合", "three-formations" => "三阵皆明", _ => id
    };
}
