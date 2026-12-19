using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// These hooks are called once by the existing action/formation. Proc damage is applied
// by DamageEnemy; it never calls this hook recursively. Low-FX does not affect this path.
public sealed partial class CombatSimulation
{
    private static readonly SwordSchool[] EdgeCard = [SwordSchool.ReturnEdge];
    private IReadOnlyList<SwordSchool>? _castUltSchools;

    public bool MoveInkCard(int id, ActionSlot? target, int position=-1) =>
        !Lab && World.ManualOpen && World.Manual.MoveCard(id, target, position);

    private void SealInkUltimate()
    {
        _castUltSchools = World.Manual.CardsActive ? World.Manual.GetAll(ActionSlot.Ultimate) switch
        {
            { Count:0 } => Pure,
            var schools => new List<SwordSchool>(schools).AsReadOnly()
        } : null;
    }
    private SwordSchool InkUltimatePalette() =>
        _castUltSchools is { Count:>0 } ? _castUltSchools[0] :
        _castUltSchools!=null ? SwordSchool.ReturnEdge : World.Manual.Primary(ActionSlot.Light);

    // Query the actual release's local area. A stamp on Dash cannot hit a distant
    // target behind the player; Flying can pick a distant target along the chosen ray.
    private EnemyState? CardTarget(ActionSlot slot, Vector2 from, Vector2 axis, bool hunt)
    {
        EnemyState? best=null;
        float reach=slot switch { ActionSlot.Light=>180, ActionSlot.Heavy=>420, ActionSlot.Dash=>235,
            ActionSlot.Flying=>620, _=>470 };
        reach*=World.Hero.RangeMult;
        float bestScore=float.MaxValue;
        foreach (var e in World.Enemies)
        {
            if(e.Dead || e.Hp<=0) continue;
            var d=e.Pos-from;
            float along=d.Dot(axis), side=Mathf.Abs(d.Cross(axis)), distance=d.LengthSquared();
            if(distance>(reach+e.Radius)*(reach+e.Radius)) continue;
            if (slot!=ActionSlot.Ultimate && along < -e.Radius) continue;
            if (slot==ActionSlot.Dash && side>54+e.Radius) continue;
            if (slot==ActionSlot.Heavy && side>110+e.Radius) continue;
            if (slot==ActionSlot.Flying && side>80+.35f*Math.Max(0,along)+e.Radius) continue;
            float score=distance/(reach*reach+1) + (hunt ? 1.25f*Math.Clamp(e.Hp/Math.Max(1,e.MaxHp),0,1) : 0);
            if(score<bestScore || (score==bestScore && best!=null && e.Id<best.Id)) { best=e; bestScore=score; }
        }
        return best;
    }

    private bool HasCardNeighbour(EnemyState target,float reach)
    {
        float r=reach*reach;
        foreach(var e in World.Enemies)
            if(e.Id!=target.Id && !e.Dead && e.Hp>0 && target.Pos.DistanceSquaredTo(e.Pos)<=r) return true;
        return false;
    }

    private EnemyState? AdjacentCardTarget(Vector2 origin, int excluded, float r)
    {
        EnemyState? best=null; float range=r*r;
        foreach (var e in World.Enemies)
        {
            if (e.Dead || e.Hp<=0 || e.Id==excluded) continue;
            float d=e.Pos.DistanceSquaredTo(origin);
            if (d<range || (d==range && best!=null && e.Id<best.Id)) { best=e; range=d; }
        }
        return best;
    }

