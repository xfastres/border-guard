using System;
using Godot;

namespace LingguanInk;

// Rank two is offered in the build slot of the first earned draft. The follow-up
// belongs to the equipped light card, never the school selected at character creation.
public sealed partial class CombatSimulation
{
    private FireRingState? _ember;
    private float _chargedUntil;

    private bool HasSecondVerse(SwordSchool school)
    {
        int id = InkCards.Starter(school);
        var book = World.Manual;
        return book.CardsActive && book.RankOf(id) >= 2 && book.EquippedSlot(id) == ActionSlot.Light;
    }

    internal static string SecondVerseHint(SwordSchool school) => school switch
    {
        SwordSchool.ReturnEdge => "K 后横移，让回剑穿过敌群",
        SwordSchool.Thunder => "普攻命中后 3 秒内按 K，近敌越多雷爆越强",
        _ => "空格留火，引敌入圈再按 K 引爆"
    };

    internal bool RecallReady => HasSecondVerse(SwordSchool.ReturnEdge);
    internal bool EmberReady => _ember != null && World.FireRings.Contains(_ember) && HasSecondVerse(SwordSchool.Lantern);
    internal bool ThunderReady => _chargedUntil > World.ElapsedTime && HasSecondVerse(SwordSchool.Thunder);

    private void PlantEmber(Vector2 origin, bool automatic)
    {
        if (!HasSecondVerse(SwordSchool.Lantern)) return;
        if (_ember != null) World.FireRings.Remove(_ember);
        _ember = new FireRingState
        {
            Pos = origin, Radius = 132 * World.Hero.RangeMult, Duration = 3.6f,
            TickTimer = .12f, DamagePerTick = 12 * World.Hero.DamageMult, Automatic = automatic
        };
        World.FireRings.Add(_ember);
    }

    private void ReleaseSecondVerse(Volley volley, bool recall, bool automatic)
    {
        var h = World.Hero;
        if (recall)
        {
            // Lock the tip on cast, sample the catch position only at turnaround.
            // A sideways step sweeps a second line. Both passes share one K receipt.
            Vector2 tip = h.Pos + h.AimDir * 480f;
            Vector2 fallback = -h.AimDir;
            float power = 58f * h.DamageMult;
            Schedule(.52f, () =>
            {
                var back = h.Pos - tip;
                var axis = back.LengthSquared() > .01f ? back.Normalized() : fallback;
                SpawnCrescentWave(volley, tip, axis, SwordSchool.ReturnEdge, false, false,
                    power, 84f, automatic);
                World.Waves[^1].Duration = (back.Length() + 42f) / World.Waves[^1].Speed;
            });
        }
        if (ThunderReady)
        {
            _chargedUntil = 0;
            const float radius = 265f;
            int count = 0;
            foreach (var enemy in World.Enemies)
                if (!enemy.Dead && enemy.Pos.DistanceSquaredTo(h.Pos) <= radius * radius) count++;
            if (count > 0)
            {
                float power = (26 + Math.Min(6, count) * 9) * h.DamageMult;
                var color = SwordManual.SchoolPrimary(SwordSchool.Thunder);
                World.ShockRings.Add(new ShockRingVfx { Pos=h.Pos, StartRadius=14, EndRadius=radius,
                    Duration=.26f, Color=color, Width=4 });
                int shown = 0;
                foreach (var enemy in World.Enemies)
                {
                    var delta = enemy.Pos - h.Pos;
                    if (enemy.Dead || delta.LengthSquared() > radius * radius) continue;
                    if (shown++ < 6) SpawnLightningBolt(h.Pos, enemy.Pos, 3f, color);
                    DamageEnemy(enemy, power, delta.Normalized() * 155, delta.Angle(),
                        ThunderOnly, false, false, HitSource.Chain, automatic);
                }
                World.EmitAudio("thunder");
            }
        }
        if (HasSecondVerse(SwordSchool.Lantern) && _ember is {} ember && World.FireRings.Remove(ember))
        {
            _ember = null;
            TriggerLotusExplosion(ember.Pos, ember.Radius * 1.25f, 86 * h.DamageMult, automatic);
        }
    }
}
