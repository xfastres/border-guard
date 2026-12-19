using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public readonly record struct JourneyWindow(int Second, JourneyPhase Phase, int Entered, int Killed, int OtherRemoved, int Alive, int Near, int BlockedExits, float Received);
public sealed partial class CombatSimulation
{
    public InkJourney? Journey { get; private set; }
    private readonly List<JourneyWindow> _journeyWindows = new();
    public IReadOnlyList<JourneyWindow> JourneyWindows => _journeyWindows;
    private JourneyDecision _arrival;
    private int _arrivalAt, _observeAt, _graceUntil, _lastWindow, _lastSpawned, _lastKills, _lastAlive, _siteAfter, _beaconEnemy;
    private bool _beaconQueued, _bossArrival;
    private JourneyLoad _load;
    private Vector2 _lane2,_lane3;
    private int _lanes=1;
    public int JourneyLaneCount => _lanes;
    public Vector2 JourneyLane(int key) => key==1?_lane2:key==2?_lane3:ArrivalPosition;
    private float _lastTaken, _windowTaken;
    public Vector2 ArrivalPosition { get; private set; }
    public Vector2? JourneyGate { get; private set; }
    public bool HasJourneyArrival => Journey!=null && _arrivalAt>0;
    public bool IsJourneyBossArrival => _bossArrival;
    public int JourneyStageKills => World.KillCount;
    public float ArrivalProgress => Journey==null || _arrivalAt==0 ? 0 :
        Math.Clamp(1f-(_arrivalAt-Journey.Ticks)/(float)(_bossArrival?120:_beaconQueued?66:48),0f,1f);