    private void OnInkCast(ActionSlot slot, Vector2 axis, bool automatic)
    {
        var m=World.Manual;
        if(!m.CardsActive) return;
        var cards=m.EquippedCards(slot);
        if(cards.Count==0) return;
        if(axis.LengthSquared()<.01f) axis=Vector2.Right; else axis=axis.Normalized();
        var origin=World.Hero.Pos;
        EnemyState? closest=null, hunted=null;
        bool queriedClosest=false, queriedWounded=false, paid=false;
        bool pact=m.RankOf(12)>0;
        void PayPact()
        {
            if(!pact || paid) return;
            float hp=World.Hero.Hp;
            if(hp>1) World.Hero.Hp=Math.Max(1f,hp-2f);
            paid=true;
        }
        // At most five equipped cards take part, regardless of collection size.
        foreach (int id in cards)
        {
            int rank=m.RankOf(id), verse=id%3;
            bool seedOnly=verse==0 && rank==1 && slot!=ActionSlot.Ultimate;
            bool loneThunder=id==InkCards.Starter(SwordSchool.Thunder) && slot==ActionSlot.Light;
            if(seedOnly && !loneThunder) continue; // school's base effect is already live
            EnemyState? target;
            if (verse==1)
            {
                if(!queriedWounded || hunted?.Dead==true) { queriedWounded=true; hunted=CardTarget(slot,origin,axis,true); }
                target=hunted;
            }
            else
            {
                if(!queriedClosest || closest?.Dead==true) { queriedClosest=true; closest=CardTarget(slot,origin,axis,false); }
                target=closest;
            }
            if(target==null) continue;
            if(loneThunder && !HasCardNeighbour(target,265f) && m.ChargeLoneThunder(target.Id,World.ElapsedTime))
            {
                CardStrike(SwordSchool.Thunder,target.Pos+new Vector2(-14,-65),target,
                    14f*World.Hero.DamageMult*(pact?1.4f:1f),automatic);
                PayPact();
            }
            if(seedOnly || target.Dead || target.Hp<=0) continue;
            float basePower=(slot switch { ActionSlot.Light=>7f, ActionSlot.Heavy=>18f, ActionSlot.Dash=>11f,
                ActionSlot.Flying=>13f,_=>31f })*(1+.36f*(rank-1))*World.Hero.DamageMult*(pact?1.4f:1f);
            var school=InkCards.School(id);
            var point=target.Pos;
            bool evolved=m.IsEvolved(id);
            LanternTrialForm wick = evolved && id == LanternTrialCard ? SelectedLanternTrial : LanternTrialForm.Legacy;
            float travel=slot switch {
                ActionSlot.Heavy => Math.Min(.72f, origin.DistanceTo(point)/880f),
                ActionSlot.Flying => Math.Min(.75f, origin.DistanceTo(point)/840f), _=>0 };
            // The ranged extra travels with the strike. The original pose/slot/rank
            // survives rearranging the book while the blade is in flight.
            if(travel>0) Schedule(travel,Impact); else Impact();

            void Impact()
            {
                if(verse==2) // Stationary ward, not a homing bonus.
                {
                    if(!CardWard(school,point,basePower,automatic)) return;
                }
                else
                {
                    if(target.Dead || target.Hp<=0 || (verse!=1 && target.Pos.DistanceSquaredTo(point)>120f*120f)) return;
                    CardStrike(school,origin,target,basePower,automatic);
                }
                PayPact();
                if(rank<InkCards.MaxRank) return;
                if (wick != LanternTrialForm.Legacy)
                {
                    QueueWickEvolution(wick, point, basePower * .9f, automatic);
                    return;
                }
                // Mastery repeats at a remembered contact; evolution pursues a
                // second foe when possible, or strikes the isolated Boss again.
                int victim=target.Id;
                Schedule(.16f, ()=>
                {
                    EnemyState? next=evolved ? AdjacentCardTarget(point,victim,185f) : null;
                    if (next==null && !target.Dead && target.Hp>0 && target.Pos.DistanceSquaredTo(point)<220f*220f) next=target;
                    if(next!=null) CardStrike(school,point,next,basePower*(evolved?.90f:.60f),automatic);
                });
            }
        }
    }

