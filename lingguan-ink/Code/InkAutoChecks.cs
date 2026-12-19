using System;
using Godot;
namespace LingguanInk;

internal static class InkAutoChecks
{
    private const float Dt=1f/60;
    private static void Check(bool ok,string why) { if (!ok) throw new InvalidOperationException("M5 auto: "+why); }
    private static CombatSimulation Room()
    {
        var s=new CombatSimulation(true) { AutoSlash=false,Assist=true };
        s.PracticePack(0,114); s.World.ManualOpen=false; return s;
    }
    private static EnemyState Foe(CombatSimulation s,Vector2 p,EnemyKind kind=EnemyKind.Wisp)
    {
        var e=new EnemyState { Id=++s.World.NextEnemyId,Kind=kind,Hp=10000,MaxHp=10000,Radius=12,Pos=p,AttackCooldown=80,StaggerTimer=80 };
        s.World.Enemies.Add(e); return e;
    }
    private static int Cast(CombatSimulation s, HitSource skill) => s.Meter.Casts[(int)skill];
    private static int Auto(CombatSimulation s, HitSource skill) => s.Meter.Automatic[(int)skill];
    private static void Ticks(CombatSimulation s,int ticks) { for(int i=0;i<ticks;i++) s.Step(Dt,default); }
    private static bool Left(Vector2 p) => p.X<0;
    private static void AttackChoices()
    {
        var defaults=new CombatSimulation(); defaults.Reset();
        Check(defaults.AutoSlash && !defaults.AutoHeavy && !defaults.AutoFlying && !defaults.AutoDash && !defaults.AutoUltimate,
            "wrong five-skill defaults");
        var s=Room(); Foe(s,Vector2.Left*210); s.Step(Dt,default);
        Check(Auto(s,HitSource.Heavy)==1 && Auto(s,HitSource.Flying)==1,"assist coupled to basic attack");
        Check(Left(s.World.Waves[0].Dir) && s.World.Hero.Pos==Vector2.Zero,"remote assist missed the target or stole player movement");
        var heavyOnly=Room(); heavyOnly.SetAutoSkill(ActionSlot.Flying,false); Foe(heavyOnly,Vector2.Left*200);
        heavyOnly.Step(Dt,default);
        Check(Auto(heavyOnly,HitSource.Heavy)==1 && Cast(heavyOnly,HitSource.Flying)==0,"heavy/flying settings coupled");
        var swordsOnly=Room(); swordsOnly.AutoHeavy=false; Foe(swordsOnly,Vector2.Left*200); swordsOnly.Step(Dt,default);
        Check(Cast(swordsOnly,HitSource.Heavy)==0 && Auto(swordsOnly,HitSource.Flying)==1,"flying could not operate alone");
        var manual=Room(); Foe(manual,Vector2.Left*200); manual.Step(Dt,new InputFrame{
            HeavyPressed=true,FlyingPressed=true,AimDir=Vector2.Right });
        Check(Cast(manual,HitSource.Flying)==1 && Cast(manual,HitSource.Heavy)==1 &&
            Auto(manual,HitSource.Heavy)==0 && Auto(manual,HitSource.Flying)==0 &&
            manual.World.Waves[0].Dir.X>0,"manual aim or ownership stolen by automatic target");
        float heavy=manual.World.Hero.HeavyCooldown, flying=manual.World.Hero.FlyingCooldown;
        Ticks(manual,6);
        Check(heavy>manual.World.Hero.HeavyCooldown && flying>manual.World.Hero.FlyingCooldown &&
            Cast(manual,HitSource.Heavy)==1 && Cast(manual,HitSource.Flying)==1,"manual and auto bypassed cooldown");
        var isolated=Room(); isolated.CopyAutoSkills(swordsOnly); isolated.SetAutoSkill(ActionSlot.Heavy,true);
        Check(!swordsOnly.AutoHeavy && isolated.AutoHeavy,"lab preference leaked into run");
        isolated.AutoDash=true; isolated.Reset(); Check(isolated.AutoDash,"restart lost session access preference");
    }

    // Small collision fixture: use normal startup/socket/Step. The target's real HP
    // and the existing cast meter distinguish a paid J from a swing that simply started.
    private static (CombatSimulation run, EnemyState foe) FlyingRoom(float reach, bool learned = true, bool light = true)
    {
        var s = new CombatSimulation { AutoSlash = light, AutoHeavy = false, AutoFlying = true };
        s.BeginGrowthRun(97);
        Check(s.ChooseGrowthStarter(SwordSchool.ReturnEdge), "learned flying fixture starter");
        if (learned)
        {
            s.World.ManualOpen = true;
            Check(s.MoveInkCard(InkCards.Starter(SwordSchool.ReturnEdge), ActionSlot.Flying), "learned flying fixture socket");
            s.World.ManualOpen = false;
        }
        s.World.Enemies.Clear();
        return (s, Foe(s, Vector2.Left * reach));
    }

