using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LingguanInk;

public enum V12GrowthAdvance { None, Choice, Natural }
public enum V12GrowthPage { Closed, Rewards, Book }
public readonly record struct V12GrowthPick(int Id, int Priority, bool Surprise=false);
public sealed record V12GrowthOffer(int Number, int[] Rows, bool Refreshed, bool Major);
public sealed record V12GrowthState(int Version, uint Rng, int LevelsGained, int Resolved, int Breakthroughs,
    int Skipped, int Shards, int Misses, int[] Excluded, string[] Witnesses, V12GrowthOffer? Offer,
    bool VigilAccess=false, int VigilState=0);

// A run-scoped, presentation-independent ledger. Seeing an offer and claiming a row are separate
// operations. The cached offer and PRNG state, not just the starting seed, survive a safe-point restore.
public sealed class V12GrowthRun
{
    public const int Sand=110, Tonic=111, Intent=112;
    static readonly int[] Pity=[5,10,15,20,30,45,65,85,100];
    static readonly int[] MajorAt=[7,17,25];
    readonly HashSet<int> _excluded=[];
    readonly HashSet<string> _witnesses=new(StringComparer.Ordinal);
    uint _rng;
    V12GrowthOffer? _offer;
    bool _granting;
    public V12GrowthRun(int seed,bool vigilAccess=false)
    {
        VigilAccess=vigilAccess;
        _rng=unchecked((uint)seed ^ 0x9E3779B9u);
        if (_rng==0) _rng=0x6D2B79F5u;
    }
    internal bool VigilAccess {get;private set;}
    internal int VigilState {get;private set;} // 0 unchosen, 1 armed, 2 used
    internal bool ArmVigil()
    {
        if(!Safe || !_granting || !VigilAccess || VigilState!=0)return false;
        VigilState=1;return true;
    }
    internal bool ConsumeVigil()
    {
        if(Safe || VigilState!=1)return false;
        VigilState=2;return true;
    }
    public bool Safe {get;private set;}
    public V12GrowthPage Page {get;private set;}
    public bool Paused => Safe && Page!=V12GrowthPage.Closed;
    public int LevelsGained {get;private set;}
    public int NaturalCount => LevelsGained / 2;
    public int Pending => (LevelsGained+1)/2 - Resolved;
    public int Resolved {get;private set;}
    public int Breakthroughs {get;private set;}
    public int Skipped {get;private set;}
    public int Shards {get;private set;}
    public int Misses {get;private set;}
    public int ExclusionsRemaining => 2 - _excluded.Count;
    internal bool HasBankedOffer => _offer!=null;
    public V12GrowthOffer? Offer => Page==V12GrowthPage.Rewards ? Clone(_offer) : null;
    static V12GrowthOffer? Clone(V12GrowthOffer? offer) => offer==null ? null : offer with {Rows=(int[])offer.Rows.Clone()};

    // V1.2 contains finite enemies, rather than the old 5,000-kill timed respawn regime.
    // Thresholds apply to real orb receipts only. No per-wave gifts or ceiling that
    // guarantees a target number of levels. Compute in 64 bits after a corruption guard.
    public static int CostToNext(int level)
    {
        long n=Math.Max(1, level)-1;
        return n>60000 ? int.MaxValue : (int)Math.Min(int.MaxValue,26L+3L*n+4L*n*n/5L);
    }
    public V12GrowthAdvance RecordLevel(int newHeroLevel)
    {
        if (newHeroLevel!=LevelsGained+2) return V12GrowthAdvance.None;
        LevelsGained++;
        return (LevelsGained&1)==1 ? V12GrowthAdvance.Choice : V12GrowthAdvance.Natural;
    }
    // Only call after a paid contact/actual combat rule. The key is a fixed rule identifier,
    // not a hit serial; repeated use of one rule is not discovery of many different rules.
    public bool Witness(string ruleKey)
    {
        if (string.IsNullOrWhiteSpace(ruleKey)||ruleKey.Length>64||_witnesses.Count>=24) return false;
        return _witnesses.Add(ruleKey);
    }
    public void SetSafe(bool value)
    {
        Safe=value;
        if (!value) Close();
    }
    public void Close() => Page=V12GrowthPage.Closed;
    public bool OpenBook()
    {
        if (!Safe) return false;
        Page=V12GrowthPage.Book; return true;
    }
    public bool OpenRewards(IEnumerable<V12GrowthPick> candidates)
    {
        if (!Safe || Pending==0) return false;
        if (_offer is null) _offer=Roll(candidates,false,EligibleMajor());
        Page=V12GrowthPage.Rewards;
        return true;
    }
    bool EligibleMajor() => Breakthroughs<MajorAt.Length && LevelsGained>=MajorAt[Breakthroughs]
        && _witnesses.Count>Breakthroughs;
    bool CanResolve => !_granting && Safe && Page==V12GrowthPage.Rewards && _offer!=null && Pending>0;
    public bool Refresh(IEnumerable<V12GrowthPick> candidates)
    {
        if (!CanResolve || _offer!.Refreshed) return false;
        _offer=Roll(candidates,true,_offer.Major); return true;
    }
    public bool CanBanish(int id) => CanResolve && ExclusionsRemaining>0 &&
        IsCardReward(id) && _offer!.Rows.Contains(id) && !_excluded.Contains(id);

