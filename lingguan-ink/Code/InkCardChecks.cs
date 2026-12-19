using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkCardChecks
{
    internal static void Run()
    {
        static void Need(bool condition, string rule)
        { if (!condition) throw new InvalidOperationException("INK CARDS: " + rule); }
        Need(Enum.GetNames<ActionSlot>().Contains("Ultimate"), "absolute fifth slot is absent");
        var manual = new SwordManual();
        Need(manual.GetAll((ActionSlot)4).Count == 0, "ultimate starts plain");
        manual.BeginCards(SwordSchool.Thunder);
        Need(manual.RankOf(3) == 1 && manual.EquippedSlot(3) == ActionSlot.Light &&
             manual.GetAll(ActionSlot.Heavy).Count == 0 && !manual.CanAcquire(9), "starter/loadout leak");
        Need(manual.Acquire(3) && manual.RankOf(3) == 2, "duplicate did not rank");
        Need(manual.Acquire(3) && !manual.CanAcquire(3) && !manual.Acquire(3) && !manual.IsEvolved(3), "cap or premature evolution");
        Need(manual.Acquire(4) && manual.IsEvolved(3), "guaranteed evolution requires no reward RNG");
        Need(manual.MoveCard(3, ActionSlot.Dash) && manual.EquippedCardCount == 2 &&
            !manual.Has(ActionSlot.Light, SwordSchool.Thunder) && manual.Has(ActionSlot.Dash, SwordSchool.Thunder), "old socket retained passive");
        Need(manual.Acquire(0) && manual.ActiveLinks == 1 && manual.CanAcquire(9) && !manual.CanAcquire(10), "link eligibility");
        Need(manual.Acquire(9) && !manual.CanAcquire(9), "advanced link duplicate");
        Need(manual.MoveCard(0, null) && manual.ActiveLinks == 0 && manual.RankOf(0) == 1, "stale link or lost rank");
        Need(manual.MoveCard(0, ActionSlot.Ultimate) && manual.ActiveLinks == 1, "ultimate link");
        foreach (int id in new[]{1,2,5,6,7,8}) Need(manual.Acquire(id), "distinct card " + id);
        foreach (int id in new[]{0,1,2,3,4}) if (manual.EquippedSlot(id) != ActionSlot.Ultimate)
            Need(manual.MoveCard(id, ActionSlot.Ultimate), "fifth socket missing " + id);
        var previous = manual.EquippedSlot(5);
        Need(!manual.MoveCard(5, ActionSlot.Ultimate) && manual.EquippedSlot(5) == previous, "overflow destroyed source");
        Need(manual.MoveCard(4, ActionSlot.Ultimate, 0) && manual.EquippedCards(ActionSlot.Ultimate)[0] == 4, "within-slot reordering");
        Need(manual.ActiveLinks == 7 && manual.CanAcquire(12), "three-school link / optional debt");
        foreach (int id in new[]{-1,13,100}) Need(!manual.CanAcquire(id) && !manual.MoveCard(id, null), "out-of-range reward");
        manual.BeginCards(SwordSchool.Lantern);
        Need(!manual.CanAcquire(12) && manual.RankOf(9) == 0 && manual.EquippedCardCount == 1 && !manual.IsEvolved(3), "new run retained old ownership");
        TestCast();
        TestRealLinksAndPact();
        TestUltSnapshot();
        TestTravelAndWardCap();
        TestSoloStarter();
        GD.Print("INK CARDS PASS five sockets; distinct cards; mastery -> deterministic evolution; advanced and risk; cast effects");
    }

    private static void TestCast()
    {
        static (float Damage, int Scars, int Projectiles) Cast(SwordSchool school, bool mastery, ActionSlot slot, bool low = false)
        {
            var sim = new CombatSimulation();
            sim.Reset(); sim.Assist = sim.AutoSlash = sim.Reinforcements = false;
            var world = sim.World;
            world.Enemies.Clear(); world.LowVfx = low;
            var foe = new EnemyState { Id=900, Kind=EnemyKind.Boss, Hp=50000, MaxHp=50000,
                Pos = Vector2.Right * 100, Radius = 25, AttackCooldown=999 };
            world.Enemies.Add(foe); world.Hero.CritChance = 0;
            world.Manual.BeginCards(school);
            int id = InkCards.Starter(school);
            if (mastery) { world.Manual.Acquire(id); world.Manual.Acquire(id); }
            if (slot != ActionSlot.Light)
            {
                if (sim.MoveInkCard(id, slot)) throw new Exception("INK CARDS moved outside pause");
                world.ManualOpen = true;
                if (!sim.MoveInkCard(id, slot)) throw new Exception("INK CARDS cannot move when paused");
                world.ManualOpen = false;
            }
            world.Hero.Intent = world.Hero.MaxIntent;
            sim.Step(1.0/60, new InputFrame { AimDir=Vector2.Right, Move=slot==ActionSlot.Dash ? Vector2.Right : Vector2.Zero,
                LightPressed=slot == ActionSlot.Light, DashPressed=slot==ActionSlot.Dash, UltPressed=slot==ActionSlot.Ultimate });
            int minePeak=world.ThunderMines.Count;
            for (int i=0; i<35; ++i) { sim.Step(1.0/60, default); minePeak=Math.Max(minePeak,world.ThunderMines.Count); }
            return (50000-foe.Hp, world.Manual.CardBursts, minePeak);
        }
        var baseHit = Cast(SwordSchool.Thunder, false, ActionSlot.Light);
        var masteryHit = Cast(SwordSchool.Thunder, true, ActionSlot.Light);
        var lowHit = Cast(SwordSchool.Thunder, true, ActionSlot.Light, true);
        if (!(masteryHit.Damage > baseHit.Damage && masteryHit.Scars > baseHit.Scars && masteryHit == lowHit))
            throw new Exception($"INK CARDS mastery or low FX {baseHit} {masteryHit} {lowHit}");
        var travel = Cast(SwordSchool.Thunder, false, ActionSlot.Dash);
        if (travel.Projectiles <= baseHit.Projectiles) throw new Exception("INK CARDS moving thunder light -> dash produced no trail");
        var ult = Cast(SwordSchool.Lantern, true, ActionSlot.Ultimate);
        if (ult.Scars==0 || ult.Damage<=0) throw new Exception("INK CARDS no authored ultimate payload");
    }
    private static CombatSimulation BossPractice()
    {
        var sim=new CombatSimulation(); sim.Reset(); sim.Assist=sim.AutoSlash=sim.Reinforcements=false;
        var w=sim.World; w.Enemies.Clear(); w.Hero.CritChance=0;
        w.Enemies.Add(new EnemyState{Id=901,Kind=EnemyKind.Boss,Hp=50000,MaxHp=50000,Pos=Vector2.Right*100,
            Radius=26,AttackCooldown=999});
        return sim;
    }

    private static void TestRealLinksAndPact()
    {
        foreach (bool advanced in new[]{false,true})
        {
            var s=BossPractice(); var m=s.World.Manual;
            m.BeginCards(SwordSchool.ReturnEdge);
            m.Acquire(6); m.MoveCard(6,ActionSlot.Dash); // two different slots; no Flying-page trick
            if (s.Next!=Technique.Garden || advanced&&!m.Acquire(10)) throw new Exception("INK CARDS link discovery");
            s.World.Hero.ComboStep=3; s.World.Hero.ComboResetTimer=1;
            s.Step(1.0/60,new InputFrame{LightPressed=true,AimDir=Vector2.Right});
            int rings=0;
            for (int i=0;i<220;i++) { s.Step(1.0/60,default); rings=Math.Max(rings,s.World.FireRings.Count); }
            if (m.TriggeredLinks(1)!=1 || (rings>0)!=advanced || s.Meter.Damage[(int)HitSource.Garden]<=0)
                throw new Exception("INK CARDS link not actually cast, damaged, or upgraded: "+advanced);
        }
        foreach (float health in new[]{.5f,50f})
        {
            var s=BossPractice(); var m=s.World.Manual;
            m.BeginCards(SwordSchool.ReturnEdge); m.Acquire(0); m.Acquire(0); m.Acquire(1);
            m.MoveCard(1, ActionSlot.Light); m.Acquire(12);
            s.World.Hero.Hp=health; s.Step(1.0/60,new InputFrame{LightPressed=true,AimDir=Vector2.Right});
            float expected=health>1 ? health-2 : health;
            if(s.World.Hero.Hp!=expected) throw new Exception($"INK CARDS blood pact charged incorrectly {health} -> {s.World.Hero.Hp}");
        }
    }

    private static void TestUltSnapshot()
    {
        var s=BossPractice(); var w=s.World; var m=w.Manual;
        m.BeginCards(SwordSchool.ReturnEdge); m.Acquire(3); m.MoveCard(3,ActionSlot.Ultimate);
        w.Hero.Intent=w.Hero.MaxIntent;
        s.Step(1.0/60,new InputFrame{UltPressed=true,AimDir=Vector2.Right});
        w.ManualOpen=true; s.MoveInkCard(3,ActionSlot.Heavy); w.ManualOpen=false;
        for (int i=0;i<32;i++) s.Step(1.0/60,default);
        if(w.UltDrops.Count==0 || w.UltDrops.Any(drop=>drop.School!=SwordSchool.Thunder ||
            drop.AppliedSchools is not {Count:1} || drop.AppliedSchools[0]!=SwordSchool.Thunder))
            throw new Exception("INK CARDS mid-cast transfer re-authored already-launched Q");
    }

    private static void TestTravelAndWardCap()
    {
        var s=BossPractice(); var w=s.World; var m=w.Manual;
        m.BeginCards(SwordSchool.ReturnEdge); m.Acquire(1); m.MoveCard(1,ActionSlot.Heavy);
        var enemy=w.Enemies[0]; enemy.Pos=Vector2.Right*360;
        s.Step(1.0/60,new InputFrame{AimDir=Vector2.Right,HeavyPressed=true});
        if(enemy.Hp!=enemy.MaxHp || m.CardBursts!=0) throw new Exception("INK CARDS remote contact preceded blade travel");
        for(int i=0;i<42;i++) s.Step(1.0/60,default);
        if(enemy.Hp==enemy.MaxHp || m.CardBursts==0) throw new Exception("INK CARDS ranged contact never arrived");

        s=BossPractice(); w=s.World; m=w.Manual;
        m.BeginCards(SwordSchool.Thunder); m.Acquire(3); m.Acquire(3); m.Acquire(4); m.MoveCard(4,null);
        m.Acquire(5); m.MoveCard(5,ActionSlot.Flying); m.Acquire(12);
        for(int i=0;i<24;i++) w.ThunderMines.Add(new ThunderMineState{Pos=new Vector2(8500+i*100,13000),Duration=40,Radius=15});
        w.Hero.Hp=50; s.Step(1.0/60,new InputFrame{AimDir=Vector2.Right,FlyingPressed=true});
        for(int i=0;i<13;i++) s.Step(1.0/60,default);
        if(w.Hero.Hp!=50 || m.CardBursts!=0) throw new Exception("INK CARDS empty/full ward charged pact");
    }

    private static void TestSoloStarter()
    {
        if(!InkCards.SlotHint(3,ActionSlot.Dash).Contains("雷印") ||
           !InkCards.SlotHint(3,ActionSlot.Light).Contains("传导")) throw new Exception("INK CARDS portable card hides actual changed action");
        var s=BossPractice(); var w=s.World; w.Manual.BeginCards(SwordSchool.Thunder);
        for(int swing=0;swing<3;swing++)
        {
            w.Hero.AttackCooldown=0; w.Enemies[0].Pos=w.Hero.Pos+Vector2.Right*95;
            s.Step(1.0/60,new InputFrame{LightPressed=true,AimDir=Vector2.Right});
            if(w.Manual.CardBursts!=(swing==2?1:0)) throw new Exception("INK CARDS solo starter produced no third-hit discharge");
            for(int t=0;t<8;t++) s.Step(1.0/60,default);
        }
        w.Manual.Acquire(0);
        if(w.Manual.CardPriority(0)<=w.Manual.CardPriority(3)) throw new Exception("INK CARDS guarantee ignored recent pivot");
    }

}