    private static void LearnedFlyingPace()
    {
        var (near, foe) = FlyingRoom(100);
        near.Step(Dt, default);
        Check(foe.Hp < foe.MaxHp && near.Meter.AutoDamage[(int)HitSource.Light] > 0f &&
            Cast(near, HitSource.Flying) == 0 && near.World.Hero.FlyingCooldown == 0f,
            "learned auto E launched before the first near J had a beat");
        for (int i = 0; i < 24 && Cast(near, HitSource.Flying) == 0; ++i) Ticks(near, 1);
        Check(Auto(near, HitSource.Flying) == 1 && near.World.FlyingSwords.Count == 8,
            "learned auto E did not resume with its original fan");

        // T disables automatic slashes only. A held or tapped manual J still owns first contact.
        foreach (bool held in new[] { true, false })
        {
            var (directed, target) = FlyingRoom(100, light: false);
            var input = new InputFrame { LightHeld = held, LightPressed = !held, AimDir = Vector2.Left };
            directed.Step(Dt, input);
            Check(target.Hp < target.MaxHp && directed.Meter.Damage[(int)HitSource.Light] > 0f &&
                Auto(directed, HitSource.Light) == 0 && Cast(directed, HitSource.Flying) == 0,
                "learned E preempted manual melee with automatic slashes off");
            for (int i = 0; i < 24 && Cast(directed, HitSource.Flying) == 0; i++)
                directed.Step(Dt, held ? input : default);
            Check(Auto(directed, HitSource.Flying) == 1 && directed.World.FlyingSwords.Count == 8,
                "learned E did not resume after manual contact");
        }

        var slash = new SlashArcVfx { Pos = new Vector2(350, 420), Radius = 144, Duration = .2f, IsBasicSlash = true };
        Check(InkVfxRenderer.MeleeOverlap(null, slash.Pos) == 0f &&
            InkVfxRenderer.MeleeOverlap(slash, slash.Pos + Vector2.Right * 144) == 1f &&
            InkVfxRenderer.MeleeOverlap(slash, slash.Pos + Vector2.Right * 200) == 0f,
            "automatic blade focus escaped the moving melee footprint");
        slash.Age = slash.Duration;
        Check(InkVfxRenderer.MeleeOverlap(slash, slash.Pos) == 0f, "expired swing dimmed a later blade");

        var (miss, _) = FlyingRoom(90, light: false);
        var away = new InputFrame { LightHeld = true, AimDir = Vector2.Right };
        for (int i = 0; i < 24; i++) miss.Step(Dt, away);
        Check(Cast(miss, HitSource.Flying) == 0 && miss.Meter.Damage[(int)HitSource.Light] == 0f,
            "whiff falsely counted as a paid manual hit");
        miss.Step(Dt, away);
        Check(Auto(miss, HitSource.Flying) == 1, "held manual whiff starved auto E");

        var (manual, _) = FlyingRoom(100);
        manual.World.Hero.AttackCooldown = 1f; // no paid J yet
        Ticks(manual, 1);
        Check(Cast(manual, HitSource.Flying) == 0, "test did not enter a pending E");
        manual.Step(Dt, new InputFrame { FlyingPressed = true, AimDir = Vector2.Right });
        Vector2 mean = Vector2.Zero;
        foreach (var blade in manual.World.FlyingSwords) mean += blade.Vel.Normalized();
        Check(Cast(manual, HitSource.Flying) == 1 && Auto(manual, HitSource.Flying) == 0 &&
            manual.World.FlyingSwords.Count == 8 && mean.Normalized().Dot(Vector2.Right) > .98f &&
            MathF.Abs(manual.World.Hero.FlyingCooldown - 2.9f) < .001f, "manual E stolen or delayed during the hold");
        Ticks(manual, 2);
        Check(Cast(manual, HitSource.Flying) == 1, "auto E bypassed the shared manual cooldown");

        foreach (var (distance, learned, light, blades) in
            new[] { (300f, true, true, 8), (100f, true, false, 8), (100f, false, true, 1) })
        {
            var (unchanged, _) = FlyingRoom(distance, learned, light);
            Ticks(unchanged, 1);
            Check(Auto(unchanged, HitSource.Flying) == 1 && unchanged.World.FlyingSwords.Count == blades,
                "far, independent or empty E was wrongly delayed");
        }

        var (exit, close) = FlyingRoom(100);
        exit.World.Hero.AttackCooldown = 1f;
        Ticks(exit, 1);
        close.Pos = Vector2.Left * 300;
        Ticks(exit, 1);
        Check(Auto(exit, HitSource.Flying) == 1, "auto E held after the only near target left");

        var (cap, original) = FlyingRoom(100);
        cap.World.Hero.AttackCooldown = 1f;
        Ticks(cap, 1);
        cap.World.ManualOpen = true;
        Ticks(cap, 64);
        Check(cap.Journey!.Ticks == 1 && Cast(cap, HitSource.Flying) == 0, "book pause used the E hold");
        cap.World.ManualOpen = false;
        Ticks(cap, 11);
        original.Pos = Vector2.Left * 300;
        Foe(cap, Vector2.Down * 100);
        Ticks(cap, 12);
        Check(cap.Journey.Ticks == 24 && Cast(cap, HitSource.Flying) == 0, "auto E fired before the cap");
        Ticks(cap, 1);
        Check(cap.Journey.Ticks == 25 && Auto(cap, HitSource.Flying) == 1 && Cast(cap, HitSource.Light) == 0,
            "auto E exceeded 24 live ticks when the target changed and J was still unavailable");
        GD.Print("INK LEARNED AUTO E PASS near actual J damage, manual direction/shared cooldown, far/empty/independent, exit, paused 24-tick cap");
    }

