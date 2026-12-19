using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace LingguanInk;

// Deliberately opt-in; not called by a normal game session. To run, add a temporary
// Control to an isolated Godot SceneTree, await Run(stage), and quit on success.
internal static class V12GrowthHudChecks
{
    internal static async Task Run(Control stage)
    {
        void Need(bool ok,string why){if(!ok)throw new InvalidOperationException("V12 Growth HUD: "+why);}
        async Task Frame(){await stage.ToSignal(stage.GetTree(),SceneTree.SignalName.ProcessFrame);await stage.ToSignal(stage.GetTree(),SceneTree.SignalName.ProcessFrame);}
        var root=stage.GetViewport();
        void KeyPress(Key k)
        {
            using var press=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=true};
            using var release=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=false};
            root.PushInput(press,true);root.PushInput(release,true);
        }
        var sim=new CombatSimulation();sim.World.Manual.BeginCards(SwordSchool.ReturnEdge);
        var g=new V12GrowthRun(71);var h=new V12GrowthHud();stage.AddChild(h);
        int persisted=0;h.Bind(g,sim,()=>persisted++);await Frame();
        Button Button(string name) => h.FindChild(name,true,false) as Button ?? throw new InvalidOperationException("Missing HUD button "+name);
        async Task Click(string name)
        {
            await Frame();var b=Button(name);Need(b.IsVisibleInTree() && !b.Disabled,name+" inactive");
            // Narrow windows allow scrolling rather than clipping controls out of reach.
            for(Node? p=b.GetParent();p!=null;p=p.GetParent())
                if(p is ScrollContainer sc){sc.EnsureControlVisible(b);break;}
            await Frame();
            var pos=b.GetGlobalRect().GetCenter();Need(root.GetVisibleRect().HasPoint(pos),name+" offscreen "+pos);
            using var move=new InputEventMouseMotion{Position=pos,GlobalPosition=pos};
            using var down=new InputEventMouseButton{Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.Left,Pressed=true};
            using var up=new InputEventMouseButton{Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.Left,Pressed=false};
            root.PushInput(move,true);root.PushInput(down,true);root.PushInput(up,true);
            await Frame();
        }
        g.RecordLevel(2);g.RecordLevel(3);g.RecordLevel(4);h.Sync();
        KeyPress(Key.G);await Frame();Need(!g.Paused && persisted==0,"battle key leaked");
        g.SetSafe(true);h.Sync();await Frame();
        Need(!g.Paused,"break forcibly opened an offer");
        await Click("OpenRewards");Need(g.Offer?.Rows.Length==3,"click to open");
        int id=g.Offer!.Rows[0],before=sim.World.Manual.RankOf(id);await Click("Take1");
        Need(g.Pending==1&&!g.Paused&&sim.World.Manual.RankOf(id)==before+1,"click did not acquire selected row");
        KeyPress(Key.G);await Frame();Need(g.Page==V12GrowthPage.Rewards,"shortcut to next separately earned offer");
        await Click("Refresh");Need(g.Offer!.Refreshed && Button("Refresh").Disabled,"one free refresh");
        var rows=(int[])g.Offer.Rows.Clone();
        KeyPress(Key.Escape);await Frame();Need(!g.Paused,"defer failed");
        KeyPress(Key.G);await Frame();Need(g.Offer!.Rows.SequenceEqual(rows),"reopening re-rolled");
        KeyPress(Key.Key2);await Frame();Need(g.Pending==0 && !g.Paused,"keyboard choice failed");
        KeyPress(Key.Tab);await Frame();Need(g.Page==V12GrowthPage.Book,"book opening");
        int priorRank=sim.World.Manual.RankOf(0);await Click("Card0");await Click("DestDash");await Click("Equip");
        Need(sim.World.Manual.EquippedSlot(0)==ActionSlot.Dash,"preview/equip did not change real loadout");
        await Click("Unequip");Need(sim.World.Manual.RankOf(0)==priorRank && sim.World.Manual.EquippedSlot(0)==null,"put into reserve");
        KeyPress(Key.Tab);await Frame();Need(!g.Paused,"book did not close");
        GD.Print($"V12 GROWTH HUD CHECKS PASS view={root.GetVisibleRect().Size} actual-choice-rank={sim.World.Manual.RankOf(id)} accepted-actions={persisted}");
        stage.RemoveChild(h);h.Free();
    }
}
