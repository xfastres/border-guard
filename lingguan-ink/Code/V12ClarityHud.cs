using Godot;

namespace LingguanInk;

// Presentation only. Consume paid manual contacts, not the number of accepted commands.
// Nothing here issues an input, advances the clock, changes an enemy or persists a lesson.
public partial class InkHud
{
    private const float V12GoalMaxWidth=338f,V12GoalMargin=20f,V12WideBossHalf=270f;
    private bool _v12NoticedFormation;
    private float _v12FormationUntil;
    private bool? _v12CompactBoss;
    private float _v12ObjectiveWidth=-1f;

    private void V12FitObjective()
    {
        float width=Mathf.Clamp(GetViewport().GetVisibleRect().Size.X-365,160,V12GoalMaxWidth);
        if(_v12ObjectiveWidth==width)return;
        _v12ObjectiveWidth=width;
        var paper=(PanelContainer)_statsLabel.GetParent().GetParent();
        _statsLabel.AutowrapMode=_hint.AutowrapMode=_next.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        paper.OffsetLeft=-V12GoalMargin-width;
        paper.OffsetRight=-V12GoalMargin;
    }

    private void V12ResetPresentation()
    {
        _v12NoticedFormation=false;
        _v12FormationUntil=-1f;
        _v12CompactBoss=null;
        _v12ObjectiveWidth=-1f;
    }

    private (string lesson,string formation) V12BattleCopy(CombatSimulation sim,V12SwordFeedback sword)
    {
        bool auto=sim.BuildAutoReady;
        if(!auto){_v12NoticedFormation=false;_v12FormationUntil=-1f;}
        bool fighting=sim.V12Clock?.Phase==V12Phase.Fighting;
        if(!fighting)return ("","");
        if(auto && !_v12NoticedFormation)
        {
            _v12NoticedFormation=true;
            _v12FormationUntil=sim.World.ElapsedTime+4f;
        }
        bool didRecall=sim.V12ManualReturnProved;
        bool didSteer=sim.V12ManualSteerProved;
        string help=sword.Hint switch {
            // A genuine empty/stuck state always explains the actionable way out.
            V12SwordHint.Anchored or V12SwordHint.Rearm or V12SwordHint.EmptyHeld => sword.GuideText,
            V12SwordHint.FirstShot when !auto => "WASD 走位 · 瞄准敌人，左键 / J 发剑",
            V12SwordHint.ReturningCatch when sim.V12Swords.Catches==0 && !auto => sword.GuideText,
            V12SwordHint.SteerOrRecall when !didRecall && !auto => "横移，再轻点右键 / K：让回剑穿过敌人",
            V12SwordHint.SteerOrRecall when !didSteer && !auto => "指向另一群敌人，按 E 改向",
            _ => ""
        };
        // When the player is blocked, show the fix rather than a second competing line.
        return (help,!sim.Lab && help.Length==0 && auto && sim.World.ElapsedTime<_v12FormationUntil
            ? "周天已成 · 出招可手动接管" : "");
    }

    private void V12FitBossPanel(bool candidate)
    {
        if(!candidate && _v12CompactBoss==null)return;
        float width=GetViewport().GetVisibleRect().Size.X;
        // Test actual lane clearance; a fixed 1220 breakpoint still overlapped
        // the 338-wide objective on 1220–1255 pixel canvases.
        bool compact=candidate && width*.5f+V12WideBossHalf+8f>width-V12GoalMargin-V12GoalMaxWidth;
        if(_v12CompactBoss==compact)return;
        _v12CompactBoss=compact;
        // Top corners belong to the player and the objective. On a small canvas, dock the
        // boss just above the action strip, not below the busy centre of the arena.
        _bossBarPanel.AnchorTop=_bossBarPanel.AnchorBottom=compact?1:0;
        _bossBarPanel.AnchorLeft=_bossBarPanel.AnchorRight=.5f;
        _bossBarPanel.OffsetLeft=compact?-166:-V12WideBossHalf;
        _bossBarPanel.OffsetRight=compact?166:V12WideBossHalf;
        _bossBarPanel.OffsetTop=compact?-133:16;
        _bossBarPanel.OffsetBottom=compact?-82:74;
        var track=(ColorRect)_bossHpFill.GetParent();
        track.CustomMinimumSize=new(compact?292:500,compact?8:14);
        _bossHpFill.Position=new(2,2);
        _bossHpLabel.AddThemeFontSizeOverride("font_size",compact?13:15);
        var style=InkUiTheme.MakeFlatBox(InkUiTheme.InkPaperBg,InkUiTheme.VermilionRim,1,4,compact?9:18,compact?3:13);
        _bossBarPanel.AddThemeStyleboxOverride("panel",style);
    }
}
