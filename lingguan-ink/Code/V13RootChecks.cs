using System;
using Godot;

namespace LingguanInk;

internal static class V13RootChecks
{
    internal static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException("V13: "+why);}
    private static readonly V13InputCommand[] Empty=[];
    private static V13InputCommand Press(ActionSlot slot,Vector2? d=null)=>new(slot,V13Gesture.Press,d??Vector2.Right);
    private static V13InputCommand Release(ActionSlot slot)=>new(slot,V13Gesture.Release,Vector2.Right);
    private static EnemyState Foe(V13Arena a,Vector2 pos)
    {
        var e=a.Spawn(EnemyKind.Brute,pos); e.Hp=e.MaxHp=860;e.Speed=0;e.AttackCooldown=60;e.Radius=13;return e;
    }
    private static void Wait(V13Arena a,int steps)
    {
        for(int i=0;i<steps;i++)a.Tick(Vector2.Zero,Empty);
    }
    internal static void Run(bool basic)
    {
        foreach(var school in Enum.GetValues<V13School>())
            if(school!=V13School.Common){Basic(school);Relocation(school);}
        GuardAndDodge();
        EarlyReturn();

        var noProgress=new V13Arena(97,V13School.Duanyue,true);
        for(int i=0;i<16;i++)
        {
            var target=Foe(noProgress,noProgress.Hero.Pos);
            target.Hp=1;
            Need(noProgress.Hit(target,10,Vector2.Right,ActionSlot.Light),"failed real short-test kill");
        }
        Wait(noProgress,30);
        Need(noProgress.World.KillCount==16&&noProgress.Hero.Xp==0&&noProgress.Hero.Level==1&&noProgress.World.XpOrbs.Count==0,
            "isolated rehearsal ran full-expedition growth");
        var saturated=new V13Arena(97,V13School.Duanyue,true);
        var flood=new V13InputCommand[66];
        Array.Fill(flood,Release(ActionSlot.Heavy));
        flood[63]=Press(ActionSlot.Light);flood[64]=Release(ActionSlot.Light);
        saturated.Tick(Vector2.Zero,flood);
        Wait(saturated,50);
        var stance=(V13Duanyue)saturated.Form(V13School.Duanyue);
        Need(stance.ChargesReleased==1&&!stance.Charging&&saturated.WalkScale==1,"late release dropped by the real combat layer");
        GD.Print("V13 COMPLETE INPUT PASS | 66 ordered events reach the combat layer, no stuck charge");
        if(basic){GD.Print("V13 B GATE PASS | eight real left/right commands, same shared dash, no E/Q");return;}
        V13Replay.Run();
    }
    private static void Basic(V13School school)
    {
        var a=new V13Arena(97,school,true);
        var l=ActionSlot.Light;var r=ActionSlot.Heavy;
        a.Hero.Pos=Vector2.Zero;
        var initial=Foe(a,new Vector2(school==V13School.Duanyue?96:150,0));
        var oldHp=initial.Hp;
        a.Tick(Vector2.Zero,[Press(l),Release(l)]);
        Wait(a,25);
        Need(a.Accepted[0]>0&&initial.Hp<oldHp,$"{school} left did not produce real paid damage");
        oldHp=initial.Hp;
        if(school==V13School.Duanyue)
        {
            // Real geometry invokes DamageHero on the next enemy step, not a fake nearby trigger.
            var s=(V13Duanyue)a.Form(school);
            a.Tick(Vector2.Zero,[Press(r)]);
            Need(s.Guarding && s.Parries==0,"standing near an idle target gave free parry");
            var threat=a.Spawn(EnemyKind.Brute,a.Hero.Pos+Vector2.Right*75);
            threat.AttackCooldown=60;threat.Speed=0;threat.TelegraphTimer=.004f;
            threat.TelegraphDuration=.68f;threat.TelegraphTarget=threat.Pos;
            a.Tick(Vector2.Zero,[Release(r)]);
            Need(s.Parries==1&&a.Hero.Hp==120,"real front slam was not parried exactly once");
        }
        else if(school==V13School.Huifeng)
        {
            a.Tick(Vector2.Zero,[Press(r),Release(r)]);Wait(a,30);
            Need(a.Accepted[1]>0&&initial.Hp<oldHp,"early return did not pay its own pass");
        }
        else if(school==V13School.Minglei)
        {
            a.Tick(Vector2.Zero,[Press(r),Release(r)]);Wait(a,10);
            Need(a.Accepted[1]>0&&((V13Minglei)a.Form(school)).Objects==0&&initial.Hp<oldHp,"burst did not consume a true peg or pay geometry");
        }
        else
        {
            a.Hero.Hp=84;float previous=a.Hero.Hp;
            a.Tick(Vector2.Zero,[Press(r),Release(r)]);Wait(a,10);
            Need(a.Accepted[1]>0&&a.Hero.Hp>previous&&((V13Randeng)a.Form(school)).Absorbed==1,"fire lacked actual sacrificed healing");
        }
        a.World.Enemies.Clear();
        Wait(a,30);
        Vector2 start=a.Hero.Pos;float intent=a.Hero.Intent;
        a.Tick(Vector2.Up,[Press(ActionSlot.Dash,Vector2.Up),Press(ActionSlot.Flying),Press(ActionSlot.Ultimate)]);
        Wait(a,8);
        Need(a.Hero.Pos.DistanceTo(start)>100&&a.Hero.InvulnTimer>0&&Math.Abs(a.Hero.Intent-intent)<.001f&&a.Accepted[3]==0&&a.Accepted[4]==0,
            $"{school} B dash not free or unsupported E/Q paid");
        GD.Print($"V13 B STYLE school={school} accepted={string.Join(',',a.Accepted)} hits={a.Hits} damage={a.DamageDealt:F1} hp={a.Hero.Hp:F1}");
    }
    private static void Relocation(V13School school)
    {
        var a=new V13Arena(97,school,true);
        a.Hero.Pos=Vector2.Zero;
        var l=ActionSlot.Light;
        var old=Foe(a,new Vector2(125,0));
        a.Tick(Vector2.Zero,school==V13School.Duanyue?[Press(l),Release(l)]:[Press(l)]);
        for(int i=0;i<110;i++)a.Tick(Vector2.Down,Empty);
        Need(a.Hero.Pos.Length()>500,"relocation didn't reach the next fight");
        var next=Foe(a,a.Hero.Pos+Vector2.Right*(school==V13School.Duanyue?92:150));
        int tick=a.TickIndex;
        a.SetAim(Vector2.Right);
        for(int i=0;i<90 && next.Hp==next.MaxHp;i++)
        {
            var attacks=school==V13School.Duanyue
                ? (i%24==0?new[]{Press(l),Release(l)}:Empty)
                : new[]{new V13InputCommand(l,V13Gesture.Held,Vector2.Right)};
            a.Tick(Vector2.Zero,attacks);
        }
        Need(next.Hp<next.MaxHp,$"{school} could not hit a new direction after leaving field, without touching old objects");
        GD.Print($"V13 RELOCATION FIRST NEW TARGET school={school} distance={a.Hero.Pos.Length():F0} steps={a.TickIndex-tick} oldHp={old.Hp:F1} newDamage={next.MaxHp-next.Hp:F1}");
    }
    private static void EarlyReturn()
    {
        float Case(bool recall)
        {
            var a=new V13Arena(97,V13School.Huifeng,true);
            a.Hero.Pos=Vector2.Zero;
            a.Tick(Vector2.Zero,[Press(ActionSlot.Light)]);
            Wait(a,3);
            var enemy=a.Spawn(EnemyKind.Brute,new Vector2(75,0));
            enemy.Speed=0;enemy.AttackCooldown=60;enemy.TelegraphTimer=.004f;
            enemy.TelegraphDuration=.68f;enemy.TelegraphTarget=enemy.Pos;
            a.Tick(Vector2.Zero,recall?[Press(ActionSlot.Heavy)]:Empty);
            Need(!recall||a.Blocks==1,"early returning bundle did not protect against real flank slam");
            return a.Hero.Hp;
        }
        Need(Case(false)==86&&Case(true)==120,"payoffs of actual early return vs letting outbound continue");
        GD.Print("V13 REAL EARLY RECALL PASS | no recall slam 120→86, correct timed return 120→120");
    }
    private static void GuardAndDodge()
    {
        foreach(var school in new[]{V13School.Duanyue,V13School.Huifeng,V13School.Minglei,V13School.Randeng})
        {
            var a=new V13Arena(97,school,true);a.Hero.Pos=Vector2.Zero;
            var threat=a.Spawn(EnemyKind.Brute,new Vector2(80,0));
            threat.Speed=0;threat.AttackCooldown=60;threat.TelegraphTimer=.004f;
            threat.TelegraphDuration=.68f;threat.TelegraphTarget=threat.Pos;
            a.Tick(Vector2.Left,[Press(ActionSlot.Dash,Vector2.Left)]);
            Need(a.Hero.Hp==120&&a.World.Counter.Earned==1,$"{school} did not earn base dodge from actual slam");
            // The counter is manual and uses the declared light input, even for a charge-release style.
            Wait(a,12);
            a.Tick(Vector2.Zero,[Press(ActionSlot.Light),Release(ActionSlot.Light)]);
            Need(a.World.Counter.Casts==1,$"{school} had no base counter through supported controls");
        }
    }
}