    public void ResetJourney(int seed)
    {
        if (Lab) return;
        ClearJourney();
        Journey = new(seed);
        _lastAlive=_lastSpawned=Meter.Spawned;
        _lastKills=World.KillCount;
    }
    public void ClearJourney()
    {
        ResetJourneyStrikes(); _march.Clear(); _guards.Clear(); _lanes=1;
        Journey=null; JourneyGate=null; _arrival=default; _load=default; ArrivalPosition=Vector2.Zero;
        _journeyWindows.Clear(); _arrivalAt=_observeAt=_graceUntil=_lastWindow=_lastSpawned=_lastKills=
            _lastAlive=_siteAfter=_beaconEnemy=0;
        _memoryReceiptThrough=0; _memoryReceipt="";
        _beaconQueued=_bossArrival=false; _lastTaken=_windowTaken=0;
    }
    public void AdvanceJourneyClock() => Journey?.AdvanceClock();
    internal void AdvanceJourneyWorld()
    {
        var j=Journey;
        if (j==null || Lab || World.GameOver || World.Victory) return;
        TickJourneyStrikes();
        if(World.GameOver || World.Victory)return;
        RejoinAbandoned();
        if(j.Ticks>=_observeAt)
        {
            _observeAt=j.Ticks+15;
            _load=MeasureJourneyThreat();
            if(j.EarlyEligible(World.KillCount) && JourneyGate==null)
            {
                var axis=World.Hero.AimDir.Normalized();
                if(axis==Vector2.Zero)axis=Vector2.Right;
                JourneyGate=World.Hero.Pos+axis.Rotated(.55f)*500f;
                AddCallout(JourneyGate.Value,"叩关碑已醒 · 可提前挑战",new Color(.95f,.65f,.42f));
                World.EmitAudio("chime");
            }
            if(j.Seconds-_lastWindow>=10)
            {
                int born=Meter.Spawned-_lastSpawned, killed=World.KillCount-_lastKills;
                int other=_lastAlive+born-killed-_load.Alive;
                if(_journeyWindows.Count>=256)_journeyWindows.RemoveAt(0);
                _journeyWindows.Add(new(j.Seconds,j.Phase,born,killed,other,_load.Alive,_load.Near,_load.OccupiedExits,Meter.Taken-_windowTaken));
                _lastWindow=j.Seconds;_lastAlive=_load.Alive;_lastKills=World.KillCount;_lastSpawned=Meter.Spawned;_windowTaken=Meter.Taken;
            }
        }
        TickJourneyMarch();
        var load=_load with { Alive=CountJourneyAlive()+_march.Count+(_arrivalAt!=0?_arrival.Count:0), Kills=World.KillCount };
        var d=j.Decide(load);
        if(d.Next is JourneyDecisionKind.ForcedBoss or JourneyDecisionKind.EarlyBoss)
        {
            _beaconQueued=false; _bossArrival=true; _lanes=1; _journeyDanger.Clear(); _arrival=d;
            ArrivalPosition=(d.Next==JourneyDecisionKind.EarlyBoss && JourneyGate.HasValue) ? JourneyGate.Value :
                World.Hero.Pos+FacingJourney()*Math.Max(340f,Math.Min(VisibleHalf.X,VisibleHalf.Y));
            JourneyGate=null; _arrivalAt=j.Ticks+120;
            AddCallout(ArrivalPosition,"关印将裂",new Color(.96f,.39f,.28f)); World.EmitAudio("chime");
            return;
        }
        if(_arrivalAt>0 && j.Ticks>=_arrivalAt)
        {
            if(_bossArrival)
            {
                if(!World.BossSpawned) SpawnBoss(ArrivalPosition);
            }
            else if(!World.GameOver)
                LandJourneyPack(_arrival);
            _arrivalAt=0; _arrival=default; _beaconQueued=_bossArrival=false;
        }
        if(d.Next==JourneyDecisionKind.Pack && _arrivalAt==0)
        {
            var dir=Vector2.FromAngle(Mathf.DegToRad(d.Bearing)); var h=World.Hero;
            var view=VisibleHalf.X>1 && VisibleHalf.Y>1 ? VisibleHalf:new Vector2(640,360);
            // Split the SAME pre-budgeted formation among distant ink seams. One well-aimed
            // lotus clears a lane without deleting its peers off-screen. Actual warnings
            // lock in three places before bodies arrive; new pressure does not chase kills.
            Vector2 Lane(Vector2 v,int i) {
                float edge=Math.Min(view.X/Math.Max(.001f,Math.Abs(v.X)),view.Y/Math.Max(.001f,Math.Abs(v.Y)));
                float depth = i==0?.65f:i==1?.82f:.97f;
                return h.Pos+v*Math.Clamp(depth*edge,185f+i*18,465f+i*32);
            }
            _arrival=d;_lanes=d.Count>=6?3:d.Count>=2?2:1;
            ArrivalPosition=Lane(dir,0);_lane2=Lane(dir.Rotated(2.08f),1);_lane3=Lane(dir.Rotated(-2.08f),2);
            _arrivalAt=j.Ticks+48;
        }
    }
    private JourneyLoad MeasureJourneyThreat()
    {
        var j=Journey!;
        int near=0, alive=0, mask=0;
        foreach(var e in World.Enemies)
        {
            if(e.Dead)continue;alive++;
            var v=e.Pos-World.Hero.Pos;
            if(v.LengthSquared()>210f*210f)continue;
            near++;
            if(v.LengthSquared()<=165f*165f)mask|=1<<(int)MathF.Floor((v.Angle()+Mathf.Pi)*8/Mathf.Tau+.5f)%8;
        }
        if(Meter.Taken>_lastTaken) _graceUntil=j.Ticks+4*60;
        _lastTaken=Meter.Taken;
        return new(alive,near,System.Numerics.BitOperations.PopCount((uint)mask), j.Ticks<_graceUntil || World.Hero.Hp<World.Hero.MaxHp*.22f,World.KillCount);
    }
    private int CountJourneyAlive()
    {
        // UpdateEnemies prunes dead bodies on its own tick; they must not consume budget.
        // This small array is bounded by the director (max 102); lab benchmarks never call it.
        int alive=0;
        foreach(var e in World.Enemies)if(!e.Dead)alive++;
        return alive;
    }
    private Vector2 FacingJourney() => World.Hero.AimDir.LengthSquared()>.001f? World.Hero.AimDir.Normalized():Vector2.Right;
    private void LandJourneyPack(JourneyDecision d)
    {
        var j=Journey!;
        // These bodies were budgeted at the warning, including pending columns. A
        // falling phase cap forbids new calls; it does not retract a promised arrival.
        int count=Math.Min(d.Count,Math.Max(0,102-CountJourneyAlive()-_march.Count));
        if(count==0)return;
        bool elite=d.Elite && (_beaconQueued || CountBrutes()<j.EliteCap);
        Vector2 axis=Vector2.FromAngle(Mathf.DegToRad(d.Bearing)), left=axis.Orthogonal();
        for(int i=0;i<count;i++)
        {
            EnemyKind kind=elite && i==0?EnemyKind.Brute : i-(elite?1:0)<d.Chargers?EnemyKind.Charger:EnemyKind.Wisp;
            // A loose wedge leaves distinct silhouettes. Phase/reward RNG cannot move the pack.
            int lane=i%_lanes, rank=i/_lanes, row=rank/3, column=(rank%3)-1;
            var pos=JourneyLane(lane)+axis*(row*32)+left*(column*36+(row%2)*13);
            int spread=_beaconQueued?0:j.Phase==JourneyPhase.Boss?28:j.Phase==JourneyPhase.Crest?64:j.Phase==JourneyPhase.Ebb?90:78;
            int due=j.Ticks+(count<=1?0:i*spread/(count-1));
            bool guard=!_beaconQueued && !j.BossBegun && j.Seconds>=12 && i<_lanes &&
                (d.Beat%2==0 || j.Phase==JourneyPhase.Crest);
            // Guard bears a frontal ink screen only on the march, not a larger health pool.
            // A screen blocks early ranged damage. Keep the director's charger budget:
            // converting all three screened front ranks used to triple charge lanes.
            _march.Add(new JourneyArrival(due,pos,JourneyLane(lane),kind,guard,_beaconQueued&&i==0));
        }
        TickJourneyMarch();
    }

