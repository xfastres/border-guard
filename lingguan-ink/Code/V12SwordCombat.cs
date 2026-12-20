using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// The same finite blade owns its appearance, swept collision and target. Only commands can
// move a suspended blade. Decorative FX, rendering FPS, and equipment UI do not run this clock.
public sealed partial class CombatSimulation
{
    public V12SwordRack V12Swords { get; } = new();
    public const float V12BurstCost = 36f;
    public bool V12CanBurst => V12BurstAvailability(
        V12Swords.Roaming+V12Swords.Anchored,V12Swords.Returning,V12Swords.Ready)==V12BurstStatus.Ready;
    public Action<ActionSlot,Vector2,bool,long>? V12SwordAccepted { get; set; }
    public Action<long,ActionSlot,EnemyState,Vector2,bool>? V12SwordPaid { get; set; }
    // The final flag distinguishes the hand-catch cut from the real returning swept leg.
    // Both pay the base sword and the same book action; only the returning leg teaches its route.
    internal Action<long,ActionSlot,EnemyState,Vector2,bool,bool>? V12SwordPaidDetailed { get; set; }
    internal bool V12ManualReturnProved { get; private set; }
    internal bool V12ManualSteerProved { get; private set; }
    public Func<ActionSlot,bool>? V12SwordWantsAnchor { get; set; }
    internal const ulong V12FullRecallMicros=280_000;
    private const float FullRecall=V12FullRecallMicros/1_000_000f, Cadence=.135f, ManualPriority=.45f;
    internal const float V12BladeRadius=10;
    private float _v12NextFire, _v12SteerLock, _v12RecallAge, _v12ManualLease, _v12BurstLock;
    private bool _v12FireArmed, _v12RecallArmed, _v12ContactSound, _v12FeedbackFireHeld;
    private Vector2 _v12RecallPoint, _v12TapPoint;
    private float _v12TapWindow, _v12CatchAccentLock;
    private readonly List<(float t,int id,EnemyState enemy)> _v12SwordCrossings = new(64);

    public void V12SwordClearInput()
    {
        _v12FireArmed=_v12RecallArmed=false; _v12RecallAge=_v12TapWindow=0; V12Swords.LongRecallProgress=0;
        V12Swords.FireLatched=false; _v12FeedbackFireHeld=false;
    }
    public void V12SwordReset(int capacity=1)
    {
        V12Swords.Reset(capacity,World.Hero.Pos,true); V12SwordClearInput();
        V12ManualReturnProved=V12ManualSteerProved=false;
        _v12NextFire=_v12ManualLease=_v12SteerLock=_v12BurstLock=_v12CatchAccentLock=0;
    }
    // A verified safety checkpoint preserves the tutorial, not blade state or combat credit.
    internal void V12RestoreManualProof(bool returnProved,bool steerProved)
    {
        V12ManualReturnProved=returnProved;
        V12ManualSteerProved=steerProved;
    }