public partial class V13Playtest
{
    private async void RunEntryCheck()
    {
        try
        {
            void KeyEvent(Key key,bool down) {
                using var evt=new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=down};
                GetViewport().PushInput(evt,true);
            }
            void Tap(Key key){KeyEvent(key,true);KeyEvent(key,false);}
            async System.Threading.Tasks.Task Frames(int n)
            {
                for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            await Frames(2);
            Tap(Key.Key3);await Frames(2);
            V13RootChecks.Need(_arena.Starter==V13School.Minglei&&_arena.TickIndex>0,"normal F6 scene did not switch school");
            // A single right press has already been consumed while still held.
            Tap(Key.J); await Frames(2);
            V13RootChecks.Need(_arena.Accepted[0]>0,"actual viewport J not accepted");
            KeyEvent(Key.K,true);await Frames(3);
            V13RootChecks.Need(_arena.Accepted[1]>0,"actual viewport K waited for release");
            KeyEvent(Key.K,false);
            Tap(Key.Key1);await Frames(2);
            KeyEvent(Key.J,true);await Frames(4);
            int before=((V13Duanyue)_arena.Form(V13School.Duanyue)).ChargesReleased;
            Tap(Key.Escape);int paused=_arena.TickIndex;
            KeyEvent(Key.J,false);await Frames(4);
            V13RootChecks.Need(_arena.TickIndex==paused,"paused entry keeps sim ticking");
            Tap(Key.Escape);await Frames(4);
            V13RootChecks.Need(((V13Duanyue)_arena.Form(V13School.Duanyue)).ChargesReleased==before,"released charge after pause");
            KeyEvent(Key.J,true);await Frames(2);
            Notification((int)NotificationApplicationFocusOut);
            KeyEvent(Key.J,false);Notification((int)NotificationApplicationFocusIn);
            await Frames(4);
            V13RootChecks.Need(((V13Duanyue)_arena.Form(V13School.Duanyue)).ChargesReleased==before,"lost focus released charge");
            Tap(Key.J);await Frames(3);
            V13RootChecks.Need(((V13Duanyue)_arena.Form(V13School.Duanyue)).ChargesReleased==before+1,"fresh input blocked after focus returned");
            _arena.World.HitstopTimer=0;await Frames(2);
            int paidBefore=_arena.Accepted[0];
            var filterButton=(Button)_tools.GetChild(1);
            var buttonPoint=filterButton.GetGlobalRect().GetCenter();
            using(var move=new InputEventMouseMotion{Position=buttonPoint,GlobalPosition=buttonPoint})GetViewport().PushInput(move,true);
            foreach(bool down in new[]{true,false})
            {
                using var click=new InputEventMouseButton{Position=buttonPoint,GlobalPosition=buttonPoint,Pressed=down,ButtonIndex=MouseButton.Left};
                GetViewport().PushInput(click,true);
            }
            await Frames(3);
            V13RootChecks.Need(_arena.Accepted[0]==paidBefore,"clicked UI as well as paying for a simultaneous sword");
            V13RootChecks.Need(_arena.Mono&&!_panel.Visible&&!_actors.Visible&&!_ground.Visible&&!_arena.World.ShowNumbers,"mono leaks school HUD or colored actor");
            Tap(Key.F8);await Frames(2);
            V13RootChecks.Need(_arena.Mono&&_anonymousMode&&!_panel.Visible&&!_answers,"anonymous view reveals order early");
            Tap(Key.R);await Frames(2);
            V13RootChecks.Need(_arena.TickIndex<12&&_arena.Hero.Hp==120,"rehearsal restart did not clear state");
            GD.Print("V13 ENTRY PASS | real scene keys and immediate K, pause/focus no stale charge, mono/anonymous/restart, isolated");
            GetTree().Quit(0);
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
