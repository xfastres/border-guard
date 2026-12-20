using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    public const int V12TideWaves=15;
    private V12TidePlan _v12Plan;
    private readonly List<V12TideArrival> _v12March=new(32);
    private int _v12Group,_v12Next,_v12Born,_v12StartKills,_v12Retreated,_v12TotalTicks;
    private bool _v12Early,_v12Rallied,_v12StandardPromised;
    internal Vector2? V12TideBeacon {get;private set;}
    private EnemyState? _v12Objective;
    private int _v12PassGroup=-1;
    internal Vector2 V12TidePassAxis {get;private set;}
    internal bool V12TidePass=>_v12Plan.HasPass;
    private bool V12TidePassWaiting=>_v12PassGroup>=0 && _v12PassGroup==_v12Group;
    // The stone is a signal, not an emergence point. Project the prospective entrance
    // near the signal only while actionable or waiting for director capacity.
    internal (Vector2 Gate,Vector2 Axis)? V12TidePassGuide =>
        V12TidePass && !V12TideSafe && !World.GameOver && !World.Victory &&
        V12TideBeacon is Vector2 signal &&
        (V12TidePassWaiting || V12TideSiteOpen && World.Hero.Pos.DistanceSquaredTo(signal)<=100*100)
            ? V12TideGuidedEntrance(signal) : null;
    internal bool V12TideSiteOpen=>V12TideBeacon.HasValue && !_v12Rallied && !_v12StandardPromised && _v12Group<_v12Plan.Groups;
    private float _v12Armor;
    private string _v12HudPrefix="",_v12HudRest="",_v12HudText="";
    private (int Amount,bool Marked,string Hint)? _v12HudKey;
    internal bool V12TideActive=>V12TideWave>0;
    internal int V12TideWave=>_v12Plan.Wave;
    internal int V12TideRegion=>_v12Plan.Region;
    internal int V12TideBudget {get;private set;}
    internal int V12TidePending=>_v12March.Count;
    internal int V12TideWaveTicks {get;private set;}
    internal int V12TideWaveKills=>Math.Max(0,World.KillCount-_v12StartKills);
    internal int V12TideObjectiveId=>_v12Objective?.Id??0;
    internal bool V12TideSafe {get;private set;}
    internal bool V12TideCanChallenge=>V12TideSafe && V12TideWave>=4 && V12TideWave<V12TideWaves-1 && !World.GameOver && !World.Victory;
    internal IReadOnlyList<V12TideArrival> V12TideMarch=>_v12March;
    internal string V12TideStatus
    {
        get
        {
            if(!V12TideActive)return "";
            if(V12TideSafe && V12TideWave<V12TideWaves)return _v12HudRest;

            V12TideKind kind=_v12Plan.Kind;
            int amount=kind==V12TideKind.Hunt?V12TideWaveKills:
                kind==V12TideKind.General && _v12Armor>0?(int)MathF.Round(_v12Armor):-1;
            bool marked=kind==V12TideKind.Banner && _v12Objective!=null;
            string hint="";
            if(kind==V12TideKind.Hunt && _v12Group==_v12Plan.Groups &&
                _v12March.Count==0 && V12TideBudget-amount is >0 and <=4)
            {
                EnemyState? last=null;float best=float.MaxValue;
                foreach(var e in World.Enemies)if(!e.Dead)
                {
                    float dist=e.Pos.DistanceSquaredTo(World.Hero.Pos);
                    if(dist<best){best=dist;last=e;}
                }
                if(last!=null && best>280*280)hint=JourneyCompass(last.Pos-World.Hero.Pos);
            }
            if(V12TidePassWaiting)hint="WAIT";
            else if(V12TideSiteOpen && V12TideBeacon is Vector2 beacon)
            {
                var delta=beacon-World.Hero.Pos;
                hint=delta.LengthSquared()<=100*100?"F":JourneyCompass(delta);
            }

            // Values/compass are sampled every frame; never time-gate a changed prompt.
            // Only allocate the label if its actual observable state changes.
            var state=(amount,marked,hint);
            if(_v12HudKey is { } previous && previous==state)return _v12HudText;
            _v12HudKey=state;
            string aim=kind switch
            {
                V12TideKind.Banner=>marked?"斩旗 · 护卫可不杀":"找出墨旗统领",
                V12TideKind.General=>amount>=0?$"可击穿阵衣 {amount}":"击溃墨渊镇关将",
                _=>$"歼敌 {amount}/{V12TideBudget}"
            };
            string suffix=hint.Length==0?"": hint=="WAIT"?" · 引阵已发 · 待入口警示":
                V12TidePass && V12TideSiteOpen ? (hint=="F"?" · F 引阵 · 预看入口":" · 引阵碑 "+hint):
                kind==V12TideKind.Hunt?" · 残敌 "+hint:hint=="F"?" · F 鸣烽诱旗":" · 烽台 "+hint;
            return _v12HudText=_v12HudPrefix+aim+suffix;
        }
    }

    internal void V12TideBegin(int seed,int wave=1,int region=0)
    {
        if(wave<1 || wave>V12TideWaves)throw new ArgumentOutOfRangeException(nameof(wave));
        if(region<0 || region>V12TidePlan.MaxRegion)throw new ArgumentOutOfRangeException(nameof(region));
        // Legacy Reset()/BeginGrowthRun() stage a procedural ring; never count these
        // bootstrap actors as receipts or import the old clock- or kill-triggered boss.
        ClearJourney(); World.Enemies.Clear(); World.ActiveBoss=null;World.BossSpawned=false;
        V12TideDisarm(); Meter.Spawned=0;
        _v12TotalTicks=0;_v12Early=false;V12TideOpen(seed,wave,region);
    }

    private void V12TideOpen(int seed,int wave,int region)
    {
        _v12Plan=new(wave,seed,region); V12TideBudget=_v12Plan.Total;
        string realm=region>0?$"第{region}境 · ":"";
        _v12HudPrefix=$"{realm}第{wave}/{V12TideWaves}潮 · {_v12Plan.Name} · ";
        _v12HudRest=wave<V12TideWaves?$"{realm}第{wave}潮已破 · 下潮 {new V12TidePlan(wave+1,seed,region).Name}":"";
        _v12HudKey=null;
        // Combat rolls advance on hits as before, but restart at a deterministic wave
        // boundary. Drafts and the order plan never consume this stream.
        uint waveKey=unchecked((uint)seed*2654435761u ^ (uint)wave*2246822519u ^ (uint)region*0x85EBCA6Bu ^ 0xA4C3812Du);
        World.Rng=new Random(unchecked((int)(waveKey^(waveKey>>16))));
        _v12Group=_v12Born=_v12Retreated=V12TideWaveTicks=0;
        _v12StartKills=World.KillCount;_v12Next=1;_v12Armor=0;
        _v12Objective=null;_v12March.Clear();V12TideSafe=false;
        _v12Rallied=_v12StandardPromised=false;_v12PassGroup=-1;_v12Bow.Clear();
        V12TidePassAxis=Vector2.FromAngle(Mathf.DegToRad((int)((waveKey>>9)%360)));
        V12TideBeacon=_v12Plan.Kind==V12TideKind.Banner || V12TidePass?
            World.Hero.Pos+Vector2.FromAngle(Mathf.DegToRad((int)(waveKey%360)))*280f:null;
    }

    // Optional map signal: spend position and telegraph time to draw this wave's
    // ordinary formation (or existing standard) into a displayed arrival lane.
    // It cannot spawn an extra reward farm or change the kill budget.
    internal bool V12TideInteract()
    {
        if(!V12TideActive || V12TideSafe || World.Victory || World.GameOver || World.ManualOpen ||
            !V12TideSiteOpen || V12TideBeacon is not Vector2 at ||
            World.Hero.Pos.DistanceSquaredTo(at)>100*100)return false;
        _v12Rallied=true;_v12Next=V12TideWaveTicks+1;
        if(V12TidePass){
            _v12PassGroup=_v12Group;
            AddCallout(at,"引阵已发 · 看入口标记",new Color(.62f,.83f,.75f),1.2f);
            World.EmitAudio("chime");return true;
        }
        AddCallout(at,"烽起 · 墨旗向此集结",new Color(.94f,.68f,.38f),1.2f);World.EmitAudio("chime");return true;
    }

    internal bool V12TideAdvance(bool earlyBoss=false)
    {
        if(!V12TideSafe || World.GameOver || World.Victory || V12TideWave>=V12TideWaves || (earlyBoss && !V12TideCanChallenge))return false;
        _v12Early=earlyBoss;
        V12TideOpen(_v12Plan.Seed,earlyBoss?V12TideWaves:V12TideWave+1,V12TideRegion);
        return true;
    }

    internal V12TideSnapshot V12TideCapture()
    {
        if(!V12TideSafe || World.GameOver || World.Victory)throw new InvalidOperationException("Tides save at a completed nonterminal wave only.");
        return new(_v12Plan.Seed,V12TideWave,_v12Born,V12TideWaveKills,_v12Retreated,_v12TotalTicks,V12TideWaveTicks,_v12Early,Meter.Spawned,World.KillCount,World.NextEnemyId,V12TideRegion);
    }

    internal void V12TideRestore(V12TideSnapshot state)
    {
        if(state is null || state.ClearedWave<1 || state.ClearedWave>=V12TideWaves || state.Kills<1 ||
            state.Retreated<0 || state.Born!=(long)state.Kills+state.Retreated ||
            state.TotalBorn<state.Born || state.TotalKills<state.Kills || state.TotalKills>state.TotalBorn ||
            state.NextEnemyId<1 || state.CombatTicks<state.WaveTicks || state.WaveTicks<1 || state.Early || state.Region<0 || state.Region>V12TidePlan.MaxRegion)
            throw new ArgumentException("Invalid completed tide",nameof(state));
        var recorded=new V12TidePlan(state.ClearedWave,state.Seed,state.Region);
        if(state.Born>recorded.Total || (recorded.Kind==V12TideKind.Hunt &&
            (state.Born!=recorded.Total || state.Kills!=state.Born || state.Retreated!=0)))
            throw new ArgumentException("Incomplete ordinary tide receipt",nameof(state));
        V12TideBegin(state.Seed,state.ClearedWave,state.Region);_v12TotalTicks=state.CombatTicks;
        Meter.Spawned=state.TotalBorn;World.KillCount=state.TotalKills;World.NextEnemyId=state.NextEnemyId;
        V12TideWaveTicks=state.WaveTicks;_v12Born=state.Born;_v12Retreated=state.Retreated;
        _v12StartKills=World.KillCount-state.Kills; _v12Group=_v12Plan.Groups;
        _v12Early=state.Early;V12TideSafe=true;
    }

    internal void V12TideBeforeStep()
    {
        if(!V12TideActive || V12TideSafe || World.Victory || World.GameOver)return;
        V12TideWaveTicks++;_v12TotalTicks++;
        for(int i=0;i<_v12March.Count;)
        {
            var m=_v12March[i];
            if(m.Due>V12TideWaveTicks){i++;continue;}
            _v12March.RemoveAt(i);V12TideLand(m);
        }
        int alive=0;foreach(var e in World.Enemies)if(!e.Dead)alive++;
        // Maximum one outstanding entrance group. Reserve its entire headcount, so load
        // can delay but never trim an already promised formation.
        if(_v12Group<_v12Plan.Groups && _v12March.Count==0)
        {
            var next=_v12Plan.Order(_v12Group);
            next=next with { Standard=_v12Plan.Kind==V12TideKind.Banner && !_v12StandardPromised && (next.Standard || _v12Rallied) };
            if(alive+next.Amount<=_v12Plan.Capacity)
            {
                if(alive==0) _v12Next=Math.Min(_v12Next,V12TideWaveTicks+(_v12Plan.Pressing?0:24));
                else if(alive is 1 or 2 && _v12Next>V12TideWaveTicks &&
                    _v12Plan.CanRelay(next.Group) && V12TideTailVisible())
                    _v12Next=V12TideWaveTicks;
                if(V12TideWaveTicks>=_v12Next)
                { if(next.Standard)_v12StandardPromised=true; V12TideTell(next);_v12Group++;_v12Next=V12TideWaveTicks+_v12Plan.GapTicks(_v12Group); }
            }
        }
        // Once a formation is spent, ranged remnants must close instead of orbiting a
        // clear condition. Re-entry retains health, status, id and original kill value.
        if(_v12Group==_v12Plan.Groups && alive<=5)
            foreach(var e in World.Enemies)if(!e.Dead)e.StandOff=false;
        V12TideBowStep(_v12Plan.Kind==V12TideKind.Hunt && _v12Group==_v12Plan.Groups && _v12March.Count==0 && alive<=5);
        if((V12TideWaveTicks%15)==0)RejoinAbandoned();
        if(World.ActiveBoss is {} boss && !boss.Dead && V12TideWaveTicks%30==0)
        {
            float view=(VisibleHalf.X>1 && VisibleHalf.Y>1?VisibleHalf:new Vector2(640,360)).Length();
            if(boss.Pos.DistanceSquaredTo(World.Hero.Pos)>MathF.Pow(Math.Max(1900,view+840),2))
            {
                // Only offscreen -> offscreen. Never teleport a danger volume on top of a player.
                var dir=World.Hero.Vel.LengthSquared()>1?World.Hero.Vel.Normalized():Vector2.Right;
                boss.Pos=World.Hero.Pos+dir*(view+165); boss.ChargeTimer=boss.TelegraphTimer=0;
                boss.AttackCooldown=1.2f;boss.Vel=boss.KnockbackVel=Vector2.Zero;
            }
        }
    }

    private bool V12TideTailVisible()
    {
        // Called only after every entrant in the previous group has landed.
        // Favor the active screen, not an offscreen straggler that still counts for victory.
        var half=VisibleHalf.X>2 && VisibleHalf.Y>2?VisibleHalf:new Vector2(640,360);
        const float margin=22f;
        var center=World.CameraPos;
        foreach(var enemy in World.Enemies)
        {
            if(enemy.Dead)continue;
            var offset=enemy.Pos-center;
            if(Math.Abs(offset.X)>half.X-margin || Math.Abs(offset.Y)>half.Y-margin)return false;
        }
        return true;
    }

    private (Vector2 Gate,Vector2 Axis) V12TideGuidedEntrance(Vector2 signal)
    {
        var hero=World.Hero.Pos;
        var half=VisibleHalf.X>2 && VisibleHalf.Y>2?VisibleHalf:new Vector2(640,360);
        var camera=World.CameraPos;
        var toward=signal+V12TidePassAxis*245f-hero;
        var axis=toward.LengthSquared()>1?toward.Normalized():V12TidePassAxis;
        float edge=Math.Min(half.X/Math.Max(.01f,Math.Abs(axis.X)),half.Y/Math.Max(.01f,Math.Abs(axis.Y)));
        var inset=new Vector2(Math.Max(1,half.X-26),Math.Max(1,half.Y-26));
        var gate=(hero+axis*Math.Min(edge*.87f,550f)).Clamp(camera-inset,camera+inset);
        // Near an extreme camera edge, do not squeeze the lead line to the player's
        // feet. Pick the visible inward lane from the closest tactical sector.
        const float clear=146;
        if(gate.DistanceSquaredTo(hero)<clear*clear)
        {
            var inward=(camera-hero).Normalized();
            if(inward.IsZeroApprox())inward=half.X>=half.Y?Vector2.Right:Vector2.Down;
            gate=(hero+inward*clear).Clamp(camera-inset,camera+inset);
        }
        var approach=(gate-hero).Normalized();
        return (gate,approach.IsZeroApprox()?axis:approach);
    }

    private void V12TideTell(V12TideOrder order)
    {
        var half=VisibleHalf.X>2 && VisibleHalf.Y>2?VisibleHalf:new Vector2(640,360);
        var hero=World.Hero.Pos;var axis=Vector2.FromAngle(Mathf.DegToRad(order.Bearing));
        var baselineShape=V12TideRegion==0?order.Shape:new V12TidePlan(V12TideWave,_v12Plan.Seed).Order(order.Group).Shape;
        // Calling the general early commits to a two-front retinue; the icon, paid population,
        // health and death condition do not change. A prepared sword build can kill through either flank.
        if(order.General && _v12Early)order=order with{Shape=V12Formation.Pincers};
        (Vector2 Gate,Vector2 Axis)? guided=null;
        if(V12TidePass && order.Group==_v12PassGroup && V12TideBeacon is Vector2 signal)
        {
            // Freeze the exact same projection shown by the signal. If a prior
            // group delayed the reveal, the final cue starts only now for 45+ ticks.
            guided=V12TideGuidedEntrance(signal);
            axis=guided.Value.Axis;
            order=order with{Shape=V12Formation.Spearhead};
        }
        bool first=V12TideWave==1 && order.Group==0;
        int warn=order.General?90:first?60:45;
        int region=V12TideRegion;
        // High-realm formations close earlier and approach from new directions. Keep the
        // ordinary composition after the opening front: heavy-unit orb value is much
        // higher and turning every later squad into brutes would undo growth cadence.
        Vector2? leaderGate=null;
        for(int i=0;i<order.Amount;i++)
        {
            bool column=order.Shape is V12Formation.Wedge or V12Formation.Spearhead;
            int lanes=column?1:order.Shape==V12Formation.Crosswind?3:2;
            int lane=i%lanes;
            float angle=order.Shape switch {V12Formation.Pincers=>lane==0?-1.12f:1.12f,
                V12Formation.Crosswind=>lane==0?0f:lane==1?-1.92f:1.64f,
                V12Formation.Crescent=>lane==0?-.39f:.39f,_=>0f};
            var dir=axis.Rotated(angle);
            float edge=Math.Min(half.X/Math.Max(.01f,Math.Abs(dir.X)),half.Y/Math.Max(.01f,Math.Abs(dir.Y)));
            // A small viewport has no room for the usual minimum distance: cap the
            // gate by the actual visible ray even if the outer ranks march offscreen.
            var gate=guided?.Gate??hero+dir*Math.Min(edge*.87f,550f);
            if(order.Standard && _v12Rallied && V12TideBeacon is Vector2 beacon)gate=beacon+dir*42f;
            int rank=i/lanes;
            float lateral=((rank+1)/2)*((rank%2)==0?-1:1)*27f;
            var body=order.Shape==V12Formation.Spearhead?
                gate+dir*(rank/3*38f)+dir.Orthogonal()*((rank%3-1)*34f):
                gate+dir*(Math.Abs(lateral)*.48f+Math.Max(0,rank-7)*9f)+dir.Orthogonal()*lateral;
            bool general=order.General && i==order.Amount/2;
            bool captain=order.Standard && i==order.Amount/2;
            if(general || captain)leaderGate=gate;
            bool pursuit=region>0 && V12TideWave==1 && (i+order.Group*2)%(7-region)==0;
            bool screen=region>=2 && V12TideWave<=2 && order.Group==1 && i==2;
            int stagger=order.Shape switch {V12Formation.Crosswind=>lane*36+rank*3,V12Formation.Spearhead=>rank/3*14, V12Formation.Pincers=>lane*18+rank*3,_=>i*3};
            var kind=general?EnemyKind.Boss:
                captain || screen || (V12TideWave>=3 && order.Group%5==3 && i==1) || (baselineShape==V12Formation.Spearhead && i==1 && order.Group%2==0)?EnemyKind.Brute:
                (pursuit || (V12TideWave>=2 && (i+order.Group)%5==0))?EnemyKind.Charger:EnemyKind.Wisp;
            bool bow=kind==EnemyKind.Wisp && (order.General ? i==3 :
                !order.Standard && V12TideWave>=7 && order.Group%9==3 && i==3);
            _v12March.Add(new(V12TideWaveTicks+warn+(order.General?0:stagger),V12TideWaveTicks,gate,body,kind,captain,general,bow,bow&&order.General,guided.HasValue));
        }
        if(leaderGate is Vector2 objectiveGate)
        {AddCallout(objectiveGate,order.General?"阵鼓三声 · 将至":"墨旗立 · 统领将至",new Color(.92f,.68f,.39f),1.1f);World.EmitAudio("boss");}
        else if(first)World.EmitAudio("chime");
    }

    private void V12TideLand(V12TideArrival m)
    {
        int region=V12TideRegion;
        if(m.General)
        {
            SpawnBoss(m.Body);
            _v12Objective=World.ActiveBoss;
            _v12Armor=180f+24f*region; // finite pool; overflow still reaches HP in this hit
            if(_v12Objective is { } general)
            {
                // Retain the actual radius test, RNG choice and full windup in shared AI.
                // This is spawn recovery only; even a first-frame kill remains legitimate.
                general.AttackCooldown=.55f/(1f+.08f*region);
                if(region>0)
                {
                    general.Hp=general.MaxHp*=1f+.14f*region;
                    general.Speed*=1f+.06f*region;
                }
            }
        }
        else
        {
            var e=CreateEnemy(m.Kind,m.Body); float scale=1f+(V12TideWave-1)*.023f;
            if(m.Standard){scale*=1.65f;e.Radius*=1.13f;_v12Objective=e;}
            if(region>0){scale*=1f+.10f*region;e.Speed*=1f+.06f*region;e.AttackCooldown/=1f+.08f*region;}
            e.Hp=e.MaxHp*=scale; World.Enemies.Add(e);Meter.Spawned++;
            if(m.Archer && _v12Bow.Count<2)_v12Bow.Add(new(e,m.Escort){Next=V12TideWaveTicks+24});
        }
        _v12Born++;
    }

    internal float V12TideJudge(EnemyState e,float offered)
    {
        if(!V12TideActive || !ReferenceEquals(e,World.ActiveBoss) || e.Dead || _v12Armor<=0 || offered<=0)return offered;
        // Guarded hits still transmit 65%; deplete the finite shell before the remainder
        // crosses. Neither low damage nor a single lethal blow waits for a counterscript.
        float absorbed=Math.Min(_v12Armor,offered*.35f);_v12Armor-=absorbed;
        if(_v12Armor<=.001f){_v12Armor=0;AddCallout(e.Pos+Vector2.Up*58,"阵衣贯破",new Color(.94f,.80f,.58f));}
        return offered-absorbed;
    }

    internal bool V12TideAfterStep()
    {
        if(!V12TideActive || World.GameOver)return false;
        if(V12TideSafe)return true;
        bool clear=_v12Plan.Kind switch {
            V12TideKind.Hunt=>_v12Group==_v12Plan.Groups && _v12March.Count==0 &&
                _v12Born==V12TideBudget && V12TideWaveKills>=V12TideBudget && CountJourneyAlive()==0,
            _=>_v12Objective is {Dead:true}
        };
        if(!clear)return false;
        V12TideSafe=true;
        if(_v12Rallied && _v12Objective is {Dead:true} leader)
        {
            SpawnJourneyReward(leader.Pos,42f);
            AddCallout(leader.Pos+Vector2.Up*45,"破旗酬灵 · 四十二魄",new Color(.77f,.84f,.66f));
        }
        V12TideBeacon=null;
        _v12Retreated=CountJourneyAlive(); // record objective escapes, never credit them as kills
        if(_v12Retreated>0 || _v12March.Count>0)AddCallout(World.Hero.Pos+Vector2.Up*70,"阵旗已折 · 余部退潮",new Color(.70f,.83f,.82f));
        World.Enemies.Clear();_v12March.Clear();V12TideDisarm();
        return true;
    }

    private void V12TideDisarm()
    {
        _v12Bow.Clear();World.EnemyShots.Clear();_delayedActions.Clear();_scheduled.Clear();
        _journeyDanger.Clear();_march.Clear();_guards.Clear();
        World.Waves.Clear();World.FlyingSwords.Clear();World.ThunderMines.Clear();World.FireRings.Clear();
        World.ShadowEchoes.Clear();World.UltDrops.Clear();World.Form=null;World.Hero.UltActiveTimer=0;
        World.LightBufferTimer=World.HeavyBufferTimer=World.FlyingBufferTimer=World.DashBufferTimer=World.UltBufferTimer=0;
    }
}
