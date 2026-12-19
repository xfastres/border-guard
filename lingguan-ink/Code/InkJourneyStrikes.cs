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
    // Once impact is paid its lifetime can exceed the scheduled tick after hitstop.
    internal bool Outstanding(int now) => !Spent && (ActiveThrough == 0 || now <= ActiveThrough);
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
    private int _wardOpportunities, _wardBeat, _wardOpensAt, _wardClosesAt, _wardNext;
    private bool _answeredBeat, _perfectReply;
    private JourneyStrike? _committed;
    public int WardInterrupts { get; private set; }
    public int WardCuts { get; private set; }
    public int WardPunishes { get; private set; }
    public int WardCounterPunishes { get; private set; }
    public bool WardActive => _wardStart>0;
    // Opens AFTER the real active hazard, never just because its nominal wall tick elapsed.
    private bool WardRecovering => WardActive && _committed==null && _wardOpensAt>0 &&
        Journey is {} j && j.Ticks>=_wardOpensAt && j.Ticks<=_wardClosesAt;
    public bool WardExposed => WardRecovering && !_answeredBeat;
    public Vector2 WardFacing => _wardFacing;
    public string WardTell => WardExposed ? "金隙 · 错身还剑" : WardRecovering ? "金隙已用 · 防下一式" : _wardPattern switch {
        0=>"穿门 · 离开枪路",1=>"回刃 · 越过刃线",_=>"落印 · 踏入内圈"};
    private int _ambientAt,_ambientBeat,_wardStart,_wardPhase,_wardPattern;
    private Vector2 _wardFacing;
    private void ResetJourneyStrikes()
    {
        _journeyDanger.Clear();JourneyLaneHits=WardPulses=WardOpportunities=_wardOpportunities=WardInterrupts=WardCuts=WardPunishes=WardCounterPunishes=0;
        _ambientAt=20*InkJourney.Hz;_ambientBeat=_wardStart=_wardPhase=_wardBeat=_wardNext=_wardOpensAt=_wardClosesAt=0;
        _answeredBeat=_perfectReply=false;_committed=null;
    }
    // Three distinct commitments. A real Z through a stroke, or a close flank hit during
    // its recovery, damages the seal. Auto and manual use the same hit type and landing.
    // Repeated hits on the same opening cannot be banked. Ranged builds can outlast it.
    private float JudgeJourneyBlow(EnemyState e,float offered,HitSource source)
    {
        var j=Journey;
        if(j==null)return offered;
        if(!ReferenceEquals(e,World.ActiveBoss))return JudgeMarchGuard(e,offered,source);
        if(WardActive)
        {
            if(!_answeredBeat && source==HitSource.Counter &&
                (_committed?.ImpactVisible==true || WardExposed))
            {
                if(_committed!=null) _perfectReply=true; // pay only after the live volume has finished
                else AnswerWard(e,2,true);
            }
            else if(WardExposed && !_answeredBeat && source is HitSource.Light or HitSource.Heavy or HitSource.Step)
            {
                var v=World.Hero.Pos-e.Pos;
                if(v.LengthSquared()<=245f*245f && v.LengthSquared()>4 && v.Normalized().Dot(_wardFacing)<.25f)
                    AnswerWard(e,source==HitSource.Heavy?2:1,false);
            }
            if(WardActive)return 0;
        }
        if(_wardPhase>=2)return offered;
        float floor=e.MaxHp*(_wardPhase==0?.70f:.32f);
        if(e.Hp-offered>floor)return offered;
        _wardPhase++;_wardStart=j.Ticks;_wardBeat=0;_wardOpportunities=0;WardCuts=0;
        _wardNext=j.Ticks+10;_wardOpensAt=_wardClosesAt=0;_answeredBeat=_perfectReply=false;_committed=null;
        _wardPattern=_wardPhase-1;
        _wardFacing=(World.Hero.Pos-e.Pos).Normalized();if(_wardFacing==Vector2.Zero)_wardFacing=Vector2.Right;
        e.ChargeTimer=e.TelegraphTimer=0; e.Vel=e.KnockbackVel=Vector2.Zero; e.AttackCooldown=3f;
        _journeyDanger.RemoveAll(h=>!h.Ward);
        World.EmitAudio("boss");
        AddCallout(e.Pos+Vector2.Up*76,_wardPhase==1?"一重阵衣 · 避锋还剑":"二重阵衣 · 回刃落印",new Color(.94f,.73f,.54f));
        return Math.Max(0,e.Hp-floor);
    }
    private void AnswerWard(EnemyState boss,int weight,bool counter)
    {
        _answeredBeat=true;WardPunishes++;if(counter)WardCounterPunishes++;
        WardCuts=Math.Min(3,WardCuts+weight);
        if(WardCuts>=3 && _wardOpportunities>=2) {EndJourneyWard(boss,true);return;}
        World.EmitAudio("hit_heavy");
        AddCallout(boss.Pos+Vector2.Up*58,$"裂纹 {WardCuts}/3",new Color(.98f,.84f,.55f));
    }
    private void EndJourneyWard(EnemyState boss,bool cut)
    {
        _wardStart=_wardNext=_wardOpensAt=_wardClosesAt=0;_committed=null;
        boss.SealLoad=boss.SealRelease=0;boss.SealAim=Vector2.Zero;
        boss.AttackCooldown=cut?2.4f:1.2f; boss.StaggerTimer=cut?1f:.42f;
        if(cut)WardInterrupts++;
        World.EmitAudio("heavy");
        AddCallout(boss.Pos+Vector2.Up*66,cut?"阵衣破 · 追斩":"三式尽 · 反击",new Color(.86f,.86f,.69f));
    }
    private void StartWardBeat(EnemyState boss)
    {
        var j=Journey!;var target=World.Hero.Pos;
        var axis=(target-boss.Pos).Normalized();if(axis==Vector2.Zero)axis=_wardFacing;
        _wardFacing=axis;boss.SealAim=axis;
        _wardPattern=(_wardBeat+_wardPhase-1)%3;_wardBeat++;
        _wardNext=_wardOpensAt=_wardClosesAt=0;_answeredBeat=_perfectReply=false;
        bool ring=_wardPattern==2;
        // First stroke starts at the weapon. The crosscut and inner-ring stroke lock the
        // player's current footprint, leaving their indicated escape route open.
        float reach=Math.Clamp(boss.Pos.DistanceTo(target)+108f,230f,670f);
        Vector2 center=_wardPattern switch {
            0=>boss.Pos+axis*(reach*.5f),1=>target,_=>target-axis*108f};
        var blade=_wardPattern==1?axis.Orthogonal():axis;
        int tell=_wardPattern switch {0=>78,1=>63,_=>82};
        _committed=AddJourneyStrike(ring,center,blade,tell,23+_wardPhase*2,true);
        if(_wardPattern==0)_committed.Length=reach*.5f;
        else if(_wardPattern==1){_committed.Length=196;_committed.Width=44;}
        WardPulses++;
    }
    private void TickJourneyStrikes()
    {
        var j=Journey!;
        if(WardActive && World.ActiveBoss is EnemyState boss)
        {
            // Bypass the legacy random attack while the authored exchange owns the boss.
            boss.AttackCooldown=3f;boss.StaggerTimer=.08f;
            boss.SealAim=_wardFacing;
            if(_committed is {} swing) {
                if(!swing.ImpactVisible) {
                    boss.SealLoad=swing.WarningProgress(j.Ticks);boss.SealRelease=0;
                } else {
                    boss.SealLoad=0;
                    boss.SealRelease=Math.Clamp((swing.ActiveThrough-j.Ticks+1)/13f,0,1);
                }
            } else if(_wardOpensAt>0 && j.Ticks>_wardClosesAt) {
                _wardOpensAt=_wardClosesAt=0;
                if(_wardBeat>=3)EndJourneyWard(boss,false);
                else StartWardBeat(boss);
            } else if(_wardNext>0 && j.Ticks>=_wardNext) StartWardBeat(boss);
        }
        if(!j.BossBegun && j.Ticks>=_ambientAt)
        {
            // Fire at the old position, never the input state. Leave the ebb clear for
            // harvesting and skip entire volleys when a mob has already closed the exit.
            bool crest = j.Phase == JourneyPhase.Crest;
            bool firing = crest || j.Phase == JourneyPhase.Build;
            bool open = j.Ticks >= _graceUntil && _load.Near < 14;
            if (firing && open)
            {
                int b=_ambientBeat++;float a=Mathf.DegToRad((b*137+(j.Seed&255))%360);
                // Crossbow galleries fire from visible fixed crests. The lane targets the
                // old footprint, never tracks the player while winding up.
                int tell=(j.Tier==0?83:68)+(World.Hero.Hp<World.Hero.MaxHp*.22f?20:0);
                var lane = AddJourneyStrike(false,World.Hero.Pos,Vector2.FromAngle(a),tell,
                    (j.Seconds < 30 ? 12 : crest ? 23 : 18) + 2*j.Tier,false);
                if (j.Seconds >= 30) lane.Width = crest ? 51 : 39;
            }
            // Recheck only after a pause. No queued shots carry into the next wave.
            int gap = !firing || !open ? 2 : j.Seconds < 30 ? 12 : crest ? 5 : 8;
            _ambientAt = j.Ticks + gap * InkJourney.Hz;
        }
        for(int i=_journeyDanger.Count-1;i>=0;i--)
        {
            var h=_journeyDanger[i];
            if(j.Ticks>=h.Impact && h.ActiveThrough==0) {
                h.ActiveThrough=j.Ticks+12;
                // Count actual active windows, not casts requested or elapsed wall time.
                if(h.Ward) {
                    _wardOpportunities++; WardOpportunities++;
                    if(World.ActiveBoss is {} b){b.SealLoad=0;b.SealRelease=1f;b.Squash=1.27f;}
                    World.EmitAudio("heavy");
                }
            }
            if(h.ActiveThrough>0 && j.Ticks>h.ActiveThrough){
                _journeyDanger.RemoveAt(i);
                if(h.Ward && ReferenceEquals(h,_committed) && World.ActiveBoss is {} b) {
                    _committed=null; _wardOpensAt=j.Ticks;_wardClosesAt=j.Ticks+(_wardPattern==2?86:69);
                    b.SealLoad=b.SealRelease=0;
                    World.EmitAudio("chime");
                    if(_perfectReply)AnswerWard(b,2,true);
                }
                continue;
            }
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
    private JourneyStrike AddJourneyStrike(bool ring,Vector2 center,Vector2 axis,int warning,int damage,bool ward)
    {
        var j=Journey!;
        var hazard=new JourneyStrike {Shape=ring?JourneyStrikeShape.Ring:JourneyStrikeShape.Lane,
            Center=center,Axis=axis,Length=ring?174:340,Width=ring?72:ward?37:27,
            Start=j.Ticks,Impact=j.Ticks+warning,Damage=damage,Ward=ward};
        _journeyDanger.Add(hazard);
        World.EmitAudio(ward?"boss":"dash");
        return hazard;
    }
}