    private static CombatSimulation DodgeRoom()
    {
        var s=Room(); s.Assist=false; s.AutoDash=true;
        var brute=Foe(s,Vector2.Left*110,EnemyKind.Brute);
        brute.TelegraphDuration=.68f; brute.TelegraphTimer=.05f;
        return s;
    }
    private static void Safety()
    {
        InputFrame right=new(){ Move=Vector2.Right };
        var s=DodgeRoom(); s.Step(Dt,right);
        Check(Auto(s,HitSource.Step)==1 && s.World.Hero.DashDir.X>.99f,"did not take a checked exit from a live slam");
        var still=DodgeRoom(); still.Step(Dt,default); Check(Cast(still,HitSource.Step)==0,"guessed a direction with no movement input");
        var blocked=DodgeRoom(); Foe(blocked,Vector2.Right*160); blocked.Step(Dt,right);
        Check(Cast(blocked,HitSource.Step)==0,"dashed through another body");
        var landing=DodgeRoom(); landing.World.EnemyShots.Add(new EnemyWaveShot{ Pos=Vector2.Right*226,Radius=6,Duration=1,Damage=8 });
        landing.Step(Dt,right); Check(Cast(landing,HitSource.Step)==0,"dashed into a threatened landing point");
        var blind=DodgeRoom(); blind.VisibleHalf=new Vector2(202,250); blind.Step(Dt,right);
        Check(Cast(blind,HitSource.Step)==0,"dashed at unseen terrain");
        var early=DodgeRoom(); early.World.Enemies[0].TelegraphTimer=.40f; early.Step(Dt,right);
        Check(Cast(early,HitSource.Step)==0,"dashed for a warning before danger was imminent");
        var idle=Room(); idle.AutoDash=true; Foe(idle,Vector2.Left*60); idle.Step(Dt,right);
        Check(Cast(idle,HitSource.Step)==0,"nearby uncommitted enemy triggered a dash");
        var off=DodgeRoom(); off.AutoDash=false; off.Step(Dt,right); Check(Cast(off,HitSource.Step)==0,"manual-only dash fired itself");
        var user=DodgeRoom(); user.Step(Dt,new InputFrame{DashPressed=true,Move=Vector2.Up});
        user.Step(Dt,right); Check(Cast(user,HitSource.Step)==1 && Auto(user,HitSource.Step)==0 && user.World.Hero.DashDir.Y<-.99f,
            "auto overrode manual dodge direction or bypassed dodge cooldown");
        var projectile=Room(); projectile.Assist=false; projectile.AutoDash=true;
        projectile.World.EnemyShots.Add(new EnemyWaveShot { Pos=Vector2.Up*40,Dir=Vector2.Down,Speed=400,Radius=6,Duration=1,Damage=8 });
        projectile.Step(Dt,right); Check(Auto(projectile,HitSource.Step)==1,"approaching projectile ignored");
    }

