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
        (!page.Exact || (page.Seed.HasValue && !string.IsNullOrWhiteSpace(page.Build)));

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
        IReadOnlyDictionary<string,string>? discoveryBuilds)
    {
        if(discoveryBuilds==null || discoveryBuilds.Count==0)return;
        int exact=profile.ArtSources.Values.Count(page=>page.Exact);
        foreach(var id in QualifiedDiscoveries(facts).Distinct(StringComparer.Ordinal))
        {
            if(exact>=MaxExactArtSources || !discoveryBuilds.TryGetValue(id,out string? build) ||
                !BoundText(build,ExactBuildLength) || string.IsNullOrWhiteSpace(build))continue;
            if(profile.ArtSources.TryGetValue(id,out var prior))
            {
                if(prior.Exact)continue; // Retain the first real witness, not the latest pretty recap.
            }
            else if(profile.ArtSources.Count>=MaxArtSources)continue;
            profile.ArtSources[id]=new(run.Id,run.Seed,id,build,true);
            exact++;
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
