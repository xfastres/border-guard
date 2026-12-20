using System;
using Godot;

namespace LingguanInk;

// A stationary training target isolates geometry. The real run callbacks and DamageEnemy
// account for the results, so no synthetic damage/event can satisfy the receipt.
internal static class V12SwordReceiptChecks
{
    const float Dt=1f/60;
    static void Require(bool value,string reason)
    { if(!value)throw new InvalidOperationException("V12 SWORD RECEIPTS: "+reason); }

    static V12Run Begin(bool low)
    {
        var r=V12Run.BeginPractice(new CombatSimulation(),8831,SwordSchool.ReturnEdge);
        var w=r.Sim.World;
        w.Enemies.Clear();w.Hero.CritChance=0;w.Hero.DamageMult=1;w.LowVfx=low;
        return r;
    }

    static EnemyState Enemy(CombatSimulation s,Vector2 offset)
    {
        var e=new EnemyState {Id=721, Kind=EnemyKind.Wisp, Pos=s.World.Hero.Pos+offset,
            Hp=200,MaxHp=200,Radius=10,AttackCooldown=99};
        s.World.Enemies.Add(e); return e;
    }

    static void Wait(CombatSimulation sim,int count)
    { for(int i=0;i<count;i++)sim.V12SwordTick(Dt,default); }

    static void Fire(CombatSimulation sim)
    {
        sim.V12SwordTick(Dt,new(sim.World.Hero.Pos+Vector2.Right*240,FirePressed:true));
        Wait(sim,32);
    }

    static float DualContact(bool low,bool catchOnly,bool withBook=false)
    {
        var r=Begin(low);var s=r.Sim;
        if(withBook) Require(s.World.Manual.MoveCard(InkCards.Starter(SwordSchool.ReturnEdge),ActionSlot.Heavy),
            "training card could not move to recall");
        int legacy=0,swept=0,catches=0;long returnedBy=0;
        s.V12SwordPaidDetailed+=(id,slot,e,contact,automatic,catchCut)=>{
            Require(slot==ActionSlot.Heavy&&!automatic&&id>0,"wrong detailed event");
            if(catchCut)catches++; else swept++;
        };
        s.V12SwordPaid+=(id,slot,e,contact,automatic)=>{
            Require(slot==ActionSlot.Heavy&&!automatic&&id>0,"wrong legacy event");
            if(returnedBy==0)returnedBy=id;
            Require(returnedBy==id,"same recall produced a new book action");
            legacy++;
        };
        Fire(s);
        var foe=Enemy(s,catchOnly?new(48,39):new(49,0));
        s.V12SwordTick(Dt,new(s.World.Hero.Pos,RecallPressed:true));
        Wait(s,30);
        var facts=r.Facts;
        int expected=catchOnly?1:2, returning=catchOnly?0:1, damage=catchOnly?32:84;
        GD.Print($"V12 SWORD RECEIPTS low={low} catchOnly={catchOnly} damage={200-foe.Hp} paid={facts.PaidHits} return={facts.ReturnHits} legacy={legacy}");
        float drawn=200-foe.Hp;
        Require((withBook?drawn>damage:drawn==damage) && facts.PaidHits==expected && legacy==expected &&
            catches==1 && swept==returning &&
            facts.ReturnHits==returning && s.V12Swords.Catches==1,
            "catch and swept return share a book action, not a separate return receipt");
        Require(Array.Exists(r.Growth.Capture().Witnesses,x=>x=="return-thread")==!catchOnly,
            "a stationary catch cut alone paid the return-footwork lesson");
        Require(s.V12ManualReturnProved==!catchOnly && !s.V12ManualSteerProved,
            "catch cut or unrelated command completed a manual proof");
        return drawn-damage;
    }

    static void ManualProof()
    {
        var s=Begin(false).Sim;
        Fire(s);
        var point=s.World.Hero.Pos+new Vector2(240,215);
        s.V12SwordTick(Dt,new(point,SteerPressed:true)); Wait(s,26);
        s.V12SwordTick(Dt,new(point,RecallPressed:true)); Wait(s,28);
        Require(s.V12Swords.Catches==1&&!s.V12ManualReturnProved&&!s.V12ManualSteerProved,
            "airborne E/K (caught with no hit) retired a lesson");
        foreach(bool auto in new[]{true,false})
        {
            s.V12SwordSafePoint();s.World.Enemies.Clear();Fire(s);
            var e=Enemy(s,new Vector2(240,110));
            if(auto)s.V12SwordTick(Dt,default,new V12SwordIntent(ActionSlot.Flying,point));
            else s.V12SwordTick(Dt,new(point,SteerPressed:true));
            Wait(s,26);
            Require(e.Hp==155&&s.V12ManualSteerProved==!auto&&!s.V12ManualReturnProved,
                "missed manual redirect or auto erroneously proved the lesson");
        }
        s.V12SwordSafePoint();
        Require(s.V12ManualSteerProved,"ordinary safe point reset a lesson within the same expedition");
        s.V12SwordReset();
        Require(!s.V12ManualSteerProved&&!s.V12ManualReturnProved,"fresh sword run inherited a lesson");
    }

    internal static void Run()
    {
        foreach(bool low in new[]{false,true}){
            DualContact(low,false);
            DualContact(low,true);
            var shared=DualContact(low,false,true);var catchAlone=DualContact(low,true,true);
            Require(Mathf.Abs(shared-catchAlone)<.001f && shared>0,
                "catch does not pay a valid book card, or paid its card a second time in the same action");
        }
        ManualProof();
    }
}
