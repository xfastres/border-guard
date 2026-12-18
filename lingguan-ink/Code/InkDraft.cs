using System;
using System.Collections.Generic;
using System.Linq;

namespace LingguanInk;

internal readonly record struct InkReward(int Id, int Priority, bool Surprise = false);
internal sealed record InkDraftOffer(IReadOnlyList<int> Rows, bool Refreshed);

// One per run. Only the original offer may advance pity. An offer survives
// closing its UI; only resolving the level should remove its snapshot.
internal sealed class InkDraft(int seed)
{
    private static readonly int[] Chance = [5, 10, 15, 20, 30, 45, 65, 85, 100];
    private readonly Random _rng = new(unchecked(seed ^ 0x6A09E667));
    private readonly Dictionary<int, InkDraftOffer> _offers = new();
    private readonly HashSet<int> _excluded = new();
    public int Misses { get; private set; }
    public int ExclusionsRemaining => 2 - _excluded.Count;

    public InkDraftOffer Open(IEnumerable<InkReward> catalog, int level)
    {
        if (_offers.TryGetValue(level, out var existing)) return existing;
        return _offers[level] = Roll(catalog, refresh: false);
    }

    public InkDraftOffer? Refresh(IEnumerable<InkReward> catalog, int level)
    {
        if (!_offers.TryGetValue(level, out var existing) || existing.Refreshed) return null;
        return _offers[level] = Roll(catalog, refresh: true);
    }

    public void Close(int level) => _offers.Remove(level);

    public bool Exclude(int id) => ExclusionsRemaining > 0 && _excluded.Add(id);

    public bool Banish(IEnumerable<InkReward> catalog, int level, int id)
    {
        if (!_offers.TryGetValue(level, out var existing) || !existing.Rows.Contains(id) || !Exclude(id))
            return false;
        var rows = existing.Rows.ToList();
        int i = rows.IndexOf(id);
        var replacements = catalog.Where(x => !_excluded.Contains(x.Id) && !x.Surprise && !rows.Contains(x.Id))
            .Select(x => x.Id).Distinct().Order().ToArray();
        if (replacements.Length == 0) rows.RemoveAt(i);
        else rows[i] = replacements[_rng.Next(replacements.Length)];
        _offers[level] = new(rows.AsReadOnly(), existing.Refreshed);
        return true;
    }

    private InkDraftOffer Roll(IEnumerable<InkReward> catalog, bool refresh)
    {
        // Sort by ID to keep fixed-seed results stable regardless of caller ordering.
        var eligible = catalog.Where(x => !_excluded.Contains(x.Id))
            .GroupBy(x => x.Id).Select(g => g.First()).OrderBy(x => x.Id).ToArray();
        var normal = eligible.Where(x => !x.Surprise).ToList();
        var rare = eligible.Where(x => x.Surprise).ToArray();
        var picks = new List<int>(3);
        bool show = rare.Length > 0 && _rng.Next(100) < Chance[Misses];
        if (normal.Count > 0)
        {
            int best = normal.Max(x => x.Priority);
            var preferred = normal.Where(x => x.Priority == best).ToArray();
            var first = preferred[_rng.Next(preferred.Length)];
            picks.Add(first.Id);
            normal.Remove(first);
        }
        DrawNormal();
        if (show)
        {
            picks.Add(rare[_rng.Next(rare.Length)].Id);
            Misses = 0;
        }
        else
        {
            DrawNormal();
            if (rare.Length > 0 && !refresh) Misses = Math.Min(Misses + 1, Chance.Length - 1);
        }
        return new(picks.AsReadOnly(), refresh);

        void DrawNormal()
        {
            if (normal.Count == 0) return;
            int index = _rng.Next(normal.Count);
            picks.Add(normal[index].Id);
            normal.RemoveAt(index);
        }
    }
}