    private void CardStrike(SwordSchool school, Vector2 from, EnemyState target, float power, bool automatic)
    {
        if(target.Dead || target.Hp<=0) return;
        var to=target.Pos; var dir=(to-from).Normalized();
        if(dir==Vector2.Zero) dir=Vector2.FromAngle(World.Hero.FacingAngle);
        float angle=dir.Angle();
        var colors=school switch { SwordSchool.Lantern=>LanternOnly, SwordSchool.Thunder=>ThunderOnly, _=>EdgeCard };
        var source=school switch { SwordSchool.ReturnEdge=>HitSource.Echo, SwordSchool.Thunder=>HitSource.Chain, _=>HitSource.Lotus };
        if(school==SwordSchool.Thunder)
        {
            SpawnLightningBolt(from==to ? to+new Vector2(-18,-46) : from,to,3f,SwordManual.SchoolPrimary(school));
            World.EmitAudio("thunder");
        }
        else if(school==SwordSchool.Lantern)
        {
            World.ShockRings.Add(new ShockRingVfx{Pos=to,StartRadius=6,EndRadius=37,Duration=.23f,
                Width=3,Color=SwordManual.SchoolPrimary(school),Lotus=true});
            World.EmitAudio("fire");
        }
        else
        {
            World.Slashes.Add(new SlashArcVfx{Pos=to-dir*18,CenterAngle=angle,ArcSpan=1.8f,Radius=48,
                Thickness=6,SwingSign=-1,School=school,Duration=.16f,IsShadow=true});
            World.EmitAudio("slash_edge");
        }
        DamageEnemy(target,power,dir*65f,angle,colors,false,false,source,automatic);
        World.Manual.CountBurst();
    }

    private bool CardWard(SwordSchool school, Vector2 point, float power, bool automatic)
    {
        if(school==SwordSchool.Thunder)
        {
            if(World.ThunderMines.Count>=24) return false;
            World.ThunderMines.Add(new ThunderMineState{Pos=point,Duration=1.75f,Radius=71f,Damage=power*1.25f});
        }
        else if(school==SwordSchool.Lantern)
        {
            if(World.FireRings.Count>=18) return false;
            World.FireRings.Add(new FireRingState{Pos=point,Radius=LanternWardRadius,Duration=1.25f,TickTimer=.12f,DamagePerTick=power*.55f,HealHeroInside=true});
        }
        else
        {
            var guard=AdjacentCardTarget(point,-1,88f);
            if(guard==null) return false;
            // Wait a short beat at this location rather than following the enemy.
            Schedule(.14f,()=> {
                var occupant=AdjacentCardTarget(point,-1,88f);
                if(occupant!=null) CardStrike(school,point-Vector2.Right*35,occupant,power*1.2f,automatic);
            });
        }
        World.ShockRings.Add(new ShockRingVfx{Pos=point,StartRadius=12,EndRadius=71,Duration=.22f,
            Width=2.5f,Color=SwordManual.SchoolPrimary(school)});
        World.Manual.CountBurst();
        return true;
    }

    // Formation.Resolve calls CardFormation for growth runs; lab presets retain
    // their original Flying-page-only resolution. The advanced version is a real
    // second strike/field, not a label, scale-only boost or extra reward roll.
    private void OnInkFormation(Formation f)
    {
        var m=World.Manual;
        if(!m.CardsActive) return;
        m.CountLink(f.Kind);
        if(m.RankOf(9+(int)f.Kind)==0) return;
        Vector2 point=f.Kind==Technique.Fault ? f.Pillar(Formation.Pillars-1) : f.Center;
        Schedule(f.End,()=>
        {
            if(f.Kind==Technique.Garden)
                CardWard(SwordSchool.Lantern,point,28*f.Damage,true);
            else if(f.Kind==Technique.Fault)
                TriggerLotusExplosion(point,f.Radius*1.2f,55*f.Damage);
            else
            {
                var e=AdjacentCardTarget(point,-1,f.Radius);
                if(e!=null) CardStrike(SwordSchool.Thunder,point+new Vector2(0,-60),e,68*f.Damage,true);
            }
        });
    }
}
