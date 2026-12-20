using Godot;

namespace LingguanInk;

// Per-draw values, never retained by the simulation. Positions use world units.
internal readonly record struct HeroPose(Vector2 Pos, Vector2 Hip, Vector2 Shoulder, Vector2 Head,
    Vector2 Hand, Vector2 Elbow, Vector2 FreeHand, Vector2 Hem, Vector2 LeftFoot, Vector2 RightFoot,
    Vector2 LeftKnee, Vector2 RightKnee, float Facing, float Blade, float Torque, float Plant,
    float Stride, int Sign, int Swing, float Progress, bool Hurt, bool Dashing, SwordSchool School);

internal readonly record struct EnemyPose(int Id, EnemyKind Kind, Vector2 Pos, float Radius,
    float FacingX, float Health, Vector2 Step, Vector2 Offset, float Lean, float ScaleY,
    float Sway, float HitReact, Vector2 HitDir, bool Flash, bool Burning, bool ThunderMarked,
    float Windup, bool Charging, Vector2 AttackDir, float Slam, float Time);

internal readonly record struct DeathPose(EnemyKind Kind, Vector2 Pos, float Radius,
    Vector2 KnockDir, bool Burned, float Progress, Color RimColor, bool LowVfx);

internal static class ActorPoses
{
    internal static HeroPose Hero(HeroState h, SwordSchool school)
    {
        bool swinging = h.AttackAnimTimer > 0f;
        float dur = Mathf.Max(0.01f, h.AttackAnimDuration);
        float p = swinging ? 1f - h.AttackAnimTimer / dur : 1f;
        int kind = h.SwingKind;
        int sign = h.LastSwingSign >= 0 ? 1 : -1;
        bool heavy = swinging && kind == 4;
        bool finisher = swinging && kind == 3;
        float amp = heavy ? 1.35f : finisher ? 1.22f : kind == 2 ? 1.08f : kind == 1 ? 0.96f : 0.82f;

        // Use the resolved attack, including buffered aim. Turning stays smooth between swings.
        var arc = swinging ? h.ActiveSwing : null;
        float facing = arc?.CenterAngle ?? h.FacingAngle;
        float follow = (arc?.ArcSpan ?? 2f) * 0.5f * sign;
        float chamber = (heavy ? -1.25f : -0.95f) * sign;
        float split = arc == null ? 0.4f : Mathf.Clamp(arc.Duration / (2.6f * dur), 0.25f, 0.65f);
        float blade;
        float torque;
        if (!swinging)
        {
            blade = chamber * 0.82f;
            torque = blade * 0.22f;
        }
        else if (arc is { IsSwordCatch:true })
        {
            float settle=Mathf.SmoothStep(.57f,1f,p);
            facing=Mathf.LerpAngle(facing,h.FacingAngle,settle);
            blade=Mathf.Lerp(arc.HeadOffset,chamber*.82f,settle);
            torque=Mathf.Lerp(.62f*sign*amp,chamber*.82f*.22f,Mathf.SmoothStep(0f,1f,p));
        }
        else if (p < split)
        {
            float u = p / split;
            blade = arc?.HeadOffset ?? follow;
            torque = Mathf.Lerp(0.62f, 0.2f, u) * sign * amp;
        }
        else
        {
            float u = (p - split) / (1f - split);
            facing = Mathf.LerpAngle(facing, h.FacingAngle, u * u);
            blade = Mathf.LerpAngle(follow, chamber * 0.82f, u * u);
            torque = Mathf.Lerp(0.2f, -0.28f, u) * sign * amp;
        }

        float bob = Mathf.Sin(h.WalkPhase * 2f) * (h.Vel.Length() > 25f ? 2.2f : 0f)
                  + Mathf.Sin(h.BreathPhase) * 0.8f;
        bool hurtFlash = h.HurtFlashTimer > 0f;
        float plant = swinging && p < split ? (1f - p / split) : 0f;
        Vector2 aim = Vector2.FromAngle(facing);
        Vector2 travel = h.Vel.Normalized();
        float run = Mathf.Clamp(h.Vel.Length() / 270f, 0f, 1f);
        float stride = Mathf.Sin(h.WalkPhase) * run;
        Vector2 hip = h.Pos + aim * (plant * (heavy ? 9f : finisher ? 7f : 4f))
            + new Vector2(stride * 1.8f, -19f + h.CrouchOffset * 0.55f - bob * 0.5f);
        // Rotate the shoulder line across the hips; the free arm counters the blade.
        Vector2 shoulder = hip + new Vector2(0, -19f + plant*4f)
            + aim * (plant * 7f) + travel * (run * 5f) + new Vector2(torque*5f, 0);
        Vector2 head = shoulder + new Vector2(aim.X*2f, -10f);
        Vector2 hemLag = (-h.Vel * 0.036f - aim * plant * 11f).LimitLength(17f);
        hemLag.Y *= 0.4f;
        // Rotate the off-hand in the same projected body space as the blade. A binary
        // left/right flip used to throw this hand 28px when crossing a vertical heading.
        float reach = 14f + plant*9f;
        var freeHand = shoulder + new Vector2((-aim.X+aim.Y*.52f)*reach, 12f-plant*8f-aim.Y*reach*.26f)
            - travel * (stride * 8f);
        Vector2 hem = hip + new Vector2(-torque*10f, 14f) + hemLag;

        // Load the lead foot at contact, then release into the next step.
        float drive = plant * (heavy ? 1f : finisher ? .8f : .45f);
        Vector2 lead = aim * (drive * 3f);
        shoulder += lead;
        head += lead * .75f;
        freeHand -= lead;
        Vector2 footSpread = new Vector2(6f + plant * 3f, 0)
            + travel * (stride * 11f) + aim * (plant * 7f);
        float lift = Mathf.Cos(h.WalkPhase) * run * (1f - drive);
        float leftLift = Mathf.Max(0f, -lift), rightLift = Mathf.Max(0f, lift);
        Vector2 left = h.Pos - footSpread + Vector2.Down * (1f - leftLift * 6f);
        Vector2 right = h.Pos + footSpread + Vector2.Down * (1f - rightLift * 6f);
        Vector2 leftKnee = hip.Lerp(left, .48f) + travel * (leftLift * 6f) + new Vector2(-2,-2);
        Vector2 rightKnee = hip.Lerp(right, .48f) + travel * (rightLift * 6f) + new Vector2(2,-2);
        Vector2 hand = shoulder + Vector2.FromAngle(facing + blade) * (16f + plant*7f) + Vector2.Down*2;
        Vector2 elbow = shoulder.Lerp(hand, .52f) + Vector2.Down * (5f - plant * 4f);
        return new HeroPose(h.Pos, hip, shoulder, head, hand, elbow, freeHand, hem, left, right,
            leftKnee, rightKnee, facing, blade, torque, plant, stride, sign, swinging ? kind : -1,
            p, hurtFlash, h.DashTimer > 0, arc?.School ?? school);
    }

