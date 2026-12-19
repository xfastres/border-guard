using System;
using Godot;
namespace LingguanInk;

internal static class InkCounterChecks
{
    private const float Dt = 1f / 60f;
    private static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("M5: " + why); }
    private static CombatSimulation Room()
    {
        var s = new CombatSimulation(true) { AutoSlash = false, Assist = false };
        s.PracticePack(0, 71);
        s.World.ManualOpen = false;
        return s;
    }
    private static readonly InputFrame Dash = new() { DashPressed = true, AimDir = Vector2.Right, Move = Vector2.Right };
    private static void Shot(CombatSimulation s, Vector2 pos) => s.World.EnemyShots.Add(new EnemyWaveShot
        { Pos = pos, Dir = Vector2.Right, Damage = 9, Radius = 4, Duration = .06f });
    private static bool SawWindow(CombatSimulation s) => s.World.Callouts.Exists(c => c.Text.StartsWith("看破"));
    private static void Ticks(CombatSimulation s, int n) { for (int i=0;i<n;i++) s.Step(Dt, default); }
    private static EnemyState Target(CombatSimulation s, int id, Vector2 pos)
    {
        var e = new EnemyState { Kind=EnemyKind.Boss, Id=id, Pos=pos, Radius=3, Hp=1000, MaxHp=1000,
            StaggerTimer=500, AttackCooldown=500 };
        s.World.Enemies.Add(e);
        return e;
    }

    private static void Windows()
    {
        var s = Room(); Shot(s, Vector2.Left*15); s.Step(Dt, Dash);
        Check(SawWindow(s) && s.World.Hero.Hp == 120 && s.World.EnemyShots.Count == 1,
            "crossed footprint must earn, not damage the player or absorb a missed projectile");
        var miss=Room(); Shot(miss,Vector2.Up*32); miss.Step(Dt,Dash);
        Check(!SawWindow(miss),"outside a live projectile counted");
        var empty=Room(); empty.Step(Dt,Dash); Ticks(empty,8);
        Shot(empty,empty.World.Hero.Pos+Vector2.Right*15); empty.Step(Dt,default);
        Check(!SawWindow(empty) && empty.World.Hero.Hp==120,"late ordinary iframe counted as perfect");
        var still=Room(); Shot(still,Vector2.Zero); still.Step(Dt,default);
        Check(!SawWindow(still) && still.World.Hero.Hp==111,"undodged shot changed damage or earned a window");
        var hurt=Room(); hurt.World.Hero.InvulnTimer=.3f; Shot(hurt,Vector2.Left*15); hurt.Step(Dt,Dash);
        Check(!SawWindow(hurt),"existing damage immunity earned a window");
        var god=Room(); god.Invincible=true; Shot(god,Vector2.Left*15); god.Step(Dt,Dash);
        Check(!SawWindow(god),"lab invincibility earned a window");
        var wave=Room(); Shot(wave,Vector2.Right*18); Shot(wave,Vector2.Right*18); wave.Step(Dt,Dash);
        Check(wave.World.Counter.Earned==1 && wave.World.EnemyShots.Count==0,"one real dash earned twice");
        var approaching=Room();
        var enemy=Target(approaching,1,Vector2.Left*124f); enemy.Kind=EnemyKind.Brute;
        enemy.TelegraphTimer=.25f; enemy.TelegraphDuration=.68f;
        approaching.Step(Dt,Dash);
        Check(!SawWindow(approaching),"warning alone counted before impact");
        var ring=Room(); enemy=Target(ring,1,Vector2.Left*194f); enemy.BossPattern=1;
        enemy.TelegraphTimer=.001f; enemy.TelegraphDuration=.78f; ring.Step(Dt,Dash);
        Check(SawWindow(ring) && ring.World.Hero.Hp==120,"genuine vacated boss slam failed");
        var near=Room(); enemy=Target(near,1,Vector2.Left*198f); enemy.BossPattern=1;
        enemy.TelegraphTimer=.001f; enemy.TelegraphDuration=.78f; near.Step(Dt,Dash);
        Check(!SawWindow(near),"boss slam radius expanded");
        var charge=Room(); enemy=Target(charge,1,Vector2.Left*22f); enemy.Kind=EnemyKind.Charger;
        enemy.ChargeTimer=.08f; enemy.ChargeDir=Vector2.Right; charge.Step(Dt,Dash);
        Check(SawWindow(charge),"live charger did not test the vacated footprint");
        var panel=Room(); Shot(panel,Vector2.Right*18); panel.Step(Dt,Dash);
        float until=panel.World.Counter.ReadyUntil, at=panel.World.ElapsedTime;
        panel.World.ManualOpen=true; Ticks(panel,120);
        Check(panel.World.ElapsedTime==at && panel.World.Counter.ReadyUntil==until,"pause consumed the window");
        panel.World.ManualOpen=false; Ticks(panel,55);
        panel.Step(Dt,new InputFrame{ LightPressed=true,AimDir=Vector2.Right });
        Check(panel.World.Counter.Casts==0,"expired window fired");
        panel.Reset(); Check(panel.World.Counter.Earned==0 && panel.World.Counter.Age<0 && panel.World.Counter.ReadyUntil<0,
            "restart leaked a window, trail or statistical record");
    }

    private readonly record struct Outcomes(float A,float B,float C,float Outside,float Direct,float Chain,int Hits,float Stop);
    private static Outcomes Replay(SwordSchool school,bool low=false,bool automatic=false,bool at30=false,bool mix=false)
    {
        var s=Room(); var w=s.World; var h=w.Hero;
        w.Manual.SetSingle(ActionSlot.Dash,school);
        if (mix) { w.Manual.AddSchool(ActionSlot.Dash,SwordSchool.Thunder); w.Manual.AddSchool(ActionSlot.Dash,SwordSchool.Lantern); }
        w.Manual.SetSingle(ActionSlot.Light,SwordSchool.Lantern);
        w.LowVfx=low; w.ReduceShake=low; w.ShowNumbers=!low; h.CritChance=0;
        Shot(s,Vector2.Right*19); s.Step(Dt,Dash); Ticks(s,17);
        Check(w.Counter.Earned==1 && w.Counter.Casts==0,"dash auto-fired or missed its opportunity");
        // Remove unrelated dash aftermath in this fixture. Real commands and fixed-step damage remain unchanged.
        w.ThunderMines.Clear(); w.ShadowEchoes.Clear(); w.FireRings.Clear();
        Target(s,10,h.Pos+Vector2.Right*15); s.AutoSlash=automatic;
        s.Step(Dt,new InputFrame{ AimDir=Vector2.Right,LightPressed=!automatic });
        s.AutoSlash=false; w.Enemies.Clear();
        Check(w.Counter.Casts==1 && s.Meter.Automatic[(int)HitSource.Counter]==(automatic?1:0),"window not consumed once");
        var c=w.Counter;
        var a=Target(s,11,c.From(0).Lerp(c.To(0),.76f));
        var b=Target(s,12,c.From(1).Lerp(c.To(1),.5f));
        var end=Target(s,13,c.From(2).Lerp(c.To(2),.50f));
        // This foe is inside the bounding rectangle but outside every swept capsule.
        var outside=Target(s,14,(c.Points[1]+c.Points[3])*.5f);
        int ttl=at30 ? 26 : 52;
        bool pauseSeen=false, sawTrace=false, fire=false;
        for (int i=0;i<ttl;i++)
        {
            s.Step(at30?2*Dt:Dt,default);
            pauseSeen |= w.HitstopTimer>0; sawTrace |= c.Age>=.14f && c.Age<.3f;
            fire |= b.BurnTimer>0 || end.BurnTimer>0;
        }
        Check(pauseSeen && sawTrace && c.Age<0, "missing impact hold, visible trace, or final retirement");
        Check(c.Casts==1 && c.Hits.Count==(c.Echo?4:3),"sweep hit outside its path, missed a leg or hit one foe twice per leg");
        Check(fire==(school==SwordSchool.Lantern || mix),"lantern burn not inherited from dash socket");
        int idx=(int)HitSource.Counter;
        float direct=s.Meter.Damage[idx];
        Check(direct==(c.Echo?106:88) && s.Meter.AutoDamage[idx]==(automatic?direct:0),"direct hit budget/manual-auto attribution");
        Check(s.Meter.Total==s.Meter.ChannelSum(),"damage source totals diverged");
        return new(a.Hp,b.Hp,end.Hp,outside.Hp,direct,s.Meter.Damage[(int)HitSource.Chain],c.Hits.Count,(float)s.HitstopTime);
    }

    public static void Run()
    {
        Windows();
        var lamp=Replay(SwordSchool.Lantern);
        Check(lamp.Outside==1000 && lamp.A<1000 && lamp.B<1000 && lamp.C<1000 && lamp.Chain==0,"outline and true contact did not agree");
        var echo=Replay(SwordSchool.ReturnEdge); Check(echo.Direct==106 && echo.Hits==4,"return blade had no second pass");
        var bolt=Replay(SwordSchool.Thunder); Check(bolt.Chain>0,"thunder did not conduct");
        var full=Replay(SwordSchool.ReturnEdge,mix:true);
        Check(full==Replay(SwordSchool.ReturnEdge,low:true,mix:true),"low FX, hidden numbers or reduced shake changed outcomes");
        Check(full==Replay(SwordSchool.ReturnEdge,at30:true,mix:true),"30 Hz vs 60 Hz changed counter outcomes");
        var auto=Replay(SwordSchool.ReturnEdge,automatic:true,mix:true);
        Check(full.Direct==auto.Direct && full.Chain==auto.Chain && full.Hits==auto.Hits,"manual got a bonus or auto lost a stroke");
        GD.Print($"INK COUNTER PASS: vacated/iframe/live/boss/charge; three cuts {lamp.Direct:F0}; echo {echo.Direct:F0}; chain {bolt.Chain:F2}; lowFX/30Hz parity.");
    }
}
