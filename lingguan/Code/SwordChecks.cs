using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // --sword-verify: real scene resources, real Advance/Hurt path, no test-only damage formula.
    static void Demand(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("SWORD: " + message);
    }

    void CheckSword()
    {
        try
        {
            for (int i = 0; i < swordFrames.Length; i++)
                Demand(swordFrames[i].GetSize() == Vector2.One * 512, "bad art " + (i+1));
            CheckClock();
            CheckMomentum();
            CheckCrowdFooting();
            CheckSteel();
            CheckRouteIntents();
            CheckBattleInput();
            CheckProjectedInk();
            CheckBossRoutes();
            var aim = V.Back;
            foreach (bool round in new[] { false, true })
            {
                var area = new Danger(V.Zero, aim, 4.6f, round ? Mathf.Pi : MathF.Acos(.23f));
                Demand(area.Contains(V.Zero), "dead center hole");
                Demand(area.Contains(aim * 4.6f), "exact rim");
                Demand(!area.Contains(aim * 4.601f), "past rim");
                Demand(area.Contains(-aim) == round, "behind the shoulder");
                if (!round)
                {
                    Demand(area.Contains(aim.Rotated(V.Up, area.HalfArc - .001f)), "inner edge");
                    Demand(!area.Contains(aim.Rotated(V.Up, area.HalfArc + .001f)), "outer edge");
                }
                foreach (var (point, guard, hit) in new (V, Protection, bool)[] {
                    (V.Zero, Protection.None, true), (aim*4.598f, Protection.None, true),
                    (aim*4.602f, Protection.None, false), (-aim, Protection.None, round),
                    (V.Zero, Protection.Dodge, false), (aim, Protection.Wound, true),
                    (V.Zero, Protection.Skill, false)
                })
                {
                    ClearField();
                    Spawn(Enemy.General);
                    var foe = foes.Single();
                    foe.Siege = false;
                    foe.Arrival = 0;foe.Node.Show();foe.Body.Show();
                    foe.Position = V.Zero;
                    foe.Pattern = round ? 2 : 0;
                    hero.Position = V.Zero;
                    hp = 400;
                    invulnerable = 0;
                    protection = Protection.None;
                    if (guard != Protection.None) Protect(guard, .2f);
                    BeginThreat(foe, round ? V.Zero : aim, .025f);
                    var preview = foe.Mark;
                    hero.Position = point;
                    Advance(foe, 1/60f);
                    Demand(hp == 400 && foe.Mark == preview, "early or moving marker");
                    Advance(foe, 1/60f);
                    Demand(hp == (hit ? 333 : 400), $"boss {round} at {point} guard={guard}, hp={hp}");
                    Advance(foe, 1/60f);
                    Demand(hp == (hit ? 333 : 400), "second release");
                    GD.Print($"SWORD danger={(round ? "disc":"fan")} at={point} guard={guard} hp=400->{hp}");
                }
            }
            ClearField();
            Spawn(Enemy.General);
            var target=foes.Single();
            target.Arrival=0;target.Node.Show();target.Body.Show(); target.Position=V.Back*1.65f; target.Delay=999;
            hero.Position=V.Zero; hp=400; invulnerable=0; dash=0;
            ResetMotion();
            float before=target.Hp;
            List<int> contacts=[];
            for(int i=0;i<148;i++)
            {
                Step(1/60f,V.Zero,V.Back,true,false,0);
                if (target.Hp<before)
                {
                    Demand(sword.Frame==new[]{3,7,11}[contacts.Count],"health changed off the visible stroke");
                    contacts.Add(i); before=target.Hp;
                }
            }
            Demand(contacts.SequenceEqual(new[]{16,50,88}), "real hit cadence: "+string.Join(",",contacts));
            GD.Print("SWORD PASS 16 PNG; 148ticks; J held/tap/cancel; fan & disc; life damage=16,50,88");
            GetTree().Quit();
        }
        catch(Exception ex) {GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    void CheckProjectedInk()
    {
        duel=true;
        ResetSword();
        var foe=foes.Single();
        foe.Arrival=0;foe.Node.Show();foe.Body.Show();
        hero.Position=new V(6.34f,0,-3.5f);
        for(int n=0;n<16;n++)
        {
            body.Texture=swordFrames[n];
            body.Scale=new V(1.06f,.83f,1);
            body.Rotation=camera.Rotation+new V(0,0,(n-8)*.023f);
            var ink=ProjectionInk.On(body,camera.GlobalBasis.Z);
            foreach(var px in new[]{new Vector2(256,452),new Vector2(174,412),new Vector2(336,357),new Vector2(421,97)})
            {
                var p=body.ToGlobal(new V(px.X-256,452-px.Y,0)*body.PixelSize);
                var lifted=p+camera.GlobalBasis.Z*3.7f;
                Demand((ink.Uv(lifted)*512).DistanceTo(px)<.006f,"ink contact "+n);
            }
        }
        DrawSword();
        foe.Position=hero.Position+V.Back*1.50f;
        SortActors();
        Demand(body.RenderPriority<foe.Body.RenderPriority,"hidden hero must stay behind");
        Demand(ProjectionInk.On(body,camera.GlobalBasis.Z).Overlaps(foe.Body),"foreground gate");
        foe.Position=hero.Position+V.Forward*1.50f;
        SortActors();
        Demand(body.RenderPriority>foe.Body.RenderPriority,"normal foreground order");
        foe.Position=hero.Position+V.Right*9f;
        Demand(!ProjectionInk.On(body,camera.GlobalBasis.Z).Overlaps(foe.Body),"off-axis gate");
        GD.Print("SWORD depth 16x4 projection; foreground, behind & separated");
        duel=false;ResetSword();
    }

    void CheckBossRoutes()
    {
        foreach(bool walk in new[]{false,true})
        {
            duel=true;standCase=!walk;walkCase=walk;
            ResetSword();
            Foe foe=foes.Single();
            int attacks=0;
            for(int i=0;i<660 && attacks<3;i++)
            {
                ReadTape(out V move,out V aim,out bool held,out int commands);
                float before=hp;
                Step(1/60f,move,aim,held,false,commands);
                if(foe.Pattern==attacks)continue;
                attacks=foe.Pattern;
                bool outside=walk && attacks==3;
                float expected=outside?0:67;
                Demand(before-hp==expected,$"natural release {attacks} walk={walk} hp={before}->{hp}");
                if(attacks==3)
                {
                    float offset=hero.Position.DistanceTo(foe.Mark.Center);
                    Demand(foe.Mark.Round && (walk ? offset>foe.Mark.Radius : offset<.001f),"real disc foot");
                    GD.Print($"SWORD disc walk={walk} dist={offset} radius={foe.Mark.Radius} hp={before}->{hp} t={i}");
                }
            }
            Demand(attacks==3,"natural enemy attack timeout");
        }
        standCase=walkCase=duel=false;
    }

    static void CheckClock()
    {
        foreach(bool held in new[]{true,false})
        {
            var c=new SwordClock();
            List<int> ranks=[], times=[], travelHits=[];
            var frames=new HashSet<int>();
            for(int t=0;t<296;t++)
            {
                c.Tick(held,!held && t is 0 or 20 or 56 or 131 or 169 or 207,false);
                frames.Add(c.Frame);
                if(c.Sweeping)travelHits.Add(t);
                if(!c.Contact)continue;
                times.Add(t);ranks.Add(c.Rank);
            }
            Demand(frames.Count==16,"missing art");
            Demand(travelHits.SequenceEqual(new[]{11,45,83,159,193,231}),"air shifted away from the blade");
            Demand(times.SequenceEqual(new[]{16,50,88,164,198,236}),"two cycles");
            Demand(ranks.SequenceEqual(new[]{1,2,3,1,2,3}),"wrong sequence");
        }
        var single=new SwordClock();
        int hits=0;
        for(int i=0;i<120;i++) {single.Tick(false,i==0,false);if(single.Contact)hits++;}
        Demand(hits==1 && single.Frame==1,"one tap chained by itself");
        single.Tick(false,true,false);
        Demand(single.Rank==1,"timeout");
        foreach(int at in new[]{14,17})
        {
            var c=new SwordClock();
            for(int t=0;t<at;t++)c.Tick(true,false,false);
            c.Evade(); c.Tick(false,true,false);
            Demand(c.Rank==(at<16?1:2),"evade consumed wrong rank");
        }
        var strong=new SwordClock();
        strong.Tick(false,false,true);
        Demand(strong.Rank==3 && strong.Heavy,"heavy opening");
    }
}
