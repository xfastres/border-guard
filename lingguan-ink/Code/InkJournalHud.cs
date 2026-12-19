using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private InkRunJournal? _journal = null;

    private void BeginJournalRun()
    {
        int seed = GrowthRunSeed();
        _run.BeginGrowthRun(seed);
        _run.ApplyInkMetaUnlocks(_journal?.Profile);
        _run.ApplyInkMetaRewardAccess(_journal?.Profile);
        _journal?.Begin(_run, seed);
    }

    internal static InkRunBuildEvidence CaptureInkBuild(CombatSimulation sim)
    {
        var m = sim.World.Manual;
        string[] slotKeys = ["light", "heavy", "dash", "flying", "ultimate"];
        var cards = new List<InkRunCard>();
        for (int i = 0; i < InkCards.SlotCount; i++)
            foreach (int id in m.EquippedCards((ActionSlot)i))
                cards.Add(new(slotKeys[i], $"verse-{id}", m.RankOf(id)));
        var seen = new List<string>();
        var next = new List<string>();
        for (int id = 0; id < InkCards.RewardCount; id++)
        {
            if (m.RankOf(id) == 0) continue;
            seen.Add($"verse-{id}");
            if (InkCards.IsCard(id) && !m.IsEvolved(id)) next.Add($"verse-{id}");
        }
        return new(cards.AsReadOnly(), seen.AsReadOnly(), next.AsReadOnly());
    }
}

public partial class InkHud
{
    private InkRunJournal? _journal;
    private Label _journalRecommendation = null!, _journalSaveStatus = null!, _journalDetail = null!;
    private Button _retryJournal = null!;
    private InkRunResult? _renderedJournal;
    private InkMetaWriteState? _renderedResultState;

    internal void BindJournal(InkRunJournal journal) => _journal = journal;

    private void BuildJournal(VBoxContainer root)
    {
        Label RecapLine(int fontSize, Color color)
        {
            var line = MakeLabel("", fontSize, color);
            line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            line.MouseFilter = Control.MouseFilterEnum.Ignore;
            line.Visible = false;
            root.AddChild(line);
            return line;
        }

        _journalRecommendation = RecapLine(22, new Color(1f,.92f,.74f));
        _journalSaveStatus = RecapLine(17, new Color(.82f,.94f,.89f));
        _journalDetail = RecapLine(15, new Color(.83f,.9f,.95f));
        _retryJournal = Tool(root, "重试保存本局", () => { _journal?.RetryCommit(); Refresh(); });
        _retryJournal.Visible = false;
    }

    private void RefreshJournal()
    {
        var result = _journal?.Result;
        if (_sim is not { Lab: false } || !_endBanner.Visible || result == null)
        {
            _retryJournal.Visible = _journalRecommendation.Visible = _journalSaveStatus.Visible = _journalDetail.Visible = false;
            _renderedJournal = null;
            return;
        }
        var state = _journal?.LastCommit?.State;
        _journalRecommendation.Visible = _journalSaveStatus.Visible = _journalDetail.Visible = true;
        _retryJournal.Visible = state is InkMetaWriteState.Unavailable;
        if (ReferenceEquals(_renderedJournal, result) && state == _renderedResultState) return;
        _renderedJournal = result;
        _renderedResultState = state;
        var end = TimeSpan.FromSeconds(result.Seconds);
        string best = result.BestSingleCombination is { } bestLink
            ? InkRunJournal.CombinationLabel(bestLink.Id) + $" · {bestLink.PeakDamage:F0} 伤害"
            : "无";
        var paidLinks = result.Combinations.Where(x => x.Damage > 0).OrderByDescending(x => x.Damage)
            .Select(x => $"{InkRunJournal.CombinationLabel(x.Id)} {x.Damage:F0}");
        string linkTotals = result.BestCombination != null
            ? "阵法累计伤害：" + string.Join(" / ", paidLinks) : "";
        var progress = _journal?.LastCommit;
        string findings = progress is { State: InkMetaWriteState.Saved } && progress.NewCards.Count > 0
            ? "新发现：" + string.Join("、", progress.NewCards.Select(JournalCardName)) : "";
        string combinations = progress is { State: InkMetaWriteState.Saved } && progress.NewCombinations.Count > 0
            ? "新阵法：" + string.Join("、", progress.NewCombinations.Select(InkRunJournal.CombinationLabel)) : "";
        string unlock = string.Join("、", new[]
        {
            InkMetaContent.VoltJustUnlocked(progress, result) ? InkMetaContent.VoltName : "",
            progress is { State: InkMetaWriteState.Saved } && progress.NewCombinations.Contains("garden", StringComparer.Ordinal)
                ? InkMetaRewardPool.VigilName : ""
        }.Where(x => x.Length > 0));
        if (unlock.Length > 0) unlock = "已解锁：" + unlock;
        string discoveries = string.Join("　", new[] { findings, combinations, unlock }.Where(x => x.Length > 0));
        var savedProfile = _journal is { ReadState: InkMetaReadState.New or InkMetaReadState.Ready or InkMetaReadState.Recovered }
            ? _journal.Profile : null;
        string hint = JournalNextRunHint(result, savedProfile);
        string build = string.Join("　", result.Build.GroupBy(x => x.Slot).Select(group =>
            InkRunJournal.SlotLabel(group.Key) + "：" + string.Join("、", group.Select(x => $"{JournalCardName(x.Id)}{x.Rank}重"))));
        string save = state is InkMetaWriteState.Saved or InkMetaWriteState.Duplicate
            ? $"已记录 · 历史 {_journal!.Profile.Runs} 局／胜 {_journal.Profile.Wins} 局"
            : state == InkMetaWriteState.Unavailable
                ? "暂不能保存。R 重试；Shift+R 放弃本局记录并重开。"
                : "本局存档未写入（现有存档保持不动）";
        // A normal recipe names the missing piece first. Lead visually with its
        // action, without changing either sentence or the fallback notices.
        int actionStart = hint.IndexOf("。下局可试：", StringComparison.Ordinal) + 1;
        _journalRecommendation.Text = hint[actionStart..];
        _journalSaveStatus.Text = save;
        _journalSaveStatus.AddThemeColorOverride("font_color", state switch
        {
            InkMetaWriteState.Saved or InkMetaWriteState.Duplicate => new Color(.82f,.94f,.89f),
            InkMetaWriteState.Unavailable => new Color(1f,.82f,.65f),
            _ => new Color(.92f,.87f,.8f)
        });
        _journalDetail.Text = string.Join("\n", new[]
        {
            hint[..actionStart], $"战斗 {end:mm\\:ss}  ·  受伤 {result.Taken:F0}  ·  单次最强阵法：{best}",
            linkTotals, build, discoveries
        }.Where(x => x.Length > 0));
    }