    // A safe boundary repacks surviving blades but never reuses serials within this run.
    public void V12SwordSafePoint()
    {
        V12Swords.Reset(V12Swords.Capacity,World.Hero.Pos,false); V12SwordClearInput();
        _v12NextFire=_v12ManualLease=_v12SteerLock=_v12BurstLock=_v12CatchAccentLock=0;
    }
    public void V12SwordTick(float dt,V12SwordInput input,V12SwordIntent? auto=null)
    {
        if (!(dt>0) || dt>.1f || World.ManualOpen || World.GameOver || World.Victory) return;
        _v12ContactSound=false; _v12FeedbackFireHeld=input.FireHeld;
        _v12CatchAccentLock=Math.Max(0,_v12CatchAccentLock-dt);
        _v12NextFire=Math.Max(0,_v12NextFire-dt);
        _v12SteerLock=Math.Max(0,_v12SteerLock-dt);
        _v12BurstLock=Math.Max(0,_v12BurstLock-dt);
        _v12ManualLease=Math.Max(0,_v12ManualLease-dt);
        _v12TapWindow=Math.Max(0,_v12TapWindow-dt);
        bool ordered=input.Commands is not null || input.RecallHeldSeconds.HasValue;
        bool manual=_v12TapWindow>0 || V12SwordHasManualPriority(input) || (!ordered && _v12RecallArmed);
        if (manual) _v12ManualLease=ManualPriority;
        if (ordered)
        {
            bool hasFire=false;
            if (!input.FireHeld) { _v12FireArmed=false; V12Swords.FireLatched=false; }
            _v12RecallArmed=false;
            _v12RecallAge=0;
            float age=input.RecallHeldSeconds.GetValueOrDefault();
            V12Swords.LongRecallProgress=input.RecallHeld && float.IsFinite(age)
                ? Math.Clamp(age/FullRecall,0f,1f) : 0f;
            if (input.Commands is { } commands)
                for(int i=0;i<commands.Count && !World.Victory && !World.GameOver;i++)
                {
                    var command=commands[i];
                    if (command.Slot==ActionSlot.Light)
                    {
                        hasFire=true;
                        V12SwordArmFire(command.Aim);
                        V12SwordTryFire(input);
                    }
                    else
                    {
                        V12SwordApply(command.Slot,command.Aim,command.Move,false,command.RecallAll);
                        if (command.Slot==ActionSlot.Heavy) V12Swords.LongRecallProgress=0;
                    }
                }
            // A held repeat cannot overtake a newly delivered manual edge.
            if (!hasFire && !World.Victory && !World.GameOver) V12SwordTryFire(input);
        }
        else V12SwordTickLegacyManual(dt,input);
        if(!manual && _v12ManualLease<=0 && auto is {} request)
            V12SwordApply(request.Slot,request.Target,Vector2.Zero,true,request.All);
        foreach(var blade in V12Swords.Blades)
            if (!World.GameOver && !World.Victory) V12SwordAdvance(blade,dt);
    }
    private static bool V12SwordHasManualPriority(V12SwordInput x) => x.Commands is not null || x.RecallHeldSeconds.HasValue
        ? x.FireHeld||x.RecallHeld||x.Commands is { Count: > 0 }
        : x.FirePressed||x.FireHeld||x.RecallPressed||x.RecallHeld||x.SteerPressed||x.DashPressed||x.BurstPressed;

    private void V12SwordTickLegacyManual(float dt,V12SwordInput input)
    {
        if (!input.FireHeld && !input.FirePressed) { _v12FireArmed=false; V12Swords.FireLatched=false; }
        if (input.FirePressed) V12SwordArmFire(input.FireAim??input.AimWorld);
        V12SwordTryFire(input);
        if (input.RecallPressed) { _v12RecallArmed=true; _v12RecallAge=0; _v12RecallPoint=input.RecallAim??input.AimWorld; }
        if (_v12RecallArmed)
        {
            // Firing and blade movement still stop during hitstop. The physical intent
            // (how long a button was held) must not be shortened by that presentation.
            if (float.IsFinite(input.RecallHeldDuringHitstop))
                _v12RecallAge+=Math.Clamp(input.RecallHeldDuringHitstop,0f,FullRecall);
            if (input.RecallHeld) _v12RecallAge+=dt;
            V12Swords.LongRecallProgress=Math.Clamp(_v12RecallAge/FullRecall,0,1);
            if (!input.RecallHeld || _v12RecallAge+.00001f>=FullRecall)
            {
                V12SwordApply(ActionSlot.Heavy,_v12RecallPoint,input.Move,false,_v12RecallAge+.00001f>=FullRecall);
                _v12RecallArmed=false; V12Swords.LongRecallProgress=0;
            }
        }
        if(input.SteerPressed) V12SwordApply(ActionSlot.Flying,input.SteerAim??input.AimWorld,input.Move,false,false);
        if(input.DashPressed) V12SwordApply(ActionSlot.Dash,input.DashAim??input.AimWorld,input.DashMove??input.Move,false,false);
        if(input.BurstPressed) V12SwordApply(ActionSlot.Ultimate,input.BurstAim??input.AimWorld,input.Move,false,false);
    }

    private void V12SwordArmFire(Vector2 aim)
    {
        _v12FireArmed=true; V12Swords.FireLatched=V12Swords.Ready==0;
        _v12TapWindow=V12Swords.Ready>0 ? .16f : 0;
        _v12TapPoint=aim;
    }

