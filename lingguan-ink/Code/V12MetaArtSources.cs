using System;
using System.Collections.Generic;
using System.Linq;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    // Fixed bounds keep this evidence index independent of both the recap window and
    // unbounded user play. The candidate has far fewer distinct physical rule IDs.
    private const int MaxArtSources=128, MaxExactArtSources=64, ExactBuildLength=1024;

    private static bool ValidArtPage(string id,V12MetaArtPage? page) =>
        page!=null && page.SourceRun!=Guid.Empty && page.Rule==id &&
        BoundText(page.Build,page.Exact?ExactBuildLength:4096) &&
        (!page.Exact || (page.Seed.HasValue && !string.IsNullOrWhiteSpace(page.Build))) &&
        (page.PracticeBook==null ? page.PracticeSourceRun==null && page.PracticeSeed==null :
            page.Exact && page.PracticeSourceRun is {} origin && origin!=Guid.Empty && page.PracticeSeed.HasValue &&
            page.PracticeBook.LastSchool==-1 && page.PracticeBook.Bursts==0 &&
            SwordManual.V12IsValidBuild(page.PracticeBook) && Array.TrueForAll(page.PracticeBook.UsedLinks,n=>n==0));

    public V12MetaArtPage? GetArtSource(string id) => FindArtSource(Profile,id);

    private static V12MetaArtPage? FindArtSource(V12MetaProfile profile,string id)
    {
        if(!profile.Discoveries.Contains(id))return null;
        if(profile.ArtSources.TryGetValue(id,out var remembered) && remembered.Exact)return remembered;
        if(profile.ArtPages.TryGetValue(id,out var named) && !string.IsNullOrWhiteSpace(named.Build))return named;
        if(remembered!=null)return remembered;
        // Older saves only have the closing arrangement. It can be offered as context,
        // never described as the precise configuration when the rule paid out.
        var receipt=profile.History.FirstOrDefault(h=>!string.IsNullOrWhiteSpace(h.BuildSummary) &&
            QualifiedDiscoveries(h.Facts).Contains(id,StringComparer.Ordinal));
        return receipt==null?null:new(receipt.Id,receipt.Seed,id,receipt.BuildSummary);
    }

    private static void RetainExactSources(V12MetaProfile profile,V12MetaCheckpoint run,V12MetaEvidence facts,
        IReadOnlyDictionary<string,string>? discoveryBuilds,IReadOnlyDictionary<string,V12BuildSnapshot>? practiceBooks)
    {
        if(discoveryBuilds==null || discoveryBuilds.Count==0)return;
        int exact=profile.ArtSources.Values.Count(page=>page.Exact);
        foreach(var id in QualifiedDiscoveries(facts).Distinct(StringComparer.Ordinal))
        {
            if(!discoveryBuilds.TryGetValue(id,out string? build) || !BoundText(build,ExactBuildLength) ||
                string.IsNullOrWhiteSpace(build))continue;
            profile.ArtSources.TryGetValue(id,out var prior);
            if(prior is {Exact:true} && (prior.PracticeBook!=null || prior.Build!=build))continue;
            if(prior is not {Exact:true} && (exact>=MaxExactArtSources ||
                prior==null && profile.ArtSources.Count>=MaxArtSources))continue;
            var page=prior is {Exact:true}?prior:new V12MetaArtPage(run.Id,run.Seed,id,build,true);
            if(practiceBooks!=null && practiceBooks.TryGetValue(id,out var book) && SwordManual.V12IsValidBuild(book))
            {
                // A rehearsal copies learned rules and the slot layout, NOT hit history, trigger
                // counts or a primed inter-school combo. Always own the arrays, including reserves.
                page=page with {PracticeBook=new(book.Version,(int[])book.Ranks.Clone(),
                    Array.ConvertAll(book.Slots,row=>(int[])row.Clone()),-1,new int[3],0),
                    PracticeSourceRun=run.Id,PracticeSeed=run.Seed};
            }
            if(prior is not {Exact:true})exact++;
            profile.ArtSources[id]=page;
            // Same visible layout re-observed after upgrading? Keep the original first witness,
            // and carry the independent practice origin instead of inventing the old reserve.
            if(page.PracticeBook!=null && profile.ArtPages.TryGetValue(id,out var named) &&
                named.PracticeBook==null && named.Build==build && named.Exact)
                profile.ArtPages[id]=page;
        }
    }

    private static void RetainEvictedSummary(V12MetaProfile profile,V12MetaRecap receipt)
    {
        if(string.IsNullOrWhiteSpace(receipt.BuildSummary))return;
        var sources=profile.ArtSources;
        // Reserve the exact-witness budget, even if a migrated archive has many older aliases.
        int approximate=sources.Count(row=>!row.Value.Exact);
        foreach(var id in QualifiedDiscoveries(receipt.Facts).Distinct(StringComparer.Ordinal))
        {
            if(approximate>=MaxArtSources-MaxExactArtSources ||
                !profile.Discoveries.Contains(id) || sources.ContainsKey(id))continue;
            sources[id]=new(receipt.Id,receipt.Seed,id,BoundLegacySummary(receipt.BuildSummary,ExactBuildLength));
            approximate++;
        }
    }
}
