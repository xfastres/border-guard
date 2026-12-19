using System;
using System.Collections.Generic;

namespace LingguanInk;

public enum JourneyPhase { Build, Crest, Ebb, Breath, Boss }
public enum JourneyDecisionKind { Wait, Pack, EarlyBoss, ForcedBoss }
public enum JourneySiteKind { Spring, Beacon, Memory }

public readonly record struct JourneySite(int CellX, int CellY, int X, int Y, JourneySiteKind Kind);
public readonly record struct JourneyLoad(int Alive, int Near, int OccupiedExits, bool Hurt, int Kills);
public readonly record struct JourneyDecision(JourneyDecisionKind Next, int Beat, int Count = 0, int Chargers = 0, bool Elite = false, int Bearing = 0);

// Pure run director. One call to AdvanceClock for every live 60 Hz tick, including a sword's
// hitstop; book/level-up, death, victory, lab and OS pause must not call it. Decide is called
// only when the world can accept a formation. Missed beats are discarded, never banked.
public sealed class InkJourney
{
    public const int Hz = 60, EarlyTicks = 20 * 60 * Hz, FinaleTicks = 26 * 60 * Hz;
    public const int EarlyKills = 360, CellSize = 940, SiteReach = 108;
    private readonly HashSet<(int, int)> _claimed = new();
    private int _next = 4 * Hz, _beat;
    private bool _requested;
    public int Seed { get; }
    public int Ticks { get; private set; }
    public int Seconds => Ticks / Hz;
    public bool BossBegun { get; private set; }
    public bool WasEarly { get; private set; }
    public int SitesClaimed => _claimed.Count;
    public int Tier => Seconds < 300 ? 0 : Seconds < 720 ? 1 : Seconds < 1200 ? 2 : 3;
    public JourneyPhase Phase
    {
        get
        {
            if (BossBegun) return JourneyPhase.Boss;
            int sec = Seconds % 96;
            return sec < 48 ? JourneyPhase.Build : sec < 67 ? JourneyPhase.Crest
                : sec < 84 ? JourneyPhase.Ebb : JourneyPhase.Breath;
        }
    }
    public int Cap => Phase switch
    {
        JourneyPhase.Boss => 16, JourneyPhase.Breath => 12 + 4 * Tier,
        JourneyPhase.Ebb => 20 + 8 * Tier, JourneyPhase.Crest => 42 + 20 * Tier,
        _ => 30 + 16 * Tier
    };
    public int EliteCap => !BossBegun && Seconds >= 90 ? 1 + Tier : 0;
    public InkJourney(int seed) => Seed = seed;
    public void AdvanceClock() => Ticks++;
    public bool EarlyEligible(int kills) => !BossBegun && !_requested && Ticks >= EarlyTicks && Ticks < FinaleTicks && kills >= EarlyKills;
    public bool AskBoss(int kills)
    {
        if (!EarlyEligible(kills)) return false;
        _requested = true;
        return true;
    }
    public JourneyDecision Decide(JourneyLoad load)
    {
        if (!BossBegun && (_requested || Ticks >= FinaleTicks))
        {
            WasEarly = _requested;
            BossBegun = true;
            _requested = false;
            _next = Ticks + 10 * Hz; // the introduction has the floor
            return new(WasEarly ? JourneyDecisionKind.EarlyBoss : JourneyDecisionKind.ForcedBoss, ++_beat);
        }
        if (Ticks < _next) return default;
        int beat = ++_beat;
        uint dice = Mix((uint)Seed ^ unchecked((uint)beat * 0x85ebca6bu));
        var phase=Phase;
        int gapTicks = phase switch {
            JourneyPhase.Boss => 8*Hz, JourneyPhase.Crest => 65, JourneyPhase.Ebb => 155,
            JourneyPhase.Breath => 90, _ => Seconds<30 ? 105 : 79 };
        // Small deterministic syncopation; no RNG streams shared with rewards, drops or crits.
        _next = Ticks + gapTicks + (int)(dice % 11u);
        int wanted = phase switch {
            JourneyPhase.Boss => 2, JourneyPhase.Crest => 8 + 2 * Tier,
            JourneyPhase.Ebb => 2 + Tier, JourneyPhase.Breath => 0, _ => 4 + Tier };
        // A notated crest accent creates a crowd rather than a perpetual trickle.
        // No more than one beat in four; the rest of the time budget stays unchanged.
        if(phase==JourneyPhase.Crest && Seconds>=90 && beat%4==0)wanted+=8+3*Tier;
        // Near bodies, blocked escape headings and recent injury throttle *existing beats*.
        // There is no arrival budget indexed by kills and spent beats never become debt.
        if (load.Hurt || load.Near >= 7 || load.OccupiedExits >= 5) wanted /= 2;
        if (load.Near >= 18 || (load.OccupiedExits >= 7 && load.Hurt)) wanted = 0;
        int count = Math.Clamp(wanted, 0, Math.Max(0, Cap - Math.Max(0,load.Alive)));
        bool elite = EliteCap>0 && count>=3 && phase!=JourneyPhase.Ebb &&
            (phase==JourneyPhase.Crest ? beat % (4-Math.Min(2,Tier))==0 : beat % 8==0);
        int chargers = phase==JourneyPhase.Boss || Seconds<36 ? 0 :
            Math.Min(count-(elite ? 1:0), phase==JourneyPhase.Crest ? 2+Tier : Tier>0?2:1);
        return count==0 ? new(JourneyDecisionKind.Wait,beat) :
            new(JourneyDecisionKind.Pack,beat,count,chargers,elite,(int)((dice>>8)%360u));
    }

    // Stateless chunk hashing: new land is available in every direction without allocating an
    // endless world or moving a marker with the player. Only a voluntarily claimed site uses RAM.
    public JourneySite Site(int cx, int cy)
    {
        uint a=Mix((uint)Seed ^ unchecked((uint)cx*0x9e3779b1u) ^ unchecked((uint)cy*0x85ebca6bu));
        uint b=Mix(a ^ 0x51ed270bu);
        int x=cx*CellSize + 190 + (int)(a % 560u);
        int y=cy*CellSize + 190 + (int)(b % 560u);
        return new(cx,cy,x,y,(JourneySiteKind)((b>>12)%3u));
    }
    public bool IsClaimed(JourneySite site) => _claimed.Contains((site.CellX,site.CellY));
    public JourneySite Nearest(float x, float y, bool skipClaimed = true)
    {
        int cx=(int)MathF.Floor(x/CellSize), cy=(int)MathF.Floor(y/CellSize);
        JourneySite best=Site(cx,cy);
        double bestSq=double.MaxValue;
        for(int iy=cy-1;iy<=cy+1;iy++)
        for(int ix=cx-1;ix<=cx+1;ix++) {
            var s=Site(ix,iy);
            if(skipClaimed && IsClaimed(s))continue;
            double dx=s.X-x, dy=s.Y-y, d=dx*dx+dy*dy;
            if(d<bestSq) { bestSq=d; best=s; }
        }
        return best;
    }
    public bool Claim(JourneySite s,float x,float y)
    {
        if (BossBegun || s!=Site(s.CellX,s.CellY) || !float.IsFinite(x) || !float.IsFinite(y)) return false;
        double dx=s.X-x,dy=s.Y-y;
        return dx*dx+dy*dy<=SiteReach*SiteReach && _claimed.Add((s.CellX,s.CellY));
    }
    private static uint Mix(uint x)
    {
        unchecked { x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return x^(x>>16); }
    }
}
