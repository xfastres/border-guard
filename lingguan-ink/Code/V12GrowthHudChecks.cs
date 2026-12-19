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
        void KeyPress(Key k, bool ctrl=false, bool shift=false)
        {
            using var press=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=true,CtrlPressed=ctrl,ShiftPressed=shift};
            using var release=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=false,CtrlPressed=ctrl,ShiftPressed=shift};
            root.PushInput(press,true);root.PushInput(release,true);
        }
        var sim=new CombatSimulation();sim.World.Manual.BeginCards(SwordSchool.ReturnEdge);
        var g=new V12GrowthRun(71);var h=new V12GrowthHud();stage.AddChild(h);
        int persisted=0, pageMoves=0;h.Bind(g,sim,()=>persisted++,()=>pageMoves++);await Frame();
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
        await Click("OpenRewards");Need(g.Offer?.Rows.Length==3 && persisted==1,"brand-new shown choices must persist once");
        KeyPress(Key.Escape);await Frame();KeyPress(Key.Tab);await Frame();KeyPress(Key.Escape);await Frame();KeyPress(Key.G);await Frame();
        Need(persisted==1 && pageMoves==5 && g.Paused,
            "development: book and cached pages must shield input without a disk write");
        var content = h.FindChild("Contents",true,false) as VBoxContainer;
        var scroll = content?.GetParent() as ScrollContainer;
        var kicker=h.FindChildren("*","Label",true,false).OfType<Label>()
            .FirstOrDefault(l=>l.IsVisibleInTree() && l.Text.Contains("休整已停表",StringComparison.Ordinal));
        Need(scroll!=null && kicker!=null && !scroll.IsAncestorOf(kicker),
            "reward title and frozen clock scroll away with cards");
        var headerBefore=kicker!.GetGlobalRect().Position;
        Need(root.GetVisibleRect().Encloses(kicker.GetGlobalRect()),"the pause banner is clipped off-screen");
        string? startFocus=root.GuiGetFocusOwner()?.Name;
        Need(startFocus=="Bank","opening a reward should focus fixed controls, not jump-scroll to accept");
        var firstTitle=h.FindChildren("*","Label",true,false).OfType<Label>()
            .First(l=>l.Text==InkCards.Name(g.Offer!.Rows[0]));
        Need(scroll!.GetGlobalRect().Encloses(firstTitle.GetGlobalRect()),"opening reward hid the first card title");
        KeyPress(Key.Space);await Frame();
        Need(g.Pending==2 && g.Paused && g.Resolved==0,"Space dash activated focused reward");
        KeyPress(Key.Key1,ctrl:true);await Frame();
        Need(g.Pending==2 && g.Paused && g.Resolved==0,"Ctrl+1 consumed an ordinary reward shortcut");
        KeyPress(Key.Tab);await Frame();var next=root.GuiGetFocusOwner();
        Need(g.Page==V12GrowthPage.Rewards && next!=null && next.Name=="Take1","Tab escaped the modal instead of navigating");
        KeyPress(Key.Tab,shift:true);await Frame();
        Need(root.GuiGetFocusOwner()?.Name=="Bank","Shift+Tab did not reverse focus inside reward modal");
        Button("Details").GrabFocus();
        KeyPress(Key.Enter);await Frame();
        Need(g.Paused && Button("Details").Text=="收起规则" && root.GuiGetFocusOwner()?.Name=="Details",
            "Enter activation or focus after rebuild failed");
        var headerAfter=h.FindChildren("*","Label",true,false).OfType<Label>()
            .First(l=>l.IsVisibleInTree() && l.Text.Contains("休整已停表",StringComparison.Ordinal));
        Need(headerAfter.GetGlobalRect().Position==headerBefore &&
             root.GetVisibleRect().Encloses(Button("Bank").GetGlobalRect()),
            "card scrolling moved the fixed title or its Close control");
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
        // Arrange a guard already acquired into its normal recall slot, then test only the
        // keyboard/mouse preview and not a fabricated attack or automatic socket move.
        Need(sim.World.Manual.RankOf(5)>0||V12BuildBook.Acquire(sim.World.Manual,5),"guard-preview setup");
        KeyPress(Key.Escape);await Frame();KeyPress(Key.Tab);await Frame();
        ActionSlot? oldSlot=sim.World.Manual.EquippedSlot(5);
        await Click("Card5");await Click("DestLight");
        Need(oldSlot==ActionSlot.Heavy && sim.World.Manual.EquippedSlot(5)==oldSlot &&
            h.FindChild("PreviewAction",true,false) is Label hint && hint.IsVisibleInTree() &&
                hint.Text.Contains("长按 K / 右键收回",StringComparison.Ordinal) &&
                scroll.GetGlobalRect().Encloses(hint.GetGlobalRect()),
            "guard move preview hides how to recover a pinned blade or moves the card implicitly");
        var focus=root.GuiGetFocusOwner();
        KeyPress(Key.Tab);await Frame();
        Need(g.Page==V12GrowthPage.Book && root.GuiGetFocusOwner()!=focus,"Tab closed book rather than navigating");
        await Click("CloseBook");Need(!g.Paused,"fixed close button did not close the book");
        GD.Print($"V12 GROWTH HUD CHECKS PASS view={root.GetVisibleRect().Size} actual-choice-rank={sim.World.Manual.RankOf(id)} accepted-actions={persisted}");
        stage.RemoveChild(h);h.Free();
    }
}
