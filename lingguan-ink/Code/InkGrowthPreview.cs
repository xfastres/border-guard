using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private enum GrowthPreviewBeat { Starter, Fight, Draft, Refreshed, Banked, Reopened, Book, Reslot, TestCast }
    private int _growthPreview = -1, _growthBeatStart, _growthResumeCasts;
    private float _growthResumeLightDamage;
    private GrowthPreviewBeat _growthBeat;
    private InkDraftOffer? _growthSavedOffer;

    private void NextGrowthBeat(GrowthPreviewBeat beat, int frame)
    {
        _growthBeat = beat;
        _growthBeatStart = frame;
    }

    // Explicit fixed-step camera script, not human or device performance evidence.
    // Combat is driven only by normal inputs. No free XP, spawn, cooldown or clock edits.
    private InputFrame GrowthPreviewInput()
    {
        int t = _growthPreview++, beatAge = t - _growthBeatStart;
        var w = _run.World;
        var h = w.Hero;
        if (t == 899)
        {
            int casts = _run.Meter.Casts[(int)HitSource.Flying] - _growthResumeCasts;
            float lightDamage = _run.Meter.Damage[(int)HitSource.Light] - _growthResumeLightDamage;
            bool complete = _growthBeat == GrowthPreviewBeat.TestCast && casts > 0 && lightDamage > 0 && !w.GameOver;
            GD.Print(FormattableString.Invariant($"GROWTH PREVIEW complete={complete} frame={t + 1} kills={w.KillCount} afterReslotFlying={casts} afterReslotLightDamage={lightDamage:F1}"));
            if (!complete) GD.PushError("Growth preview did not complete the earned draft and live test cast in 900 frames.");
        }
        if (w.GameOver || w.Victory) return default;

        switch (_growthBeat)
        {
            case GrowthPreviewBeat.Starter when t >= 80 && _run.NeedsStarter:
                if (_run.ChooseGrowthStarter(SwordSchool.Thunder))
                {
                    GD.Print($"GROWTH PREVIEW starter=True frame={t}");
                    NextGrowthBeat(GrowthPreviewBeat.Fight, t);
                }
                break;

            case GrowthPreviewBeat.Fight when _run.GrowthOffer is { Rows.Count: 3 } &&
                w.KillCount > 0 && h.Level == 2 && _run.GrowthPending == 1:
                GD.Print($"GROWTH PREVIEW earned=True frame={t} kills={w.KillCount} fightTicks={_run.Journey?.Ticks}");
                NextGrowthBeat(GrowthPreviewBeat.Draft, t);
                break;

            case GrowthPreviewBeat.Draft when beatAge >= 64:
                if (_run.RefreshGrowth())
                {
                    GD.Print($"GROWTH PREVIEW refresh=True frame={t}");
                    NextGrowthBeat(GrowthPreviewBeat.Refreshed, t);
                }
                break;

            case GrowthPreviewBeat.Refreshed when beatAge >= 68 && _run.GrowthOffer is { Refreshed: true } offerToBank:
                _growthSavedOffer = offerToBank;
                w.ManualOpen = false; // Same as the draft's 暂存 button.
                NextGrowthBeat(GrowthPreviewBeat.Banked, t);
                break;

            case GrowthPreviewBeat.Banked when beatAge >= 96:
                w.ManualOpen = true; // Same as Tab reopen.
                if (ReferenceEquals(_growthSavedOffer, _run.GrowthOffer))
                {
                    GD.Print($"GROWTH PREVIEW bank=True frame={t} fightTicks={_run.Journey?.Ticks}");
                    NextGrowthBeat(GrowthPreviewBeat.Reopened, t);
                }
                break;

            case GrowthPreviewBeat.Reopened when beatAge >= 66 && _run.GrowthOffer is { Rows.Count: 3 } offer:
                if (_run.AcceptGrowth(offer.Rows[0]))
                {
                    GD.Print($"GROWTH PREVIEW choice=True frame={t} reward={offer.Rows[0]}");
                    NextGrowthBeat(GrowthPreviewBeat.Book, t);
                }
                break;

            case GrowthPreviewBeat.Book when beatAge >= 10 && _run.GrowthPending == 0:
                int card = InkCards.Starter(SwordSchool.Thunder);
                if (beatAge is 10 or 14 or 18 or 60)
                {
                    using var tap = new InputEventKey { Keycode = beatAge==60 ? Key.Enter : Key.Right, Pressed = true };
                    _hud._Input(tap);
                }
                if (w.Manual.EquippedSlot(card) == ActionSlot.Flying)
                {
                    GD.Print($"GROWTH PREVIEW reslot=True frame={t} card={card} slot={ActionSlot.Flying} keyboard=True");
                    NextGrowthBeat(GrowthPreviewBeat.Reslot, t);
                }
                break;

            case GrowthPreviewBeat.Reslot when beatAge >= 68:
                _growthResumeCasts = _run.Meter.Casts[(int)HitSource.Flying];
                _growthResumeLightDamage = _run.Meter.Damage[(int)HitSource.Light];
                w.ManualOpen = false;
                NextGrowthBeat(GrowthPreviewBeat.TestCast, t);
                break;
        }

        if (w.ManualOpen || _run.NeedsStarter) return default;

        // Aim at real enemies on the current camera; pursue nearby drops when
        // the path is clear. The tail earns its visual hits rather than swiping air.
        var half = _run.VisibleHalf;
        bool Visible(Vector2 point) => Mathf.Abs(point.X - w.CameraPos.X) <= half.X &&
            Mathf.Abs(point.Y - w.CameraPos.Y) <= half.Y;
        EnemyState? nearest = null;
        float nearSq = float.PositiveInfinity;
        foreach (var enemy in w.Enemies)
        {
            if (enemy.Dead || !Visible(enemy.Pos)) continue;
            float d = h.Pos.DistanceSquaredTo(enemy.Pos);
            if (d < nearSq) { nearSq = d; nearest = enemy; }
        }
        if (nearest == null)
        {
            Vector2 toward = new Vector2(1f, .35f).Normalized();
            foreach (var orb in w.XpOrbs)
            {
                if (!Visible(orb.Pos)) continue;
                float d = h.Pos.DistanceSquaredTo(orb.Pos);
                if (d < nearSq) { nearSq = d; toward = h.Pos.DirectionTo(orb.Pos); }
            }
            return new InputFrame { Move = toward, AimDir = toward };
        }

        Vector2 aim = h.Pos.DirectionTo(nearest.Pos);
        Vector2 run = nearSq > 122f * 122f ? aim : aim.Orthogonal();
        bool uncork = _growthBeat == GrowthPreviewBeat.TestCast ? t - _growthBeatStart >= 96 : w.ElapsedTime > 1.20f;
        return new InputFrame
        {
            Move = run, AimDir = aim, LightHeld = nearSq < 162f * 162f,
            HeavyPressed = uncork && h.HeavyCooldown <= 0f && nearSq < 240f * 240f,
            FlyingPressed = uncork && h.FlyingCooldown <= 0f && nearSq < 490f * 490f
        };
    }
}
