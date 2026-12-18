using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public enum JourneyStrikeShape { Lane, Ring }
public sealed class JourneyStrike
{
    public JourneyStrikeShape Shape;
    public Vector2 Center, Axis;
    public float Length, Width, Damage;
    public int Start, Impact, ActiveThrough;
    public bool Spent, Ward;
    internal bool ImpactVisible => ActiveThrough > 0;
    internal float WarningProgress(int clock) => ImpactVisible ? 1f :
        Math.Clamp((clock - Start) / (float)Math.Max(1, Impact - Start), 0f, .985f);
    public bool Contains(Vector2 p)
    {
        var v=p-Center;
        if(Shape==JourneyStrikeShape.Ring) { float d=v.LengthSquared();return d>=Width*Width&&d<=Length*Length; }
        return MathF.Abs(v.Dot(Axis))<=Length && MathF.Abs(v.Dot(Axis.Orthogonal()))<=Width;
    }
}
public sealed partial class CombatSimulation
{
    private readonly List<JourneyStrike> _journeyDanger=new(3);
    public IReadOnlyList<JourneyStrike> JourneyDanger => _journeyDanger;
    public int JourneyLaneHits { get; private set; }
    public int WardPulses { get; private set; }
    public int WardOpportunities { get; private set; }
    private int _wardOpportunities;
    public int WardInterrupts { get; private set; }
    public int WardCuts { get; private set; }
    public bool WardActive => _wardStart>0;
    public Vector2 WardFacing => _wardFacing;
    private int _ambientAt,_ambientBeat,_wardStart,_wardPhase,_wardBeat,_wardLastCut;
    private Vector2 _wardFacing;
    private static readonly int[] WardSequence={12,153,302};
    private void ResetJourneyStrikes()
    {
        _journeyDanger.Clear();JourneyLaneHits=WardPulses=WardOpportunities=_wardOpportunities=WardInterrupts=WardCuts=0;
        _ambientAt=20*InkJourney.Hz;_ambientBeat=_wardStart=_wardPhase=_wardBeat=0;_wardLastCut=-100;
    }
    // Two authored phase turns, not more HP. Overflow cannot skip the boss's actions; a
    // close fighter can cut the guard from a flank. Everybody else can dodge the three
    // warnings and punish the recovery. Weak-site hints show only while the guard is up.
    private float JudgeJourneyBlow(EnemyState e,float offered,HitSource source)
    {
        var j=Journey;
        if(j==null)return offered;
        if(!ReferenceEquals(e,World.ActiveBoss))return JudgeMarchGuard(e,offered,source);
        if(WardActive)
        {
            var v=World.Hero.Pos-e.Pos;
            if(source is HitSource.Light or HitSource.Heavy or HitSource.Step &&
                v.LengthSquared()<=260*260 && v.LengthSquared()>4 && v.Normalized().Dot(_wardFacing)<.25f && j.Ticks-_wardLastCut>=11)
            {
                _wardLastCut=j.Ticks;WardCuts=Math.Min(3,WardCuts+1);
                if(WardCuts==3 && _wardOpportunities>=2) EndJourneyWard(e,true);
            }
            if(WardActive)return 0; // the releasing blow must still respect the NEXT floor
        }
        if(_wardPhase>=2)return offered;
        float floor=e.MaxHp*(_wardPhase==0?.70f:.32f);
        if(e.Hp-offered>floor)return offered;
        _wardPhase++;_wardStart=j.Ticks;_wardBeat=0;_wardOpportunities=0;WardCuts=0;_wardLastCut=j.Ticks-20;
        _wardFacing=(World.Hero.Pos-e.Pos).Normalized();if(_wardFacing==Vector2.Zero)_wardFacing=Vector2.Right;
        e.ChargeTimer=e.TelegraphTimer=0; e.Vel=Vector2.Zero; e.AttackCooldown=3f;
        _journeyDanger.RemoveAll(h=>!h.Ward);
        World.EmitAudio("boss");
        AddCallout(e.Pos+Vector2.Up*76,_wardPhase==1?"一重阵衣 · 侧斩可破":"二重阵衣 · 先避墨潮",new Color(.94f,.73f,.54f));
        return Math.Max(0,e.Hp-floor);
    }
    private void EndJourneyWard(EnemyState boss,bool cut)
    {
        _wardStart=0;_journeyDanger.RemoveAll(h=>h.Ward);
        boss.AttackCooldown=cut?2.4f:1.2f; boss.StaggerTimer=cut?1f:.42f;
        if(cut)WardInterrupts++;
        World.EmitAudio("heavy");
        AddCallout(boss.Pos+Vector2.Up*66,cut?"阵衣破 · 追斩":"阵衣散 · 反击",new Color(.86f,.86f,.69f));
    }
    private void TickJourneyStrikes()
    {
        var j=Journey!;
        if(WardActive && World.ActiveBoss is EnemyState boss)
        {
            boss.AttackCooldown=3f;boss.StaggerTimer=.08f;
            int age=j.Ticks-_wardStart;
            if((WardCuts>=3 && _wardOpportunities>=2) || age>=438)EndJourneyWard(boss,WardCuts>=3);
            else if(_wardBeat<WardSequence.Length && age>=WardSequence[_wardBeat])
            {
                int beat=_wardBeat++; WardPulses++;
                var axis=(World.Hero.Pos-boss.Pos).Normalized(); if(axis==Vector2.Zero)axis=_wardFacing;
                bool ring=(_wardPhase+beat)%3==0;
                var center=World.Hero.Pos;
                if(ring)center-=axis*112f;else if(beat==1)axis=axis.Orthogonal();
                AddJourneyStrike(ring,center,axis,beat==2?76:65,23+_wardPhase*2,true);
            }
        }
        if(!j.BossBegun && j.Ticks>=_ambientAt)
        {
            if(j.Phase!=JourneyPhase.Breath && j.Ticks>=_graceUntil && _load.Near<14)
            {
                int b=_ambientBeat++;float a=Mathf.DegToRad((b*137+(j.Seed&255))%360);
                // Crossbow galleries fire from visible fixed crests. The lane targets the
                // old footprint, never tracks the player while winding up.
                int tell=(j.Tier==0?83:68)+(World.Hero.Hp<World.Hero.MaxHp*.22f?20:0);
                AddJourneyStrike(false,World.Hero.Pos,Vector2.FromAngle(a),tell,12+3*j.Tier,false);
            }
            _ambientAt=j.Ticks+(j.Tier==0?22:j.Tier==1?19:15)*60+((_ambientBeat*13)%45);
        }
        for(int i=_journeyDanger.Count-1;i>=0;i--)
        {
            var h=_journeyDanger[i];
            if(j.Ticks>=h.Impact && h.ActiveThrough==0) {
                h.ActiveThrough=j.Ticks+12;
                // Count actual active windows, not casts requested or elapsed wall time.
                if(h.Ward) { _wardOpportunities++; WardOpportunities++; }
            }
            if(h.ActiveThrough>0 && j.Ticks>h.ActiveThrough){_journeyDanger.RemoveAt(i);continue;}
            if(j.Ticks<h.Impact || h.Spent)continue;
            if(WatchingCounter && h.Contains(World.Counter.DodgeRoot)) EarnCounter();
            if(!h.Contains(World.Hero.Pos))continue;
            h.Spent=true;
            float old=World.Hero.Hp;
            var push=h.Shape==JourneyStrikeShape.Ring?(World.Hero.Pos-h.Center).Normalized():h.Axis.Orthogonal();
            DamageHero(h.Damage,push*175);
            if(World.Hero.Hp<old)JourneyLaneHits++;
        }
    }
    private void AddJourneyStrike(bool ring,Vector2 center,Vector2 axis,int warning,int damage,bool ward)
    {
        var j=Journey!;
        _journeyDanger.Add(new JourneyStrike {Shape=ring?JourneyStrikeShape.Ring:JourneyStrikeShape.Lane,
            Center=center,Axis=axis,Length=ring?174:340,Width=ring?72:ward?37:27,
            Start=j.Ticks,Impact=j.Ticks+warning,Damage=damage,Ward=ward});
        World.EmitAudio(ward?"heavy":"dash");
    }
}
