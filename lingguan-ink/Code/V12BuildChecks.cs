// Module fixture: real deck, real HP and battle meter; no player profile read or written.
using Godot;
using System;
using System.Linq;
using System.Text.Json;

namespace LingguanInk;

public static class V12BuildChecks
{
    private static void Assert(bool pass, string reason)
    {
        if (!pass) throw new InvalidOperationException("V12 build: " + reason);
    }

    private static EnemyState Mob(int id, float x, float hp = 240)
        => new() { Id = id, Kind = EnemyKind.Wisp, Pos = new Vector2(x, 0), Hp = hp, MaxHp = 240, Radius = 14 };

    public static string Run()
    {
        foreach (var school in Enum.GetValues<SwordSchool>())
        {
            var sim = new CombatSimulation(); sim.Reset();
            var m = sim.World.Manual; m.BeginCards(school);
            sim.World.Enemies.Clear(); sim.World.Enemies.Add(Mob(10, 100));
            sim.World.ManualOpen = false;
            Assert(m.EquippedCardCount == 1 && !sim.BuildAutoReady &&
                sim.V12BuildSuggest(0, false, 1, 0, 0, true) == null, "starter may not silently play");
            int starter = InkCards.Starter(school), hunt = (starter+4)%9, seal = (starter+8)%9;
            Assert(V12BuildBook.Acquire(m,hunt) && V12BuildBook.Acquire(m,seal), "cross-school cards available");
            Assert(!sim.BuildAutoReady,"novice pursuit and a guard do not automate the entire run after only two rewards");
            Assert(V12BuildBook.Acquire(m,hunt) && m.RankOf(hunt)==2,"second pursuit must be earned as a third real choice");
            Assert(m.EquippedSlot(hunt) == ActionSlot.Flying && m.EquippedSlot(seal) == ActionSlot.Heavy && sim.BuildAutoReady,
                "built automation has three live sockets");
            var intent = sim.V12BuildSuggest(24,false,1,0,0,false);
            Assert(intent is { Slot: ActionSlot.Light } && intent.Value.Target == sim.World.Enemies[0].Pos, "automaton uses issued resource and real enemy position");
            Assert(sim.V12BuildSuggest(48,true,1,0,0,false)==null && sim.V12BuildSuggest(49,false,1,0,0,false)==null, "manual holds routes");
            var threatened=sim.World.Enemies[0]; threatened.Kind=EnemyKind.Boss; threatened.BossPattern=1;
            threatened.TelegraphTimer=.19f;
            var evade=sim.V12BuildSuggest(96,false,1,0,0,false);
            Assert(evade is {Slot:ActionSlot.Dash} && evade.Value.Target.DistanceTo(threatened.Pos)>195f,
                "earned defensive command steers out of a visible boss slam");
            Assert(sim.World.Hero.DashCooldown==0 && sim.World.Hero.InvulnTimer==0, "a suggestion alone cannot grant invulnerability");
            Assert(m.MoveCard(seal,null) && !sim.BuildAutoReady, "unhooking recall cancels future automation");
            Assert(V12BuildBook.Acquire(m,starter) && V12BuildBook.Acquire(m,starter) && !V12BuildBook.Acquire(m,starter),
                "repeat upgrades not extra copies");
            Assert(m.EquippedCards(ActionSlot.Light).Count==1 && !m.IsEvolved(starter), "rank and sockets are separate from evolution");
            Assert(V12BuildBook.Acquire(m,InkCards.Partner(starter)) && m.IsEvolved(starter), "deterministic partner unlock");
            var dto=m.V12CaptureBuild(); var json=JsonSerializer.Serialize(dto);
            var split=new SwordManual();
            Assert(split.V12RestoreBuild(JsonSerializer.Deserialize<V12BuildSnapshot>(json)) &&
                JsonSerializer.Serialize(split.V12CaptureBuild())==json, "save/load retains ordered and unequipped cards and ranks");
            var bad = dto with { Slots = [[starter,starter],[],[],[],[]] };
            Assert(!split.V12RestoreBuild(bad) && JsonSerializer.Serialize(split.V12CaptureBuild())==json, "rejected duplicate placement does not mutate deck");
        }

        static (float a,float b,float c,float repeat,string chain) Pair(bool flip,bool low)
        {
            var sim=new CombatSimulation(); sim.Reset(); var w=sim.World; w.Hero.CritChance=0; w.Enemies.Clear(); w.Rng=new Random(259);
            w.ManualOpen=false; w.LowVfx=low;
            var m=w.Manual; m.BeginCards(SwordSchool.ReturnEdge);
            V12BuildBook.Acquire(m,3); m.MoveCard(3,ActionSlot.Light,flip ? 0 : 1);
            int observed=0;sim.V12BuildWitness=key=>{ Assert(key=="net","stable discovery ID"); observed++; };
            var a=Mob(10,100); var b=Mob(11,140); var c=Mob(12,245);
            w.Enemies.AddRange([a,b,c]); sim.V12BuildOnHit(1,ActionSlot.Light,a,a.Pos,false);
            var before=sim.Meter.Total; sim.V12BuildOnHit(1,ActionSlot.Light,a,a.Pos,false);
            Assert(observed==1,"witness only once on an actual paid link");
            return (a.Hp,b.Hp,c.Hp,sim.Meter.Total-before,sim.V12LastLink);
        }
        var x=Pair(false,false); var y=Pair(true,false);
        Assert(x.a!=y.a || x.b!=y.b || x.c!=y.c, "socket order changes who actually loses HP");
        Assert(x.repeat==0 && y.repeat==0, "same primary command cannot pay for its chain twice");
        Assert(x==Pair(false,true) && y==Pair(true,true), "low FX never changes targets, power, or chain outcome");
        Assert(!string.IsNullOrWhiteSpace(x.chain), "registered link comes from actually paid hits");
        static int PaidAcrossSlots(float gap, float offset)
        {
            var sim=new CombatSimulation(); sim.Reset(); var w=sim.World;
            w.Hero.CritChance=0; w.Enemies.Clear(); w.Manual.BeginCards(SwordSchool.ReturnEdge);
            V12BuildBook.Acquire(w.Manual,4); // Pursuit on steer, not Light.
            var a=Mob(1,100); var b=Mob(2,100+offset); w.Enemies.AddRange([a,b]);
            int witnessed=0; sim.V12BuildWitness=k=>{if(k=="net")witnessed++;};
            w.ElapsedTime=1f; sim.V12BuildOnHit(1,ActionSlot.Light,a,a.Pos,false);
            w.ElapsedTime+=gap; sim.V12BuildOnHit(2,ActionSlot.Flying,b,b.Pos,false);
            return witnessed;
        }
        Assert(PaidAcrossSlots(.7f,90)==1 && PaidAcrossSlots(1.3f,90)==0 && PaidAcrossSlots(.7f,300)==0,
            "cross-page link needs two close physical impacts inside the window");
        return $"V12 BUILD PASS: three earned recipes; shared manual reservation; safe snapshot; order A→B={x.a:F1}/{x.b:F1}/{x.c:F1} vs B→A={y.a:F1}/{y.b:F1}/{y.c:F1}; repeat=0; low FX identical";
    }
}
