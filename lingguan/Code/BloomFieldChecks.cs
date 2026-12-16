using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Last test in --campaign-check. Play both opening fights using the real
    // clock, controls, draft keys, movement and enemy population. The last
    // subtest isolates one exact overlap to exclude false-positive ripostes.
    void CheckBuildContacts()
    {
        Demand(CampaignTesting && CampaignActive && campaignTestPath==null,"scratch-only build probe");
        const float dt=1f/60;
        int? savedSeed=forcedSeed;
        var savedLineage=lineage;
        forcedSeed=6121;
        lineage=new Bloom.Lineage(0,"");
        int lightning=0,echoes=0;
        void WatchHit(HitEvent hit)
        {
            if(CampaignBattle!=2 || hit.Attack!=null)return;
            if(hit.Damage==24)lightning++;
            if(hit.Damage==EchoHit)echoes++;
        }
        Hit+=WatchHit;
        try
        {
            foreach(int school in new[]{0,1})
            {
                ResetSword();
                bool chosen=false;
                int hitsBefore=lightning+echoes;
                int ticks=0;
                for(;ticks<1500;ticks++)
                {
                    if(phase==Phase.End)break;
                    if(phase==Phase.Draft)
                    {
                        Demand(CampaignBattle==1 && !chosen,"wrong first reward");
                        FrostInput(school==0 ? Key.Key1 : Key.Key2);
                        Demand(phase==Phase.Battle && bloom.School==school && CampaignBattle==2,
                            "first pick unreachable");
                        Pause();
                        Demand(paused && Text("BloomRecap").Text.Contains(BuildCopy((Bloom.Card)school,1).title)
                            && Text("BloomLegacy").Text.Contains("余烬"),"missing pause build overview");
                        Pause();
                        chosen=true;
                        continue;
                    }
                    if(road==Road.Decision)break;
                    TickJade(dt);StepFX(dt);
                    var nearest=Nearest(hero.Position);
                    V goal=Travelling ? Waypoint : nearest?.Position ?? hero.Position;
                    var aim=hero.Position.DirectionTo(goal);
                    float range=hero.Position.DistanceTo(goal);
                    bool approach=Travelling || range>1.78f;
                    var move=approach ? aim : V.Zero;
                    bool inRange=!Travelling && nearest!=null && range<2.25f;
                    bool heavy=inRange && CampaignBattle==2 && school==0 && heavyCd<=0;
                    // Leave the late reflection time to reach its own target;
                    // the storm route rewards continuous attacks instead.
                    bool held=inRange && !heavy && echoTarget==null;
                    int request=heavy ? Crush : CampaignBattle==1 && nearest!=null && skillCd<=0 ? Skill : 0;
                    Step(dt,move,aim,held,false,request);
                }
                GD.Print($"BLOOM-ROUTE seed=6121 school={school} ticks={ticks} kills={kills} battle={CampaignBattle} road={road} echoes={echoes} lightning={lightning}");
                Demand(chosen && road==Road.Decision && CampaignBattle==2 && kills==7,
                    "could not clear both opening fights");
                Demand(lightning+echoes>hitsBefore && (school==0 ? echoes>0 && lightning==0 : lightning>0),
                    "school not expressed in second fight");
                int purse=gold;
                CampaignInput(Key.Enter);
                Demand(CampaignBattle==3 && gold>=purse,"optional market forced a purchase");
            }
        }
        finally { Hit-=WatchHit;forcedSeed=savedSeed; }

        CheckChargedKill();

        // A clean encounter, without the controller nudging coordinates during
        // attacks. Test the precise paid release, not proximity to the marker.
        ResetSword();ClearField();hero.Position=V.Zero;
        OfferBuild(1);
        Demand(ApplyBuild(2) && !ApplyBuild(2),"double spend");
        Spawn(Enemy.Mage);
        var mage=foes.Single();
        RemoveSeal(mage);
        mage.Arrival=0;mage.Position=V.Right*1.45f;mage.Delay=99;
        hp=PlayerHealth-75;float before=hp,life=mage.Hp;
        jadeCharges=1;
        foreach(var shield in new[]{Protection.Skill,Protection.Dodge,Protection.Dodge})
        {
            BeginThreat(mage,hero.Position,.7f);
            mage.Wind=0;
            Protect(shield,.20f);
            ReleaseThreat(mage,hero.Position);
            if(shield==Protection.Skill)Demand(mage.Hp==life && hp==before,"E triggered counter");
        }
        Demand(hp==before+10 && mage.Hp==life-CounterHit,"counter did not pay exactly once");
        using var state=new ConfigFile();
        WriteBuildCheckpoint(state);
        string encoded=bloom.Encode();
        bloom=new Bloom();
        Demand(ReadBuildCheckpoint(state) && bloom.Encode()==encoded && jade==Jade.Riposte,
            "school changed on resume");
        CampaignBattle=2;
        BankBuildRun(false);
        var once=lineage;
        BankBuildRun(false);
        Demand(lineage==once && lineage.Ash==1 && LastBankedRunId==CampaignRunId,"double-bank on defeat");
        ResetSword();OfferBuild(2);
        Demand(OffersTorrent,"failed run did not open the W2 sidegrade");
        lineage=savedLineage;
        GD.Print("BLOOM FIELD PASS opening=2 forks=2 counter=1 saves=1 sidegrade=1");
        CheckVowRain();
        CheckThunderShop();
    }

    void CheckChargedKill()
    {
        ResetSword();ClearField();hero.Position=V.Zero;facing=V.Right;
        OfferBuild(1);Demand(ApplyBuild(1),"no storm choice");
        Spawn(Enemy.Mage);
        var last=foes.Single();
        RemoveSeal(last);last.Arrival=0;last.Position=V.Right*1.55f;
        Spawn(Enemy.Wolf);
        var pendingWolf=foes[^1];
        pendingWolf.Arrival=.55f;pendingWolf.Position=last.Position+V.Back*.9f;
        ContactSword(Light);ContactSword(Light);
        Demand(last.Hp>0 && BuildStatus.Contains("下剑引雷"),"missing ready signal");
        ContactSword(Heavy);
        Demand(last.Hp<=0 && pendingWolf.Hp==pendingWolf.Max && bloom.Sparks==2 &&
            BuildStatus.Contains("下剑引雷"),"empty lethal strike spent charge or hit a spawning target");
        Cleanup();int coins=gold;
        Cleanup();
        Demand(kills==1 && coins>0 && gold==coins,"charged kill paid twice");
        using var checkpoint=new ConfigFile();
        WriteBuildCheckpoint(checkpoint);
        ResetSword();
        Demand(bloom.Sparks==0 && bloom.School==-1 && !BuildStatus.Contains("下剑引雷"),"charge leaked to a new run");
        Demand(ReadBuildCheckpoint(checkpoint) && bloom.Sparks==2 && BuildStatus.Contains("下剑引雷"),
            "saved ready charge not restored");
        ClearField();hero.Position=V.Zero;facing=V.Right;
        Spawn(Enemy.General);
        var next=foes.Single();
        RemoveSeal(next);next.Arrival=0;next.Position=V.Right*1.82f;
        ContactSword(Heavy);
        Demand(bloom.Sparks==0 && !BuildStatus.Contains("下剑引雷") &&
            Math.Abs(next.Max-next.Hp-114-bloom.BoltDamage)<.01f,"restored bolt did not discharge exactly once");
        GD.Print("BLOOM EMPTY KILL PASS kills=1 charge=2 fresh=0 resumed=2 spent=1");
    }
}