    private void V12SwordTryFire(V12SwordInput input)
    {
        if ((_v12TapWindow<=0 && !(_v12FireArmed && input.FireHeld)) || V12Swords.FireLatched) return;
        if (V12Swords.Ready==0) { V12Swords.FireLatched=true; _v12TapWindow=0; }
        else if (V12SwordApply(ActionSlot.Light,_v12TapWindow>0 ? _v12TapPoint : input.AimWorld,input.Move,false,false))
        { _v12TapWindow=0; if(V12Swords.Ready==0) V12Swords.FireLatched=true; }
    }
    private Vector2 V12SwordAim(Vector2 target)
    {
        var delta=target-World.Hero.Pos;
        return delta.LengthSquared()>.001f ? delta.Normalized() :
            World.Hero.AimDir.LengthSquared()>.001f ? World.Hero.AimDir.Normalized() : Vector2.Right;
    }
    // One geometry predicate for the chooser and the real command: a suggested E must
    // make a visible change, not request the same path or affect a pinned/returning blade.
    private static bool V12SwordWouldRetarget(V12Blade blade,Vector2 end) =>
        (blade.Phase is V12BladePhase.Outgoing or V12BladePhase.Hover) &&
        blade.Pos.DistanceSquaredTo(end)>=25 &&
        (blade.Phase!=V12BladePhase.Outgoing || blade.Target.DistanceSquaredTo(end)>=9);

    private Vector2 V12SwordEndpoint(Vector2 target)
    {
        var h=World.Hero;
        return h.Pos+(target-h.Pos).LimitLength(730*Math.Clamp(h.RangeMult,.7f,1.8f));
    }

    internal bool V12SwordHasUsefulSteer(Vector2 target)
    {
        if(!target.IsFinite() || _v12SteerLock>0) return false;
        var end=V12SwordEndpoint(target);
        foreach(var blade in V12Swords.Blades) if(V12SwordWouldRetarget(blade,end)) return true;
        return false;
    }

