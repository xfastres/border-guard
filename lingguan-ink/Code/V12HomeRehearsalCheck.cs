using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
namespace LingguanInk;
public partial class V12HomeRehearsalCheck:Node
{
    public override void _Ready()=>Callable.From(Test).CallDeferred();
    private static IEnumerable<T> Scan<T>(Node n) where T:Node {
        foreach(var c in n.GetChildren()){if(c is T t)yield return t;foreach(var x in Scan<T>(c))yield return x;}
    }
    private static void Yes(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
    private async void Test(){
        var dir=Directory.CreateTempSubdirectory("lg-home-rehearsal-").FullName;
        try{
            var store=new V12MetaStore(dir);
            var run=V12Run.Begin(new(),97,SwordSchool.Thunder,store);
            for(int i=0;i<60*180&&!run.Clock.CanSave;i++)run.Step(1d/60,V12Replay.Act(run,i));
            Yes(run.Clock.CanSave&&store.Profile.Discoveries.Contains("return-thread"),"real first-wave recall witness");
            Yes(run.Advance(false),"actual next wave");
            for(int i=0;i<60*240&&run.Clock.Phase==V12Phase.Fighting;i++)run.Step(1d/60,default);
            Yes(run.Clock.Phase==V12Phase.Defeat&&store.BuildFacility("library")&&store.Research("return-thread","横渡"),"legit defeated run banked and titled");
            if(store.Profile.Facilities["arena"]==0)Yes(store.BuildFacility("arena"),"repair training facility");
            var fresh=new V12MetaStore(dir);var home=new V12HomeLayer();AddChild(home);home.Enter(fresh);
            void Move(Vector2 v){for(int i=0;i<850&&home.Walker.Feet.DistanceTo(v)>3.7f;i++)home.Walker.Advance((v-home.Walker.Feet).Normalized(),1f/60);Yes(home.Walker.Feet.DistanceTo(v)<5,"walk");home.Walker.Stop();}
            var anchor=V12HomeWalk.Sites.Single(s=>s.Key=="library").Approach;Move(new(660,home.Walker.Feet.Y));Move(new(660,anchor.Y));Move(anchor);
            Yes(home.TryUseNear(),"walk to library");
            void Select(string control,string match){
                var n=Scan<OptionButton>(home).Single(x=>x.Name==control);
                int i=Enumerable.Range(0,n.ItemCount).Single(i=>n.GetItemText(i).Contains(match,StringComparison.Ordinal));n.Select(i);n.EmitSignal(OptionButton.SignalName.ItemSelected,(long)i);}
            Select("LibraryBook","横渡");
            var button=Scan<Button>(home).FirstOrDefault(b=>b.Name=="StudyRehearsal"&&b.IsVisibleInTree());
            Yes(button!=null&&!button.Disabled,"saved witnessed book cannot be practiced from its archive");
            var archive=fresh.Profile.ArtPages["return-thread"];
            Yes(archive.PracticeBook!=null && archive.PracticeSeed==97,"earned witness is a real snapshot, not just a translated recap");
            var bytes=File.ReadAllBytes(fresh.SavePath);var backup=File.ReadAllBytes(fresh.SavePath+".bak");
            var quote=fresh.QuoteGeneration;
            V12HomeRehearsal? requested=null;
            home.RehearsalRequested+=req=>{requested=req;home.Leave();};
            button!.EmitSignal(BaseButton.SignalName.Pressed);Yes(requested?.Name=="横渡"&&!home.Active,"archive launch passed its selected record");
            string Show(V12BuildSnapshot b)=>JsonSerializer.Serialize(b);
            (int hits,int links,int clearTick,float hp,string layout) Compare(V12HomeRehearsal? picked,bool low){
                var t=V12Run.BeginPractice(new CombatSimulation(true),V12HomeRehearsal.PracticeSeed,SwordSchool.ReturnEdge);
                if(picked!=null)Yes(picked.Apply(t),"apply to isolated training");
                t.Sim.World.LowVfx=low;
                var start=t.Sim.World.Manual.V12CaptureBuild();
                int clear=-1;for(int i=0;i<1800;i++){t.Step(1d/60,V12Replay.Act(t,i));if(clear<0&&t.Sim.World.Enemies.Count==0)clear=i;}
                return(t.Facts.PaidHits,t.Facts.ChainHits,clear,t.Sim.World.Enemies.Sum(e=>e.Hp),Show(start));
            }
            var paid=Compare(requested,false);var lite=Compare(requested,true);var bare=Compare(null,false);

            Yes(paid.hits>0 && paid==lite,"paid recall trial/low FX consistent");
            Yes(paid.layout==Show(archive.PracticeBook!) && bare.layout!=paid.layout,"durable slots/ranks genuinely replace default practice");
            Yes((paid.hits,paid.links,paid.clearTick,paid.hp)!=(bare.hits,bare.links,bare.clearTick,bare.hp),"two legal loadouts had no observable battle difference");
            var ev=new V12MetaTrial(1,1,2,3,Guid.NewGuid());Yes(object.ReferenceEquals(requested!.Progress(ev),requested.Progress(ev)),"same display state allocates repeated status");
            home.Enter(fresh);home.ReturnFromRehearsal("横渡",new(100,33,19,7,Guid.NewGuid()));
            Yes(fresh.Profile.TrialSeal==0&&fresh.QuoteGeneration==quote&&File.ReadAllBytes(fresh.SavePath).SequenceEqual(bytes)&&
                File.ReadAllBytes(fresh.SavePath+".bak").SequenceEqual(backup),"trial mutated profile, primary or backup");
            var arena=V12HomeWalk.Sites.Single(s=>s.Key=="arena").Approach;Move(new(660,home.Walker.Feet.Y));Move(new(660,arena.Y));Move(arena);Yes(home.TryUseNear(),"walk into arena");
            Select("ArenaBook","横渡");var b2=Scan<Button>(home).Single(b=>b.Name=="ArenaRehearsal");Yes(!b2.Disabled,"arena route");
            // Another session changes this legal named recipe; never silently run a different one.
            var other=new V12MetaStore(dir);Yes(other.Research("return-thread","改名之谱"),"competing real edit");
            requested=null;b2.EmitSignal(BaseButton.SignalName.Pressed);
            Yes(home.Active && requested==null&&Scan<Label>(home).Any(l=>l.IsVisibleInTree()&&l.Text.Contains("请重新选择")),"stale panel started different data");
            Select("ArenaBook","改名之谱");b2=Scan<Button>(home).Single(b=>b.Name=="ArenaRehearsal");b2.EmitSignal(BaseButton.SignalName.Pressed);
            Yes(requested?.Name=="改名之谱" && !home.Active,"reconfirmed still cannot rehearse");home.Free();
            var next=V12Run.Begin(new(),97,SwordSchool.ReturnEdge,new V12MetaStore(dir));var initial=Show(next.Sim.World.Manual.V12CaptureBuild());
            Yes(!requested!.Apply(next)&&Show(next.Sim.World.Manual.V12CaptureBuild())==initial&&initial!=paid.layout,"isolated build leaked into played run");
            // Older receipts cannot reconstruct reserves, passive links, or slot order from a display summary.
            var oldDir=Directory.CreateDirectory(Path.Combine(dir,"old")).FullName;
            var old=new V12MetaStore(oldDir);Yes(old.BeginRun(13,SwordSchool.Thunder,out var id),"old head");
            var f=new V12MetaEvidence(10,24,5,3,2,0,80,[],[]);
            Yes(old.SaveSafe(id,1,0,"{}",f)&&old.FinishRun(id,false,f,"旧摘要","")&&old.BuildFacility("library")&&old.Research("return-thread","无原谱"),"old fixture");
            Yes(V12HomeRehearsal.Read(old,"return-thread",out var reason)==null&&reason.Contains("旧摘要"),"older text-only summary synthesized a book");
            await ArchiveLayout(old);
            GD.Print($"V12HOME PAID PRACTICE PASS same 16 real training targets, default hits/clearTick={bare.hits}/{bare.clearTick} archived={paid.hits}/{paid.clearTick} low-matched; primary+backup+generation unchanged; new-run untouched; stale retry and legacy refusal");
            GetTree().Quit(0);
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
        finally{try{Directory.Delete(dir,true);}catch(IOException){}}
    }

    // A text-only old archive can have a long, legitimate title. At all supported
    // sizes the selector must fit without hiding Escape's visible counterpart.
    private async System.Threading.Tasks.Task ArchiveLayout(V12MetaStore store)
    {
        const string full="暮雨横渡旧关雪夜再见孤城又斩长风一剑倚天归来";
        Yes(store.Research("return-thread",full),"long valid archive title refused");
        if(store.Profile.Facilities["arena"]==0)Yes(store.BuildFacility("arena"),"old arena");
        var view=new SubViewport {Size=new(480,360),HandleInputLocally=true};
        AddChild(view);var small=new V12HomeLayer();view.AddChild(small);small.Enter(store);
        try{
            async System.Threading.Tasks.Task Frames(){for(int j=0;j<8;j++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            await Frames();
            foreach(var site in new[]{"library","arena"})
            {
                var there=V12HomeWalk.Sites.Single(s=>s.Key==site).Approach;
                void Walk(Vector2 p){
                    for(int i=0;i<900 && small.Walker.Feet.DistanceTo(p)>3.7f;i++)
                        small.Walker.Advance((p-small.Walker.Feet).Normalized(),1f/60);
                    Yes(small.Walker.Feet.DistanceTo(p)<5,"narrow walk "+p);small.Walker.Stop();
                }
                Walk(new(660,small.Walker.Feet.Y));Walk(new(660,there.Y));Walk(there);
                Yes(small.TryUseNear()&&small.OpenSite==site,"open long archive");
                foreach(var size in new[]{new Vector2I(480,360),new Vector2I(640,360),new Vector2I(1600,900)}){
                    view.Size=size;await Frames();
                    var menu=Scan<OptionButton>(small).Single(b=>b.Name==(site=="library"?"LibraryBook":"ArenaBook"));
                    var panel=Scan<PanelContainer>(small).Single(b=>b.Name=="SiteDialog");
                    var close=Scan<Button>(small).Single(b=>b.Name=="CloseSite");
                    int i=Enumerable.Range(0,menu.ItemCount).Single(i=>menu.GetItemText(i).Contains(full,StringComparison.Ordinal));
                    menu.Select(i);menu.EmitSignal(OptionButton.SignalName.ItemSelected,(long)i);await Frames();
                    Yes(view.GetVisibleRect().Encloses(close.GetGlobalRect())&&view.GetVisibleRect().Encloses(panel.GetGlobalRect()),
                        $"long {site} archive at {size} pushed modal out: {panel.GetGlobalRect()}");
                    Yes(menu.TooltipText.Contains(full,StringComparison.Ordinal),"full selected title not accessible");
                    GD.Print($"V12HOME ARCHIVE WIDTH PASS {site} canvas={size} panel={panel.GetGlobalRect()} close={close.GetGlobalRect()} legacy=true");
                }
                Scan<Button>(small).Single(b=>b.Name=="CloseSite").EmitSignal(BaseButton.SignalName.Pressed);
            }
        }finally{view.Free();}
    }
}