    public bool Banish(IEnumerable<V12GrowthPick> candidates,int id)
    {
        if (!CanBanish(id)) return false;
        var offer=_offer!;
        _excluded.Add(id);
        int index=Array.IndexOf(offer.Rows,id);
        var choices=Eligible(candidates).Where(x=>!x.Surprise && !offer.Rows.Contains(x.Id)).ToList();
        if(choices.Count>0)
        {
            // Exclusion only replaces the clicked row. The guide row stays guided;
            // elsewhere the replacement keeps the original unbiased ordinary pool.
            if(index==0)
            {
                int best=choices.Max(x=>x.Priority);
                choices.RemoveAll(x=>x.Priority!=best);
            }
            offer.Rows[index]=choices[Next(choices.Count)].Id;
        }
        else
        {
            var fallback=Reserves().Where(x=>!offer.Rows.Contains(x)).ToArray();
            offer.Rows[index]=fallback[Next(fallback.Length)];
        }
        return true;
    }
    public bool Choose(int id,Func<int,bool> grant)
    {
        if (!CanResolve || !_offer!.Rows.Contains(id)) return false;
        _granting=true;
        try
        {
            if (!grant(id)) return false;
            if (_offer.Major) Breakthroughs++;
            if (IsReserve(id)) Shards+=id==Sand ? 3:1;
            Finish(); return true;
        }
        finally {_granting=false;}
    }
    public bool Skip()
    {
        if (!CanResolve) return false;
        Skipped++;Shards++;Finish();return true;
    }
    public bool SpendThreeShards(Action grant)
    {
        if (!Safe || Shards < 3 || _granting) return false;
        _granting=true;
        try { grant(); Shards-=3; return true; }
        finally { _granting=false; }
    }
    void Finish() {Resolved++;_offer=null;Close();}

