using System;
using Godot;

namespace LingguanInk;

// Short, deterministic geometry checks. Only the controlled targets and starter ranks
// are fixtures. Inputs pass through the normal buffers and collisions.
internal static class InkSecondVerseChecks
{
    private static CombatSimulation Setup(SwordSchool school, bool learned = true)
    {
        var sim = new CombatSimulation();
        sim.BeginGrowthRun(97);
        sim.ChooseGrowthStarter(school);
        sim.AutoSlash = false;
        sim.World.Enemies.Clear();
        sim.World.Hero.CritChance = 0;
        if (learned) sim.World.Manual.Acquire(InkCards.Starter(school));
        return sim;
    }

    private static EnemyState Target(CombatSimulation sim, float x, float y)
    {
        var foe = new EnemyState { Id=sim.World.NextEnemyId++, Kind=EnemyKind.Wisp,
            Pos=new Vector2(x,y), Hp=1000, MaxHp=1000, Radius=17, AttackCooldown=99 };
        sim.World.Enemies.Add(foe);
        return foe;
    }

    private static float Catch(bool learned, bool step)
    {
        var s = Setup(SwordSchool.ReturnEdge, learned);
        var side = Target(s, 165, 132);
        for (int i=0; i<78; i++)
            s.Step(1.0/60, new InputFrame { AimDir=Vector2.Right, HeavyPressed=i==0,
                Move=step ? Vector2.Down : Vector2.Zero });
        if (s.Meter.Finished[(int)HitSource.Heavy] != 1)
            throw new Exception("returning blade counted K twice or never finished");
        return 1000-side.Hp;
    }

    private static float Burst(bool charged, bool crowd, bool low = false)
    {
        var s = Setup(SwordSchool.Thunder);
        s.World.LowVfx = low;
        Target(s, 85, 0);
        if (charged) s.Step(1.0/60, new InputFrame { AimDir=Vector2.Right, LightPressed=true });
        var rear = Target(s, -170, 0);
        if (crowd) { Target(s, 0, 160); Target(s, 0, -160); }
        s.Step(1.0/60, new InputFrame { AimDir=Vector2.Right, HeavyPressed=true });
        if (s.ThunderReady) throw new Exception("K did not consume thunder");
        return 1000-rear.Hp;
    }

    private static float Burn(bool trigger)
    {
        var s = Setup(SwordSchool.Lantern);
        var rear = Target(s, -70, 0);
        for (int i=0; i<18; i++)
            s.Step(1.0/60, new InputFrame { AimDir=Vector2.Right, Move=Vector2.Right,
                DashPressed=i==0, HeavyPressed=trigger && i==17 });
        if (s.World.FireRings.Count != (trigger ? 0 : 1)) throw new Exception("ember lifetime");
        return 1000-rear.Hp;
    }

    public static void Run()
    {
        float cut = Catch(true,true), pair = Burst(true,false), pack = Burst(true,true);
        float field = Burn(false), blast = Burn(true);
        GD.Print($"INK VERSE side={cut} pair={pair} pack={pack} field={field} blast={blast}");
        if (cut<=0 || Catch(false,true)!=0 || Catch(true,false)!=0 ||
            Burst(false,true)!=0 || pair<=0 || pack<=pair || Burst(true,true,true)!=pack ||
            field<=0 || blast<=field) throw new Exception("second verse input did not change damage");
    }
}
