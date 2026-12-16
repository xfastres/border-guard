using Godot;
using V=Godot.Vector3;
using Card=Bloom.Card;

public partial class Game
{
    // Same route, same posted company and input controller, only one different
    // purchase at W2. No Spawn/position/health/charge edits in this check.
    void CheckThunderShop()
    {
        var savedLineage=lineage;
        var savedSeed=forcedSeed;
        int savedSchool=pilotSchool;
        var savedPilot=pilotStyle;
        lineage=new Bloom.Lineage(0,"");
        forcedSeed=6121;pilotSchool=1;pilotStyle=PilotStyle.Learner;
        const float dt=1f/60;
        try
        {
            V arrival=V.Inf, strike=V.Inf;
            V[]? company=null;
            foreach(bool buy in new[]{false,true})
            {
                ResetSword();
                for(int t=0;t<1600 && !(CampaignBattle==2 && road==Road.Decision);t++)
                    CampaignControls(dt);
                Demand(CampaignBattle==2 && kills==7 && bloom.School==1,"shop trial failed to play opening");
                int choice=Array.IndexOf(buildOffers,Card.Resonance);
                int before=gold;
                Demand(choice>=0 && BuildAvailable(choice) && bloom.Sparks==2,"seed no longer offers charged 霆裂");
                if(buy)
                {
                    FrostInput(Key.F);
                    var card=Btn("Draft"+choice);
                    Demand(card.Text.Contains("第四剑") && card.Text.Contains("第三") && card.Text.Contains("连川")
                        && Text("DraftSub").Text.Contains("茶钱 6 银"),"霆裂 card omits actions, opportunity cost or follow-up");
                    float fontSize=card.GetThemeFontSize("font_size");
                    var font=card.GetThemeFont("font");
                    Demand(card.Text.Split('\n').All(line=>font.GetStringSize(line,fontSize:(int)fontSize).X<=276) && card.GetMinimumSize().Y<=326,
                        "霆裂 card line overflows");
                    FrostInput((Key)((int)Key.Key1+choice));
                    Demand(gold==before-12 && bloom[Card.Resonance]==1 && purchases==1,"shop did not settle");
                }
                else
                {
                    FrostInput(Key.Enter);
                    Demand(gold==before+6 && bloom[Card.Resonance]==0 && purchases==0,"tea did not remain free");
                }
                for(int t=0;t<300 && Travelling;t++)CampaignControls(dt);
                Demand(CampaignBattle==3 && !Travelling && foes.Count==4,"actual W3 could not be reached");
                var homes=foes.Select(f=>f.Home).ToArray();
                if(!buy){arrival=hero.Position;company=homes;}
                else Demand(hero.Position==arrival && homes.SequenceEqual(company!),"purchase moved the same W3 formation");

                int w3Start=clockTick;
                var hits=new List<Foe>();
                void Arc(HitEvent h)
                {
                    if(h.Attack==null && h.Damage==bloom.BoltDamage)hits.Add(h.Victim);
                }
                Hit+=Arc;
                float walked=0;
                float turn=1;
                try
                {
                    for(int t=0;t<540 && hits.Count==0 && CampaignBattle==3 && !Travelling;t++)
                    {
                        var active=foes.Where(f=>BloomTarget(f)).ToArray();
                        V aim=V.Right, move=V.Zero;
                        int press=0;
                        if(active.Length>0)
                        {
                            var center=active.Aggregate(V.Zero,(p,q)=>p+q.Position)/active.Length;
                            var off=center.DirectionTo(hero.Position);
                            float distance=hero.Position.DistanceTo(center);
                            var tangent=new V(-off.Z,0,off.X)*turn;
                            move=(tangent+off*Math.Clamp(2.9f-distance,-1f,1f)).Normalized();
                            if((hero.Position+move).DistanceSquaredTo(Limits(hero.Position+move))>.08f)
                            {
                                turn=-turn;
                                move=(-tangent+off*Math.Clamp(2.9f-distance,-1f,1f)).Normalized();
                            }
                            if(walked>1.7f && !sword.Active && heavyCd<=0 && bloom.Sparks==2 &&
                               ReadShopGroup(active) is V bearing)
                            {aim=bearing;move=V.Zero;press=Crush;}
                            else if(sword.Active)move=V.Zero;
                        }
                        else move=V.Right;
                        V old=hero.Position;
                        Step(dt,move,aim,false,false,press,press==Crush?aim:null);
                        walked+=old.DistanceTo(hero.Position);
                        clockTick++;
                    }
                }
                finally {Hit-=Arc;}
                GD.Print($"THUNDER PROBE buy={buy} dt={clockTick-w3Start} walked={walked:F2} cast={sword.Heavy} hp={hp:F0} arced={hits.Count} ids={string.Join(",",hits.Select(f=>f.Ordinal))} foot={hero.Position}");
                Demand(sword.Heavy && walked>1.7f && hits.Count==(buy?3:2) && hits.Distinct().Count()==hits.Count,
                    "real charged K did not pay the expected distinct neighbours");
                if(!buy)strike=hero.Position;
                else Demand(hero.Position.DistanceSquaredTo(strike)<.00001f,"purchase changed footwork before the K");
            }
        }
        finally {lineage=savedLineage;forcedSeed=savedSeed;pilotSchool=savedSchool;pilotStyle=savedPilot;}
        GD.Print("THUNDER SHOP PASS two actual W3 openings / grouped K 2 versus 3");
        CheckThunderContacts();
        CheckRelayPriority();
    }

    // The scripted reader can choose a bearing, not spawn a special cluster.
    // Look for a living front guard and a bend around two adjacent flanking
    // enemies, rather than trying to hold a wave until it stands in a row.
    V? ReadShopGroup(Foe[] active)
    {
        if(active.Length<3)return null;
        var guards=active.Where(f=>f.Kind==Enemy.Soldier).ToArray();
        foreach(var guard in guards)
        {
            V facing=hero.Position.DirectionTo(guard.Position);
            foreach(float bend in new[]{0f,.19f,-.19f,.38f,-.38f,.62f,-.62f})
            {
                V bearing=facing.Rotated(V.Up,bend);
                V side=new(-bearing.Z,0,bearing.X);
                bool InCut(Foe f)
                {
                    var gap=f.Position-hero.Position;
                    return MatchCut(gap.Length(),gap.Dot(bearing),gap.Dot(side),3.34f,.42f,Pad(f)*.63f,true)>=0;
                }
                var physical=active.Where(InCut).OrderBy(f=>hero.Position.DistanceSquaredTo(f.Position)).ToArray();
                if(physical.FirstOrDefault()!=guard || guard.Hp<=114*(guard.OpenTime>0?1.40f:1f))continue;
                var neighbours=active.Where(f=>f!=guard && (!physical.Contains(f) || f.Hp>160))
                    .OrderBy(f=>guard.Position.DistanceSquaredTo(f.Position)).ToArray();
                if(neighbours.Length<2 || neighbours[0].Position.DistanceTo(guard.Position)>4.38f)continue;
                if(neighbours.Skip(1).Any(f=>f.Position.DistanceTo(neighbours[0].Position)<4.38f))
                    return bearing;
            }
        }
        return null;
    }
}
