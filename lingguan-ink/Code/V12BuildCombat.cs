using System;
using Godot;

namespace LingguanInk;

public readonly record struct V12BuildIntent(ActionSlot Slot, Vector2 Target, bool RecallAll = false);

public sealed partial class CombatSimulation
{
    // Ordered rules run once for a real primary command, not once for every blade, hit
    // spark, or bouncing derivative. A tiny monotonic window also handles delayed arrivals.
    private readonly long[] _buildPaid = new long[128]; // serial+1; zero means empty
    private long _buildNewest = -1;
    private int _buildManualUntil = -1, _buildNextDecision, _buildSteers;
    private SwordSchool? _buildLastSchool;
    private Vector2 _buildLastPoint;
    private float _buildLastTime;
    public bool BuildAutoReady => V12BuildBook.AutoReady(World.Manual);
    public string BuildAutoHint => V12BuildBook.AutoHint(World.Manual);
    public Action<string>? V12BuildWitness { get; set; }
    public string V12LastLink { get; private set; } = "";

    public void V12ResetBuildRuntime()
    {
        Array.Clear(_buildPaid); _buildNewest=-1; _buildManualUntil=-1;
        _buildNextDecision=_buildSteers=0; _buildLastSchool=null; _buildLastTime=0; V12LastLink="";
    }

    public bool V12BuildWantsAnchor(ActionSlot slot)
    {
        if (slot is not (ActionSlot.Light or ActionSlot.Flying)) return false;
        var cards=World.Manual.EquippedCards(slot);
        for(int i=0;i<cards.Count;i++) if(cards[i]%3==2) return true;
        return false;
    }

    // A suggestion, never an alternate action/damage path. It cannot spend or conjure a
    // sword. One accepted manual gesture reserves a short interval so auto can't instantly
    // undo a placement. Keep manualIntent true while a held button still owns its intent.
    public V12BuildIntent? V12BuildSuggest(int liveTick, bool manualIntent, int docked, int roaming, int anchored, bool burstReady, Vector2 requestedMove=default)
    {
        if (manualIntent) { _buildManualUntil=liveTick+42; return null; }
        if (World.GameOver || World.Victory || World.ManualOpen || liveTick<_buildManualUntil ||
            liveTick<_buildNextDecision || !BuildAutoReady) return null;
        _buildNextDecision=liveTick+15; // Bounds target lookups even when 200 enemies surround the player.
        EnemyState? best=null; float reach=650f*World.Hero.RangeMult, nearest=reach*reach;
        int close=0;
        foreach(var e in World.Enemies)
        {
            if(e.Dead || e.Hp<=0) continue;
            float d=e.Pos.DistanceSquaredTo(World.Hero.Pos); if(d<200f*200f) close++;
            if(d<nearest || (d==nearest && best!=null && e.Id<best.Id)) { best=e; nearest=d; }
        }
        if(World.Hero.DashCooldown<=0 && World.Hero.DashTimer<=0 && V12BuildEvade(requestedMove,out var escape))
            return new(ActionSlot.Dash,escape);
        if(best==null) return null;
        if(burstReady && (liveTick/15)%4==2 && roaming+anchored>0 && (best.Kind==EnemyKind.Boss || close>=6))
            return new(ActionSlot.Ultimate,best.Pos);
        if(docked>0) return new(ActionSlot.Light,best.Pos);
        // A suggestion with the blade already there (or still on its way to the very
        // same landing point) is not a steer. Use the real return path instead of
        // idling for two decision intervals while the sword dispatcher rejects E.
        if(roaming>0 && _buildSteers<2 && V12SwordHasUsefulSteer(best.Pos))
            return new(ActionSlot.Flying,best.Pos);
        if(roaming>0)
        {
            // At long range, "no useful steer" can mean a real outbound path is
            // already doing its job. Do not recall a blade before its paid sweep.
            foreach(var blade in V12Swords.Blades)
                if(blade.Phase==V12BladePhase.Outgoing) return null;
        }
        if(roaming+anchored>0)
            return new(ActionSlot.Heavy,best.Pos,anchored>0);
        return null; // Swords still returning; never fake a reload.
    }

    private bool V12ProcAvailable(long serial) =>
        serial>=0 && serial<long.MaxValue &&
        (_buildNewest<0 || serial>_buildNewest-_buildPaid.Length) &&
        _buildPaid[(int)(serial%_buildPaid.Length)]!=serial+1;

    private void V12RecordProc(long serial)
    {
        _buildPaid[(int)(serial%_buildPaid.Length)]=serial+1;
        _buildNewest=Math.Max(_buildNewest,serial);
    }

    private bool V12SpendProc(long serial)
    {
        if(!V12ProcAvailable(serial)) return false;
        V12RecordProc(serial);
        return true;
    }

