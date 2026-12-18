using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkDraftChecks
{
    public static void Run()
    {
        static void Need(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("INK DRAFT " + message);
        }
        InkReward[] deck = [
            new(0, 100), new(1, 0), new(2, 0), new(3, 0), new(4, 0), new(5, 0, true)
        ];
        for (int seed = 0; seed < 200; seed++)
        {
            var d = new InkDraft(seed);
            var twin = new InkDraft(seed);
            var battle = new Random(seed);
            int initialBattleRoll = new Random(seed).Next();
            for (int i = 0; i < 16; i++)
            {
                int before = d.Misses;
                var offer = d.Open(deck, i + 2);
                var repeat = twin.Open(deck, i + 2);
                Need(offer.Rows.SequenceEqual(repeat.Rows), "seed drift");
                Need(offer.Rows.Count == 3 && offer.Rows[0] == 0 && offer.Rows.Distinct().Count() == 3, "three unique with preferred pick");
                Need(ReferenceEquals(offer, d.Open([], i + 2)), "banked offer changed on reopen");
                bool rare = offer.Rows.Contains(5);
                Need(!rare || d.Misses == 0, "shown rare must reset");
                Need(rare || d.Misses == before + 1, "miss should count once");
                if (before == 8) Need(rare, "hard pity");
                var fresh = d.Refresh(deck, i + 2);
                var twinFresh = twin.Refresh(deck, i + 2);
                Need(fresh != null && twinFresh != null && fresh.Rows.SequenceEqual(twinFresh.Rows), "seeded refresh");
                Need(fresh!.Rows.Contains(5) || d.Misses == (rare ? 0 : before + 1), "refresh added a miss");
                Need(d.Refresh(deck, i + 2) == null, "second refresh");
                d.Close(i + 2); twin.Close(i + 2);
                Need(d.Open([], i + 2).Rows.Count == 0, "empty deck fake reward");
            }
            Need(battle.Next() == initialBattleRoll, "external battle RNG changed");
        }
        int guaranteed = 0;
        for (int seed = 0; seed < 1000; seed++)
        {
            var d = new InkDraft(seed);
            for (int level = 2; level < 40; level++)
            {
                int before = d.Misses;
                var rows = d.Open(deck, level).Rows;
                if (before == 8)
                {
                    Need(rows.Contains(5) && d.Misses == 0, "100 percent pity did not show");
                    guaranteed++;
                }
                d.Close(level);
            }
        }
        Need(guaranteed > 0, "hard pity test never reached");
        var bank = new InkDraft(83);
        var first = bank.Open(deck, 2);
        var second = bank.Open(deck, 3);
        Need(ReferenceEquals(first, bank.Open([], 2)) && ReferenceEquals(second, bank.Open([], 3)), "two banked offers");
        Need(bank.Exclude(4) && !bank.Exclude(4) && bank.Exclude(3) && !bank.Exclude(2), "bounded unique banish");
        Need(bank.Open(deck, 4).Rows.All(id => id != 4 && id != 3), "banished entry drawn");
        int prior = bank.Misses;
        bank.Open(deck.Where(c => !c.Surprise), 5);
        Need(prior == bank.Misses, "no eligible surprise consumed pity");
        GD.Print("INK DRAFT PASS seeds=200 offers=3200");
    }
}
