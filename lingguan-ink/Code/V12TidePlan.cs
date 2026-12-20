using System;
using Godot;

namespace LingguanInk;

internal enum V12TideKind { Hunt, Banner, General }
internal enum V12Formation { Wedge, Pincers, Crescent, Crosswind, Spearhead }
internal readonly record struct V12TideOrder(int Amount, int Group, V12Formation Shape, int Bearing, bool Standard, bool General);
internal readonly record struct V12TideArrival(int Due, int Start, Vector2 Gate, Vector2 Body, EnemyKind Kind, bool Standard, bool General, bool Archer=false, bool Escort=false, bool Guided=false);

// Only safe-point data is serializable. Individual pending actors/strikes are never saveable.
internal sealed record V12TideSnapshot(int Seed, int ClearedWave, int Born, int Kills, int Retreated,
    int CombatTicks, int WaveTicks, bool Early, int TotalBorn, int TotalKills, int NextEnemyId, int Region = 0);

// Budget and formation pattern belong to the wave, not to a player's kill rate, reward RNG,
// or presentation. Returning from a study panel no more rerolls troops than going low-VFX does.
internal readonly record struct V12TidePlan(int Wave,int Seed,int Region=0)
{
    internal const int MaxRegion=3; // matches the first expedition's cultivation boundary
    internal V12TideKind Kind => Wave==CombatSimulation.V12TideWaves?V12TideKind.General:
        Wave is 4 or 9 ? V12TideKind.Banner : V12TideKind.Hunt;
    internal int Groups => Kind==V12TideKind.General?7:8+Wave+Math.Max(0,Wave-3)*2;
    internal int Capacity => Kind==V12TideKind.General?38+Region*2:Math.Min(72,18+Wave*4+Region*2);
    // Author a few relayed fronts, not permanent pressure that scales to the build's DPS.
    internal bool CanRelay(int group) =>
        (Wave is (8 or 11 or 13 or 14) && group%3==2) ||
        // Three extra handoffs in wave 11's crest; the between-beats, low and exit still breathe.
        (Wave==11 && group is (18 or 21 or 24));
    // Authored fast exchange, with clear breaths at the opening/exit, not an endless DPS-scaled budget.
    internal bool Pressing => Kind==V12TideKind.Hunt && Wave is 11 or 13 or 14;
    internal bool HasPass => Wave is 7 or 12;
    internal int GapTicks(int nextGroup)
    {
        // A rising front, a tight paired crest, then a final wider approach.
        int phase=(nextGroup*4)/Math.Max(1,Groups);
        int gap=Kind==V12TideKind.General?330:phase switch {0=>346,1=>292,2=>238,_=>308};
        if(Pressing)gap=phase switch{0=>195,1=>147,2=>142,_=>176};
        int scaled=gap-(gap*Region*6)/100;
        // Even at high realm let the staggered crosswind finish landing before its next authored beat.
        return Pressing?Math.Max(145,scaled):scaled;
    }
    internal V12TideOrder Order(int group)
    {
        uint key=unchecked((uint)Seed^((uint)Wave*0x9E3779B9u)^((uint)(group+1)*0x85EBCA6Bu)^((uint)Region*0xA1625DD7u));
        key^=key>>16; key*=0x7feb352du; key^=key>>15;
        bool general=Kind==V12TideKind.General && group==0;
        bool banner=Kind==V12TideKind.Banner && group==Groups-3;
        int count = Kind==V12TideKind.General?(general?8:6+group%3):Math.Clamp(4+Wave/2+group%4,4,15);
        if(Wave>1 && group*2>=Groups && group*4<Groups*3)count+=2;
        // Later fronts alternate a staggered double-flank and a screened spearhead. They
        // increase the number of real breakable units, not living HP or an empty timer.
        var shape=Region>0 && group%3==0
            ? (group%2==0?V12Formation.Crosswind:V12Formation.Spearhead)
            : Wave<5 ? (V12Formation)((key>>12)%3) : (V12Formation)((key>>12)%5);
        return new(count,group,shape,(int)(key%360),banner,general);
    }
    internal int Total
    {
        get { int result=0; for(int i=0;i<Groups;i++)result+=Order(i).Amount;return result; }
    }
    internal string Name => Kind switch {V12TideKind.General=>"墨渊决阵",V12TideKind.Banner=>"斩旗退兵",
        _=>(Wave%3) switch {1=>"踏雪前锋",2=>"夹河双翼",_=>"回风偃月"}};
}
