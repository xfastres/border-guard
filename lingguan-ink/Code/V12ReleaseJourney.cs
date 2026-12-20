using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private async Task V12ReleaseJourney(string directory)
    {
        _v12Store=new V12MetaStore(directory);
        V12EnterHome();
        V12PushKey(Key.R);
        await V12NextProcessFrame();
        V12PushKey(Key.Key2);
        await V12NextProcessFrame();
        var live=_v12!;
        Need(live.Starter==SwordSchool.Thunder && !Sim.BuildAutoReady && live.Growth.Pending==0,
            "main journey did not enter from a clean candidate and legal-starter screen");
        V12PushKey(Key.J);
        await V12NextProcessFrame();
        Need(live.TrialResult.Issued>0,"first actual game input did not leave the sword hand");
        int paidBeforeAutonomy=0;
        bool autofocus=false;
        for(int wave=1;wave<=CombatSimulation.V12TideWaves;wave++)
        {
            if(wave>1)
            {
                GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
                V12PushKey(Key.Enter);
                Need(live.Clock.Phase==V12Phase.Fighting,"normal next-tide press did not enter battle");
            }
            for(int step=0;step<60*220 && live.Clock.Phase==V12Phase.Fighting;step++)
            {
                // The production session steps, physical input has already exercised normal entry.
                // Disengage scripted combat commands once the build legitimately permits takeover.
                var f=autofocus?default:V12Replay.Act(live,step);
                live.Step(1d/60d,f);
            }
            if(wave==CombatSimulation.V12TideWaves)break;
            Need(live.Clock.CanSave&&live.Clock.CompletedWaves==wave,"normal full candidate route stopped short of safe break "+wave);
            if(live.Growth.Pending>0)
            {
                await V12NextProcessFrame();
                V12PushKey(Key.G);
                await V12NextProcessFrame();
                Need(live.Growth.Paused&&live.Growth.Offer!=null,"actual G failed to open earned reward at "+wave);
                while(live.Growth.Offer is {} offer)
                {
                    int pick=offer.Rows.OrderByDescending(x=>MatrixChoice(live.Sim.World.Manual,x)).First();
                    Need(live.CommitGrowth(()=>V12GrowthService.Choose(live.Growth,live.Sim,pick)),"legal earned reward not committed");
                    if(live.Growth.Pending==0)break;
                    Need(live.CommitGrowth(()=>live.Growth.OpenRewards(V12GrowthService.Catalog(live.Sim.World.Manual,live.Growth))),
                        "cannot open next earned offer through normal transaction");
                }
                // After G we stay in the same production HUD; ESC closes it without starting the next wave.
                V12PushKey(Key.Escape);
                await V12NextProcessFrame();
                Need(!live.Growth.Paused,"reward exit leaked modal focus into next tide");
            }
            if(!autofocus && live.Sim.BuildAutoReady)
            {
                autofocus=true;
                paidBeforeAutonomy=live.Facts.PaidHits;
            }
        }
        Need(autofocus&&live.Clock.Phase==V12Phase.Victory&&live.Facts.PaidHits>paidBeforeAutonomy,
            "normal scene complete candidate journey did not win after earned automation");
        await V12NextProcessFrame();
        Need(_v12Store!.Profile.Wins==1 && _v12Store.Active==null &&
            _v12Menu.IsVisibleInTree(),"actual main candidate did not reach and commit victory recap");
        V12PushKey(Key.Enter);
        await V12NextProcessFrame();
        Need(_v12Home.Active,"visible completed recap did not lead back to courtyard");
        Need(_v12Store.BuildFacility("library") &&
            _v12Store.Research("return-thread","留作复练"),"paid journey could not prepare archive practice with earned resources");
        var original=_v12Store.Profile.ArtPages["return-thread"].PracticeBook;
        Need(original!=null,"paid return witness did not preserve an exact book to rehearse");
        V12EnterHome();
        void Walk(Vector2 to)
        {
            for(int i=0;i<850&&_v12Home.Walker.Feet.DistanceTo(to)>3.7f;i++)
                _v12Home.Walker.Advance((to-_v12Home.Walker.Feet).Normalized(),1f/60);
            Need(_v12Home.Walker.Feet.DistanceTo(to)<5,"courtyard route obstructed");
            _v12Home.Walker.Stop();
        }
        var at=V12HomeWalk.Sites.Single(s=>s.Key=="library").Approach;
        Walk(new(660,_v12Home.Walker.Feet.Y)); Walk(new(660,at.Y)); Walk(at);
        V12PushKey(Key.F);
        await V12NextProcessFrame();
        Need(_v12Home.OpenSite=="library","normal interact did not open the archive");
        var titles=_v12Home.FindChild("LibraryBook",true,false) as OptionButton
            ?? throw new InvalidOperationException("no actual archive selection");
        int named=Enumerable.Range(0,titles.ItemCount)
            .Single(i=>titles.GetItemText(i).Contains("留作复练",StringComparison.Ordinal));
        titles.Select(named);
        titles.EmitSignal(OptionButton.SignalName.ItemSelected,(long)named);
        var launch=_v12Home.FindChild("StudyRehearsal",true,false) as Button;
        Need(launch is { Disabled:false }&&launch.IsVisibleInTree(),"walked library has no actionable earned book");
        byte[] before=File.ReadAllBytes(_v12Store.SavePath);
        byte[] backup=File.ReadAllBytes(_v12Store.SavePath+".bak");
        // Emit from actual scene button after navigation; avoid injecting a private rehearsal handler directly.
        launch!.EmitSignal(BaseButton.SignalName.Pressed);
        await V12NextProcessFrame();
        var rehearsal=_v12;
        Need(rehearsal is {Practice:true} && !ReferenceEquals(rehearsal,live) &&
            JsonSerializer.Serialize(rehearsal.Sim.World.Manual.V12CaptureBuild())==JsonSerializer.Serialize(original),
            "live archive action failed to restore slot/ranks or used active expedition");
        for(int i=0;i<420;i++) rehearsal!.Step(1d/60d,V12Replay.Act(rehearsal,i));
        Need(rehearsal!.Facts.PaidHits>0,"restored book did not actually reach a practice target");
        V12PushKey(Key.Escape);
        await V12NextProcessFrame();
        Need(_v12Home.Active && _v12Store.Profile.TrialSeal==0 && _v12Store.Profile.Wins==1 &&
             File.ReadAllBytes(_v12Store.SavePath).SequenceEqual(before) &&
             File.ReadAllBytes(_v12Store.SavePath+".bak").SequenceEqual(backup),
            "normal rehearsed archive mutated resources or either persisted copy");
        V12PushKey(Key.R);
        await V12NextProcessFrame();
        Need(_v12 is {Practice:false} && !ReferenceEquals(_v12,live) && Sim.World.Hero.Level==1 &&
            Sim.World.Manual.EquippedCardCount==1,"quick retry inherited rehearsed card layout");
        GD.Print("V12 COMPLETE SCENE JOURNEY PASS | clean entry → 15 waves → owned archive rehearsal → unchanged bytes → next run");
    }

    private static int MatrixChoice(SwordManual book,int id)
    {
        if(!InkCards.IsCard(id))return -3;
        int role=id%3;
        bool ready=Enumerable.Range(0,InkCards.CardCount).Any(i=>i%3==role&&book.RankOf(i)>=(role==1?2:1));
        return (role==1&&!ready?100:role==2&&!ready?70:10)+(role==1&&book.RankOf(id)==1?40:0);
    }
}
