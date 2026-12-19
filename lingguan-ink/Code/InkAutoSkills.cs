using System;
using Godot;
namespace LingguanInk;

// Choices belong to this session. Resetting a run doesn't reset access preferences; the lab is separate.
public sealed partial class CombatSimulation
{
    private const int LearnedAutoEWaitTicks = 24;
    private int _learnedAutoEDeadline;
    private float _learnedAutoELightDamage;

    private bool HoldLearnedAutoE()
    {
        // Caller already requires either auto slashes or a real manual light input.
        // Independent E (no J input, T off) runs separately in EvaluateAutoSkills.
        if (!GrowthActive ||
            Journey is not { } clock || World.Manual.EquippedCards(ActionSlot.Flying).Count == 0 ||
            FindTarget(152f * World.Hero.RangeMult + 12f, true) == null) return false;

        // One bounded melee beat per ready E, using the live Journey clock;
        // losing/swapping targets neither renews it nor holds a ranged-only cast.
        float lightDamage = Meter.Damage[(int)HitSource.Light];
        if (_learnedAutoEDeadline == 0)
        {
            _learnedAutoEDeadline = clock.Ticks + LearnedAutoEWaitTicks;
            _learnedAutoELightDamage = lightDamage;
        }
        return clock.Ticks < _learnedAutoEDeadline && lightDamage <= _learnedAutoELightDamage;
    }

    public bool AutoHeavy { get; set; }
    public bool AutoFlying { get; set; }
    public bool AutoDash { get; set; }
    public bool AutoUltimate { get; set; }
    private bool _ultWasAutomatic;

    // Compatibility for earlier scripted trials that compare the two offensive assists as a group.
    public bool Assist { get => AutoHeavy || AutoFlying; set { AutoHeavy=value; AutoFlying=value; } }

    public bool AutoSkill(ActionSlot slot) => slot switch {
        ActionSlot.Light=>AutoSlash, ActionSlot.Heavy=>AutoHeavy, ActionSlot.Dash=>AutoDash,
        ActionSlot.Flying=>AutoFlying, ActionSlot.Ultimate=>AutoUltimate, _=>false
    };
    public void SetAutoSkill(ActionSlot slot, bool enabled)
    {
        switch(slot) {
            case ActionSlot.Light: AutoSlash=enabled; break;
            case ActionSlot.Heavy: AutoHeavy=enabled; break;
            case ActionSlot.Flying: AutoFlying=enabled; break;
            case ActionSlot.Dash: AutoDash=enabled; break;
            case ActionSlot.Ultimate: AutoUltimate=enabled; break;
        }
    }
    public void CopyAutoSkills(CombatSimulation from)
    {
        AutoSlash=from.AutoSlash; AutoHeavy=from.AutoHeavy; AutoFlying=from.AutoFlying;
        AutoDash=from.AutoDash; AutoUltimate=from.AutoUltimate;
    }

    // Input buffer and timers have already been sampled. Never invent key edges or override a manual cast.
    private void EvaluateAutoSkills(Vector2 move, bool manualOrder)
    {
        if(manualOrder || World.UltBufferTimer>0f || World.ManualOpen || World.GameOver || World.Victory) return;
        var h=World.Hero;
        if(h.DashTimer>0f || h.UltActiveTimer>0f) return;
        if(AutoDash && h.DashCooldown<=0f && h.InvulnTimer<=0f && move.LengthSquared()>.01f &&
            ThreatWithin(h.Pos,.09f) && ClearDashRoute(move.Normalized()))
        {
            ExecuteDash(move,automatic:true);
            return;
        }
        if(AutoUltimate && h.Intent>=h.MaxIntent && WorthUltimate())
        {
            ExecuteUltimate(automatic:true);
            return;
        }
        bool autoHeavyReady = AutoHeavy && !SwordWindAutoProtected && h.HeavyCooldown <= 0f && h.AttackCooldown <= 0f;
        // With light on, retain the existing four-hit heavy follow-through and flying formation
        // reservation. With light off, either companion skill can actually fight on its own.
        if(AutoSlash || World.Form != null || (!AutoFlying || h.FlyingCooldown>0f) &&
            !autoHeavyReady) return;
        var target=FindTarget(510f);
        if(target==null) return;
        var offset=target.Pos-h.Pos;
        Vector2 old=h.AimDir;
        if(offset.LengthSquared()>.01f) h.AimDir=offset.Normalized();
        if(AutoFlying && h.FlyingCooldown<=0f) ExecuteFlyingSwords(automatic:true);
        if(autoHeavyReady && offset.LengthSquared()<=350f*350f)
            ExecuteHeavySlash(independent:true);
        h.AimDir=old;
    }

    private bool WorthUltimate()
    {
        int crowd=0;
        foreach(var e in World.Enemies) {
            if(e.Dead || e.Hp<=0 || e.Pos.DistanceSquaredTo(World.Hero.Pos)>440f*440f) continue;
            if(e.Kind==EnemyKind.Boss || ++crowd>=4) return true;
        }
        return false;
    }

    private static bool NearLine(Vector2 p,Vector2 start,Vector2 end,float radius)
    {
        Vector2 d=end-start; float n=d.LengthSquared();
        float t=n>.001f ? Mathf.Clamp((p-start).Dot(d)/n,0f,1f) : 0f;
        return p.DistanceSquaredTo(start+d*t)<=radius*radius;
    }