    private bool V12SwordApply(ActionSlot slot,Vector2 target,Vector2 move,bool automatic,bool all)
    {
        if (!target.IsFinite()) return false;
        var h=World.Hero; var aim=V12SwordAim(target);
        // Clamp an off-map cursor to the usable reach; never replace an explicit cursor with a nearby enemy.
        var end=V12SwordEndpoint(target);
        var hand=h.Pos+aim*14;
        long serial=V12Swords.LastActionId+1;
        switch(slot)
        {
        case ActionSlot.Light:
            if(_v12NextFire>0 || V12Swords.Ready==0) return false;
            foreach(var b in V12Swords.Blades) if(b.Phase==V12BladePhase.Ready)
            { b.Leg(V12BladePhase.Outgoing,hand,end,slot,automatic,serial); break; }
            _v12NextFire=Cadence; h.AimDir=aim;
            V12SwordPose(.12f,1,aim); UseCounterIfReady(automatic);
            Meter.Cast(HitSource.Light,automatic); World.EmitAudio("flying"); break;
        case ActionSlot.Flying:
            if(_v12SteerLock>0) return false;
            bool redirected=false;
            foreach(var b in V12Swords.Blades)
                if(V12SwordWouldRetarget(b,end))
                {
                    b.Leg(V12BladePhase.Outgoing,b.Pos,end,slot,automatic,serial); redirected=true;
                }
            if(!redirected) return false;
            _v12SteerLock=.17f; h.AimDir=aim; V12SwordPose(.11f,2,aim);
            Meter.Cast(HitSource.Flying,automatic); World.EmitAudio("slash_edge"); break;
        case ActionSlot.Heavy:
            if(V12Swords.Roaming==0 && !(all && V12Swords.Anchored>0)) return false;
            var gathering=automatic ? null : V12SwordLane.Nearest(V12Swords,h.Pos,all);
            Vector2 gatherFace=gathering==null ? h.AimDir : h.Pos.DirectionTo(gathering.Pos);
            foreach(var b in V12Swords.Blades)
                if(b.Phase is V12BladePhase.Outgoing or V12BladePhase.Hover || all && b.Phase==V12BladePhase.Anchored)
                    b.Leg(V12BladePhase.Returning,b.Pos,h.Pos,slot,automatic,serial);
            V12SwordPose(.12f,2,gatherFace); Meter.Cast(HitSource.Heavy,automatic); World.EmitAudio("slash_edge");break;
        case ActionSlot.Dash:
            if(h.DashCooldown>0 || h.DashTimer>0) return false;
            // Arm before granting i-frames: an evaded real volume, not the button, earns the counter.
            ArmCounterDodge(); h.DashCooldown=h.DashMaxCooldown*h.CooldownMult; h.DashTimer=V12DashDuration;
            h.DashDir=move.IsFinite() && move.LengthSquared()>.01f ? move.Normalized() : aim;
            h.InvulnTimer=Math.Max(h.InvulnTimer,V12DashInvulnerability); h.AimDir=h.DashDir; h.Squash=.76f;
            // Build's takeoff wards follow the committed dash ray, not a separate cursor ray.
            end=h.Pos+h.DashDir*(V12DashSpeed*V12DashDuration*h.MoveSpeedMult);
            Meter.Cast(HitSource.Step,automatic); World.EmitAudio("dash"); break;
        case ActionSlot.Ultimate:
            // No free screen nuke: the actually deployed group converges. No mandatory return after Q.
            if(!V12CanBurst) return false;
            h.Intent-=V12BurstCost; _v12BurstLock=.75f;
            foreach(var b in V12Swords.Blades) if(b.Phase is V12BladePhase.Hover or V12BladePhase.Outgoing or V12BladePhase.Anchored)
            {
                var axis=b.Pos.DirectionTo(end);
                if(axis.LengthSquared()<.01f) axis=aim;
                b.Leg(V12BladePhase.Outgoing,b.Pos,end+axis*32,slot,automatic,serial);
            }
            V12SwordPose(.23f,4,aim); Meter.Cast(HitSource.Ult,automatic); World.EmitAudio("ult"); break;
        default: return false;
        }
        V12Swords.LastActionId=serial;
        V12SwordAccepted?.Invoke(slot,slot==ActionSlot.Heavy?h.Pos:end,automatic,serial);
        return true;
    }
    private void V12SwordPose(float time,int kind,Vector2 dir)
    {
        var h=World.Hero; h.AttackAnimDuration=time; h.AttackAnimTimer=time;
        h.ActiveSwing=null; h.SwingKind=kind; h.LastSwingSign=-h.LastSwingSign; h.Squash=kind==4?1.14f:1.04f;
        if(dir.LengthSquared()>.001f) h.AimDir=dir.Normalized();
    }
    private void V12SwordAdvance(V12Blade b,float dt)
    {
        if(b.Phase==V12BladePhase.Ready) { b.Pos=World.Hero.Pos; return; }
        if(b.Phase is V12BladePhase.Hover or V12BladePhase.Anchored) { b.Previous=b.Pos;return; }
        bool returning=b.Phase==V12BladePhase.Returning;
        if(returning) b.Target=World.Hero.Pos; // Recompute every tick. Cross-stepping changes the live collision capsule.
        var a=b.Pos; var z=b.Pos.MoveToward(b.Target,dt*(returning?1170f:b.Slot==ActionSlot.Ultimate?1460f:920f));
        var line=z-a; float len2=line.LengthSquared(); b.Previous=a; b.Pos=z;
        if(len2>.00001f)
        {
            b.Dir=line.Normalized();
            _v12SwordCrossings.Clear();
            float minX=Math.Min(a.X,z.X),maxX=Math.Max(a.X,z.X);
            float minY=Math.Min(a.Y,z.Y),maxY=Math.Max(a.Y,z.Y);
            float bladeRadius=b.Slot==ActionSlot.Ultimate?20f:V12BladeRadius;
            foreach(var enemy in World.Enemies)
            {
                if(enemy.Dead || enemy.Hp<=0) continue;
                Vector2 p=enemy.Pos;
                float rad=enemy.Radius+bladeRadius;
                // Expanded AABB is only a reject. First circle entry below determines real contact.
                if(p.X<minX-rad || p.X>maxX+rad || p.Y<minY-rad || p.Y>maxY+rad || b.Paid.Contains(enemy.Id))
                    continue;
                if(!V12BladeEntry(a,line,len2,p,rad,out float t))continue;
                _v12SwordCrossings.Add((t,enemy.Id,enemy));
            }
            _v12SwordCrossings.Sort(static (a,b)=>a.t!=b.t?a.t.CompareTo(b.t):a.id.CompareTo(b.id));
            foreach(var (t,id,e) in _v12SwordCrossings)
            {
                if(e.Dead || e.Hp<=0 || !b.Paid.Add(id)) continue;
                Vector2 contact=a+line*t;
                float power=(b.Slot switch {ActionSlot.Heavy=>52f, ActionSlot.Flying=>45f, ActionSlot.Ultimate=>115f, _=>42f});
                if(V12SwordContact(b,e,contact,power,b.Dir) && !returning && b.Slot!=ActionSlot.Ultimate &&
                    V12SwordWantsAnchor?.Invoke(b.Slot)==true)
                { V12Swords.Pin(b.Id,contact); break; }
                if(World.Victory || World.GameOver) break;
            }
        }
        if(b.Phase==V12BladePhase.Anchored || b.Pos.DistanceSquaredTo(b.Target)>.01f) return;
        if(!returning) { b.Phase=V12BladePhase.Hover; return; }
        V12SwordCatch(b);
    }
    // Exact first entry of the blade's centre against an expanded body. Used by
    // both the short swept tick and the optional, read-only route guide.
    internal static bool V12BladeEntry(Vector2 start,Vector2 segment,float lengthSquared,Vector2 body,float radius,out float t)
    {
        t=0;
        Vector2 relative=body-start;
        float outside=relative.LengthSquared()-radius*radius;
        if(outside<=0)return true;
        float forward=relative.Dot(segment);
        if(forward<=0)return false;
        float discriminant=forward*forward-lengthSquared*outside;
        if(discriminant<0)return false;
        t=outside/(forward+Mathf.Sqrt(discriminant)); // avoids cancellation near a body's surface
        return t<=1;
    }
    private bool V12SwordContact(V12Blade b,EnemyState e,Vector2 contact,float basePower,Vector2 dir,bool catchCut=false)
    {
        float before=e.Hp;
        var source=b.Slot switch {ActionSlot.Heavy=>HitSource.Heavy,ActionSlot.Flying=>HitSource.Flying,
            ActionSlot.Ultimate=>HitSource.Ult,_=>HitSource.Light};
        // School acts via the visible socket graph, not the legacy hardwired school chain.
        DamageEnemy(e,basePower*World.Hero.DamageMult,dir*(source==HitSource.Heavy?180f:85f),
            dir.Angle(),Pure,grantIntent:true,triggerChain:false,source:source,automatic:b.Automatic);
        if(e.Hp>=before) return false;
        if (!b.Automatic && !catchCut)
        {
            if (b.Slot==ActionSlot.Heavy) V12ManualReturnProved=true;
            else if (b.Slot==ActionSlot.Flying) V12ManualSteerProved=true;
        }
        V12SwordPaidDetailed?.Invoke(b.ActionId,b.Slot,e,contact,b.Automatic,catchCut);
        V12SwordPaid?.Invoke(b.ActionId,b.Slot,e,contact,b.Automatic);
        if(!_v12ContactSound && !_presentationCrit)
        { _v12ContactSound=true; World.EmitAudio(source is HitSource.Heavy or HitSource.Ult?"hit_heavy":"hit"); }
        return true;
    }
    private void V12SwordCatch(V12Blade b)
    {
        var h=World.Hero; var face=-b.Dir; if(face.LengthSquared()<.001f) face=h.AimDir;
        // The hand catches on the approached side. The catch arc and its damage use the same geometry.
        const float timing=.14f;
        V12SwordPose(timing,0,face);
        var arc=new SlashArcVfx {Pos=h.Pos,CenterAngle=face.Angle(),ArcSpan=2.18f,
            Radius=86f*Math.Clamp(h.RangeMult,.7f,1.8f),School=SwordSchool.ReturnEdge,Thickness=13,
            Duration=timing,SwingSign=h.LastSwingSign,IsSwordCatch=true};
        World.Slashes.Add(arc);
        h.ActiveSwing=arc;
        float radiusSquared=arc.Radius*arc.Radius,threshold=Mathf.Cos(arc.ArcSpan*.5f);
        bool paidCatch=false;
        if(!World.Victory && !World.GameOver)
        {
            foreach(var e in World.Enemies)
            {
                if(e.Dead || e.Hp<=0) continue;
                var delta=e.Pos-arc.Pos;
                float distanceSquared=delta.LengthSquared();
                if(distanceSquared<=radiusSquared && (distanceSquared<.01f || face.Dot(delta.Normalized())>=threshold))
                    paidCatch |= V12SwordContact(b,e,e.Pos,32f,face,catchCut:true);
                if(World.Victory||World.GameOver) break;
            }
        }
        // A close hand-catch cut has weight. Do not freeze every distant hit or every
        // blade in a converging volley. Both manual and earned auto use the same cap.
        if(paidCatch && _v12CatchAccentLock<=0)
        {
            _v12CatchAccentLock=.25f;
            World.HitstopTimer=Mathf.Max(World.HitstopTimer,.032f);
            AddDirectionalShake(face,.12f);
        }
        World.EmitAudio("slash_edge"); V12Swords.Catches++;
        b.Leg(V12BladePhase.Ready,h.Pos,h.Pos,ActionSlot.Light,false,0);
    }
}