    private static void Ultimate()
    {
        var empty=Room(); empty.AutoUltimate=true; empty.World.Hero.Intent=100; empty.Step(Dt,default);
        Check(Cast(empty,HitSource.Ult)==0 && empty.World.Hero.Intent==100,"wasted ultimate on empty ground");
        var s=Room(); s.Assist=false; s.AutoUltimate=true; var h=s.World.Hero;
        Foe(s,Vector2.Down*110,EnemyKind.Boss); h.Intent=99; s.Step(Dt,default);
        Check(Cast(s,HitSource.Ult)==0,"auto ultimate bypassed resource gate");
        h.Intent=100; s.Step(Dt,default); Ticks(s,48);
        Check(Auto(s,HitSource.Ult)==1 && h.Intent<100 && Cast(s,HitSource.Ult)==1 &&
            s.Meter.AutoDamage[(int)HitSource.Ult]>0,"opted-in ultimate not cast or damage not attributed");
        s.Step(Dt,new InputFrame{ UltPressed=true }); Check(Cast(s,HitSource.Ult)==1,"manual recast while automatic ultimate active");
        var user=Room(); user.Assist=false; user.AutoUltimate=true; Foe(user,Vector2.Down*90,EnemyKind.Boss);
        user.World.Hero.Intent=100; user.Step(Dt,new InputFrame{ UltPressed=true,AimDir=Vector2.Left });
        Check(Cast(user,HitSource.Ult)==1 && Auto(user,HitSource.Ult)==0 && user.World.Hero.Intent==0,
            "same-frame manual ultimate lost priority or did not pay");
        var crowd=Room(); crowd.Assist=false; crowd.AutoUltimate=true; crowd.World.Hero.Intent=100;
        for(int i=0;i<3;i++) Foe(crowd,Vector2.Right*(100+i*25)); crowd.Step(Dt,default);
        Check(Cast(crowd,HitSource.Ult)==0,"single weak group spent ultimate");
        Foe(crowd,Vector2.Right*175); crowd.World.ManualOpen=true; Ticks(crowd,3);
        Check(Cast(crowd,HitSource.Ult)==0,"paused simulation auto-cast");
        crowd.World.ManualOpen=false; crowd.Step(Dt,default); Check(Auto(crowd,HitSource.Ult)==1,"four-target trigger failed");
    }

    private static (CombatSimulation s, JourneyStrike lane) Gallery()
    {
        var s=new CombatSimulation { AutoSlash=false, Assist=false, AutoDash=true };
        s.BeginGrowthRun(61); s.ChooseGrowthStarter(SwordSchool.ReturnEdge);
        s.World.Enemies.Clear(); var j=s.Journey!;
        // Fast-forward only this fixture's setup. The authored gallery, its live shape, player
        // command and hit resolution below all use the production fixed-step simulation.
        while(j.Ticks<20*InkJourney.Hz) j.AdvanceClock(); s.Step(Dt,default);
        Check(s.JourneyDanger.Count>0,"missing real gallery warning");
        var line=s.JourneyDanger[0];
        while(j.Ticks<line.Impact-2) j.AdvanceClock();
        s.World.Hero.Pos=line.Center+line.Axis.Orthogonal()*(line.Width-1f);
        s.World.CameraPos=s.World.Hero.Pos;
        return (s,line);
    }
    private static void JourneyThreats()
    {
        var (s,line)=Gallery();
        s.Step(Dt,new InputFrame { Move=line.Axis.Orthogonal() });
        Check(Auto(s,HitSource.Step)==1,"did not evade live gallery impact");
        Ticks(s,3); Check(s.World.Counter.Earned==1 && s.Meter.Taken==0,
            "evading the earned gallery impact did not give a real no-damage counter");
        var (blocked,lane)=Gallery();
        blocked.Step(Dt,new InputFrame { Move=lane.Axis });
        Check(Cast(blocked,HitSource.Step)==0,"chose a landing still inside the gallery lane");
        var (late,delayed)=Gallery();
        var hero=late.World.Hero;hero.Pos=delayed.Center+delayed.Axis.Orthogonal()*(delayed.Width+36);
        late.World.HitstopTimer=.35f;
        for(int n=0;n<35 && !delayed.ImpactVisible;n++)late.Step(Dt,default);
        Check(delayed.ImpactVisible && late.Journey!.Ticks>delayed.Impact+12 && !delayed.Spent,"fixture did not exercise delayed live window");
        hero.Pos=delayed.Center+delayed.Axis.Orthogonal()*(delayed.Width-1);late.World.CameraPos=hero.Pos;
        late.Step(Dt,new InputFrame{Move=delayed.Axis.Orthogonal()});
        Check(Auto(late,HitSource.Step)==1 && late.Meter.Taken==0,"auto dodge ignored a still-live delayed impact");
    }
    public static void Run()
    {
        AttackChoices(); LearnedFlyingPace(); Safety(); Ultimate(); JourneyThreats();
        GD.Print("INK AUTO PASS: five individual switches; hand/auto shared cooldowns, aim and intent; defensive route/landing guards; pause and lab isolation.");
    }
}