    internal static EnemyPose Enemy(EnemyState e, float time)
    {
        bool readying = e.TelegraphTimer > 0f;
        bool charging = e.ChargeTimer > 0f;
        float windup = readying ? Mathf.SmoothStep(0, 1,
            1f - e.TelegraphTimer / Mathf.Max(.001f, e.TelegraphDuration)) : 0f;
        Vector2 direction = charging ? e.ChargeDir : readying ? e.TelegraphTarget - e.Pos : Vector2.Zero;
        direction = direction.LengthSquared() > .001f ? direction.Normalized() : new Vector2(e.FacingX, 0);
        bool heavy = e.Kind is EnemyKind.Brute or EnemyKind.Boss;
        bool slamming = e.Kind == EnemyKind.Brute || (e.Kind == EnemyKind.Boss && e.BossPattern == 1);
        float slam = slamming ? Mathf.Clamp((e.Squash - 1f) / .38f, 0, 1) : 0;
        bool guard=e.SealAim.LengthSquared()>.001f;
        if(guard) {
            direction=e.SealAim;windup=Mathf.SmoothStep(0,1,e.SealLoad);
            slam=e.SealRelease;slamming=true;readying=windup>0;
        }
        float weight = e.Kind == EnemyKind.Boss ? .28f : heavy ? .45f : 1f;
        float gait = readying || charging || e.StaggerTimer > 0 ? 0f : Mathf.Clamp(e.Vel.Length()/60f, 0, 1);
        float hop = Mathf.Abs(Mathf.Sin(e.WalkPhase)) * (heavy ? 2.2f : 3.4f) * gait;
        Vector2 step = e.Vel.Normalized() * (Mathf.Sin(e.WalkPhase)*e.Radius*.26f*gait);
        // Keep the feet planted. Let the torso settle after the initial recoil.
        float react = e.HitReact;
        float rebound = Mathf.Sin(react * Mathf.Pi * 2f) * (1f - react) * 2.5f;
        float lean = e.HitDir.X * (react * .32f - rebound * .06f) * weight;
        if (readying || charging) lean *= .2f;
        Vector2 offset = new(e.HitOffset.X, -hop + e.HitOffset.Y * .55f);
        if (!readying && !charging) offset -= e.HitDir * rebound * weight;
        if (slamming) offset.Y += slam*6f - windup*5f;
        else if (e.Kind is EnemyKind.Charger or EnemyKind.Boss)
            offset += direction * (charging ? 6f : -windup * 5f);
        if(guard) {
            offset += direction * (slam*8f-windup*4f);
            lean += direction.X * (slam*.15f-windup*.09f);
        }
        float scale = 1f - .06f * react * (heavy ? .4f : .7f) - slam*.14f;
        float face = (charging || readying || guard) && Mathf.Abs(direction.X) > .08f ? Mathf.Sign(direction.X) : e.FacingX;
        return new EnemyPose(e.Id, e.Kind, e.Pos, e.Radius, face, Mathf.Clamp(e.Hp / Mathf.Max(1,e.MaxHp),0,1),
            step, offset, lean, scale, Mathf.Sin(e.WalkPhase*1.4f)*4f, react, e.HitDir,
            e.HitFlashTimer > .012f, e.BurnTimer > 0, e.ThunderMarked, windup, charging, direction, slam, time);
    }

    internal static DeathPose Death(DissolvingCorpse c, bool lowVfx) =>
        new(c.Kind, c.Pos, c.Radius, c.KnockDir, c.Burned, Mathf.Clamp(c.Age / Mathf.Max(.001f, c.Duration), 0, 1),
            c.RimColor, lowVfx);
}
