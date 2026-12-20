using System;
using Godot;

namespace LingguanInk;

internal static class V13HuifengChecks
{
    internal static int Run()
    {
        int n=0;
        void Check(bool condition,string label)
        { if(!condition) throw new InvalidOperationException("回锋: "+label); n++; }
        static V13Arena New(bool b=true,bool large=false)=>new(6307,V13School.Huifeng,b,large);
        static V13Huifeng School(V13Arena a)=>(V13Huifeng)a.Form(V13School.Huifeng);
        static EnemyState Dummy(V13Arena a,Vector2 p,int id)
        {
            var e=new EnemyState{Id=id,Pos=a.Hero.Pos+p,Kind=EnemyKind.Brute,Hp=3000,MaxHp=3000,Radius=9};
            a.World.Enemies.Add(e);return e;
        }
        static void Step(V13Huifeng f,int count)
        { for(int i=0;i<count;i++) f.Tick(V13Arena.Dt); }
        var east=Vector2.Right;
        var a=New();var f=School(a);
        var e=Dummy(a,new(165,0),5001);
        Check(!f.Act(ActionSlot.Heavy,V13Gesture.Press,east)&&a.Ready(ActionSlot.Heavy),"empty recall no cost/window");
        Check(f.Act(ActionSlot.Light,V13Gesture.Press,east)&&f.DrawnBlades==2&&f.ActiveBundles==1,"starter is small, one contact lane");
        Step(f,100);
        Check(f.OutHits==1&&f.BackHits==1&&f.ActiveBundles==0&&e.Hp<e.MaxHp,"one foe, exactly one hit on each leg, two swords");
        Check(f.Stored==0&&!f.Act(ActionSlot.Flying,V13Gesture.Press,east)&&!f.Act(ActionSlot.Ultimate,V13Gesture.Press,east),"B remains only L/R plus shared dash");

        a=New(large:true);f=School(a);
        f.Act(ActionSlot.Light,V13Gesture.Press,east);
        Check(f.ActiveBundles==4&&f.DrawnBlades==36,"grown 36 blades = four real bundles, not 36 damage rolls");
        // At hand all four short sheaves overlap one large body; every sheaf
        // pays once each direction, even as overlapping for multiple frames.
        e=Dummy(a,new(55,0),5002); e.Radius=42;
        Step(f,100);
        Check(f.OutHits==4&&f.BackHits==4,"mature per-bundle leg cap");

        a=New();f=School(a);
        var crossing=Dummy(a,new(125,82),5003);
        var oldLane=Dummy(a,new(125,0),5004);
        f.Act(ActionSlot.Light,V13Gesture.Press,east);Step(f,23);
        Check(oldLane.Hp<oldLane.MaxHp&&crossing.Hp==crossing.MaxHp,"outbound ray does not target off-axis foe");
        float oldAfter=oldLane.Hp;
        Check(f.Act(ActionSlot.Heavy,V13Gesture.Press,Vector2.Left),"early recall doesn't need cursor on sword");
        Check(a.TryBlock(V12Hazard.Charge,east,10),"actual committed threat met by early guard");
        a.Hero.Pos+=new Vector2(0,155);Step(f,60);
        Check(crossing.Hp<crossing.MaxHp&&oldLane.Hp==oldAfter&&f.ActiveBundles==0,"moving the body changes paid return lane");

        a=New();f=School(a);
        V13InputCommand[] press=[new(ActionSlot.Light,V13Gesture.Press,east)];
        V13InputCommand[] held=[new(ActionSlot.Light,V13Gesture.Held,east)];
        a.Tick(Vector2.Zero,press);
        int last=0,longest=0,events=f.FlightsSent;
        for(int i=1;i<=240;i++)
        {
            a.Tick(Vector2.Zero,held);
            if(f.FlightsSent!=events){longest=Math.Max(longest,i-last);last=i;events=f.FlightsSent;}
        }
        Check(events>=16&&longest<=15&&a.Accepted[(int)ActionSlot.Flying]==0,"4s continuously held: no empty-latch, E or refire gap");
        a.CancelInput();
        for(int i=0;i<24;i++)a.Tick(Vector2.Zero,held);
        Check(f.FlightsSent==events,"lost focus/stale level must not fire");
        a.Tick(Vector2.Zero,press);
        Check(f.FlightsSent==events+1,"fresh press after boundary recovers");

        a=New(false); f=School(a);a.Hero.Intent=100f;
        Check(!f.Act(ActionSlot.Ultimate,V13Gesture.Press,east)&&a.Hero.Intent==100&&a.Ready(ActionSlot.Ultimate),"intent alone cannot invent a group");
        e=Dummy(a,new(75,0),5005);e.Radius=38;
        Check(f.Act(ActionSlot.Flying,V13Gesture.Press,east)&&f.ActiveBundles==5,"E opens a wide fan from an empty field");
        Step(f,100);
        Check(f.Stored>=2,"confirmed fan catches become visible stock");
        a.Hero.Intent=54;
        Check(!f.Act(ActionSlot.Ultimate,V13Gesture.Press,east)&&a.Ready(ActionSlot.Ultimate)&&a.Hero.Intent==54,"underfunded Q keeps group and cooldown");
        a.Hero.Intent=55;
        var north=Dummy(a,new(0,-185),5006);
        Check(f.Act(ActionSlot.Ultimate,V13Gesture.Press,east)&&a.Hero.Intent==0&&f.ActiveBundles==1,"Q spends 55 once and releases existing group in packets");
        a.SetAim(Vector2.Up);Step(f,32);
        Check(north.Hp<north.MaxHp,"direction after Q steers the next real group");
        Check(f.Act(ActionSlot.Heavy,V13Gesture.Press,east),"released Q can still be recalled");
        Step(f,95);
        Check(a.Hero.Intent==0&&f.ActiveBundles==0,"Q cannot recursively fill sword intent or strand remote bodies");

        a=New(false);f=School(a); e=Dummy(a,new(53,0),5007);
        a.Hero.DashTimer=.10f;f.Act(ActionSlot.Dash,V13Gesture.Press,east);
        Step(f,1);Check(e.Hp==e.MaxHp,"dash tail never hits ahead of actual body");
        for(int i=0;i<5;i++){ a.Hero.Pos+=east*14; if(i==4)a.Hero.DashTimer=0;Step(f,1); }
        var paid=e.Hp;Step(f,18);
        Check(paid<e.MaxHp&&e.Hp==paid,"whole lingering dash trace pays each body once");
        f.Remove(ActionSlot.Dash);
        Check(f.Objects==0,"removing a source silently cleans its lane");
        return n;
    }
}
