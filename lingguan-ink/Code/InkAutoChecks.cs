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
        var melee=Room(); melee.AutoSlash=true; melee.AutoHeavy=false;
        var close=Foe(melee,Vector2.Right*100);
        Foe(melee,Vector2.Right*380);
        melee.Step(Dt,default);
        Check(Cast(melee,HitSource.Light)==1 && Cast(melee,HitSource.Flying)==0,"opening slash stolen");
        Ticks(melee,22);
        Check(Cast(melee,HitSource.Flying)==1,"no flank cover after light");
        var wind=Room(); wind.Assist=false;
        var small=Foe(wind,Vector2.Right*92);
        wind.World.Hero.ComboStep=2; wind.World.Hero.ComboResetTimer=.8f;
        wind.Step(Dt,new InputFrame { HeavyPressed=true,AimDir=Vector2.Right });
        float initial=small.Hp;
        Ticks(wind,32);
        Check(initial<10000 && small.Hp<initial && small.Pos.X>120 && wind.World.Waves[0].Cyclone,"travelling vortex must carry and tick");
        wind.Step(Dt,new InputFrame { HeavyPressed=true,AimDir=Vector2.Right });
        Check(Cast(wind,HitSource.Heavy)==2,"second manual heavy blocked after recovery");
        var defaults=new CombatSimulation(); defaults.Reset();
        Check(defaults.AutoSlash && defaults.AutoHeavy && defaults.AutoFlying && !defaults.AutoDash && !defaults.AutoUltimate,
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
        AttackChoices(); Safety(); Ultimate(); JourneyThreats();
        GD.Print("INK AUTO PASS: five individual switches; hand/auto shared cooldowns, aim and intent; defensive route/landing guards; pause and lab isolation.");
    }
}
