using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;
namespace LingguanInk;

internal static class V12MetaR13Checks
{
    private static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException("R13 meta: "+why);}
    internal static void Run(string dir)
    {
        foreach(var school in Enum.GetValues<SwordSchool>())PaidRoute(Path.Combine(dir,"support-"+school),school);
        Supports(); Archives(Path.Combine(dir,"rehearse")); Economy(Path.Combine(dir,"economy"));
        V12MetaFinaleChecks.Run(dir);
        V12MetaProofChecks.Run(dir);
        Godot.GD.Print("R13 META PASS | three bounded support identities, immutable exact practice inventory, receipts and next-goal copy");
    }

    // The two real waves use the production player input/clock and a synthetic prior
    // purchase. At the third wave, a stationary high-HP target isolates the paid contact;
    // no gameplay event, no effects, and no fabricated damage numbers can satisfy this.
    private static void PaidRoute(string dir,SwordSchool school)
    {
        var m=new V12MetaStore(dir);
        Need(m.BeginRun(41,school,out var old)&&m.SaveSafe(old,1,0,"{}",V12MetaEvidence.Empty)&&
             m.FinishRun(old,false,V12MetaEvidence.Empty,"","")&&m.BuildFacility("pool")&&m.EquipSupport(school),"prior support");
        var r=V12Run.Begin(new(),97,SwordSchool.Thunder,m);
        const float dt=1f/60;
        for(int n=1;n<=2;n++)
        {
            for(int i=0;i<60*180 && r.Clock.Phase==V12Phase.Fighting;i++)r.Step(1d/60,V12Replay.Act(r,i));
            Need(r.Clock.CanSave && r.Clock.CompletedWaves==n && r.Sim.World.Callouts.All(c=>!c.Text.StartsWith("辅剑·")),"premature support or no break");
            if(n==1)Need(r.Advance(false),"first safe advance");
        }
        Need(r.Sim.V12Swords.Capacity>=2 && m.GetArtSource("return-thread")?.PracticeBook!=null,"witness not actually captured at wave-end");
        foreach(bool low in new[]{false,true})
        {
            string trialDir=dir+(low?"-low":"-normal");Directory.CreateDirectory(trialDir);
            var fork=new V12MetaStore(trialDir);File.Copy(m.SavePath,fork.SavePath);
            var run=V12Run.Resume(new(),new V12MetaStore(trialDir));
            Need(run.Advance(false),"failed wave three");var sim=run.Sim;var w=sim.World;var hero=w.Hero;
            w.Enemies.Clear();w.LowVfx=low;w.Callouts.Clear();hero.Pos=Vector2.Zero;hero.CritChance=0;hero.Hp=100;hero.Intent=10;
            var foe=new EnemyState{Id=900771,Kind=EnemyKind.Wisp,Radius=8,Hp=2000,MaxHp=2000,Pos=new(220,0)};
            var recoil=new Vector2(125,65);var outgoing=new Vector2(250,0);
            if(school==SwordSchool.Lantern)w.Enemies.Add(foe);
            Tick(new(outgoing,FirePressed:true));for(int i=0;i<24;i++)Tick(default);
            if(school==SwordSchool.ReturnEdge)
            {
                foe.Pos=recoil;w.Enemies.Add(foe);hero.Pos=new(0,130);
                Tick(new(outgoing,RecallPressed:true));
            }
            else if(school==SwordSchool.Thunder)
            {
                foe.Pos=new(250,125);w.Enemies.Add(foe);Tick(new(new Vector2(250,250),SteerPressed:true));
            }
            for(int i=0;i<36;i++)Tick(default);
            int paid=w.Callouts.Count(c=>c.Text.StartsWith("辅剑·",StringComparison.Ordinal));
            Need(paid==1 && foe.Hp<2000,$"real {school} route got {paid} support cues; target HP {foe.Hp}");
            bool observed=school switch {
                SwordSchool.ReturnEdge=>foe.KnockbackVel.Dot((hero.Pos-foe.Pos).Normalized())>=300,
                SwordSchool.Thunder=>hero.Intent>=22,
                _=>hero.Hp==104
            };
            Need(observed,$"{school} cue without matching physical result at third tide");
            GD.Print($"R13 SUPPORT REAL school={school} low={low} wave={sim.V12TideWave} cue={paid} health={hero.Hp} intent={hero.Intent} pull={foe.KnockbackVel.Length():F1}");
            void Tick(V12SwordInput input){w.ElapsedTime+=dt;sim.V12SwordTick(dt,input);}
        }
    }

    private static void Supports()
    {
        var pulse=new V12MetaSupportPulse();
        var h=new HeroState{Hp=110,Intent=42};
        var e=new EnemyState{Kind=EnemyKind.Wisp,Hp=40,Pos=new(240,0)};
        bool Hit(SwordSchool? school,int done,int tide,ActionSlot slot,Vector2 point)=>pulse.TryApply(school,done,tide,slot,h,e,point);
        const SwordSchool ret=SwordSchool.ReturnEdge, thunder=SwordSchool.Thunder, lamp=SwordSchool.Lantern;
        Need(!Hit(null,2,3,ActionSlot.Heavy,e.Pos)&& !Hit(ret,1,2,ActionSlot.Heavy,e.Pos)&&
            !Hit(ret,2,3,ActionSlot.Light,e.Pos),"opening or wrong slot proc");
        e.TelegraphTimer=.3f;
        Need(!Hit(ret,2,3,ActionSlot.Heavy,e.Pos)&&e.KnockbackVel==Vector2.Zero,"moved a committed windup");
        e.TelegraphTimer=0;e.Kind=EnemyKind.Boss;
        Need(!Hit(ret,2,3,ActionSlot.Heavy,e.Pos),"moved a boss");
        e.Kind=EnemyKind.Wisp;
        Need(Hit(ret,2,3,ActionSlot.Heavy,e.Pos)&& e.KnockbackVel.X==-V12MetaSupportPulse.PullSpeed &&
             e.Hp==40 && h.Intent==42 && h.Hp==110,"return did not physically pull only its original live target");
        for(int i=0;i<640;i++)Need(!Hit(ret,2,3,ActionSlot.Heavy,e.Pos),"same tide paid twice");
        h.Intent=h.MaxIntent;
        Need(!Hit(thunder,3,4,ActionSlot.Flying,e.Pos),"full intent wasted a charge");
        h.Intent=42;
        Need(!Hit(thunder,3,4,ActionSlot.Heavy,e.Pos)&&Hit(thunder,3,4,ActionSlot.Flying,e.Pos)&&h.Intent==54 &&
             h.Hp==110 && e.Hp==40,"Thunder failed an earned steer or dealt unearned damage");
        h.Intent=98;
        Need(Hit(thunder,4,5,ActionSlot.Flying,e.Pos)&&h.Intent==100,"overfilled intent");
        h.Hp=h.MaxHp;
        Need(!Hit(lamp,5,6,ActionSlot.Light,e.Pos),"full HP spent charge");
        h.Hp=117;
        Need(!Hit(lamp,5,6,ActionSlot.Light,new(139.9f,0))&&!Hit(lamp,5,6,ActionSlot.Flying,e.Pos) &&
             Hit(lamp,5,6,ActionSlot.Light,new(140,0))&&h.Hp==120 && e.Hp==40,"distant contact threshold or cap");
        h.Hp=89;
        Need(!Hit(lamp,2,3,ActionSlot.Light,e.Pos)&&Hit(lamp,6,15,ActionSlot.Light,e.Pos)&&h.Hp==93,"rewound tide or early final");
        Need(!Hit(lamp,99,100,ActionSlot.Light,e.Pos),"invalid tide accepted");
    }

    private static void Archives(string dir)
    {
        var s=new V12MetaStore(dir);
        var book=new SwordManual();book.BeginCards(SwordSchool.Thunder);
        Need(V12BuildBook.Acquire(book,4)&&V12BuildBook.Acquire(book,4)&&V12BuildBook.Acquire(book,6) &&
             book.MoveCard(6,null) && book.MoveCard(4,ActionSlot.Light,0),"legal reserve and order fixture");
        var captured=book.V12CaptureBuild() with{LastSchool=2,UsedLinks=[1,2,3],Bursts=5};
        var f=V12MetaEvidence.Empty with {PaidHits=6,ReturnHits=3,SteerHits=2};
        var layout=new Dictionary<string,string>{{"return-thread","发剑：追霆 2 → 引雷 1"},{"steer-weave","留档时无快照"}};
        var frames=new Dictionary<string,V12BuildSnapshot>{{"return-thread",captured}};
        Need(s.BeginRun(97,SwordSchool.Thunder,out var id)&&s.SaveSafe(id,1,0,"{}",f,layout,frames),"persist witnessed layout");
        var page=s.GetArtSource("return-thread")!;
        Need(page is {Exact:true,PracticeBook:not null} && page.SourceRun==id&&page.PracticeSourceRun==id&&page.PracticeSeed==97 &&
            page.PracticeBook.Ranks[4]==2 && page.PracticeBook.Ranks[6]==1 && !page.PracticeBook.Slots.SelectMany(x=>x).Contains(6) &&
            page.PracticeBook.Slots[(int)ActionSlot.Light].SequenceEqual([4,3]) && page.PracticeBook.Bursts==0 &&
            page.PracticeBook.LastSchool==-1 && page.PracticeBook.UsedLinks.All(x=>x==0),"wrong archive payload");
        captured.Ranks[4]=0;captured.Slots[(int)ActionSlot.Light][0]=3;
        Need(page.PracticeBook!.Ranks[4]==2 && page.PracticeBook.Slots[(int)ActionSlot.Light][0]==4,"caller aliases persisted");
        Need(s.FinishRun(id,false,f,"后来改过的结算谱","",expectedRevision:1,completedWaves:1) &&
            s.BuildFacility("library") && s.Research("return-thread","三转")&&s.Research("steer-weave","旧实证"),"name exact and pre-R13 source");
        var bytes=File.ReadAllBytes(s.SavePath);
        var reopened=new V12MetaStore(dir);
        var practiced=new SwordManual();
        Need(practiced.V12RestoreBuild(reopened.GetArtSource("return-thread")?.PracticeBook) && practiced.RankOf(6)==1 &&
            !practiced.EquippedSlot(6).HasValue && practiced.EquippedCards(ActionSlot.Light).SequenceEqual([4,3]) &&
            reopened.GetArtSource("steer-weave")?.PracticeBook==null && bytes.SequenceEqual(File.ReadAllBytes(s.SavePath)),"restart failed or synthesized old reserves on read");
        var fresh=V12Run.Begin(new(),98,SwordSchool.ReturnEdge,reopened);
        Need(fresh.Sim.World.Manual.RankOf(6)==0 && fresh.Sim.World.Manual.RankOf(4)==0 &&
             !fresh.Sim.BuildAutoReady && fresh.Sim.World.Hero.Level==1,"archive leaked into real expedition");
        // Real software callbacks may encounter an older named source again. Match the
        // visible layout before attesting a new reserve; do not rewrite the old witness's identity.
        var facts=f with {PaidHits=7};
        var layout2=new Dictionary<string,string>{{"steer-weave","留档时无快照"}};
        var frames2=new Dictionary<string,V12BuildSnapshot>{{"steer-weave",book.V12CaptureBuild()}};
        var next=reopened.Active!.Id;
        // Isolate the persistence layer: this store's unvalidated ledger fixture is not a playable checkpoint.
        var ledger=new V12MetaStore(dir);
        Need(ledger.SaveSafe(next,1,0,"{}",facts,layout2,frames2),"new compatible witness");
        var updated=ledger.GetArtSource("steer-weave")!;
        Need(updated.PracticeBook!=null && updated.SourceRun==id && updated.PracticeSourceRun==next &&
            updated.Seed==97 && updated.PracticeSeed==98 && ledger.Profile.ArtPages["steer-weave"].PracticeSourceRun==next,
            "old exact source overwritten, invented or not upgraded at matched witness");
        var primary=JsonNode.Parse(File.ReadAllText(s.SavePath))!;
        primary["profile"]!["artSources"]!["steer-weave"]!["practiceBook"]!["ranks"]![0]=9999;
        File.WriteAllText(s.SavePath,primary.ToJsonString());
        var recovered=new V12MetaStore(dir);
        Need(recovered.Readable && recovered.LastWarning.Length>0 && recovered.GetArtSource("steer-weave")!.PracticeBook!.Ranks[0]!=9999,
             "bad practice layout accepted instead of verified mirror");
    }

    private static void Economy(string dir)
    {
        var s=new V12MetaStore(dir);
        V12MetaGain Settle(int ordinary,bool win,int seed)
        {
            var facts=V12MetaEvidence.Empty;
            Need(s.BeginRun(seed,SwordSchool.Lantern,out var id),"start economic path");
            for(int wave=1;wave<=ordinary;wave++)Need(s.SaveSafe(id,wave,wave-1,"{}",facts),"ordinary earned receipt");
            if(win)facts=facts with{Kills=1,BossKills=1};
            Need(s.FinishRun(id,win,facts,"","",ordinary,ordinary+(win?1:0)),"terminal credit");
            var bank=s.Profile.History[0].RetainedGain!;
            Need(!s.FinishRun(id,win,facts,"","",ordinary,ordinary+(win?1:0)),"double reward");
            return bank;
        }
        Need(Settle(0,false,97)==new V12MetaGain(0,0),"instant loss farm");
        Need(Settle(1,false,98)==new V12MetaGain(6,4),"one ordinary receipt");
        Need(Settle(4,true,99)==new V12MetaGain(38,28),"early boss paid skipped waves");
        Need(Settle(4,true,100)==new V12MetaGain(30,22),"repeat early boss issued a first-win bonus");
        Need(Settle(14,true,101)==new V12MetaGain(187,145),"full win did not include full-route finale");
        Need(s.Profile.Materials==261 && s.Profile.Cultivation==199 && s.Profile.Runs==5 && s.Profile.Wins==3,"ledger cumulative reload");
    }
}
