using Godot;
using System;
using System.Linq;

namespace LingguanInk;

// Same geometry and actual E input for every build. Only the slotted pursuit,
// the caller's stance, or the fire already present changes between comparisons.
internal static class V12BuildTacticsChecks
{
    private static void Check(bool value,string message)
    { if(!value) throw new InvalidOperationException("V12 pursuit: "+message); }

    internal static string Run()
    {
        int west=Strike(1,new(-260,0)),north=Strike(1,new(0,-260));
        int thunder=Strike(4,new(-260,0)),lantern=Strike(7,new(-260,0));
        var ignite=Strike(7,new(-260,0),sourceLit:false);
        var reverse=Strike(7,new(-260,0),reverse:true);
        GD.Print($"V12 PURSUIT target IDs: edge left/north={west}/{north}; thunder={thunder}; lamp transfer/seed={lantern}/{ignite}");
        Check(west==11 && north==12,"the echo must take the line back to the moving swordswoman; left/north="+west+"/"+north);
        Check(thunder==13,"thunder must finish the frail enemy even across the return line");
        Check(lantern==14 && ignite==10 && reverse==14,"a lit enemy passes fire to a fresh neighbor; otherwise seed the original target");
        Check(Strike(1,new(-260,0),low:true)==west && Strike(4,new(-260,0),low:true)==thunder &&
            Strike(7,new(-260,0),low:true)==lantern,"targeting changes under low FX");
        Check(Strike(1,new(-260,0),slot:ActionSlot.Heavy)==-1,"a pursuit on recall must not pay on a steer");
        CheckRecommendations();
        CheckSnapshots();
        CheckCatalog();
        return "steer: echo follows left/north stance; thunder hunts wounded; fire seeds or spreads; low FX identical";
    }

    private static void CheckRecommendations()
    {
        foreach(var school in Enum.GetValues<SwordSchool>())
        {
            int starter=InkCards.Starter(school), partner=InkCards.Partner(starter);
            var m=new SwordManual();m.BeginCards(school);
            static int Recommendation(SwordManual m)
            {
                var offers=new V12GrowthRun(97);offers.RecordLevel(2);offers.SetSafe(true);
                Check(offers.OpenRewards(V12GrowthService.Catalog(m,offers)),"open an actual growth offer");
                return offers.Offer!.Rows[0];
            }
            Check(Recommendation(m)==partner,"unchanged normal opening supports pursuit");
            Check(m.MoveCard(starter,ActionSlot.Dash),"choose a dash-centered opening");
            Check(Recommendation(m)==starter,"the support row ignored a deliberate shift away from auto");
            Check(V12BuildBook.Acquire(m,starter) && Recommendation(m)==partner,"second rank wants the evolution partner");
            Check(V12BuildBook.Acquire(m,partner) && Recommendation(m)==starter,"then complete the move-attached mastery");
            Check(V12BuildBook.Preview(m,starter).Action.Contains("沿身法再布一处"),"candidate card does not explain its new action");
            Check(V12BuildBook.Acquire(m,starter) && m.IsEvolved(starter) && !V12BuildBook.AutoReady(m),"manual path should not auto-equip a new opener");
        }
    }

    private static void CheckSnapshots()
    {
        var m=new SwordManual();m.BeginCards(SwordSchool.Lantern);
        var valid=m.V12CaptureBuild();var bad=valid with {Slots=[[6],[],[],[],[6]]};
        Check(SwordManual.V12IsValidBuild(valid) && !SwordManual.V12IsValidBuild(bad) &&
            !SwordManual.V12IsValidBuild(null) && !m.V12RestoreBuild(bad) && m.RankOf(6)==1,"archive validation mutated or accepted duplicate");
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<10000;i++)if(!SwordManual.V12IsValidBuild(valid))throw new InvalidOperationException();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        Check(bytes==0,"snapshot read-only validation allocated: "+bytes);
    }

    private static void CheckCatalog()
    {
        for(int id=0;id<InkCards.RewardCount;id++)
        {
            var m=new SwordManual();m.BeginCards(InkCards.IsCard(id)?InkCards.School(id):SwordSchool.ReturnEdge);
            Check(V12BuildBook.Verb(id).Length>0,"missing catalog entry "+id);
            if(!InkCards.IsCard(id))continue;
            if(m.RankOf(id)==0)Check(V12BuildBook.Acquire(m,id),"catalog acquisition "+id);
            foreach(var slot in Enum.GetValues<ActionSlot>())
            {
                var preview=V12BuildBook.Preview(m,id,slot);
                Check(preview.Slot==slot && preview.Action.StartsWith(V12GrowthService.SlotName(slot),StringComparison.Ordinal) &&
                    !string.IsNullOrWhiteSpace(preview.Link),"missing action or link explanation "+id+"/"+slot);
            }
            Check(V12BuildBook.Acquire(m,id) && V12BuildBook.Acquire(m,id),"mastery not reachable "+id);
            int partner=InkCards.Partner(id);
            if(m.RankOf(partner)==0)
                Check(V12BuildBook.Preview(m,partner).Action.Contains("进化"+InkCards.Name(id)) &&
                    V12BuildBook.Acquire(m,partner),"offer hides the mastery unlocked in another card "+id);
            Check(m.IsEvolved(id) && V12BuildBook.Links(m,id).Contains("已进化"),"wrong evolution feedback "+id);
        }
    }

    private static int Strike(int pursuit,Vector2 hero,bool sourceLit=true,bool reverse=false,
        bool low=false,ActionSlot slot=ActionSlot.Flying)
    {
        var r=V12Run.BeginPractice(new(),97,InkCards.School(pursuit));
        var sim=r.Sim; var w=sim.World;w.LowVfx=low;w.Hero.Pos=hero;w.Hero.CritChance=0;w.Enemies.Clear();
        Check(V12BuildBook.Acquire(w.Manual,pursuit),"fixture acquisition");
        if(slot!=ActionSlot.Flying)Check(w.Manual.MoveCard(pursuit,slot),"fixture slot");
        static EnemyState Enemy(int id,Vector2 pos,float hp,bool lit) => new(){
            Id=id,Kind=EnemyKind.Wisp,Pos=pos,Hp=hp,MaxHp=1000,Radius=12,BurnTimer=lit?2:0};
        var enemies=new[]{Enemy(10,Vector2.Zero,1000,sourceLit),Enemy(11,new(-114,0),900,true),
            Enemy(12,new(0,-114),900,true),Enemy(13,new(-80,75),200,true),Enemy(14,new(60,55),1000,false)};
        w.Enemies.AddRange(reverse?enemies.Reverse():enemies);
        var pos=new Vector2(0,48);
        sim.V12Swords.Blades[0].Leg(V12BladePhase.Hover,pos,pos,ActionSlot.Light,false,0);
        for(int tick=0;tick<10;tick++)
            sim.V12SwordTick(1f/60,tick==0?new V12SwordInput(Vector2.Zero,SteerPressed:true):default);
        Check(r.Facts.PaidHits==1 && sim.Meter.Damage[(int)HitSource.Flying]==45,"one physical contact required");
        int recipient=-1;float[] expected=[955,900,900,200,1000];
        for(int i=0;i<enemies.Length;i++)
            if(enemies[i].Hp<expected[i]){Check(recipient==-1,"more than one pursuit paid");recipient=enemies[i].Id;}
        if(pursuit==7 && recipient>=0)Check(enemies.Single(e=>e.Id==recipient).BurnTimer>2,"fire target must actually burn");
        return recipient;
    }
}
