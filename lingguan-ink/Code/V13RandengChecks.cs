using System;
using Godot;

namespace LingguanInk;

// Explicit fresh/unsaved host contract: never open or even locate a player profile.
internal static class V13RandengChecks
{
    internal static int Run(Func<bool, V13Arena> fresh)
    {
        int n = 0;
        static EnemyState Foe(V13Arena a, Vector2 offset, int id)
        {
            var e = new EnemyState { Id = id, Pos = a.Hero.Pos + offset, Radius = 5f,
                Hp = 3000, MaxHp = 3000, Speed = 100f, Kind = EnemyKind.Wisp };
            a.World.Enemies.Add(e);
            return e;
        }
        void Need(bool ok, string note)
        {
            if (!ok) throw new InvalidOperationException("V13 燃灯: " + note);
            n++;
        }
        static void Steps(V13Randeng f, int count)
        { for (int i = 0; i < count; i++) f.Tick(1f/60f); }
        var aim = Vector2.Right;
        bool Act(V13Randeng f, ActionSlot slot) => f.Act(slot,V13Gesture.Press,aim);

        var a = fresh(true); var f = new V13Randeng(a); a.Hero.Hp = a.Hero.MaxHp - 40;
        var enemy = Foe(a, new Vector2(84, 26), 8890); // deliberately off direct wick
        float meter = a.Hero.Intent;
        Need(!Act(f,ActionSlot.Heavy) && a.Ready(ActionSlot.Heavy) && a.Hero.Intent == meter, "no field costs nothing");
        Need(!Act(f,ActionSlot.Flying) && !Act(f,ActionSlot.Ultimate) && !Act(f,ActionSlot.Dash) && f.Objects == 0, "B neutral/gated");
        Need(Act(f,ActionSlot.Light) && f.Objects == 1, "close forward splash");
        Need(!Act(f,ActionSlot.Heavy) && a.Ready(ActionSlot.Heavy), "oil has not ignited");
        Steps(f,45);
        Need(f.BurnTicks >= 2 && enemy.Hp < enemy.MaxHp && a.Hero.Intent == meter, "residents burn, DOT grants no sword intent");
        var hp = enemy.Hp; float heroHp = a.Hero.Hp;
        var center = a.Hero.Pos;
        a.Hero.Pos += new Vector2(420,0);
        Need(!Act(f,ActionSlot.Heavy) && f.Objects == 1 && a.Ready(ActionSlot.Heavy), "no global pool drain");
        a.Hero.Pos = center;
        Need(Act(f,ActionSlot.Heavy) && f.Objects == 0 && a.Hero.Hp > heroHp && !a.Ready(ActionSlot.Heavy) && f.Absorbed == 1, "local heal pays an actual zone");
        Steps(f,62);
        Need(enemy.Hp == hp && a.Hero.Intent == meter && f.RestoredHp > 3, "swallow stops ticks; no burst or free meter");

        a = fresh(false); f = new(a); a.Hero.Hp = a.Hero.MaxHp - 1;
        var x = Foe(a, new Vector2(75, 1), 8891);
        Need(Act(f,ActionSlot.Light) && x.Hp < x.MaxHp, "aimed wick is a real opener");
        var oldHp = x.Hp;
        x.Pos += new Vector2(0, 250);
        Steps(f,66);
        Need(x.Hp == oldHp, "no burn after leaving");
        Need(Act(f,ActionSlot.Heavy) && a.Hero.Hp == a.Hero.MaxHp && f.RestoredHp == 1f, "caps real healing");

        a = fresh(false); f = new(a); var far = Foe(a, new Vector2(208,0),8892);
        Need(Act(f,ActionSlot.Flying), "lantern");
        var pre = far.Pos; Steps(f,32);
        Need(far.Pos.DistanceTo(a.Hero.Pos) < pre.DistanceTo(a.Hero.Pos) - 40f, "lamp pulls from beyond pool");
        far.TelegraphTimer = 1f; pre = far.Pos; Steps(f,14);
        Need(far.Pos == pre, "lantern preserves committed hazard origin");
        a.Hero.Intent = 54f;
        Need(!Act(f,ActionSlot.Ultimate) && a.Hero.Intent == 54f && a.Ready(ActionSlot.Ultimate), "Q rejects before lock");
        a.Hero.Intent = 55f; Need(Act(f,ActionSlot.Ultimate) && a.Hero.Intent == 0f, "Q pays shared real intent");
        f.Remove(ActionSlot.Flying); Steps(f,240);
        Need(f.Objects == 1, "long domain survives removing a different source");
        f.Remove(ActionSlot.Ultimate);
        Need(f.Objects == 0 && a.Hero.Intent == 0f, "unequip does not refund");

        a = fresh(false); f = new(a);
        center = a.Hero.Pos; var lit = Foe(a, new Vector2(72,12),8893);
        var outside = Foe(a, new Vector2(72,76),8894);
        a.Hero.DashTimer = .12f; Act(f,ActionSlot.Dash);
        Need(!f.BurnCrossing(center + new Vector2(64,-59),center + new Vector2(64,59)), "trail not predicted");
        for (int i=1;i<=7;i++)
        {
            a.Hero.Pos = center + new Vector2(i*17,0);
            if (i==7) a.Hero.DashTimer=0f;
            Steps(f,1);
        }
        Need(!f.BurnCrossing(center + new Vector2(-80,0),center + new Vector2(-45,0)), "collinear but separated endpoint");
        Need(!f.BurnCrossing(center + new Vector2(60,29),center + new Vector2(100,29)), "parallel beyond radius");
        Need(!f.BurnCrossing(center + new Vector2(60,-70),center + new Vector2(60,-35)), "infinite wires must miss");
        meter = a.Hero.Intent; oldHp = lit.Hp;
        Need(f.BurnCrossing(center + new Vector2(64,-95),center + new Vector2(64,95)), "real centerline intersection");
        Need(f.Crossings == 1 && f.Objects == 0 && lit.Hp < oldHp && outside.Hp == outside.MaxHp && a.Hero.Intent == meter, "one extension along consumed lane only");
        Need(!f.BurnCrossing(center + new Vector2(64,-95),center + new Vector2(64,95)), "no double claim");
        a = fresh(false); f = new(a);
        var linger = Foe(a,new Vector2(84,26),8895);
        var doomed = Foe(a,new Vector2(83,25),8896); doomed.Hp = 1;
        meter = a.Hero.Intent;
        Act(f,ActionSlot.Light); Act(f,ActionSlot.Flying); Steps(f,22);
        Need(doomed.Dead && a.Hero.Intent == meter, "even a lethal derived burn must not grant intent");
        Need(f.BurnTicks == 2 && linger.Hp == linger.MaxHp - 14f, "two overlapping fields cause one damage packet per foe per beat");
        return n;
    }
}
