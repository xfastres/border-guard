using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk.NodeGame;

public partial class CombatHudController : Control
{
    private const int MaxBadges = 8;

    private ColorRect _flash = null!;
    private ProgressBar _hpBar = null!, _intentBar = null!, _xpBar = null!, _bossBar = null!;
    private Label _hpLbl = null!, _intentLbl = null!;
    private Label _comboLbl = null!, _statsLbl = null!;
    private Label _timerLbl = null!, _phaseHintLbl = null!, _bannerLbl = null!, _bossNameLbl = null!;
    private Control _bossBox = null!, _bannerBox = null!;
    private readonly PanelContainer[] _slots = new PanelContainer[5];
    private readonly ColorRect[] _slotAccents = new ColorRect[5];
    private readonly Label[] _slotKeys = new Label[5];
    private readonly Label[] _slotStates = new Label[5];
    private readonly Label[] _slotSubs = new Label[5];

    // Active Build Bar: exact card square stamps that pulse on every in-combat proc!
    private readonly PanelContainer[] _badges = new PanelContainer[MaxBadges];
    private readonly TextureRect[] _badgeIcons = new TextureRect[MaxBadges];
    private readonly Label[] _badgeCounts = new Label[MaxBadges];
    private readonly float[] _badgePulse = new float[MaxBadges];
    private readonly Color[] _badgeAccent = new Color[MaxBadges];
    private readonly List<string> _badgeOrder = new(MaxBadges);
    private readonly Dictionary<string, int> _badgeSlotById = new();
    private readonly Dictionary<string, int> _badgeStacks = new();

    public override void _Ready()
    {
        _flash = GetNode<ColorRect>("FlashOverlay");
        _hpBar = GetNode<ProgressBar>("TopLeft/HpBar");
        _hpLbl = GetNode<Label>("TopLeft/HpBar/Label");
        _intentBar = GetNode<ProgressBar>("TopLeft/IntentBar");
        _intentLbl = GetNode<Label>("TopLeft/IntentBar/Label");
        _xpBar = GetNode<ProgressBar>("TopLeft/XpBar");
        _statsLbl = GetNode<Label>("TopLeft/StatsLabel");
        _comboLbl = GetNode<Label>("TopLeft/ComboLabel");

        _timerLbl = GetNode<Label>("TopRightPanel/Box/TimerLabel");
        _phaseHintLbl = GetNode<Label>("TopRightPanel/Box/PhaseHint");
        _bossBox = GetNode<Control>("BossBox");
        _bossNameLbl = GetNode<Label>("BossBox/VBox/BossName");
        _bossBar = GetNode<ProgressBar>("BossBox/VBox/BossBar");
        _bannerBox = GetNode<Control>("BannerBox");
        _bannerLbl = GetNode<Label>("BannerBox/BannerLabel");

        for (int i = 0; i < 5; i++)
        {
            _slots[i] = GetNode<PanelContainer>($"BottomSlots/Slot{i}");
            _slotAccents[i] = GetNode<ColorRect>($"BottomSlots/Slot{i}/VBox/Accent");
            _slotKeys[i] = GetNode<Label>($"BottomSlots/Slot{i}/VBox/Pad/Box/Top/Key");
            _slotStates[i] = GetNode<Label>($"BottomSlots/Slot{i}/VBox/Pad/Box/Top/State");
            _slotSubs[i] = GetNode<Label>($"BottomSlots/Slot{i}/VBox/Pad/Box/Sub");
        }
        for (int i = 0; i < MaxBadges; i++)
        {
            _badges[i] = GetNode<PanelContainer>($"TopLeft/ActiveBuildBar/B{i}");
            _badgeIcons[i] = GetNode<TextureRect>($"TopLeft/ActiveBuildBar/B{i}/Icon");
            _badgeCounts[i] = GetNode<Label>($"TopLeft/ActiveBuildBar/B{i}/Count");
            _badges[i].PivotOffset = new Vector2(18f, 18f);
        }
    }

    public void ResetBuildBadges()
    {
        _badgeOrder.Clear();
        _badgeSlotById.Clear();
        _badgeStacks.Clear();
        for (int i = 0; i < MaxBadges; i++)
        {
            _badges[i].Visible = false;
            _badges[i].Scale = Vector2.One;
            _badges[i].Modulate = Colors.White;
            _badgePulse[i] = 0f;
        }
    }

    public void SyncBuildBadges(IReadOnlyList<(string Id, Texture2D Icon, Color Accent, string Label)> entries)
    {
        ResetBuildBadges();
        int n = Math.Min(MaxBadges, entries.Count);
        for (int i = 0; i < n; i++)
        {
            var e = entries[i];
            _badgeOrder.Add(e.Id);
            _badgeSlotById[e.Id] = i;
            _badgeStacks[e.Id] = 1;
            _badgeAccent[i] = e.Accent;
            _badgeIcons[i].Texture = e.Icon;
            _badgeCounts[i].Text = e.Label;
            _badges[i].Visible = true;
        }
    }

    public void RegisterBuildBadge(string cardId, Texture2D icon, Color accent)
    {
        if (_badgeSlotById.TryGetValue(cardId, out int slot))
        {
            _badgeStacks[cardId] = _badgeStacks.GetValueOrDefault(cardId) + 1;
            _badgeCounts[slot].Text = $"×{_badgeStacks[cardId]}";
            PulseBadge(cardId);
            return;
        }
        if (_badgeOrder.Count >= MaxBadges) return;
        int idx = _badgeOrder.Count;
        _badgeOrder.Add(cardId);
        _badgeSlotById[cardId] = idx;
        _badgeStacks[cardId] = 1;
        _badgeAccent[idx] = accent;
        _badgeIcons[idx].Texture = icon;
        _badgeCounts[idx].Text = "";
        _badges[idx].Visible = true;
        PulseBadge(cardId);
    }