    // Dash has semantic contact with the ground at takeoff, not a phantom enemy in a cone.
    // Actual sword travel, by contrast, does not pay before impact.
    public void V12BuildOnCommand(long actionId, ActionSlot slot, Vector2 aim, bool automatic)
    {
        // This is the accepted action bus; rejected suggestions and manual commands
        // that never left the hand are not counted. A real send/recall starts a new cycle.
        if(slot is ActionSlot.Light or ActionSlot.Heavy) _buildSteers=0;
        else if(slot==ActionSlot.Flying && automatic) _buildSteers=Math.Min(2,_buildSteers+1);
        if(slot!=ActionSlot.Dash || !World.Manual.CardsActive || World.GameOver || World.Victory || World.ManualOpen) return;
        var m=World.Manual;
        var page=m.EquippedCards(slot);
        if(page.Count==0 || !V12SpendProc(actionId)) return;
        var from=World.Hero.Pos; var ray=(aim-from).Normalized(); if(ray==Vector2.Zero) ray=World.Hero.AimDir;
        bool pactPaid=false; int step=0;
        foreach(int id in page)
        {
            Vector2 point=from+ray*(12f*step++); // Ordered marks, inside the dash corridor.
            var power=V12Power(m,id,slot); var school=InkCards.School(id);
            if(!V12Ward(school,point,power,automatic)) continue;
            V12PayPact(m,ref pactPaid);
            if(m.IsEvolved(id)) V12Ward(school,point+ray*52f,power*.75f,automatic);
        }
    }

    // Only call after a primary sword segment actually removed HP; never from DamageEnemy
    // itself. With five slots per page, each contact yields at most five card rules, one
    // cross-school pulse per adjacent pair and one mastery echo per card. No recursive proc.
    public void V12BuildOnHit(long actionId, ActionSlot slot, EnemyState paidEnemy, Vector2 contact, bool automatic)
    {
        var m=World.Manual;
        if(!m.CardsActive || World.GameOver || World.Victory || World.ManualOpen || slot==ActionSlot.Dash ||
            (uint)slot>=InkCards.SlotCount) return;
        var cards=m.EquippedCards(slot);
        if(cards.Count==0 || !V12ProcAvailable(actionId)) return;
        EnemyState? current=paidEnemy;
        Vector2 point=contact;
        // A physical contact can pass its element to the next nearby command for a brief
        // window. Unequipping a card is never sufficient: both casts must really connect.
        SwordSchool? last = _buildLastSchool.HasValue && World.ElapsedTime>=_buildLastTime &&
            World.ElapsedTime-_buildLastTime<=1.2f && _buildLastPoint.DistanceSquaredTo(contact)<=190f*190f
            ? _buildLastSchool : null;
        bool pactPaid=false, procPaid=false;
        foreach(int id in cards)
        {
            int verse=id%3; var school=InkCards.School(id);
            var previous=current; Vector2 origin=point;
            float power=V12Power(m,id,slot);
            // School determines the path, verse decides if it chases, stamps the ground
            // or follows the current target. The next card starts where this one ended.
            EnemyState? next;
            if(verse==1) next=V12Pursuit(school,current,point);
            else if(school==SwordSchool.Thunder && verse==0)
                next=AdjacentCardTarget(point,current?.Id??-1,198f) ?? V12Live(current);
            else next=V12Live(current) ?? AdjacentCardTarget(point,-1,126f);
            if(verse==2)
            {
                if(!V12Ward(school,point,power,automatic)) continue;
            }
            else
            {
                if(next==null) continue;
                point=next.Pos;
                float before=next.Hp; CardStrike(school,origin,next,power,automatic);
                if(next.Hp>=before) continue;
                current=next;
            }
            // A base sword hit may have killed the target with no reachable recipient.
            // Spend the shared command budget only after a real strike or ward, not on
            // that empty contact; a later blade can pay it, but never twice.
            if(!procPaid) { V12RecordProc(actionId); procPaid=true; }
            V12PayPact(m,ref pactPaid);
            if (last is { } previousSchool && previousSchool!=school)
                V12Link(previousSchool,school,origin,point,current,automatic,power);
            last=school;
            // Only enemy HP, not laying an unmatured mine, may power the subsequent command.
            if(verse!=2) { _buildLastSchool=school; _buildLastTime=World.ElapsedTime; _buildLastPoint=point; }
            if(m.RankOf(id)==InkCards.MaxRank)
            {
                var extra=m.IsEvolved(id) ? AdjacentCardTarget(point,current?.Id??-1,185f):null;
                extra ??= V12Live(current) ?? V12Live(previous);
                if(extra!=null) CardStrike(school,point,extra,power*(m.IsEvolved(id)?.9f:.6f),automatic);
            }
        }
    }

    static EnemyState? V12Live(EnemyState? e) => e is { Dead:false, Hp:>0 } ? e : null;

