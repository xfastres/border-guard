using Godot;
using System;

namespace LingguanInk;

internal static class V13MingleiChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const float dt=V13Arena.Dt;
        var east=Vector2.Right; var north=Vector2.Up;
        var l=ActionSlot.Light; var r=ActionSlot.Heavy; var e=ActionSlot.Flying; var q=ActionSlot.Ultimate;
        V13Arena Make(bool b=true) => new(13901,V13School.Minglei,modeB:b);
        static V13Minglei School(V13Arena arena) => (V13Minglei)arena.Form(V13School.Minglei);
        static void Wait(V13Arena a,ActionSlot slot)
        {
            for(int i=0;!a.Ready(slot)&&i<240;i++) a.Tick(Vector2.Zero,Array.Empty<V13InputCommand>());
        }
        static EnemyState Foe(V13Arena a,Vector2 pos)
        {
            var t=a.Spawn(EnemyKind.Brute,pos);
            t.Hp=t.MaxHp=2000; t.Speed=0; t.Radius=7; t.AttackCooldown=60;
            return t;
        }

        var a=Make(); var m=School(a);
        bool Cast(ActionSlot slot,Vector2 dir)=>m.Act(slot,V13Gesture.Press,dir);
        float intent=a.Hero.Intent;
        check(!Cast(r,east)&&a.Ready(r)&&a.Hero.Intent==intent&&m.Objects==0,"Minglei/empty-burst-free");
        check(!Cast(e,east)&&!Cast(q,east)&&!Cast(ActionSlot.Dash,east)&&m.Objects==0,"Minglei/B-neutral-dash-and-no-EQ");
        var start=a.Hero.Pos; var impact=Foe(a,start+east*150);
        check(Cast(l,east)&&!a.Ready(l)&&m.StakeCount==1&&m.PlacementHits==1&&impact.Hp<impact.MaxHp,"Minglei/directional-peg-hit");
        check(!m.Act(l,V13Gesture.Held,east)&&m.StakeCount==1,"Minglei/no-double-press-held");
        Wait(a,l);
        a.Hero.Pos=start+Vector2.Down*140;
        var waiting=Foe(a,start+new Vector2(150,70));
        var cross=Foe(a,start+new Vector2(120,70));
        var miss=Foe(a,start+new Vector2(120,-90));
        check(Cast(l,east)&&m.LinkCount==1,"Minglei/auto-link");
        float before=waiting.Hp, missHp=miss.Hp;
        m.Tick(dt); cross.Pos+=east*30; m.Tick(dt); cross.Pos+=east*30; miss.Pos+=east*60; m.Tick(dt);
        check(m.CrossHits==1&&cross.Hp<cross.MaxHp&&miss.Hp==missHp,"Minglei/two-sided-cross-only-inside-endpoints");
        for(int i=0;i<120;i++)m.Tick(dt);
        check(m.CrossHits==1&&waiting.Hp==before,"Minglei/no-dwell-ticks");
        cross.Pos-=east*60; m.Tick(dt);
        check(m.CrossHits==2,"Minglei/reverse-cross-works");
        float crossHp=cross.Hp;
        check(Cast(r,north)&&m.Objects==0&&m.LastConsumedStakes==2&&m.LastConsumedLinks==1&&
              waiting.Hp<before&&cross.Hp==crossHp&&m.BurstHits>0,"Minglei/burst-consumes-local-geometry-only");
        check(!Cast(r,north)&&m.Objects==0&&m.CrossHits==2,"Minglei/no-second-detonation");

        a=Make(); m=School(a); start=a.Hero.Pos;
        for(int i=0;i<=V13Minglei.Capacity;i++)
        {
            a.Hero.Pos=start+Vector2.Down*(60*i); Wait(a,l); Cast(l,east);
        }
        check(m.StakeCount==6&&m.LinkCount==5&&m.ReplacedOldest==1,"Minglei/bounded-oldest-replaced");
        Wait(a,l); a.Hero.Pos=start+Vector2.Up*1100;
        var ahead=Foe(a,a.Hero.Pos+north*150);
        check(m.Act(l,V13Gesture.Held,north)&&m.PlacementHits==1&&ahead.Hp<ahead.MaxHp&&
              m.LastStakePosition.DistanceSquaredTo(a.Hero.Pos+north*150)<.1f&&m.LinkCount==4&&
              m.DetachedDeployments==1&&m.DetachedImmediateHits==1,
              "Minglei/relocate-first-held-hits-forward-no-backtrack");

        a=Make(false);m=School(a);start=a.Hero.Pos;
        check(Cast(ActionSlot.Dash,east)&&m.StakeCount==1&&m.LastStakePosition==start&&a.Hero.Intent==55,
              "Minglei/C-dash-departure-peg-no-fee");
        check(Cast(e,east)&&m.StakeCount==4&&m.LinkCount==6&&!a.Ready(e),"Minglei/C-triangle-with-existing-peg");
        m.Remove(ActionSlot.Dash);
        check(m.StakeCount==3&&m.LinkCount==3&&m.BurstHits==0,"Minglei/remove-source-keeps-other-triangle");
        m.Remove(e);
        check(m.Objects==0&&m.LastConsumedStakes==0&&m.FireReactions==0,"Minglei/last-source-removal-silent");
        var near=Foe(a,start+east*80); var far=Foe(a,start+east*500);
        a.Hero.Intent=54;
        check(!Cast(q,east)&&a.Ready(q)&&a.Hero.Intent==54&&near.Hp==near.MaxHp,"Minglei/Q-unfunded");
        a.Hero.Intent=55;
        check(Cast(q,east)&&a.Hero.Intent==0&&!a.Ready(q)&&near.Hp<near.MaxHp&&far.Hp==far.MaxHp&&m.ResonanceHits==1,
              "Minglei/Q-real-charge-once-finite-self-resonance");

        // D: same triangle and two REAL accepted base dashes through its left
        // edge. The enemy at the far end of the trail is outside the primary net.
        foreach (bool learned in new[] {false,true})
        {
            a=Make(false); m=School(a); start=a.Hero.Pos;
            a.SetSafe(true); a.Reconfigure(ActionSlot.Dash,V13School.Randeng); a.SetSafe(false);
            var flame=(V13Randeng)a.Form(V13School.Randeng);
            a.FireLink=learned;
            Cast(e,east);
            for(int pass=0;pass<2;pass++)
            {
                a.Hero.Pos=start+new Vector2(-180,pass*8);
                a.Tick(Vector2.Zero,new[]{new V13InputCommand(ActionSlot.Dash,V13Gesture.Press,east)});
                for(int i=0;i<(pass==0?62:16);i++)a.Tick(Vector2.Zero,Array.Empty<V13InputCommand>());
            }
            var trailOnly=Foe(a,start+new Vector2(-150,5));
            int fields=flame.Objects;
            check(fields==2&&m.LinkCount==3&&Cast(r,east)&&m.Objects==0&&
                  m.FireReactions==(learned?1:0)&&flame.Crossings==(learned?1:0)&&
                  flame.Objects==fields-(learned?1:0)&&
                  (learned?trailOnly.Hp<trailOnly.MaxHp:trailOnly.Hp==trailOnly.MaxHp),
                  learned?"Minglei/D-two-crossing-trails-consume-extend-only-one":"Minglei/D-no-free-unlearned-extension");
        }

        float DetachedPower(bool oldCharged)
        {
            var arena=Make(); var wire=School(arena);
            arena.Hero.Pos=Vector2.Zero;
            wire.Act(l,V13Gesture.Press,east);Wait(arena,l);
            arena.Hero.Pos=Vector2.Down*120;
            wire.Act(l,V13Gesture.Press,east);
            var crossing=Foe(arena,new Vector2(120,56));
            wire.Tick(dt);
            if(oldCharged){crossing.Pos+=east*60;wire.Tick(dt);check(wire.CrossHits==1,"Minglei/local-initial-wire-actually-charged");}
            Wait(arena,l);
            arena.Hero.Pos=new Vector2(990,0);
            wire.Act(l,V13Gesture.Press,east);
            var detached=Foe(arena,wire.LastStakePosition);
            var inActualOldCable=Foe(arena,new Vector2(150,56));
            float hp=detached.Hp, earlier=inActualOldCable.Hp;
            wire.Act(r,V13Gesture.Press,east);
            check(earlier-inActualOldCable.Hp==(oldCharged?64:47),"Minglei/local wire pays own charge");
            return hp-detached.Hp;
        }
        check(DetachedPower(false)==26&&DetachedPower(true)==26,"Minglei/900px separated orphan never borrows old wire charge");

        // Endpoint continuation and same-side tangencies are not crossings,
        // even when the target paused on the wire for many simulation ticks.
        var line=new V13MingleiWire(new(1,Vector2.Zero,l),new(2,east*100,l));
        var steps = new[]{ new Vector2(45,12),new Vector2(45,0),new Vector2(45,1),
            new Vector2(45,12),new Vector2(220,15),new Vector2(220,-15),new Vector2(45,-15),new Vector2(45,15) };
        int n=0;
        for(int i=0;i<steps.Length;i++) if(line.Observe(314,steps[i],i)) n++;
        check(n==1,"Minglei/finite-sweep-tangent-extension");
    }
}
