using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private int _growthPreview = -1;

    // Deterministic Godot movie capture. Separate profile-free entry; not a
    // performance benchmark and not a replacement for an actual full playthrough.
    private InputFrame GrowthPreviewInput()
    {
        int t = _growthPreview++;
        var w = _run.World;
        switch (t)
        {
            case 110:
                GD.Print($"GROWTH PREVIEW starter={_run.ChooseGrowthStarter(SwordSchool.Thunder)}");
                break;
            case 230 when _run.GrowthPending == 0:
                w.XpOrbs.Add(new XpOrb { Pos = w.Hero.Pos, Value = w.Hero.XpToNext });
                break;
            case 320:
                GD.Print($"GROWTH PREVIEW refresh={_run.RefreshGrowth()}");
                break;
            case 400: w.ManualOpen = false; break;
            case 475: w.ManualOpen = true; break;
            case 530:
                if (_run.GrowthOffer is { Rows.Count: > 0 } offer)
                    GD.Print($"GROWTH PREVIEW choice={_run.AcceptGrowth(offer.Rows[0])}");
                break;
            case 600 when w.ManualOpen:
                GD.Print($"GROWTH PREVIEW reslot={_run.MoveInkCard(InkCards.Starter(SwordSchool.Thunder), ActionSlot.Flying)}");
                break;
            case 650: w.ManualOpen = false; break;
        }

        Vector2 dir = t < 230 ? Vector2.Right : t < 650 ? Vector2.Zero : new Vector2(.7f, .7f);
        return new InputFrame { Move = dir, AimDir = Vector2.Right, LightHeld = t >= 660 && t < 740,
            DashPressed = t == 735, FlyingPressed = t == 795 };
    }
}