    // Predict only committed attacks. Mere proximity to a walking enemy never triggers a dash.
    private bool ThreatWithin(Vector2 p,float horizon)
    {
        // The gallery and boss wards publish their exact rectangles/annuli. Never count a
        // safe ring center as dangerous or dash along a still-live rectangle.
        if(Journey is {} journey) {
            int last=journey.Ticks+(int)MathF.Ceiling(horizon*InkJourney.Hz);
            foreach(var danger in JourneyDanger)
                if(danger.Outstanding(journey.Ticks) && last>=danger.Impact && danger.Contains(p))
                    return true;
        }
        foreach(var shot in World.EnemyShots) {
            float t=Mathf.Min(horizon,shot.Duration-shot.Age);
            if(t>=0f && NearLine(p,shot.Pos,shot.Pos+shot.Dir*shot.Speed*t,shot.Radius+16f)) return true;
        }
        foreach(var e in World.Enemies) {
            if(e.Dead || e.Hp<=0) continue;
            bool boss=e.Kind==EnemyKind.Boss;
            if(e.ChargeTimer>0f && NearLine(p,e.Pos,e.Pos+e.ChargeDir*(boss?820f:680f)*
                Mathf.Min(horizon,e.ChargeTimer),e.Radius+22f)) return true;
            if(e.TelegraphTimer<=0f || e.TelegraphTimer>horizon) continue;
            if(e.Kind==EnemyKind.Brute || boss && e.BossPattern==1) {
                float radius=boss?195f:128f;
                if(p.DistanceSquaredTo(e.Pos)<=radius*radius) return true;
            } else if(e.Kind==EnemyKind.Charger || boss) {
                var dir=(e.TelegraphTarget-e.Pos).Normalized();
                if(dir==Vector2.Zero) continue;
                float t=horizon-e.TelegraphTimer;
                if(!boss || e.BossPattern==0) {
                    if(NearLine(p,e.Pos,e.Pos+dir*(boss?820f:680f)*Mathf.Min(t,boss?.36f:.28f),e.Radius+22f))
                        return true;
                } else {
                    int fan=e.Hp<e.MaxHp*.5f?5:3;
                    for(int i=0;i<fan;i++) {
                        var ray=dir.Rotated((i-(fan-1)*.5f)*.28f);
                        var from=e.Pos+ray*34f;
                        if(NearLine(p,from,from+ray*490f*t,42f)) return true;
                    }
                }
            }
        }
        return false;
    }

    private bool ClearDashRoute(Vector2 dir)
    {
        // Actual ten forward physics steps. Include the immediate braking distance in the check.
        var start=World.Hero.Pos;
        var end=start+dir*(226f*World.Hero.MoveSpeedMult);
        var relative=(end-World.CameraPos).Abs();
        if(relative.X+28f>VisibleHalf.X || relative.Y+28f>VisibleHalf.Y ||
            ThreatWithin(end,.38f) || ThreatWithin(start.Lerp(end,.65f),.20f)) return false;
        if(HasJourneyArrival && NearLine(ArrivalPosition,start,end,100f)) return false;
        foreach(var e in World.Enemies) {
            if(e.Dead || e.Hp<=0) continue;
            if(NearLine(e.Pos,start+dir*26f,end,e.Radius+19f)) return false;
        }
        return true;
    }
}

public partial class InkHud
{
    private readonly Button[] _skillSwitches = new Button[5];
    private static readonly string[] AutoLabels={"普攻","重击","闪避","飞剑","绝技"};
    private static readonly string[] AutoTips={
        "附近有敌才连斩；左键或 J 随时指定方向。T 也可切换。",
        "第四斩后协攻；关闭自动普攻时，独立对 350 范围内的目标出剑气。右键或 K 可抢先。",
        "只朝你正在按的移动方向，在真实威胁将到、可见路径和落点安全时闪。空格始终可手动闪。",
        "进入射程可自动发剑，仍可按 E 抢先瞄准。",
        "剑意满、近处有首领或至少四敌时才自动施放。Q 总可手动抢先。"
    };
    private void BuildAutoSwitches(VBoxContainer parent)
    {
        var row=Row(parent);
        for(int index=0;index<_skillSwitches.Length;index++) {
            int i=index; var slot=(ActionSlot)i;
            var b=Tool(row,"",() => { if(_sim!=null) _sim.SetAutoSkill(slot,!_sim.AutoSkill(slot)); });
            b.CustomMinimumSize=new Vector2(92,32); b.TooltipText=AutoTips[i]; _skillSwitches[i]=b;
        }
    }
    private static readonly StyleBoxFlat AutoOnStyle = InkUiTheme.MakeFlatBox(new Color(.09f, .16f, .14f, .96f), InkUiTheme.JadeAccent, 1, 4, 8, 4);
    private static readonly StyleBoxFlat AutoOffStyle = InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg, InkUiTheme.BrassDim, 1, 4, 8, 4);

    private void RefreshAutoSwitches(CombatSimulation sim)
    {
        for(int i=0;i<_skillSwitches.Length;i++) {
            bool enabled=sim.AutoSkill((ActionSlot)i);
            _skillSwitches[i].Text=AutoLabels[i]+(enabled?" · 自动":" · 手动");
            _skillSwitches[i].AddThemeStyleboxOverride("normal", enabled ? AutoOnStyle : AutoOffStyle);
            _skillSwitches[i].AddThemeStyleboxOverride("hover", enabled ? AutoOnStyle : TabActiveStyle);
            _skillSwitches[i].AddThemeColorOverride("font_color", enabled ? InkUiTheme.JadeAccent : InkUiTheme.MutedInk);
            _skillSwitches[i].Modulate=Colors.White;
        }
    }
}