    public void PulseBadge(string cardId)
    {
        if (!_badgeSlotById.TryGetValue(cardId, out int idx)) return;
        _badgePulse[idx] = 1f;
    }

    public void StepHudEffects(float dt)
    {
        for (int i = 0; i < _badgeOrder.Count; i++)
        {
            if (_badgePulse[i] <= 0f) continue;
            _badgePulse[i] = MathF.Max(0f, _badgePulse[i] - dt * 4.2f);
            float p = _badgePulse[i];
            float sc = 1f + p * 0.28f;
            _badges[i].Scale = new Vector2(sc, sc);
            var ac = _badgeAccent[i];
            _badges[i].Modulate = p > 0.01f
                ? new Color(1f + p * 0.45f, 1f + p * 0.35f, 1f + p * 0.15f, 1f).Lerp(ac * 1.45f, p * 0.35f)
                : Colors.White;
        }
    }

    public void UpdateHud(
        float hp, float maxHp,
        float intent,
        int level, float xp, float xpNeed,
        int kills, int combo,
        float elapsed, string phaseName, string phaseHint,
        StyleSpec spec, int styleTier, bool autoAttack,
        float rmbCd, float dashCd, float eCd,
        IReadOnlyList<string> picked,
        EnemyActor? boss,
        string bannerText, Color bannerCol, float bannerTimer,
        Color flashCol, float flashAlpha)
    {
        _hpBar.MaxValue = maxHp;
        _hpBar.Value = hp;
        _hpLbl.Text = $"气血 {(int)hp} / {(int)maxHp}";

        _intentBar.MaxValue = 100;
        _intentBar.Value = intent;
        _intentLbl.Text = intent >= 100f ? "剑意已满 · Q" : $"剑意 {(int)intent}";

        _xpBar.MaxValue = xpNeed;
        _xpBar.Value = xp;
        _statsLbl.Text = $"{spec.ShortName} {styleTier} 阶　境界 {level}　斩妖 {kills}";

        _comboLbl.Text = combo >= 10 ? $"{combo} 连斩" : "";

        _timerLbl.Text = phaseName;
        _phaseHintLbl.Text = phaseHint;
        _phaseHintLbl.Visible = phaseHint.Length > 0;

        if (boss != null && boss.Active)
        {
            _bossBox.Visible = true;
            int remaining = (int)MathF.Ceiling(100f * boss.Hp / boss.MaxHp);
            string opening = boss.ExposedTimer > 0f
                ? $"　破绽 +{EnemyActor.ExposureBonus * 100:0}% · {boss.ExposedTimer:0.0}s"
                : boss.IsVulnerable ? "　收招 · 趁势追击" : "";
            _bossNameLbl.Text = $"镇关墨王　{remaining}%{opening}";
            _bossNameLbl.Modulate = opening.Length > 0 ? new Color(1f, 1.4f, 1.25f) : Colors.White;
            _bossBar.MaxValue = boss.MaxHp;
            _bossBar.Value = MathF.Max(0f, boss.Hp);
        }
        else _bossBox.Visible = false;

        _bannerBox.Visible = bannerTimer > 0f;
        if (_bannerBox.Visible)
        {
            _bannerLbl.Text = bannerText;
            _bannerBox.Modulate = new Color(1f, 1f, 1f, Mathf.Min(1f, bannerTimer * 1.6f));
            _bannerLbl.Modulate = bannerCol.Lerp(Colors.White, 0.35f);
        }

        _flash.Color = new Color(flashCol.R, flashCol.G, flashCol.B, flashAlpha);

        SetSlot(0, "左键", "出剑", 0f, spec.Primary, autoAttack ? "自动" : "");
        SetSlot(1, "右键", spec.RmbName, rmbCd, spec.Primary, "");
        SetSlot(2, "空格", "闪避", dashCd, new Color(0.82f, 0.78f, 0.70f), "");
        SetSlot(3, "E", spec.EName, eCd, spec.Primary, "");
        bool qReady = intent >= 100f;
        SetSlot(4, "Q", spec.QName, qReady ? 0f : 1f, new Color(0.88f, 0.72f, 0.36f), qReady ? "可放" : $"{(int)intent}%", customNotReadyText: $"{(int)intent}%");
    }

    private void SetSlot(int i, string keyText, string sub, float cd, Color accent, string readyLabel, string? customNotReadyText = null)
    {
        bool ready = cd <= 0.01f;
        _slotKeys[i].Text = keyText;
        _slotSubs[i].Text = sub;
        _slotStates[i].Text = ready ? readyLabel : (customNotReadyText ?? $"{cd:0.0}s");
        _slotStates[i].Modulate = ready
            ? accent.Lerp(Colors.White, 0.35f)
            : new Color(0.62f, 0.62f, 0.66f, 0.85f);
        _slotAccents[i].Color = ready
            ? accent
            : new Color(0.32f, 0.34f, 0.40f, 0.60f);
        _slots[i].Modulate = ready
            ? Colors.White
            : new Color(0.74f, 0.74f, 0.78f, 0.86f);
    }
}
