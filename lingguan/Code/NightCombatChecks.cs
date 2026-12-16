using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // --campaign-check --snow-campaign --snow-combat-check. The same battle
    // functions that consume live commands, not a second combat simulator.
    Foe SnowFixture()
    {
        ClearField();CampaignBattle=10;road=Road.General;phase=Phase.Battle;
        hp=PlayerHealth;hero.Position=V.Zero;ResetMotion();
        var f=MakeFoe(Enemy.General,V.Right*2,false,2000);
        Arrive(f,Road.General,0);
        ArmEncounter(f,10,0,6121);
        f.Post=null;f.Position=V.Right*2;f.Arrival=f.Delay=0;
        f.Angle=Mathf.Pi;foes.Add(f);
        cameraFocus=RoadView(hero.Position);camera.Position=cameraFocus+Eye;
        return f;
    }

    void CheckSnowEdges()
    {
        const float dt=1/60f;

        // 9 ticks = 150 ms. A tap can arrive during a paid hold and retain
        // its original direction, but a stale cut cannot fire after recovery.
        var marks=loom!.Marks;
        int end=(int)Math.Ceiling(marks[0].Length/dt-.00001);
        foreach(int early in new[]{9,10})
        {
            var c=new LoomClock(marks);
            for(int i=0;i<=end+2;i++)
            {
                bool queued=i==end+2-early;
                c.SnowTick(false,i==0 || queued,false,queued?V.Left:V.Right,dt,i==end-7 || i==end-6);
            }
            Demand(early==9?c.Started && c.Rank==2 && c.StartAim==V.Left:!c.Active,
                $"buffer lifetime offset {early}");
        }
        // The cut is consumed on the first non-dashing tick, not when
        // the final sliver of dash movement begins.
        foreach(int early in new[]{9,10})
        {
            var distant=SnowFixture();distant.Delay=99;distant.Position=V.Back*5;
            int free=(int)Math.Ceiling(.17f/dt);
            for(int t=0;t<=free;t++)
                Step(dt,V.Zero,V.Left,false,false,t==0?Evade:t==free-early?Cut:0,V.Right);
            Demand(early==9?sword.Started && sword.StartAim==V.Right:!sword.Active,
                $"post-dash tap lifetime offset {early}");
        }
        // A fresh dash edge cancels a local brace but cannot restore damage.
        var boss=SnowFixture();boss.Delay=90;
        for(int t=0;t<10;t++)
        {
            Step(dt,V.Zero,V.Right,false,false,t==0?Cut:0);
            if(sword.Contact)break;
        }
        float after=boss.Hp;
        Step(dt,V.Left,V.Left,false,false,Evade);
        Demand(impactTicks==0 && dash>0 && !sword.Active && boss.Hp==after && SnowBrace(boss)==2,
            "dash was eaten by hit stop or released the victim");

        // Direct and held pointers both reject a target behind the cursor.
        boss=SnowFixture();boss.Position=V.Back*.31f;
        var pointer=camera.UnprojectPosition(V.Forward*.45f);
        SetFieldPress(MouseButton.Left,pointer);
        var press=ReadViewportBattleAim(false,true,false,pointer,0,V.Zero);
        var held=ReadViewportBattleAim(false,true,false,pointer,0,V.Zero);
        Demand(press.Gesture is { } g && g.Dot(V.Forward)>.99f && held.Aim.Dot(V.Forward)>.99f &&
            !press.Assist && !held.Assist,"cursor reversed into the boss");
        var small=V.Right.Rotated(V.Up,Mathf.DegToRad(11));
        var large=V.Right.Rotated(V.Up,Mathf.DegToRad(13));
        Demand(SnowBearing(V.Right,small)==small && SnowBearing(V.Right,large)==V.Right,"oversize correction");

        // A blade cannot pull you into a committed danger, through an enemy
        // root, or across a locked edge. Each test drives the normal step.
        boss=SnowFixture();boss.Position=V.Right*4.72f;
        boss.Intent=NextIntent(boss);BeginThreat(boss,hero.Position,boss.Intent.Wind);
        for(int i=0;i<8;i++)Step(dt,V.Zero,V.Right,false,false,i==0?Cut:0);
        Demand(!boss.Mark.Contains(hero.Position) && hero.Position.X>=0,"lunge crossed a warning");
        boss=SnowFixture();boss.Position=V.Right*1.30f;boss.Delay=99;
        for(int i=0;i<8;i++)Step(dt,V.Zero,V.Right,false,false,i==0?Crush:0);
        Demand(boss.Position.DistanceTo(hero.Position)>=Pad(boss)+.38f,"lunge crossed target root");
        boss=SnowFixture();hero.Position=V.Right*19.9f;boss.Position=V.Right*20.6f;
        boss.Delay=99;
        // A posted or invalid out-of-bounds target cannot count as contact.
        float before=boss.Hp;
        boss.Intent=NextIntent(boss);BeginThreat(boss,hero.Position,boss.Intent.Wind);
        for(int i=0;i<8;i++)Step(dt,V.Zero,V.Right,false,false,i==0?Cut:0);
        Demand(hero.Position.X<=20 && boss.Hp==before && impactTicks==0,"hit beyond sealed wall");

        boss=SnowFixture();
        foreach(var move in new[]{NightMove.Sweep,NightMove.Seal,NightMove.Hook,NightMove.Sweep})
        {
            hero.Position=V.Zero;boss.Position=V.Right*2;boss.Delay=0;boss.Angle=Mathf.Pi;
            Advance(boss,dt);
            Demand(SnowMove(boss)==move && boss.Wind>0,"wrong second stanza");
            if(!SnowSecond(boss))boss.Hp=boss.Max*.5f;
            hero.Position=V.Left*7;
            for(int t=0;t<96 && !boss.Fired;t++)Advance(boss,dt);
            Demand(boss.Fired && hp==PlayerHealth,"release drift in phase sequence");
            boss.ReleaseTime=0;
        }
        // Death can occur on the very frame of a trade. Exit directly to
        // fall instead of rendering attack3 at age 0 for a single frame.
        boss=SnowFixture();boss.Delay=99;
        for(int t=0;t<10;t++)
        {
            Step(dt,V.Zero,V.Right,false,false,t==0?Cut:0);
            if(sword.Contact)break;
        }
        Demand(SnowBrace(boss)>0 && loom!.Action=="attack1","missing trade fixture");
        hp=0;won=false;phase=Phase.End;road=Road.Done;
        RestAfterFight();
        Demand(SnowBrace(boss)==0 && !sword.Active && loom!.Action=="fall" &&
            loom.SampleTime==0,"lethal contact left a stale blade or brace");
        GD.Print("SNOW FALL PASS trade=fall age=0 brace=0");
        GD.Print("SNOW EDGES PASS buffer=9/10 postdash=9/10 dash=cancel+leave cursor=11/13 hazard=block body=block wall=block phase=sweep:seal-hook-sweep");
    }

    void CheckSnowCombat()
    {
        const float dt=1/60f;
        try
        {
            foreach(bool heavy in new[]{false,true})
            foreach(bool miss in new[]{false,true})
            {
                var f=SnowFixture();
                f.Position=V.Right*(miss?6:2);f.Delay=99;
                int cut=heavy?Crush:Cut;
                for(int i=0;i<16;i++)
                {
                    Step(dt,V.Zero,V.Right,false,false,i==0?cut:0);
                    if(sword.Contact)break;
                }
                int ticks=miss?0:heavy?6:3;
                Demand(sword.Contact && stroke.Count==(miss?0:1),"wrong paid contact");
                Demand(impactTicks==ticks && SnowBrace(f)==ticks,"asymmetric contact hold");
                Demand(hero.Position.X is >=.3f and <=.6f,"no authored forward step");
                var clock=(LoomClock)sword;
                double age=clock.Age;
                if(!miss)
                {
                    float force=f.Recoil;
                    Hurt(f,1,V.Left);
                    Demand(f.Recoil==force && f.HitFrom.X>.9f,"echo stole the sword impact");
                    f.Intent=NextIntent(f);BeginThreat(f,hero.Position,f.Intent.Wind);
                    float life=f.Hp;
                    for(int i=1;i<=ticks;i++)
                    {
                        Step(dt,V.Zero,V.Right,false,false,0);
                        Demand(!sword.Contact && !sword.Sweeping && f.Hp==life,"duplicate impact");
                        Demand(SnowBrace(f)==ticks-i && impactTicks==ticks-i,"asymmetric wake");
                        Demand(Math.Abs(f.WindLength-f.Wind-dt*i)<.00001f,"stalled warning");
                        if(i<ticks)Demand(clock.Age==age && f.Recoil==force,"split hold");
                    }
                    Demand(clock.Age>age && f.Recoil<force,"hold failed to release");
                    Step(dt,V.Left,V.Left,false,false,Evade);
                    Demand(!sword.Active && dash>0 && protection==Protection.Dodge,"cancel swallowed");
                }
                GD.Print($"SNOW CONTACT heavy={heavy} miss={miss} brace={ticks} age={age:F3}");
            }
            foreach(bool phase2 in new[]{false,true})
            foreach(int pattern in new[]{0,1,3})
            foreach(int route in new[]{0,1,2,3})
            {
                var f=SnowFixture();
                f.Pattern=pattern;
                if(phase2)f.Hp=f.Max*.5f;
                f.Intent=NextIntent(f);BeginThreat(f,hero.Position,f.Intent.Wind);
                var mark=f.Mark;
                NightMove move=pattern==0?NightMove.Sweep:pattern==1?NightMove.Hook:NightMove.Seal;
                int ticks=move switch {NightMove.Sweep=>phase2?46:53,NightMove.Hook=>phase2?38:43,_=>phase2?58:65};
                Demand(SnowMove(f)==move && SnowSecond(f)==phase2 && mark.Contains(hero.Position),"wrong wind");
                if(!phase2)f.Hp=f.Max*.4f; // crossing half life does not retime this stroke
                if(route==1)hero.Position=V.Left*6;
                for(int i=0;i<ticks;i++)
                {
                    if(i==ticks-6 && route>=2)Protect(route==2?Protection.Dodge:Protection.Skill,.18f);
                    float u=SnowProgress(f);
                    Demand(!f.Fired && hp==PlayerHealth && mark==f.Mark && SnowSecond(f)==phase2,"drift before release");
                    Demand(Math.Abs(u-(float)i/ticks)<.00005f && SnowProgress(f,dt/2)>=u &&
                        SnowProgress(f,2*dt)<1 && SnowProgress(f)==u,"render affected commitment");
                    Advance(f,dt);
                }
                bool open=route==2 || (route==1 && move!=NightMove.Hook);
                Demand(f.Fired && f.Warning==null && SnowProgress(f)==1 &&
                    hp==PlayerHealth-(route==0?67:0) && (f.OpenTime>0)==open,"resolution diverged");
                float life=f.Hp;
                Hurt(f,20,V.Left,Light);Hurt(f,20,V.Left,Light);
                Demand(life-f.Hp==(open?45:40),"break must pay one sword only");
                GD.Print($"SNOW WIND move={move} second={phase2} ticks={ticks} path={route} hp={hp} open={open}");
            }
            CheckSnowEdges();
            GD.Print("SNOW COMBAT PASS");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