    // A pursuit spends the same one-contact budget in each school. No secondary hit
    // dispatches another command: stance, wounds and burning alter *who* is struck.
    private EnemyState? V12Pursuit(SwordSchool school,EnemyState? contact,Vector2 point)
    {
        const float reach=215f;
        if(school==SwordSchool.Thunder) return V12Wounded(point,reach) ?? V12Live(contact);
        var live=V12Live(contact);
        var origin=contact?.Pos??point;
        // Seed an unlit contact first. Once lit, pass only to an unlit recipient;
        // refreshing the last survivor remains useful without a recursive bloom.
        if(school==SwordSchool.Lantern && live is { BurnTimer:<=0 })return live;
        var toHand=World.Hero.Pos-origin;
        float handDistance=toHand.Length();
        var axis=handDistance>.001f?toHand/handDistance:Vector2.Zero;
        float bestDistance=float.PositiveInfinity; EnemyState? best=null;
        foreach(var e in World.Enemies)
        {
            if(e.Dead || e.Hp<=0 || e.Id==contact?.Id)continue;
            var v=e.Pos-origin; float ds=v.LengthSquared();
            if(ds>reach*reach)continue;
            if(school==SwordSchool.Lantern)
            {
                if(e.BurnTimer>0)continue;
            }
            else
            {
                // The echo travels *towards the current hand*. A sideways step chooses
                // another row. Do not strike behind the contact or beyond the player.
                float along=v.Dot(axis);
                if(along<=0 || along>handDistance || Mathf.Abs(v.Cross(axis))>e.Radius+14f)continue;
            }
            if(ds<bestDistance || ds==bestDistance && (best==null || e.Id<best.Id))
            {best=e;bestDistance=ds;}
        }
        return best??live;
    }

    private EnemyState? V12Wounded(Vector2 point,float range)
    {
        float max=range*range, bestHp=2f, bestDist=max;
        EnemyState? best=null;
        foreach(var e in World.Enemies)
        {
            if(e.Dead || e.Hp<=0 || e.MaxHp<=0) continue;
            float d=e.Pos.DistanceSquaredTo(point); if(d>max) continue;
            float fraction=e.Hp/e.MaxHp;
            if(fraction<bestHp || (fraction==bestHp && (d<bestDist || (d==bestDist && (best==null || e.Id<best.Id)))))
                { best=e;bestHp=fraction;bestDist=d; }
        }
        return best;
    }

    private float V12Power(SwordManual m,int id,ActionSlot slot) => (slot switch
    {
        ActionSlot.Light=>19f,ActionSlot.Flying=>23f,ActionSlot.Heavy=>27f,ActionSlot.Dash=>16f,_=>34f
    })*(1f+.36f*(m.RankOf(id)-1))*World.Hero.DamageMult*(m.RankOf(12)>0?1.4f:1f);

    private void V12PayPact(SwordManual m,ref bool paid)
    {
        if(!paid && m.RankOf(12)>0) { World.Hero.Hp=Math.Max(1,World.Hero.Hp-2); paid=true; }
    }

    private bool V12Ward(SwordSchool school,Vector2 point,float power,bool automatic)
    {
        // Preserve the legacy authored shapes. Set attribution on the actual deployed effect.
        int mines=World.ThunderMines.Count, flames=World.FireRings.Count;
        if(school==SwordSchool.ReturnEdge)
        {
            World.ShockRings.Add(new ShockRingVfx{Pos=point,StartRadius=12,EndRadius=71,Duration=.28f,
                Width=2.5f,Color=SwordManual.SchoolPrimary(school)});
            Schedule(.14f,()=>{var e=AdjacentCardTarget(point,-1,88f); if(e!=null) CardStrike(school,point,e,power*1.2f,automatic);});
            World.Manual.CountBurst();
            return true;
        }
        if(!CardWard(school,point,power,automatic)) return false;
        if(World.ThunderMines.Count>mines) World.ThunderMines[^1].Automatic=automatic;
        if(World.FireRings.Count>flames) World.FireRings[^1].Automatic=automatic;
        return true;
    }

    private void V12Link(SwordSchool from,SwordSchool to,Vector2 origin,Vector2 end,EnemyState? target,
        bool automatic,float power)
    {
        int index=V12BuildBook.LinkIndex(from,to); if(index<0) return;
        var next=AdjacentCardTarget(end,target?.Id??-1,150f)??V12Live(target);
        if(next==null) return;
        // The link is a small follow-up, not a new command. It cannot invoke a socket.
        float before=next.Hp;
        CardStrike(to,origin,next,power*.58f,automatic);
        if(next.Hp>=before) return;
        World.Manual.CountLink((Technique)index);
        V12LastLink=InkCards.LinkName(index);
        V12BuildWitness?.Invoke(index switch {0=>"net",1=>"garden",_=>"fault"});
        if(World.Manual.RankOf(9+index)==0) return;
        switch(index)
        {
            case 0:
                var last=AdjacentCardTarget(next.Pos,next.Id,150f)??V12Live(next);
                if(last!=null) CardStrike(SwordSchool.Thunder,next.Pos,last,power*.60f,automatic);
                break;
            case 1: V12Ward(SwordSchool.Lantern,end,power*.68f,automatic);break;
            case 2:
                TriggerLotusExplosion(end,70f,power*.68f,automatic);
                break;
        }
    }
}
