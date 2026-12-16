using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // Physics fixtures in the real game. A movement trajectory copied to a video
    // editor cannot satisfy this: the gait and health values come from Step.
    void CheckMomentum()
    {
        const float dt=1f/60;
        duel=true;
        void Isolate()
        {
            ResetSword();
            // Keep the real foe, but hold its arrival while checking free movement.
            foes.Single().Arrival=30;
        }
        Isolate();
        heroForce=V.Left*5.4f;
        for(int i=0;i<14;i++)Step(dt,V.Zero,V.Back,false,false,0);
        Demand(hero.Position.X<-.2f && travel==0,"knockback counted as walking");

        Isolate();
        int slide=0;
        do
        {
            Step(dt,V.Right,V.Right,false,false,slide==0?Evade:0);
            Demand(travel==0,"evade counted as walking at "+slide);
            slide++;
        }while(dash>0 && slide<20);
        Demand(slide==11 && hero.Position.X>3f,"evade duration or distance changed");

        Isolate();
        float path=0, largestTurn=0;
        int rightSteps=0;
        for(int i=0;i<88;i++)
        {
            var start=hero.Position;
            var old=look;
            var drive=i<22?V.Right:i<40?V.Forward:i<55?V.Left:V.Zero;
            Step(dt,drive,i<55?drive:V.Left,false,false,0);
            path+=hero.Position.DistanceTo(start);
            largestTurn=Math.Max(largestTurn,old.AngleTo(look));
            Demand(!body.FlipH,"changed hands at "+i);
            if(i<22 && drive.Dot(gait)>1)rightSteps++;
        }
        Demand(rightSteps>12 && largestTurn<.34f,"turn snapped or never started");
        Demand(Math.Abs(path-travel)<.001f,"voluntary stride missed ground distance");
        Demand(gait.Length()<.001f && lean<.005f,"did not settle after braking");

        Isolate();
        hero.Position=new V(15.5f,0,0);
        for(int i=0;i<20;i++)Step(dt,V.Right,V.Right,false,false,0);
        Demand(travel==0 && lean<.005f,"pushing against a wall walked in place");

        ResetSword();
        hp=50;
        for(int i=0;i<300 && phase==Phase.Battle;i++)
            Step(dt,V.Zero,V.Back,false,false,0);
        Demand(phase==Phase.End && !won,"no natural defeat");
        for(int i=0;i<66;i++)AdvanceAftermath(dt);
        Demand(body.Scale.Y<.82f && body.Transparency<.62f && !body.FlipH,
            "defeat left the hero standing or removed the silhouette");
        Demand(foes.All(f=>f.Warning==null),"stale danger after defeat");
        ResetSword();
        Demand(body.Transparency==0 && body.Scale.Y>.98f && travel==0 && hp==400,
            "restart inherited a fallen pose");
        GD.Print($"SWORD walk path={path:F3} peakTurn={largestTurn:F3} dash={slide} defeat/restart");
        duel=false;
    }

    void CheckCrowdFooting()
    {
        const float dt=1f/60;
        duel=false;
        ResetSword();
        ClearField();
        hero.Position=V.Zero;
        Spawn(Enemy.Soldier);
        var a=foes.Single();
        a.Arrival=0;a.Life=1;a.Stun=.18f;
        a.Position=V.Right*1.6f;
        a.Push=V.Right*3.1f;
        float phaseBefore=a.Stride, before=a.Position.X;
        Advance(a,dt);
        Demand(a.Position.X>before && a.Stride==phaseBefore,"push generated a walking step");
        a.Stun=0;a.Push=V.Zero;
        a.Position=V.Right*1.14f;
        BeginThreat(a,V.Zero,.52f);
        var origin=a.Position;
        var shape=a.Mark;
        for(int j=0;j<25;j++)
        {
            Advance(a,dt);Separate();
            Demand(a.Mark==shape && a.Position==origin,"threat slid while charging");
            Demand(a.Body.Position.Length()<.015f,"the feet left their frozen position");
        }
        Spawn(Enemy.Wolf);
        var b=foes.Last();
        b.Arrival=0;b.Life=1;
        b.Position=a.Position+V.Right*.01f;
        for(int j=0;j<9;j++)Separate();
        Demand(a.Mark==shape && a.Position==origin,"separation moved a locked attacker");
        Demand(b.Position.DistanceTo(a.Position)>Pad(a)+Pad(b),"moving pair stacked");
        ClearField();
        hero.Position=new V(15.5f,0,8.91f);
        Spawn(Enemy.General);
        var trapped=foes.Single();
        trapped.Arrival=0;trapped.Life=1;
        trapped.Position=new V(15.5f,0,9);
        for(int k=0;k<22;k++)Separate();
        Demand(hero.Position==new V(15.5f,0,8.91f),"crowd auto-evaded for the player");
        float gap=trapped.Position.DistanceTo(hero.Position);
        Demand(gap>Pad(trapped)+.35f && trapped.Position==Limits(trapped.Position),"corner trap");
        GD.Print($"SWORD crowd gap={gap:F3} wind=locked forcedStride=0");
        ResetSword();
    }

    void CheckRouteIntents()
    {
        // Only this input-clock fixture holds arrivals; the recorded motion
        // route does not and therefore may be interrupted by an actual loss.
        duel=walkCase=standCase=false;
        motionTape=true;
        ResetSword();
        foreach(var f in foes)f.Arrival=99;
        List<int> releases=[];
        for(clockTick=0;clockTick<=416;clockTick++)
        {
            ReadTape(out V move,out V aim,out bool held,out int cmd);
            Step(1/60f,move,aim,held,false,cmd);
            if(stroke.Rank>0)releases.Add(clockTick);
        }
        Demand(releases.SequenceEqual(new[]{116,150,188,264,298,336,413}),
            "tap/hold route: "+string.Join(",",releases));
        GD.Print("SWORD route tap=116/150/188 hold=264/298/336 heavy=413");
        motionTape=false;
        ResetSword();
    }
}
