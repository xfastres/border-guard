// Module fixture: real deck, real HP and battle meter; no player profile read or written.
using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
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

    private static V12Run PhysicalRun(bool low)
    {
        var run=V12Run.BeginPractice(new(),97,SwordSchool.ReturnEdge);
        var w=run.Sim.World;
        w.Enemies.Clear(); w.Hero.Pos=Vector2.Zero; w.Hero.CritChance=0;
        w.LowVfx=low;
        return run;
    }

    private static string CheckOrderedCrossSlot()
    {
        static (string hint,int first,int second,float damage) Cast(bool reverse, bool low)
        {
            var r=PhysicalRun(low);var sim=r.Sim;var w=sim.World;
            V12BuildBook.Acquire(w.Manual,3);V12BuildBook.Acquire(w.Manual,4);
            var e=Mob(1,98,10000);e.MaxHp=e.Hp;w.Enemies.Add(e);
            if(reverse)
            {
                sim.V12Swords.SetCapacity(2);
                var p=new Vector2(180,0);
                sim.V12Swords.Blades[0].Leg(V12BladePhase.Hover,p,p,ActionSlot.Light,false,0);
            }
            int first=0;
            for(int i=0;i<40;i++)
            {
                w.ElapsedTime=1+i/60f;
                var command=i==(reverse?15:0)? new V12SwordInput(new(180,0),FirePressed:true)
                    :i==(reverse?0:15)? new V12SwordInput(new(50,0),SteerPressed:true):default;
                sim.V12SwordTick(1f/60,command);
                if(i==14)first=r.Facts.ChainHits;
            }
            Assert(r.Facts.PaidHits==2 && sim.Meter.Damage[(int)HitSource.Light]==42f &&
                sim.Meter.Damage[(int)HitSource.Flying]==45f,"cross-page fixture has two genuine inputs and contacts");
            return(V12BuildBook.Preview(w.Manual,4).Link,first,r.Facts.ChainHits-first,e.MaxHp-e.Hp);
        }
        var first=Cast(false,false);
        var reverse=Cast(true,false);
        Assert(first.first==1 && first.second==0 && Math.Abs(first.damage-159.02f)<.03f &&
            reverse.first==0 && reverse.second==2 && Math.Abs(reverse.damage-170.04f)<.03f,
            "measured ordered cross-page combat payoff changed");
        Assert(first==Cast(false,true) && reverse==Cast(true,true),"low FX does not change ordered links");
        Assert(first.hint.Contains("御剑 → 发剑") && !first.hint.Contains("发剑 → 御剑") &&
            first.hint.Contains("追霆") && first.hint.Contains("折影"),
            "preview advertised the wrong predecessor; not the first foreign card but the last live damage element: "+first.hint);
        return $"order {first.damage:F2}/{reverse.damage:F2}, follow-ups {first.second}/{reverse.second}";
    }

    private static string CheckUnpaidContact()
    {
        static (int contacts,float echo,float a,float b) Sweep(bool low,bool firstAlive)
        {
            var r=PhysicalRun(low);var sim=r.Sim;var w=sim.World;
            var first=Mob(1,85,firstAlive?240:1);
            var next=Mob(2,302);var last=Mob(3,540);
            w.Enemies.AddRange([first,next,last]);
            sim.V12SwordTick(1f/60,new(new(610,0),FirePressed:true));
            for(int i=0;i<35;i++)sim.V12SwordTick(1f/60,new());
            return(r.Facts.PaidHits,sim.Meter.Damage[(int)HitSource.Echo],next.Hp,last.Hp);
        }
        var dead=Sweep(false,false);
        var live=Sweep(false,true);
        Assert(dead.contacts==3 && live.contacts==3 && live.echo==19 && live.a==198 && live.b==198,
            "a genuinely paid opening contact must still use one proc for the entire command");
        Assert(dead==Sweep(true,false) && live==Sweep(true,true),"low FX does not change late socket payment");
        Assert(dead.echo==19 && dead.a==179 && dead.b==198,
            $"lethal first contact without a reachable card target must leave the one proc for the next hit (echo/B/C {dead.echo}/{dead.a}/{dead.b})");
        return $"lethal opener: one {dead.echo:F0} echo on second of {dead.contacts} contacts";
    }

    private static string CheckBloodPact()
    {
        var r=PhysicalRun(false);var s=r.Sim;var w=s.World;var m=w.Manual;
        foreach(int id in new[]{0,0,1,2,1,12}) Assert(V12BuildBook.Acquire(m,id),"blood pact earned after evolution");
        w.Hero.Hp=5;
        var e=Mob(2,110,10000);w.Enemies.Add(e);
        // Use the real V12 driver, not an artificial HP cost or cast.
        for(int i=0;i<140;i++)r.Step(1d/60,default);
        Assert(s.BuildAutoReady && s.Meter.AutoDamage[(int)HitSource.Echo]>0 && w.Hero.Hp==1,
            "blood pact is paid by hands-free runtime down to one HP");
        string hint=V12BuildBook.Preview(m,12).Action;
        Assert(hint.Contains("自动") && hint.Contains("1"),"blood pact must warn about automation and the HP floor: "+hint);
        return "no-input blood pact reaches 1 HP and warns before purchase";
    }

    private static string CheckPhysicalBoundaries()
    {
        static (int links,int contacts) Link(int gap)
        {
            var r=PhysicalRun(false);var s=r.Sim;var w=s.World;var m=w.Manual;
            V12BuildBook.Acquire(m,3);V12BuildBook.Acquire(m,4);
            w.Enemies.Add(Mob(1,50));
            w.ElapsedTime=0;
            s.V12SwordTick(1f/60,new(new(140,0),FirePressed:true));
            for(int i=0;i<14;i++)s.V12SwordTick(1f/60,new());
            int before=r.Facts.ChainHits;
            // Same contacts, with just the duration changed across the boundary.
            w.ElapsedTime=gap/60f;
            w.Enemies.Clear();w.Enemies.Add(Mob(2,125));
            m.MoveCard(3,null);m.MoveCard(4,null);m.MoveCard(0,ActionSlot.Flying);
            s.V12SwordTick(1f/60,new(new(95,0),SteerPressed:true));
            for(int i=0;i<15;i++)s.V12SwordTick(1f/60,new());
            return(r.Facts.ChainHits-before,r.Facts.PaidHits);
        }
        static (int contacts,float main,float extra) Burst(int count,bool low)
        {
            var r=PhysicalRun(low);var s=r.Sim;var w=s.World;var m=w.Manual;
            V12BuildBook.Acquire(m,3);m.MoveCard(3,ActionSlot.Ultimate);
            w.Enemies.Add(Mob(1,150,10000));w.Hero.Intent=69;
            s.V12Swords.SetCapacity(count);
            var p=new Vector2(75,0);
            foreach(var blade in s.V12Swords.Blades)blade.Leg(V12BladePhase.Hover,p,p,ActionSlot.Light,false,0);
            s.V12SwordTick(1f/60,new(new(210,0),BurstPressed:true));
            for(int i=0;i<24;i++)s.V12SwordTick(1f/60,new());
            return(r.Facts.PaidHits,s.Meter.Damage[(int)HitSource.Ult],s.Meter.Damage[(int)HitSource.Chain]);
        }
        Assert(Link(72)==(1,2) && Link(73)==(0,2),"1.2-second cross-page edge is inclusive, next beat is not");
        Assert(Burst(1,false)==(1,115f,34f) && Burst(4,false)==(4,460f,34f) &&
            Burst(4,true)==(4,460f,34f),"one or four real blades share exactly one paid socket per burst");
        return "72/73 beats 1/0 links, Q1/Q4 base 115/460 with one 34 socket each";
    }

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
        static (int,ActionSlot)[] SteerEconomy(bool moving, bool busy,float distance=120)
        {
            var sim=new CombatSimulation();sim.Reset();
            var w=sim.World; w.Hero.Pos=Vector2.Zero;w.Hero.CritChance=0;w.ManualOpen=false;
            var m=w.Manual; m.BeginCards(SwordSchool.ReturnEdge);
            V12BuildBook.Acquire(m,1);V12BuildBook.Acquire(m,2);V12BuildBook.Acquire(m,1);
            var enemy=Mob(10,distance,10000);w.Enemies.Clear();w.Enemies.Add(enemy);
            var live=new List<(int,ActionSlot)>();
            var rack=sim.V12Swords;int tick=0;
            sim.V12SwordAccepted=(slot,point,auto,serial)=>{
                live.Add((tick,slot));sim.V12BuildOnCommand(serial,slot,point,auto);
            };
            for(;tick<=60;tick++)
            {
                if(moving && tick>0 && tick%15==0) enemy.Pos+=new Vector2(52,0);
                var hint=sim.V12BuildSuggest(tick,false,rack.Ready,rack.Roaming,rack.Anchored,false);
                V12SwordIntent? command=hint is {} request && (!busy || tick!=15)
                    ?new(request.Slot,request.Target,request.RecallAll):null;
                sim.V12SwordTick(1f/60f,new(),command);
                Assert(rack.Capacity==1 && rack.Ready+rack.Roaming+rack.Anchored+rack.Returning==1,
                    "dispatch and any rejected suggestion share the same real blade");
            }
            Assert(distance<=120 || enemy.Hp<10000,"leave a valid outbound blade enough time to reach a distant target");
            return live.ToArray();
        }
        var idle=SteerEconomy(false,false);
        Assert(idle[0]==(0,ActionSlot.Light) && idle[1]==(15,ActionSlot.Heavy),
            "a stationary target should recall at the first no-op steer, not 30 frames later");
        var longFlight=SteerEconomy(false,false,620);
        Assert(longFlight[1]==(45,ActionSlot.Heavy),"recall follows completion of a long valid outbound route");
        var steering=SteerEconomy(true,false);
        Assert(steering[1]==(15,ActionSlot.Flying) && steering[2]==(30,ActionSlot.Flying) &&
            steering[3]==(45,ActionSlot.Heavy),"two duly accepted steers then real recall");
        var rejected=SteerEconomy(true,true);
        Assert(rejected[1]==(30,ActionSlot.Flying) && rejected[2]==(45,ActionSlot.Flying) &&
            rejected[3]==(60,ActionSlot.Heavy),"rejected suggestion must not consume an actual steer");
        static float DodgePastCrossfire(bool takeOver, bool low)
        {
            var r=V12Run.BeginPractice(new(),17,SwordSchool.ReturnEdge);
            var sim=r.Sim;var w=sim.World;sim.Invincible=false;w.LowVfx=low;
            w.Hero.Pos=Vector2.Zero; w.Hero.CritChance=0;w.Enemies.Clear();w.EnemyShots.Clear();
            foreach(int id in new[]{1,2,1}) V12BuildBook.Acquire(w.Manual,id);
            var brute=Mob(1,300,10000); brute.Kind=EnemyKind.Brute; brute.TelegraphTimer=.31f;
            brute.TelegraphDuration=.68f;brute.TelegraphTarget=brute.Pos;brute.Speed=0;brute.AttackCooldown=100;
            w.Enemies.Add(brute);w.EnemyShots.Add(new EnemyWaveShot{Pos=new(-80,0),Dir=Vector2.Right,
                Radius=16,Speed=340,Duration=1.35f,Damage=9});
            for(int i=0;i<34;i++)
                r.Step(1d/60,takeOver&&i==0
                    ?new InputFrame{AimWorld=new(0,-300),Move=Vector2.Up,DashPressed=true}:default);
            Assert(sim.Meter.Casts[(int)HitSource.Step]==1,"one real cooldown-bound dodge");
            return w.Hero.Hp;
        }
        Assert(DodgePastCrossfire(false,false)==120 && DodgePastCrossfire(false,true)==120 &&
            DodgePastCrossfire(true,false)==120,"automatic dodge considers its landing and coast past the invulnerability window");

        var special=V12Run.BeginPractice(new(),17,SwordSchool.ReturnEdge);
        var draft=new V12GrowthRun(10); draft.RecordLevel(2);draft.SetSafe(true);
        var book=special.Sim.World.Manual;
        V12BuildBook.Acquire(book,3);book.MoveCard(3,ActionSlot.Dash);
        Assert(draft.OpenRewards(V12GrowthService.Catalog(book)) && draft.Offer!.Rows.Contains(9),
            "seed10 legitimately earns a displayed mixed-school offer");
        var foreign=new CombatSimulation();foreign.Reset();foreign.World.Manual.BeginCards(SwordSchool.ReturnEdge);
        var orphaned=V12GrowthRun.Restore(draft.Capture());orphaned.SetSafe(true);
        Assert(orphaned.OpenRewards(V12GrowthService.Catalog(foreign.World.Manual))
            && orphaned.Offer!.Rows.Contains(9) && !V12GrowthService.Choose(orphaned,foreign,9),
            "a displayed link cannot be granted without owning its two schools");
        Assert(!V12GrowthService.Choose(draft,special.Sim,10),"never claim a reward not shown");
        draft.Close();book.MoveCard(3,null);draft.OpenBook();draft.Close();
        Assert(draft.OpenRewards(V12GrowthService.Catalog(book)) && draft.Offer!.Rows.Contains(9)
            && V12GrowthService.Choose(draft,special.Sim,9) && book.RankOf(9)==1 && book.EquippedSlot(3)==null
            && draft.Pending==0 && !V12GrowthService.Choose(draft,special.Sim,9),
            "a frozen earned reward stays claimable once after the owned school is shelved");
        var previewBook=new SwordManual();previewBook.BeginCards(SwordSchool.ReturnEdge);
        var crossPreview=V12BuildBook.Preview(previewBook,3);
        Assert(crossPreview.Slot==ActionSlot.Light && crossPreview.Link.Contains("同槽")
            && crossPreview.Link.Contains("折影") && !crossPreview.InReserve && previewBook.RankOf(3)==0,
            "reward preview predicts a real adjacent link without granting the card");
        V12BuildBook.Acquire(previewBook,1);V12BuildBook.Acquire(previewBook,2);
        var readyPreview=V12BuildBook.Preview(previewBook,1);
        Assert(readyPreview.Action.Contains("御剑") && readyPreview.Formation.Contains("成阵")
            && !V12BuildBook.AutoReady(previewBook),"next pursuit copy shows exactly what completes auto");
        V12BuildBook.Acquire(previewBook,1);V12BuildBook.Acquire(previewBook,5);
        var pinPreview=V12BuildBook.Preview(previewBook,5,ActionSlot.Light);
        Assert(pinPreview.Action.Contains("长按") && pinPreview.Link.Contains("同槽"),
            "a guard moved to launch previews paid adjacency and long recall");
        var lostPreview=V12BuildBook.Preview(previewBook,1,ActionSlot.Dash);
        Assert(lostPreview.Link.Contains("不续接") && lostPreview.Formation.Contains("停转"),
            "a dash trade-off never advertises a false nearby-strike link or hides loss of automation");

        var reserveBook=new SwordManual();reserveBook.BeginCards(SwordSchool.ReturnEdge);
        foreach(int id in new[]{1,2,3,5})
        { V12BuildBook.Acquire(reserveBook,id);reserveBook.MoveCard(id,ActionSlot.Light); }
        Assert(reserveBook.EquippedCards(ActionSlot.Light).Count==5,"fixture full launch page");
        var overflowPreview=V12BuildBook.Preview(reserveBook,6);
        Assert(overflowPreview.InReserve && overflowPreview.Action.Contains("已满") &&
            overflowPreview.Link.Contains("不触发") && reserveBook.RankOf(6)==0,
            "new card goes to reserve when its actual default page is already full");
        V12BuildBook.Acquire(reserveBook,6);
        Assert(reserveBook.EquippedSlot(6)==null && V12BuildBook.Preview(reserveBook,6).InReserve,
            "duplicate in reserve stays off the live actions even if rank advances");
        var crossSlot=V12BuildBook.Preview(reserveBook,7);
        Assert(crossSlot.Link.Contains("1.2 秒") && !crossSlot.Link.Contains("同槽"),
            "cross-slot preview is conditional on recent nearby real sword hits");
        if(OS.GetCmdlineUserArgs().Contains("--ink-v12-build-stress"))V12BuildMatrixChecks.Stress();
        if(OS.GetCmdlineUserArgs().Contains("--ink-v12-build-matrix"))V12BuildMatrixChecks.Run();
        string tactics=V12BuildTacticsChecks.Run();
        V12GrowthBanishChecks.Run();
        string r8=string.Join("; ",CheckOrderedCrossSlot(),CheckUnpaidContact(),CheckBloodPact(),CheckPhysicalBoundaries());
        return $"V12 BUILD PASS: three earned recipes; shared manual reservation; safe snapshot; order A→B={x.a:F1}/{x.b:F1}/{x.c:F1} vs B→A={y.a:F1}/{y.b:F1}/{y.c:F1}; repeat=0; low FX identical; {r8}; {tactics}";
    }
}
