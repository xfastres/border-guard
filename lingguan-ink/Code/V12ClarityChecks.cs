using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace LingguanInk;

// Isolated Control scene, actual canvas layout and real accepted commands; not a renderer benchmark.
internal static class V12ClarityChecks
{
    internal static async Task Run(Control stage)
    {
        async Task Frames(){for(int i=0;i<3;i++) await stage.ToSignal(stage.GetTree(),SceneTree.SignalName.ProcessFrame);}
        void Need(bool ok,string why){if(!ok)throw new InvalidOperationException("V12 clarity: "+why);}
        var view=new SubViewport{Size=new(800,450),Disable3D=true};
        stage.AddChild(view);
        try{
            var hud=new InkHud();view.AddChild(hud);await Frames();
            var sim=new CombatSimulation();_ = V12Run.Begin(sim,97,SwordSchool.ReturnEdge,null);hud.Bind(sim);await Frames();
            Label[] Labels()=>hud.FindChildren("*","Label",true,false).OfType<Label>().Where(l=>l.IsVisibleInTree()).ToArray();
            bool Shows(string text)=>Labels().Any(l=>l.Text.Contains(text,StringComparison.Ordinal));
            bool shot=Shows("左键 / J 发剑") && Shows("WASD");
            // Two actual commands and a completed catch should retire the generic "repeat these buttons" instruction.
            var point=sim.World.Hero.Pos+Vector2.Right*200;
            sim.V12SwordTick(1f/60,new(point,FirePressed:true)); hud.Refresh();
            for(int i=0;i<20;i++)sim.V12SwordTick(1f/60,default);
            sim.V12SwordTick(1f/60,new(point,RecallPressed:true));sim.V12SwordTick(1f/60,default);
            for(int i=0;i<23;i++)sim.V12SwordTick(1f/60,default);
            hud.Refresh();await Frames();
            bool caught=sim.V12Swords.Catches>0 && !Shows("左键 / J 发剑 · E 改向");
            bool added=V12BuildBook.Acquire(sim.World.Manual,1);
            hud.Refresh();await Frames();
            bool recipe=Shows(sim.BuildAutoHint);
            var boss=new EnemyState{Id=710,Kind=EnemyKind.Boss,Hp=900,MaxHp=900,Radius=25,
                Pos=sim.World.Hero.Pos-new Vector2(800,300)};
            sim.World.ActiveBoss=boss;sim.World.Enemies.Add(boss);hud.Refresh();await Frames();
            var top=Labels();var bossTitle=top.First(l=>l.Text.Contains("关底首领",StringComparison.Ordinal));
            var bossPanel=(PanelContainer)bossTitle.GetParent().GetParent();
            var health=top.First(l=>l.Text.StartsWith("气血 ",StringComparison.Ordinal));
            var vital=(Control)health.GetParent();
            var status=top.First(l=>l.Text.Contains("第1/15潮",StringComparison.Ordinal));
            var objective=(PanelContainer)status.GetParent().GetParent();
            bool overlap=bossPanel.GetGlobalRect().Intersects(vital.GetGlobalRect()) ||
                bossPanel.GetGlobalRect().Intersects(objective.GetGlobalRect());
            GD.Print($"V12 CLARITY view={view.Size} initial={shot} catch={sim.V12Swords.Catches} lessonRetired={caught} fullRecipeInBattle={recipe} bossOverlap={overlap} boss={bossPanel.GetGlobalRect()}");
            Need(shot && caught && added && !recipe && !overlap,"repeat lesson, battle recipe or overlapping boss/goal panels");
            // Reflow the same live controls as the player resizes their display; force
            // the actionable failure copy, not merely the shortest neutral objective.
            sim.V12SwordTick(1f/60,new(point,FirePressed:true,FireHeld:true));
            sim.V12SwordTick(1f/60,new(point,FireHeld:true));
            bool allFit=true;
            foreach(var size in new Vector2I[]{new(640,360),new(800,450),new(960,540),new(1220,686),new(1240,698),new(1264,711),new(1280,720),new(1600,900)})
            {
                view.Size=size;hud.Refresh();await Frames();hud.Refresh();await Frames();
                var healthRect=vital.GetGlobalRect();var objectiveRect=objective.GetGlobalRect();var bossRect=bossPanel.GetGlobalRect();
                bool fits=view.GetVisibleRect().Encloses(healthRect) && view.GetVisibleRect().Encloses(objectiveRect) &&
                    view.GetVisibleRect().Encloses(bossRect) && !objectiveRect.Intersects(healthRect) &&
                    !bossRect.Intersects(objectiveRect) && !bossRect.Intersects(healthRect);
                GD.Print($"V12 CLARITY LAYOUT {size} fits={fits} health={healthRect} goal={objectiveRect} boss={bossRect}");
                allFit&=fits;
            }
            Need(allFit,"crowded small-screen layout still overlaps or escapes a viewport");
            Need(Shows("松开") && Shows("收剑"),"empty held does not explain how to recover");
            int returnContacts=0,steerContacts=0;
            sim.V12SwordPaid+=(id,slot,enemy,contact,automatic)=>{
                if(automatic)return;
                if(slot==ActionSlot.Heavy)returnContacts++;
                if(slot==ActionSlot.Flying)steerContacts++;
            };
            void Settle(int n){for(int i=0;i<n;i++)sim.V12SwordTick(1f/60,default);hud.Refresh();}
            EnemyState Target(int id,Vector2 pos)
            {
                var enemy=new EnemyState{Id=id,Pos=pos,Hp=1000,MaxHp=1000,Radius=18};
                sim.World.Enemies.Add(enemy);return enemy;
            }
            sim.V12SwordTick(1f/60,new(point));Settle(22);
            Need(returnContacts==0 && Shows("让回剑穿过敌人") && !Shows("按 E 改向"),
                "accepted harmless return/catch incorrectly retired the return lesson");
            var hand=sim.World.Hero.Pos;
            var returnTarget=Target(711,hand+Vector2.Right*118);
            sim.V12SwordTick(1f/60,new(point,RecallPressed:true));Settle(24);
            Need(returnContacts>0 && returnTarget.Hp<returnTarget.MaxHp,"return proof did not pay an actual enemy");
            sim.World.Enemies.Remove(returnTarget);
            sim.V12SwordTick(1f/60,new(point,FirePressed:true));Settle(27);
            Need(!Shows("让回剑穿过敌人") && Shows("按 E 改向"),
                "paid return did not advance to the steer lesson");
            sim.V12SwordTick(1f/60,new(point+Vector2.Down*200,SteerPressed:true));Settle(27);
            Need(steerContacts==0 && Shows("按 E 改向"),"accepted harmless steer incorrectly retired its lesson");
            var live=sim.V12Swords.Blades.First(b=>b.Phase==V12BladePhase.Hover);
            var turn=live.Pos+Vector2.Up*250;
            var steerTarget=Target(712,live.Pos.Lerp(turn,.55f));
            sim.V12SwordTick(1f/60,new(turn,SteerPressed:true));Settle(25);
            Need(steerContacts>0 && steerTarget.Hp<steerTarget.MaxHp && !Shows("按 E 改向"),
                "paid manual steer did not advance past its lesson");
            sim.World.Enemies.Remove(steerTarget);
            GD.Print($"V12 CLARITY practiceProof manualReturn={returnContacts} manualSteer={steerContacts} harmless=false");
            Need(V12BuildBook.Acquire(sim.World.Manual,2) && V12BuildBook.Acquire(sim.World.Manual,1) && sim.BuildAutoReady,
                "earned-card formation fixture");
            hud.Refresh();Need(Shows("手动接管"),"newly formed auto has no handoff cue");
            sim.World.ElapsedTime+=4.1f;
            for(int i=0;i<240;i++)hud.Refresh();
            Need(!Shows("手动接管") && sim.BuildAutoReady,"formed cue did not retire after combat time");
            sim.World.LowVfx=true;hud.Refresh();
            Need(!Shows("手动接管") && sim.BuildAutoReady,"low FX resurrected lesson or altered build");


        }finally{stage.RemoveChild(view);view.Free();}
    }
}
