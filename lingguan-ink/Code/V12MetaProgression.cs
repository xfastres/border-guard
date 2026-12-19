using System;
using System.Linq;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    public const string VoltUnlockId="volt-starter", VigilUnlockId="vigil-reward";
    private static bool IsUnlockId(string id) => id is VoltUnlockId or VigilUnlockId;
    public static string UnlockName(string id) => id switch {
        VoltUnlockId=>InkMetaContent.VoltName,
        VigilUnlockId=>InkMetaRewardPool.VigilName+"（惊喜奖池）",
        _=>id
    };

    // A live ticket freezes access. Older resumes lacked these additions and keep
    // their original reward pool and RNG until that run ends, even if already earned.
    public V12MetaUnlocks Unlocks => Active is {} run ? run.RunUnlocks??default : AvailableUnlocks(Profile);

    private static V12MetaUnlocks AvailableUnlocks(V12MetaProfile profile,string[]? ignore=null)
    {
        var historical=ignore is {Length:>0}
            ? profile.Discoveries.Except(ignore,StringComparer.Ordinal)
            : profile.Discoveries.AsEnumerable();
        bool net=false,garden=false;
        foreach(var rule in historical)
        {
            switch(CanonicalLink(rule))
            {
                case "net": net=true;break;
                case "garden": garden=true;break;
            }
        }
        return new(profile.Wins>0&&net,garden);
    }

    private static string[] NewlyUnlocked(V12MetaUnlocks before,V12MetaUnlocks after)
    {
        bool volt=!before.VoltStarter&&after.VoltStarter, vigil=!before.VigilReward&&after.VigilReward;
        return volt ? (vigil?[VoltUnlockId,VigilUnlockId]:[VoltUnlockId]) : vigil?[VigilUnlockId]:[];
    }

    private static string? CanonicalLink(string id) => id switch {
        "net" or "chain:net"=>"net", "garden" or "chain:garden"=>"garden",
        "fault" or "chain:fault"=>"fault", _=>null
    };

    private static string DescribePaidLinks(V12MetaEvidence evidence,string prefix="本局实战联动：")
    {
        var paid=evidence.Rules.Select(CanonicalLink).Where(id=>id!=null)
            .Distinct(StringComparer.Ordinal).Select(id=>DiscoveryName(id!)).ToArray();
        return paid.Length==0 ? "" : prefix+string.Join("、",paid)+"。";
    }

    internal static string PendingEvolutions(SwordManual book)
    {
        // Prefer a real investment or an owned partner. A player who only made
        // it out with the starter can still get one honest, actionable direction.
        var held=Enumerable.Range(0,InkCards.CardCount)
            .Where(id=>book.RankOf(id)>0 && !book.IsEvolved(id))
            .Select(id=>(Id:id,Rank:book.RankOf(id),Partner:InkCards.Partner(id)))
            .OrderBy(x=>InkCards.MaxRank-x.Rank+(book.RankOf(x.Partner)>0?0:1))
            .ThenBy(x=>x.Id)
            .ToArray();
        var indicated=held.Where(x=>x.Rank>=2 || book.RankOf(x.Partner)>0).Take(2).ToArray();
        if(indicated.Length==0)
            indicated=held.OrderByDescending(x=>book.EquippedSlot(x.Id)==ActionSlot.Light).Take(1).ToArray();
        var candidates=indicated.Select(x=>{
                int missing=InkCards.MaxRank-x.Rank;
                var name=InkCards.Name(x.Id);
                if(missing==0)return $"{name}三重，另需习得{InkCards.Name(x.Partner)}";
                var rank=$"{name}差 {missing} 重";
                return book.RankOf(x.Partner)>0?rank:rank+$"，并习得{InkCards.Name(x.Partner)}";
            });
        return string.Join("；",candidates);
    }
}