    static bool IsCardReward(int id) => InkCards.IsCard(id) || InkCards.IsSurprise(id) || id==InkMetaRewardPool.VigilReward;
    static bool IsReserve(int id) => id is Sand or Tonic or Intent;
    static int[] Reserves() => [Sand,Tonic,Intent];
    List<V12GrowthPick> Eligible(IEnumerable<V12GrowthPick> source) =>
        source.Where(x=>IsCardReward(x.Id) && !_excluded.Contains(x.Id) &&
            (x.Id!=InkMetaRewardPool.VigilReward || (VigilAccess && VigilState==0 && LevelsGained+1>=InkMetaRewardPool.VigilMinLevel)))
        .GroupBy(x=>x.Id).Select(x=>x.First()).OrderBy(x=>x.Id).ToList();
    V12GrowthOffer Roll(IEnumerable<V12GrowthPick> candidates,bool refresh,bool major)
    {
        var cards=Eligible(candidates);
        var normal=cards.Where(x=>!x.Surprise).ToList();
        var rare=cards.Where(x=>x.Surprise).ToList();
        var fallback=Reserves().ToList();
        var rows=new List<int>(3);
        bool show=rare.Count>0 && Next(100)<Pity[Misses];
        int Take(List<int> pool){int at=Next(pool.Count),id=pool[at];pool.RemoveAt(at);return id;}
        int TakeNormal(bool guided)
        {
            if(normal.Count==0) return Take(fallback);
            List<V12GrowthPick> eligible=guided?normal.Where(x=>x.Priority==normal.Max(y=>y.Priority)).ToList():normal;
            var choice=eligible[Next(eligible.Count)];normal.Remove(choice);return choice.Id;
        }
        rows.Add(TakeNormal(true));rows.Add(TakeNormal(false));
        if(show) {rows.Add(rare[Next(rare.Count)].Id);Misses=0;}
        else {rows.Add(TakeNormal(false));if(rare.Count>0 && !refresh)Misses=Math.Min(8,Misses+1);}
        return new(Resolved+1,rows.ToArray(),refresh,major);
    }
    // Independent xorshift32 stream; replay stable across .NET runtime versions.
    uint Draw(){uint v=_rng;v^=v<<13;v^=v>>17;v^=v<<5;return _rng=v;}
    int Next(int count)
    {
        uint n=(uint)count,limit=unchecked(0u-n)%n,v;
        do{v=Draw();}while(v<limit);return (int)(v%n);
    }
    public V12GrowthState Capture() => new(1,_rng,LevelsGained,Resolved,Breakthroughs,Skipped,Shards,Misses,
        _excluded.Order().ToArray(),_witnesses.Order(StringComparer.Ordinal).ToArray(),Clone(_offer),VigilAccess,VigilState);
    public static V12GrowthRun Restore(V12GrowthState s)
    {
        if(s==null||s.Version!=1||s.Rng==0||s.LevelsGained<0||s.LevelsGained>1_000_000||s.Resolved<0||s.Resolved>(s.LevelsGained+1)/2||
           s.Breakthroughs<0||s.Breakthroughs>3||s.Breakthroughs>s.Resolved||s.Skipped<0||s.Skipped>s.Resolved-s.Breakthroughs||
           s.Shards<0||s.Misses is <0 or >8||s.Excluded==null||s.Excluded.Length>2||s.Excluded.Distinct().Count()!=s.Excluded.Length||
           s.Excluded.Any(x=>!IsCardReward(x))||s.Witnesses==null||s.Witnesses.Length>24||
           s.Breakthroughs>s.Witnesses.Length||(s.Breakthroughs>0&&s.LevelsGained<MajorAt[s.Breakthroughs-1])||
           s.Witnesses.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>64)||s.Witnesses.Distinct(StringComparer.Ordinal).Count()!=s.Witnesses.Length)
            throw new InvalidDataException("成长安全点无效");
        bool vigilOffer=s.Offer?.Rows?.Contains(InkMetaRewardPool.VigilReward)==true;
        bool vigilExcluded=s.Excluded.Contains(InkMetaRewardPool.VigilReward);
        if(s.VigilState is <0 or >2 ||
            ((vigilOffer || vigilExcluded || s.VigilState!=0) &&
             (!s.VigilAccess || s.LevelsGained+1<InkMetaRewardPool.VigilMinLevel)) ||
            (s.VigilState!=0 && (vigilOffer || vigilExcluded || s.Resolved==0)))
            throw new InvalidDataException("引渡火灯安全点无效");
        if(s.Offer is {} o && (s.Resolved==(s.LevelsGained+1)/2||o.Number!=s.Resolved+1||o.Rows==null||o.Rows.Length!=3||
            o.Rows.Distinct().Count()!=3||o.Rows.Any(x=>(!IsCardReward(x)&&!IsReserve(x)) || s.Excluded.Contains(x))||
            (o.Major && (s.Breakthroughs>=MajorAt.Length || s.LevelsGained<MajorAt[s.Breakthroughs] ||
                         s.Witnesses.Length<=s.Breakthroughs))))
            throw new InvalidDataException("奖励安全点无效");
        var run=new V12GrowthRun(0);
        run.ApplySnapshot(s);return run;
    }

    // Only the active run's synchronous edit may roll back an in-memory capture;
    // keep this instance so HUD references and simulation callbacks remain valid.
    internal void RestoreTransaction(V12GrowthState before,V12GrowthPage page)
    {
        ApplySnapshot(before);
        Page=Safe?page:V12GrowthPage.Closed;
    }

    void ApplySnapshot(V12GrowthState s)
    {
        VigilAccess=s.VigilAccess;VigilState=s.VigilState;
        _rng=s.Rng; LevelsGained=s.LevelsGained;Resolved=s.Resolved;
        Breakthroughs=s.Breakthroughs;Skipped=s.Skipped;Shards=s.Shards;Misses=s.Misses;
        _offer=Clone(s.Offer);_excluded.Clear();_excluded.UnionWith(s.Excluded);
        _witnesses.Clear();_witnesses.UnionWith(s.Witnesses);
    }
}
