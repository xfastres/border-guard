using Godot;

namespace LingguanInk;

internal sealed partial class V13Minglei
{
    internal int ResonanceHits { get; private set; }
    private bool Advanced(ActionSlot slot, Vector2 dir)
    {
        if (slot == ActionSlot.Dash)
        {
            // Host has already ACCEPTED the neutral dash and owns its whole
            // displacement/i-frame contract. The departure point becomes a peg.
            Plant(A.Hero.Pos, slot);
            A.Ring(A.Hero.Pos, 12, .15f, School);
            return true;
        }
        if (!A.Ready(slot)) return false;
        if (slot == ActionSlot.Flying)
        {
            const float radius = 103f;
            var center = A.Hero.Pos;
            var a = Plant(center + dir * radius, slot);
            var b = Plant(center + dir.Rotated(Mathf.Tau / 3) * radius, slot);
            var c = Plant(center + dir.Rotated(-Mathf.Tau / 3) * radius, slot);
            Link(a, b); Link(b, c); Link(c, a);
            A.Lock(slot, 2.5f); A.Pose(dir, .18f);
            return true;
        }
        if (slot != ActionSlot.Ultimate || !A.Spend(55f)) return false;

        // Self provides the first resonance; real pegs extend its footprint.
        // Never synthesise infinite charge, detonate the net or grant meter back.
        const float inner = 154f, outer = 91f;
        A.Ring(A.Hero.Pos, inner, .35f, School);
        foreach (var stake in _stakes) A.Ring(stake.Pos, outer, .35f, School);
        for (int i = A.World.Enemies.Count - 1; i >= 0; --i)
        {
            var e = A.World.Enemies[i];
            if (e.Dead) continue;
            bool hit = InCircle(e, A.Hero.Pos, inner);
            if (!hit)
                foreach (var stake in _stakes)
                    if (InCircle(e, stake.Pos, outer)) { hit = true; break; }
            if (!hit || !A.Hit(e, 103f, dir, slot, false)) continue;
            ResonanceHits++; A.Stroke(e.Pos + Vector2.Up * 26, e.Pos, 4, .15f, School);
        }
        A.Pose(dir, .21f); A.Lock(slot, 2.8f);
        return true;
    }
}
