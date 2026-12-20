using System;
using Godot;

namespace LingguanInk;

// A fresh, unsaved arena per case. A host can reuse precisely these checks against
// its real shared hit accounting and cooldowns, independently of the input replay.
internal static class V13DuanyueChecks
{
    internal static int Run(Func<bool, V13Arena> fresh)
    {
        int passes = 0;
        void Need(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("V13 断岳: " + what);
            passes++;
        }
        static EnemyState Target(V13Arena a, Vector2 offset, int id)
        {
            var e = new EnemyState { Id = id, Kind = EnemyKind.Brute, Pos = a.Hero.Pos + offset,
                Hp = 2000, MaxHp = 2000, Radius = 8f };
            a.World.Enemies.Add(e);
            return e;
        }
        var east = Vector2.Right;
        const float dt = 1f / 60f;
        var a = fresh(true);
        var b = new V13Duanyue(a);
        var close = Target(a,east*55,8101); var edge = Target(a,east*171,8102);
        Need(b.Act(ActionSlot.Light,V13Gesture.Press,east) && b.WalkScale < .5f, "press plants stance");
        Need(close.Hp == close.MaxHp && !b.Act(ActionSlot.Light,V13Gesture.Held,east), "no damage before release");
        Need(b.Act(ActionSlot.Light,V13Gesture.Release,east) && close.Hp < close.MaxHp && edge.Hp == edge.MaxHp,
            "same-tick tap reaches only near target");
        Need(!b.Act(ActionSlot.Light,V13Gesture.Release,east) && b.ChargesReleased == 1 && !b.Charging, "one release");
        a = fresh(true); b = new(a); var north = Vector2.Up;
        close = Target(a,north*171,8103); var behind = Target(a,-north*110,8104);
        b.Act(ActionSlot.Light,V13Gesture.Press,east);
        for (int i=0;i<120;i++) b.Act(ActionSlot.Light,V13Gesture.Held,north);
        b.Tick(8f);
        Need(b.ChargeRatio < .03f, "held repeats / one long frame cannot manufacture full charge");
        for (int i=0;i<48;i++) b.Tick(dt);
        Need(b.ChargeRatio == 1f && close.Hp == close.MaxHp, "full windup remains committed until release");
        b.Act(ActionSlot.Light,V13Gesture.Release,north);
        Need(close.Hp < close.MaxHp && behind.Hp == behind.MaxHp && b.WalkScale == 1f, "turn then release forward sector");

        a = fresh(true); b = new(a); close = Target(a,east*13,8105);
        b.Act(ActionSlot.Light,V13Gesture.Press,east); b.Tick(dt);
        Need(b.Act(ActionSlot.Heavy,V13Gesture.Press,east) && b.Guarding && !b.Charging, "right press interrupts windup immediately");
        Need(close.Hp == close.MaxHp && !b.Act(ActionSlot.Light,V13Gesture.Release,east), "standing next to a foe earns nothing");
        Need(!b.Block(V12Hazard.CrowdContact,east,8) && !b.Block(V12Hazard.Unclassified,east,8) &&
             !b.Block(V12Hazard.Charge,east,0) && b.Guarding, "incidental/empty hit cannot claim guard");
        Need(b.Block(V12Hazard.Charge,east,8) && close.Hp < close.MaxHp && !b.Guarding, "delivered charge creates actual burst");
        float defended = close.Hp;
        Need(!b.Block(V12Hazard.Charge,east,8) && close.Hp == defended && b.Parries == 1, "same hit cannot burst twice");
        a = fresh(true); b = new(a); b.Act(ActionSlot.Heavy,V13Gesture.Press,east);
        for (int i=0;i<20;i++) b.Tick(dt);
        Need(!b.Block(V12Hazard.Archer,east,9) && b.Parries == 0, "late arrow is not defended");
        foreach (var kind in new[] { V12Hazard.GroundSlam,V12Hazard.Volley,V12Hazard.Archer })
        {
            a = fresh(true); b = new(a); b.Act(ActionSlot.Heavy,V13Gesture.Press,east);
            Need(b.Block(kind,east,5), "committed " + kind);
        }
        a = fresh(true); b = new(a); b.Act(ActionSlot.Light,V13Gesture.Press,east);
        b.Remove(ActionSlot.Flying);
        Need(b.Charging, "unrelated slot removal preserves charge");
        b.Remove(ActionSlot.Light); b.Act(ActionSlot.Light,V13Gesture.Held,east);
        Need(!b.Act(ActionSlot.Light,V13Gesture.Release,east), "unequip is silent; held cannot re-arm");
        b.Act(ActionSlot.Heavy,V13Gesture.Press,east); b.Cancel();
        Need(!b.Block(V12Hazard.Volley,east,9) && !b.Charging && !b.Guarding, "boundary cancels silently");
        a = fresh(true); b = new(a); close = Target(a,east*30,8106); a.Hero.Intent = 100;
        var pos = a.Hero.Pos; b.Act(ActionSlot.Dash,V13Gesture.Press,east);
        Need(!b.Act(ActionSlot.Flying,V13Gesture.Press,east) && !b.Act(ActionSlot.Ultimate,V13Gesture.Press,east) &&
             a.Hero.Pos == pos && close.Hp == close.MaxHp && a.Hero.Intent == 100, "B has neutral dash only; E/Q inert");
        a = fresh(false); b = new(a); close = Target(a,east*48,8107); pos = a.Hero.Pos;
        a.Hero.DashTimer = .1f; b.Act(ActionSlot.Dash,V13Gesture.Press,east);
        Need(a.Hero.Pos == pos && close.Hp == close.MaxHp, "C trace cannot teleport or hit before travel");
        for (int i=0;i<5;i++)
        {
            a.Hero.Pos += east*18;
            if (i==4) a.Hero.DashTimer = 0;
            b.Tick(dt);
        }
        Need(close.Hp < close.MaxHp && b.TraceHits == 1, "swept dash hits an enemy straddling several segments once");
        a = fresh(false); b = new(a); var lane=Target(a,east*130,8108); var side=Target(a,east*130+Vector2.Up*95,8109);
        pos = a.Hero.Pos;
        Need(b.Act(ActionSlot.Flying,V13Gesture.Press,east) && a.Hero.Pos.X > pos.X + 100 &&
             lane.Hp < lane.MaxHp && side.Hp == side.MaxHp, "E crosses only actual forward corridor");
        Need(!b.Act(ActionSlot.Flying,V13Gesture.Press,east), "shared E cooldown");
        a = fresh(false); b = new(a); lane=Target(a,east*365,8110); side=Target(a,east*310+Vector2.Up*135,8111);
        a.Hero.Intent=54;
        Need(!b.Act(ActionSlot.Ultimate,V13Gesture.Press,east) && a.Hero.Intent == 54 &&
             a.Ready(ActionSlot.Ultimate) && lane.Hp == lane.MaxHp, "insufficient Q has no effects or cooldown");
        a.Hero.Intent=55;
        Need(b.Act(ActionSlot.Ultimate,V13Gesture.Press,east) && !a.Ready(ActionSlot.Ultimate) &&
             lane.Hp < lane.MaxHp && side.Hp == side.MaxHp && a.Hero.Intent == 0f, "paid Q cleaves a line, not screen, without self-charging");
        return passes;
    }
}
