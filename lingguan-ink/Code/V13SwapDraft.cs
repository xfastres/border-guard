using System;
using System.Collections.Generic;
using System.Linq;

namespace LingguanInk;

// Executable isolated example of the fourth-choice rule, NOT a new prototype of
// the formal reward/Save API. The 3 actual tides use their authored choices only.
internal enum V13TestRole { Progress, Evolve, Break }
internal readonly record struct V13TestCard(int Id,V13TestRole Role=V13TestRole.Progress,
    V13School? Form=null,bool Usable=true,bool Surprise=false,int Priority=0);
internal sealed class V13SwapDraft
{
    private static readonly int[] Odds={5,10,15,20,30,45,65,85,100};
    private readonly V13School _starter;
    private uint _stream;
    private readonly HashSet<int> _ban=new();
    private int[]? _rows;
    private bool _refreshed,_counted;
    internal int Completed {get;private set;}
    internal int Ordinal=>Completed+1;
    internal bool ShownForeign {get;private set;}
    internal int Misses {get;private set;}
    internal string Reason {get;private set;}="";
    internal V13SwapDraft(int seed,V13School starter){_stream=unchecked((uint)seed);_starter=starter;}
    // Snapshot stays in RAM, deliberately without a path/serializer/MetaStore.
    internal V13SwapDraft Copy()
    {
        var b=new V13SwapDraft(0,_starter){_stream=_stream,Completed=Completed,ShownForeign=ShownForeign,
            Misses=Misses,Reason=Reason,_refreshed=_refreshed,_counted=_counted,_rows=_rows?.ToArray()};
        b._ban.UnionWith(_ban);return b;
    }
    private int Draw(int limit)
    {
        uint n=(uint)limit,cut=unchecked(0u-n)%n,x;
        do{_stream=unchecked(_stream*1664525u+1013904223u);x=_stream;}while(x<cut);
        return (int)(x%n);
    }
    private bool Foreign(V13TestCard c)=>c.Usable && c.Form.HasValue && c.Form!=_starter && c.Form!=V13School.Common;
    internal void Ban(int id)=>_ban.Add(id);
    internal int[] Open(IReadOnlyList<V13TestCard> pool)
    {
        if(_rows!=null)return (int[])_rows.Clone();
        var legal=pool.Where(c=>c.Usable&&!_ban.Contains(c.Id)).OrderBy(c=>c.Id).ToList();
        if(legal.Select(c=>c.Id).Distinct().Count()!=legal.Count || legal.Count<3)
            throw new ArgumentException("Need three distinct eligible isolated fixture cards.");
        bool due=Ordinal==4&&!ShownForeign;
        var promises=legal.Where(c=>!c.Surprise).ToList();
        if(promises.Count==0)throw new ArgumentException("No ordinary guaranteed candidate");
        // Stable tie: highest ordinary priority inside the winning duty, then stable ID.
        var formChoices=promises.Where(Foreign).ToList();
        var first=due&&formChoices.Count>0
            ? formChoices.OrderByDescending(c=>c.Priority).ThenBy(c=>c.Id).First()
            : promises.OrderByDescending(c=>c.Role).ThenByDescending(c=>c.Priority).ThenBy(c=>c.Id).First();
        Reason=due&&formChoices.Count==0?"无合法可立即生效的异派换形": "";
        legal.Remove(first);
        var random=legal[Draw(legal.Count)]; legal.Remove(random);
        var special=legal.Where(c=>c.Surprise).ToList();
        var fallback=legal.Where(c=>!c.Surprise).ToList();
        bool hit=special.Count>0 && (fallback.Count==0 || Draw(100)<Odds[Math.Min(Misses,8)]);
        var tail=hit?special:fallback;
        var last=tail[Draw(tail.Count)];
        _rows=new[]{first.Id,random.Id,last.Id};
        if(Foreign(first)||Foreign(random)||Foreign(last))ShownForeign=true;
        if(first.Surprise||random.Surprise||last.Surprise){Misses=0;_counted=true;}
        else if(!_counted && special.Count>0){Misses=Math.Min(8,Misses+1);_counted=true;}
        return (int[])_rows.Clone();
    }
    internal void Stash(){} // reopening reads exactly the cached hand
    internal bool Refresh(IReadOnlyList<V13TestCard> pool)
    {
        if(_rows==null||_refreshed)return false;
        _refreshed=true;_rows=null;Open(pool);return true;
    }
    internal bool Finish(int? selected)
    {
        if(_rows==null || selected.HasValue&&!_rows.Contains(selected.Value))return false;
        // null = decline. One choice, regardless of how many level-ups were banked.
        Completed++;_rows=null; _refreshed=false;_counted=false; return true;
    }
}