    private const int MemorySandCost = 3;
    private const float MemoryIntentLimit = 45f;
    private const int MemoryReceiptTicks = 69; // 1.15 seconds of the fixed journey clock.
    private int _memoryReceiptThrough;
    private string _memoryReceipt = "";

    private static float MemoryIntentGain(HeroState hero)
    {
        float missing = hero.MaxIntent - hero.Intent;
        return missing > 0f ? Math.Min(missing, MemoryIntentLimit) : 0f;
    }

    public bool TryJourneyInteract() => TryJourneyInteract(spendSandForIntent: false);

    internal bool TryJourneyInteract(bool spendSandForIntent)
    {
        var j=Journey;var h=World.Hero;
        if(j==null || World.GameOver || World.Victory || World.ManualOpen || j.BossBegun)return false;
        if(JourneyGate is Vector2 gate && gate.DistanceSquaredTo(h.Pos)<=InkJourney.SiteReach*InkJourney.SiteReach)
            return !spendSandForIntent && j.AskBoss(World.KillCount);
        if(j.Ticks<_siteAfter)return false;
        var site=j.Nearest(h.Pos.X,h.Pos.Y);
        float refill = spendSandForIntent ? MemoryIntentGain(h) : 0f;
        // The chord must never silently consume a free option, including the
        // shrine. Validate cost before acquiring the same one-use site claim.
        if (spendSandForIntent && (!GrowthActive || NeedsStarter || site.Kind != JourneySiteKind.Memory ||
            GrowthShards < MemorySandCost || refill <= 0f)) return false;
        if(site.Kind==JourneySiteKind.Spring && h.Hp>=h.MaxHp)return false;
        if(site.Kind==JourneySiteKind.Beacon && (_arrivalAt>0 || _beaconEnemy>0 || j.Ticks>InkJourney.FinaleTicks-220 || j.Cap-CountJourneyAlive()-_march.Count<4))return false;
        if(!j.Claim(site,h.Pos.X,h.Pos.Y))return false;
        _siteAfter=j.Ticks+45*InkJourney.Hz;
        var at=new Vector2(site.X,site.Y);
        switch(site.Kind)
        {
            case JourneySiteKind.Spring:
                h.Hp=Math.Min(h.MaxHp,h.Hp+h.MaxHp*.24f); AddCallout(at,"寒泉回气",new Color(.63f,.89f,.86f)); break;
            case JourneySiteKind.Memory:
                // Both keys give the same original free pickup; sand only buys
                // the extra intent, never a duplicate claim or another draft.
                foreach(var orb in World.XpOrbs)orb.Magnetized=true;
                SpawnJourneyReward(at,12);
                if (spendSandForIntent)
                {
                    int previous = GrowthShards;
                    GrowthShards -= MemorySandCost;
                    h.Intent = Math.Min(h.MaxIntent, h.Intent + refill);
                    // Use the existing top-right site hint, away from the Q callout
                    // over the player. The ordinary pickup and payment sound stay.
                    _memoryReceipt = $"残简已换\n灵砂 {previous}→{GrowthShards} · 剑意 +{refill:0.#}";
                    _memoryReceiptThrough = j.Ticks + MemoryReceiptTicks;
                }
                else AddCallout(at,"残简 · 引魂归剑",new Color(.82f,.83f,.64f));
                break;
            case JourneySiteKind.Beacon:
                _beaconQueued=true;_lanes=1;_arrival=new(JourneyDecisionKind.Pack,0,4,1,true,((site.CellX^site.CellY)&7)*45);
                ArrivalPosition=at+Vector2.FromAngle(Mathf.DegToRad(_arrival.Bearing))*215; _arrivalAt=j.Ticks+66;
                AddCallout(at,"鸣烽 · 破将得灵魄",new Color(.92f,.53f,.36f));break;
        }
        World.EmitAudio("chime");return true;
    }
    internal void OnJourneyKill(EnemyState e)
    {
        _guards.Remove(e.Id);
        if(Journey==null || _beaconEnemy==0 || e.Id!=_beaconEnemy)return;
        _beaconEnemy=0;
        SpawnJourneyReward(e.Pos,40);AddCallout(e.Pos,"烽将已破 · 灵魄归剑",new Color(.94f,.73f,.34f));
    }
    private void SpawnJourneyReward(Vector2 pos,float xp) => World.XpOrbs.Add(new XpOrb { Pos=pos,Value=xp,Magnetized=true });
    public string JourneyStatus
    {
        get
        {
            if(Journey is not { } j)return "";
            string phase=j.Phase switch {JourneyPhase.Build=>"聚潮",JourneyPhase.Crest=>"浪峰",JourneyPhase.Ebb=>"退潮",JourneyPhase.Breath=>"歇剑", _=>"叩关"};
            int t=j.Seconds;
            if(_bossArrival)return "关印将裂 · 首领入场";
            if(World.ActiveBoss!=null)return WardActive ? $"{WardTell} · 裂纹 {WardCuts}/3" : $"墨渊镇关将 · {t/60:00}:{t%60:00}";
            return $"第{j.Tier+1}潮 · {phase}    {t/60:00}:{t%60:00} / 26:00";
        }
    }
    public string JourneyHint
    {
        get
        {
            if(Journey is not { } j || j.BossBegun)return "";
            var h=World.Hero;
            string gateHint = "";
            float reachSq = InkJourney.SiteReach * InkJourney.SiteReach;
            if(JourneyGate is Vector2 gate) {
                var v=gate-h.Pos;
                if(v.LengthSquared()<=reachSq)return "F  叩碑决战";
                gateHint = "叩关碑 "+JourneyCompass(v)+" · 可提前决战";
            }
            if (!_bossArrival && !World.ManualOpen && !World.GameOver && !World.Victory &&
                j.Ticks < _memoryReceiptThrough) return _memoryReceipt;
            if(j.Ticks<_siteAfter)return gateHint;
            var site=j.Nearest(h.Pos.X,h.Pos.Y);
            if(j.IsClaimed(site))return gateHint;
            var distance=new Vector2(site.X,site.Y)-h.Pos;
            if (site.Kind == JourneySiteKind.Memory && distance.LengthSquared() <= reachSq)
            {
                if (!GrowthActive) return "F  读残简 · 收拢灵魄";
                // Put the optional actions on their own line in the narrow map HUD.
                // The surrounding label already adds its current control hint first.
                string free = $"残简 · 灵砂 {GrowthShards}\nF 收拢灵魄";
                float refill = MemoryIntentGain(h);
                if (refill <= 0f) return free + " · 剑意已满";
                if (GrowthShards < MemorySandCost) return $"{free} · Shift+F 灵砂 {GrowthShards}/{MemorySandCost}";
                return $"{free} · Shift+F {MemorySandCost}砂→剑意 +{refill:0.#}";
            }
            if(gateHint.Length>0)return gateHint;
            string label=site.Kind switch { JourneySiteKind.Spring=>"寒泉", JourneySiteKind.Beacon=>"烽台",_=>"残简" };
            if(distance.LengthSquared()>reachSq)return $"{label} {JourneyCompass(distance)}";
            if(site.Kind==JourneySiteKind.Spring && h.Hp>=h.MaxHp)return "寒泉 · 气血已满";
            if(site.Kind==JourneySiteKind.Beacon && (_arrivalAt>0 || _beaconEnemy>0 || j.Ticks>InkJourney.FinaleTicks-220 || j.Cap-CountJourneyAlive()-_march.Count<4))return "烽台 · 妖潮正近";
            return site.Kind switch { JourneySiteKind.Spring=>"F  饮泉回气",JourneySiteKind.Beacon=>"F  鸣烽唤将 · 胜得灵魄",_=>"F  读残简 · 收拢灵魄" };
        }
    }
    private static string JourneyCompass(Vector2 v) => ((int)MathF.Floor((v.Angle()+Mathf.Tau+Mathf.Pi/8)*4/Mathf.Pi)&7) switch
    { 0=>"→",1=>"↘",2=>"↓",3=>"↙",4=>"←",5=>"↖",6=>"↑",_=>"↗" };
}