    internal static string JournalNextRunHint(InkRunResult result, InkMetaProfile? savedProfile)
    {
        int bestId = -1, bestSteps = int.MaxValue, bestRankGap = 0;
        bool bestNeedsPartner = false;
        foreach (var card in result.Build)
        {
            if (ParseCard(card.Id) is not int id || !InkCards.IsCard(id)
                || card.Rank < 1 || card.Rank > InkCards.MaxRank
                || !result.PendingEvolutions.Contains(card.Id, StringComparer.Ordinal)) continue;

            int rankGap = InkCards.MaxRank - card.Rank;
            bool needsPartner = !result.Learned.Contains($"verse-{InkCards.Partner(id)}", StringComparer.Ordinal);
            int steps = rankGap + (needsPartner ? 1 : 0);
            if (steps == 0 || steps >= bestSteps) continue;
            bestId = id;
            bestSteps = steps;
            bestRankGap = rankGap;
            bestNeedsPartner = needsPartner;
        }

        if (bestId >= 0)
        {
            string name = InkCards.Name(bestId), partner = InkCards.Name(InkCards.Partner(bestId));
            string missing = bestRankGap == 0 ? $"搭档「{partner}」"
                : $"{bestRankGap} 重" + (bestNeedsPartner ? $"和搭档「{partner}」" : "");
            return $"本局「{name}」化境还差 {missing}。下局可试：{name}三重＋习得{partner}。";
        }

        // Only saved progress can make a new opening selectable; the terminal
        // snapshot may still be awaiting a write or an explicit retry.
        if (savedProfile == null) return "下局可试：换一种基础剑式（存档解锁状态未确认）。";
        if (InkMetaContent.VoltUnlocked(savedProfile)) return $"下局可试：{InkMetaContent.VoltName}（开局可选）。";

        string net = $"一次{InkRunJournal.CombinationLabel("net")}命中";
        string remaining = savedProfile.Wins > 0 ? net
            : savedProfile.CombinationsSeen.Contains("net", StringComparer.Ordinal) ? "一次通关"
            : $"一次通关和{net}（可分两局）";
        return $"下局目标：{InkMetaContent.VoltName}还差{remaining}。";
    }

    private static int? ParseCard(string id) =>
        id.StartsWith("verse-", StringComparison.Ordinal) && int.TryParse(id.AsSpan(6), out int n)
        && n >= 0 && n < InkCards.RewardCount ? n : null;

    private static string JournalCardName(string id) =>
        ParseCard(id) is int n ? InkCards.Name(n) : InkRunJournal.CardLabel(id);
}
