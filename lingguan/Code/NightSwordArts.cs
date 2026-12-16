using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Encounter-local readiness is cleared on entering a new room, never
    // across a relief company. Learned techniques alone cross checkpoints.
    Foe? nightMark,nightHeat,nightMarkedHit,nightHeatedHit,nightSurvivor,nightFlightAnchor;
    float nightMarkEnd,nightFlightPaid,nightFlightBonus,nightFlightAnchorDistance;
    int nightFeats,nightSparks,nightCinders,nightFlow,nightFlightHits,nightFlightCinders;
    bool nightFlightUltimate;
    const int NightJadeWithhold=36,RecallDamage=52,NightCounterDamage=72,NightCounterHeal=8,PerCinderDamage=12,PerCinderHeal=5;
    const float NightSpillReach=4.1f;
    Foe? NightNeighbour(Foe source,float reach)
    {
        V foot=source.Position;
        return foes.Where(BloomTarget).Where(f=>f!=source && f.Position.DistanceSquaredTo(foot)<=reach*reach)
            .MinBy(f=>f.Position.DistanceSquaredTo(foot));
    }
    float NightMarkDuration=>NightMarkTime(bloom.School==0?NightRankAt(NightSlot.Flight):0);
    static float NightJumpRange(int rank)=>2.65f+.58f*rank;
    static float NightMarkTime(int rank)=>2.20f+.35f*rank;
    static int NightPower(int school,int rank)=>school switch {0=>54+16*rank,1=>42+14*rank,_=>28+10*rank};
    static int NightRecover(int rank)=>16+11*rank;
    static int NightFirePower(int rank)=>26+12*rank;
    int NightFireDamage=>NightFirePower(NightRankAt(NightSlot.Heavy));
    float NightFireRadius=>1.80f+.28f*NightRankAt(NightSlot.Heavy);
    float NightRuptureRadius=>1.85f+.30f*NightRankAt(NightSlot.Ultimate);
    int NightUltDamage=>NightPower(bloom.School,NightRankAt(NightSlot.Ultimate));
    int NightUltHeal=>NightRecover(NightRankAt(NightSlot.Ultimate));
    int NightChainLimit=>2+NightRankAt(NightSlot.Heavy);
    int NightBoltDamage=>20+6*NightRankAt(NightSlot.Heavy);
    int NightRainBase=>(128*bloom.RainPercent+50)/100;
    Foe? NightLiveMark=>nightMark is { } f && roadClock<nightMarkEnd && BloomTarget(f)?f:null;
    bool NightUltimateReady=>NightRankAt(NightSlot.Ultimate)>0 && (bloom.School==2?nightCinders==3:nightFeats>=2);

    void ResetNightEncounter()
    {
        nightMark=nightHeat=null;
        nightMarkedHit=nightHeatedHit=nightFlightAnchor=nightSurvivor=null;
        nightMarkEnd=0;
        nightSparks=nightFeats=nightCinders=nightFlow=nightFlightCinders=0;
        if(SnowSlice)jadeMark.Plane.Hide();
    }

    void NightArt(NightSlot slot,V from,V foot,int count,float paid)
    {
        var contact=new NightArtEvent(slot,bloom.School,from,foot,count,paid);
        OnNightArt?.Invoke(contact);
        if(CampaignTesting)
            GD.Print($"NIGHT t={clockTick} W{CampaignBattle} {NightProcLabel(contact)} slot={slot} school={bloom.School} count={count} paid={paid:0.0}");
    }

    void NightImprint(Foe? target)
    {
        nightMark=target;
        nightMarkEnd=roadClock+NightMarkDuration;
        if(target!=null)MarkJade(target);else jadeMark.Plane.Hide();
    }

    // These are called by the accepted contact loop, not by an animation
    // callback. The inspected foe can differ from the nearest hit of a sweep.
    void NightStartCut()=>nightMarkedHit=nightHeatedHit=nightSurvivor=null;
    void NightSawSwordHit(Foe foe,float before)
    {
        if(foe.Hp>=before)return;
        if(foe==nightMark && roadClock<nightMarkEnd)nightMarkedHit=foe;
        if(foe==nightHeat)nightHeatedHit=foe;
        if(foe.Hp>0 && (nightSurvivor==null ||
            hero.Position.DistanceSquaredTo(foe.Position)<hero.Position.DistanceSquaredTo(nightSurvivor.Position)))
            nightSurvivor=foe;
    }

    float NightExtra(Foe foe,int damage,V from)
    {
        if(!BloomTarget(foe))return 0;
        float before=foe.Hp;
        Hurt(foe,damage,from.DirectionTo(foe.Position));
        return before-Math.Max(0,foe.Hp);
    }

    (int count,float paid) NightBurst(V center,float radius,int limit,int damage)
    {
        int count=0;
        float paid=0;
        foreach(var foe in foes.Where(BloomTarget).Where(f=>center.DistanceSquaredTo(f.Position)<=radius*radius)
            .OrderBy(f=>center.DistanceSquaredTo(f.Position)).Take(limit))
        {
            float take=NightExtra(foe,damage,center);
            if(take>0){paid+=take;count++;}
        }
        return (count,paid);
    }

    (int count,float paid) NightChain(Foe anchor)
    {
        // Neither spilled lightning nor chained hits create a new sword
        // contact. Every hop uses a live neighbour and can visit it only once.
        var used=new HashSet<Foe>();
        float reach=3.45f+.38f*NightRankAt(NightSlot.Heavy);
        Foe? node=BloomTarget(anchor)?anchor:null;
        var foot=anchor.Position;
        float paid=0;
        for(int i=0;i<NightChainLimit;i++)
        {
            node??=foes.Where(BloomTarget).Where(f=>!used.Contains(f) && f.Position.DistanceSquaredTo(foot)<=reach*reach)
                .MinBy(f=>f.Position.DistanceSquaredTo(foot));
            if(node==null)break;
            paid+=NightExtra(node,NightBoltDamage,foot);
            used.Add(node);
            BloomTrace(used.Count==1?hero.Position:foot,node.Position,1,relay:used.Count>2);
            foot=node.Position;node=null;
        }
        return (used.Count,paid);
    }

    void NightResolveCut(Foe lead,bool heavy,bool final)
    {
        if(nightRanks[FlowIndex]>0)nightFlow=Math.Min(3,nightFlow+1);
        if(bloom.School==0)
        {
            if(heavy)
            {
                if(NightUltimateReady)
                {
                    var (count,paid)=NightBurst(lead.Position,NightRuptureRadius,3,NightUltDamage);
                    if(paid>0)
                    {
                        nightFeats=0;
                        NightArt(NightSlot.Ultimate,hero.Position,lead.Position,count,paid);
                    }
                }
                // The enemy has to be touched by this K, not merely
                // be nearest the player. A slain target can pass its mark
                // to a living neighbour, never beyond the link radius.
                var next=nightSurvivor is { } keeper && BloomTarget(keeper)?keeper:NightNeighbour(lead,NightSpillReach);
                if(next!=null)NightImprint(next);
            }
            else if(nightMarkedHit is { } marked)
            {
                // Early guards can die to K + J's base damage. If that J
                // actually touched the marked enemy, let its returning blade
                // cross to another live close foe. No valid target: no proc,
                // no recharge and no additional payment on the corpse.
                var recipient=BloomTarget(marked)?marked:NightNeighbour(marked,NightSpillReach);
                NightImprint(null);
                if(recipient==null)return;
                var from=recipient==marked?hero.Position:marked.Position;
                float paid=NightExtra(recipient,RecallDamage,from);
                if(paid<=0)return;
                nightFeats=Math.Min(2,nightFeats+1);
                BloomTrace(from,recipient.Position,0);
                NightArt(NightSlot.Light,from,recipient.Position,1,paid);
                int rank=NightRankAt(NightSlot.Light);
                if(rank>0 && NightNeighbour(recipient,NightJumpRange(rank)) is { } next)NightImprint(next);
            }
        }
        else if(bloom.School==1)
        {
            if((heavy || final) && nightSparks==3)
            {
                var (count,paid)=NightChain(nightSurvivor??lead);
                if(paid<=0)return;
                nightSparks=0;nightFeats=Math.Min(2,nightFeats+1);
                NightArt(NightSlot.Heavy,hero.Position,(nightSurvivor??lead).Position,count,paid);
            }
            else if(!heavy)nightSparks=Math.Min(3,nightSparks+1);
        }
        else if(bloom.School==2 && heavy && NightRankAt(NightSlot.Heavy)>0 && nightHeatedHit is { } cinder)
        {
            nightHeat=null;
            var (count,paid)=NightBurst(cinder.Position,NightFireRadius,3,NightFireDamage);
            if(paid>0)NightArt(NightSlot.Heavy,hero.Position,cinder.Position,count,paid);
        }
    }

    void NightRetort(Foe foe)
    {
        if(hp<=0 || !BloomTarget(foe))return;
        float paid=NightExtra(foe,NightCounterDamage,hero.Position);
        if(paid<=0)return;
        nightCinders=Math.Min(3,nightCinders+1);
        nightHeat=foe.Hp>0?foe:null;
        jadeHits++;
        HealBloom(NightCounterHeal);
        JadeBloom(foe,true,paid);
        NightArt(NightSlot.Dash,hero.Position,foe.Position,1,paid);
    }

    void NightBeginFlight()
    {
        nightFlightAnchor=null;
        nightFlightAnchorDistance=float.PositiveInfinity;
        nightFlightHits=0;
        nightFlightPaid=nightFlightBonus=0;
        nightFlightCinders=nightCinders;
        nightFlightUltimate=bloom.School is 1 or 2 && NightUltimateReady;
    }

    int NightFlightBase=>((128+8*nightFlow+PerCinderDamage*nightFlightCinders)*bloom.RainPercent+50)/100;
    int NightFlightExtra=>nightFlightUltimate && nightFlightHits<2+NightRankAt(NightSlot.Ultimate)?NightUltDamage:0;
    int NightFlightDamage=>NightFlightBase+NightFlightExtra;

    void NightRecordFlight(Foe target,float before)
    {
        float paid=before-Math.Max(0,target.Hp);
        if(paid<=0)return;
        nightFlightBonus+=Math.Max(0,paid-NightFlightBase);
        nightFlightPaid+=paid;
        nightFlightHits++;
        float distance=hero.Position.DistanceSquaredTo(target.Position);
        if(nightFlightAnchor==null || (target.Hp>0 && nightFlightAnchor.Hp<=0) ||
            (target.Hp>0)==(nightFlightAnchor.Hp>0) && distance<nightFlightAnchorDistance)
        {
            nightFlightAnchor=target;
            nightFlightAnchorDistance=distance;
        }
    }

    void NightEndFlight()
    {
        if(nightFlightAnchor is not { } target)return; // an empty cast spends no prep
        int school=bloom.School;
        nightFlow=0;
        int flightRank=NightRankAt(NightSlot.Flight);
        if(school==0 && flightRank>0 && BloomTarget(target))NightImprint(target);
        if(school==1 && flightRank>0 && nightFlightHits>=2)
            nightSparks=Math.Min(3,nightSparks+flightRank+1);
        float healed=0;
        if(school==2 && nightFlightCinders>0)
        {
            float pre=hp;
            HealBloom(nightFlightCinders*PerCinderHeal+(nightFlightUltimate?NightUltHeal:0));
            healed=hp-pre;
            nightCinders=0;
            int dashRank=NightRankAt(NightSlot.Dash);
            if(dashRank>0)dashCd=dashRank>=2?0:Math.Max(0,dashCd-.80f);
        }
        NightArt(NightSlot.Flight,hero.Position,target.Position,nightFlightHits,nightFlightPaid);
        if(nightFlightUltimate && (nightFlightBonus>0 || healed>0))
        {
            nightFeats=0;
            NightArt(NightSlot.Ultimate,hero.Position,target.Position,nightFlightHits,nightFlightBonus+healed);
        }
    }
}
