using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LingguanInk;

// Fixed old recorder IDs (verse-N) and current IDs (card-N) share the same
// stable catalog. Archive text is projected, not rewritten or guessed.
internal static class V12ArchiveVerses
{
    private const string Sep=" · ";

    internal static int Id(string token)
    {
        int skip=token.StartsWith("card-",StringComparison.Ordinal)?5:
            token.StartsWith("verse-",StringComparison.Ordinal)?6:0;
        if(skip==0 || !int.TryParse(token.AsSpan(skip),NumberStyles.None,CultureInfo.InvariantCulture,out int id) ||
            (uint)id>=InkCards.RewardCount ||
            !token.AsSpan(skip).SequenceEqual(id.ToString(CultureInfo.InvariantCulture).AsSpan())) return -1;
        return id;
    }

    private static string Canonical(string token) => Id(token) is int id && id>=0
        ? "card-"+id.ToString(CultureInfo.InvariantCulture) : token;

    internal static string[] Normalize(IEnumerable<string> keys) => keys.Select(Canonical)
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    private static string DisplayVerse(string token) => Id(token) is int id && id>=0 ? InkCards.Name(id) : token;

    internal static string DisplayEvolution(string summary) => string.Join(Sep,summary.Split(Sep).Select(DisplayVerse));

    internal static string DisplayBuild(string summary) => string.Join(Sep,summary.Split(Sep).Select(part=>
    {
        int slash=part.IndexOf('/'), times=part.LastIndexOf('×');
        if(slash<=0 || times<=slash+1 ||
            !int.TryParse(part.AsSpan(times+1),NumberStyles.None,CultureInfo.InvariantCulture,out int rank) ||
            rank is <1 or > InkCards.MaxRank) return part;
        string slot=part[..slash] switch
        {
            "light"=>V12GrowthService.SlotName(ActionSlot.Light),
            "heavy"=>V12GrowthService.SlotName(ActionSlot.Heavy),
            "dash"=>V12GrowthService.SlotName(ActionSlot.Dash),
            "flying"=>V12GrowthService.SlotName(ActionSlot.Flying),
            "ultimate"=>V12GrowthService.SlotName(ActionSlot.Ultimate),
            _=>part[..slash]
        };
        string key=part[(slash+1)..times];
        string name=DisplayVerse(key);
        // No current/known verse means leave the entire unknown item as originally saved.
        return name==key ? part : $"{slot}：{name} {rank} 重";
    }));
}
