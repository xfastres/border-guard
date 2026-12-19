using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace LingguanInk;

// Exercises the real house controls, real movement and the real persistent service; all gameplay
// receipts below are *synthetic* and confined to an empty temporary profile. Not a run win or proof of feel.
internal static class V12HomeChecks
{
    internal static void Run(Node host)
    {
        static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("home: "+why);}
        var qualification=new V12MetaTrial(2,1,1,0,Guid.NewGuid());
        var incomplete=V12HomeLayer.TrialProgress(qualification with {PaidReturnHits=0},false);
        Check(incomplete.Contains("回剑命中 0/1")&&!incomplete.Contains("领印"),"trial status measures real paid recall, not just input");
        Check(V12HomeLayer.TrialProgress(qualification,false).Contains("归府领印"),"all paid trial goals expose award");
        Check(V12HomeLayer.TrialProgress(qualification,true).Contains("不产试印"),"rest trial must not advertise award");
        Check(V12HomeLayer.TrialProgress(qualification,false,true).Contains("已持印"),"held seal suppresses duplicate award");
        var folder=Directory.CreateTempSubdirectory("lingguan-v12-home-").FullName;
        var layer=new V12HomeLayer();
        try
        {
            host.AddChild(layer);
            var meta=new V12MetaStore(folder);Check(meta.BeginRun(807,SwordSchool.ReturnEdge,out var id),"fixture begin");
            var witness=new V12MetaEvidence(10,24,5,3,2,0,80,[],[]);
            for(int w=1;w<=3;w++)Check(meta.SaveSafe(id,w,w-1,"{}",witness),"fixture wave");
            Check(meta.FinishRun(id,false,witness,"fixture",""),"fixture settled");
            int tries=0, ordinary=0, quick=0, resumes=0;
            Guid trialWitness=Guid.NewGuid();
            layer.DepartRequested+=q=>{if(q)quick++;else ordinary++;layer.Leave();};
            layer.TrialRequested+=()=>{tries++;layer.Leave();};
            layer.ResumeRequested+=()=>{resumes++;layer.Leave();};
            layer.Enter(meta);
            static IEnumerable<T> Scan<T>(Node n) where T:Node
            {foreach(var c in n.GetChildren()){if(c is T t)yield return t;foreach(var child in Scan<T>(c))yield return child;}}
            void Press(string prefix)
            {var b=Scan<Button>(layer).First(x=>x.Text.StartsWith(prefix,StringComparison.Ordinal)&&x.IsVisibleInTree()&&!x.Disabled);b.EmitSignal(BaseButton.SignalName.Pressed);}
            void WalkPoint(Vector2 target)
            {
                for(int i=0;i<800 && layer.Walker.Feet.DistanceTo(target)>3.7f;i++)
                    layer.Walker.Advance((target-layer.Walker.Feet).Normalized(),1f/60f);
                Check(layer.Walker.Feet.DistanceTo(target)<5,"route to "+target);layer.Walker.Stop();
            }
            void Visit(string key)
            {
                var s=V12HomeWalk.Sites.Single(x=>x.Key==key);
                var endpoint=key=="gate"?s.Foot+Vector2.Up*12:s.Approach;
                WalkPoint(new(670,layer.Walker.Feet.Y));WalkPoint(new(670,endpoint.Y));WalkPoint(endpoint);
                Check(layer.TryUseNear()&&layer.OpenSite==key,"near "+key);
            }
            // Two stores are browsing the same file. The action belongs to a rendered quote,
            // not to the new price the second store's write would otherwise substitute.
            Visit("forge");
            var other=new V12MetaStore(folder);var beforeRepair=other.Profile.Materials;
            Check(other.BuildFacility("forge"),"fixture second courtyard repairs");
            Press("修复");
            Check(meta.HasQuoteConflict&&meta.Profile.Facilities["forge"]==1&&
                meta.Profile.Materials==beforeRepair-2,"stale repair does not also purchase the upgrade");
            Check(Scan<Button>(layer).Any(b=>b.IsVisibleInTree()&&b.Text.StartsWith("扩建铸剑炉")&&b.Text.Contains("6 材料"))&&
                Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.Contains("重新确认")),"same facility reveals its latest price");
            Press("归庭");
            foreach(string key in new[]{"forge","pool","library","dao","retreat","arena"})
            {
                Visit(key);
                if(meta.Profile.Facilities[key]==0)
                {
                    int before=meta.Profile.Materials;Press("修复");
                    Check(meta.Profile.Facilities[key]==1&&meta.Profile.Materials<before,"paid construction");
                    var visual=Scan<V12HomeLandmark>(layer).Single(x=>x.Site.Key==key);
                    Check(visual.Rank==1,"new visible building level: "+key);
                }
                switch(key)
                {
                    case "forge":
                        var edit=Scan<LineEdit>(layer).Single();edit.Text="断桥";
                        var imprint=Scan<OptionButton>(layer).Single();imprint.Select(1);
                        using(var busy=File.Open(meta.SavePath+".lock",FileMode.OpenOrCreate,System.IO.FileAccess.ReadWrite,FileShare.None))
                        {
                            Press("铸入");
                            Check(Scan<LineEdit>(layer).Single().Text=="断桥"&&
                                Scan<OptionButton>(layer).Single().Selected==1&&
                                meta.Profile.CoreName!="断桥","save rejection retains name and choice without writing");
                        }
                        Press("铸入");
                        Check(meta.Profile.CoreName=="断桥"&&meta.Profile.Inscription==SwordSchool.Thunder,"retry creates named blade exactly as entered");break;
                    case "pool":
                        Scan<OptionButton>(layer).Single().Select(1);Press("将所选");
                        Check(meta.Profile.Support==SwordSchool.Thunder,"equipped support");break;
                    case "library":
                        Scan<LineEdit>(layer).Single().Text="风归涧";Press("题名");
                        Check(meta.Profile.NamedArts.ContainsValue("风归涧"),"saved discovered art");break;
                    case "dao":
                        Press("参悟");Check(meta.Profile.Studied.Length==1,"study");break;
                    case "retreat":
                        var beforePractice=meta.GetBreakthroughStatus(swordPath:false);
                        Check(Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.Contains("持有试印：0/1")),"retreat shows current seal");
                        Check(Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.Contains($"用 1 枚试印需 {beforePractice.WithSealRequired}")),"retreat shows exact alternate threshold");
                        Check(Scan<Button>(layer).Single(b=>b.Text.StartsWith("尝试修仙")).Disabled!=beforePractice.CanProceed,"button readiness agrees with current rule");
                        Press("尝试修仙");Check(meta.Profile.CultivationRealm==1,"cultivation");break;
                    case "arena":
                        Press("入场试剑");Check(tries==1&&!layer.Active,"request actual trial");
                        var kills=meta.Profile.CoreKills;layer.ReturnFromTrial(new(2,1,0,0,Guid.NewGuid()));
                        Check(layer.Active&&meta.Profile.TrialSeal==0,"no false pass");
                        Visit("arena");Press("入场试剑");layer.ReturnFromTrial(new(3,1,1,0,trialWitness));
                        Check(tries==2&&meta.Profile.TrialSeal==1&&meta.Profile.CoreKills==kills,"trial witness, isolated kills");
                        continue;
                }
                Press("归庭");
            }
            Visit("retreat");Press("尝试剑道");Check(meta.Profile.SwordRealm==1&&meta.Profile.TrialSeal==0,"independent sword breakthrough");
            Check(!meta.RecordTrial(new(3,1,1,0,trialWitness)) && meta.Profile.TrialSeal==0,"used trial receipt cannot refill consumed seal");Press("归庭");
            Visit("gate");Press("下山");Check(ordinary==1&&quick==0,"gate takes normal route");
            layer.Enter(meta);Press("R　沿用");Check(quick==1&&!layer.Active,"quick restart");
            layer.Enter(meta,true);Press("R　续上次");Check(resumes==1&&quick==1&&!layer.Active,"resume cannot overwrite");
            // Reach all seven distinct approach points but never enter the footprint of an occupied building.
            var closedCourt=new V12HomeWalk();for(int i=0;i<600;i++)closedCourt.Advance(Vector2.Up,1f/60);
            Check(closedCourt.Feet.Y>401 && V12HomeWalk.Walkable(closedCourt.Feet),"tower collision");
            // The root already entered Home before delivering a trial receipt. An unsuccessful
            // receipt updates the visible message but must not reinitialize the active walker.
            layer.Enter(meta);
            WalkPoint(new(700,500));
            layer._Process(0);
            var anchored=layer.Walker;
            var spot=anchored.Feet;
            Check(Scan<V12HomeLandmark>(layer).All(m=>m.Near==(m.Site==anchored.Near())),"near marker switches from initial landmark");
            layer.ReturnFromTrial(new(0,0,0,0,Guid.NewGuid()));
            Check(ReferenceEquals(anchored,layer.Walker)&&layer.Walker.Feet==spot&&meta.Profile.TrialSeal==0,"active trial receipt does not re-enter or grant credit");
            Check(Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.StartsWith("未得试印",StringComparison.Ordinal)),"failure presents the honest trial status");
            for(int i=0;i<53;i++)layer._Process(.10);
            Check(Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.StartsWith("WASD 移动",StringComparison.Ordinal)),"expired notice restores default prompt");
            var loaded=new V12MetaStore(folder);
            Check(loaded.Profile.CoreName=="断桥"&&loaded.Profile.Support==SwordSchool.Thunder&&
                loaded.Profile.CultivationRealm==1&&loaded.Profile.SwordRealm==1&&loaded.Profile.Runs==1,"real reload, no pretend run");

            bool CopyHas(string text)=>Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.Contains(text));
            var original=File.ReadAllBytes(loaded.SavePath);
            layer.Enter(loaded);Press("H　档案");Press("剑诀图鉴");
            Check(CopyHas("回剑穿阵")&&CopyHas("风归涧"),"codex shows actual discovered and named sword art");
            Check(!Scan<Button>(layer).Any(b=>b.IsVisibleInTree()&&b.Text.StartsWith("题名")),"shortcut cannot perform the physical library's mutations");
            Press("回档案目录");Press("成就");
            Check(CopyHas("已达成 · 剑心初明")&&CopyHas("未达成 · 破关"),"list reflects real achievement evidence and incomplete goals");
            Press("回档案目录");Press("历练战史");
            Check(CopyHas("战败")&&CopyHas("种子 807")&&CopyHas("结算剑谱：fixture"),"history projects the persisted per-run result");
            Press("归庭");
            Check(File.ReadAllBytes(loaded.SavePath).SequenceEqual(original),"opening the full archive does not write the profile");

            var replicas=Path.Combine(folder,"replicas");Directory.CreateDirectory(replicas);
            var broken=new V12MetaStore(replicas);
            byte[] healthy=File.ReadAllBytes(loaded.SavePath);
            File.WriteAllBytes(broken.SavePath+".bak",healthy);
            File.WriteAllText(broken.SavePath,"invalid primary");
            Check(broken.Reload()&&V12HomeLayer.NoticeFor(broken)==V12HomeStorageNotice.RecoveredBackup,"valid writable mirror is labeled as backup recovery");
            layer.Enter(broken);
            Check(Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.Contains("已从备份恢复")),"backup recovery is visible at home");
            File.WriteAllText(broken.SavePath+".bak","invalid backup");
            Check(!broken.Reload()&&V12HomeLayer.NoticeFor(broken)==V12HomeStorageNotice.Unreadable,"both invalid replicas are not a new account");
            layer.Enter(broken);Visit("gate");
            int rechecks=0;
            layer.RecheckStorageRequested+=()=>{rechecks++;broken.Reload();layer.Enter(broken);};
            Check(!Scan<Button>(layer).Any(b=>b.IsVisibleInTree()&&b.Text.StartsWith("下山")),"unreadable archives have no depart action");
            Press("重新检查");
            Check(rechecks==1&&!broken.Readable&&File.ReadAllText(broken.SavePath)=="invalid primary"&&
                File.ReadAllText(broken.SavePath+".bak")=="invalid backup","real recheck preserves unreadable replicas");
            File.WriteAllBytes(broken.SavePath+".bak",healthy);
            using(var oversized=File.OpenWrite(broken.SavePath))oversized.SetLength(2*1024*1024+1);
            Check(broken.Reload()&&broken.WriteProtected&&V12HomeLayer.NoticeFor(broken)==V12HomeStorageNotice.ReadOnly,
                "valid readonly profile is still inspectable");
            layer.Enter(broken);Visit("arena");
            Check(!Scan<Button>(layer).Any(b=>b.IsVisibleInTree()&&b.Text=="入场试剑")&&
                Scan<Label>(layer).Any(l=>l.IsVisibleInTree()&&l.Text.Contains("只读")),"read-only arena cannot start a sealed trial");
            GD.Print("V12 HOME PASS · 6 facilities / 7 walk-up anchors / quote refresh, dual breakthrough, trial, gate, replay and archive recovery (isolated synthetic profile)");
        }
        finally
        {
            layer.Free();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
