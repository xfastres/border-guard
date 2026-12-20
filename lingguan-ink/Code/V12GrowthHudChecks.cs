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
        await V12ClarityChecks.Run(stage);
        var sim=new CombatSimulation();sim.World.Manual.BeginCards(SwordSchool.ReturnEdge);
        var g=new V12GrowthRun(71);var h=new V12GrowthHud();stage.AddChild(h);
        int persisted=0, pageMoves=0;h.Bind(g,sim,()=>persisted++,()=>pageMoves++);await Frame();
        Button Button(string name) => h.FindChild(name,true,false) as Button ?? throw new InvalidOperationException("Missing HUD button "+name);
        async Task<Vector2> ButtonPoint(string name)
        {
            await Frame();var b=Button(name);Need(b.IsVisibleInTree() && !b.Disabled,name+" inactive");
            for(Node? p=b.GetParent();p!=null;p=p.GetParent())
                if(p is ScrollContainer sc){sc.EnsureControlVisible(b);break;}
            await Frame();
            var pos=b.GetGlobalRect().GetCenter();Need(root.GetVisibleRect().HasPoint(pos),name+" offscreen "+pos);
            return pos;
        }
        void Move(Vector2 p)
        {
            using var e=new InputEventMouseMotion{Position=p,GlobalPosition=p};root.PushInput(e,true);
        }
        void Press(Vector2 p,bool down)
        {
            using var e=new InputEventMouseButton{Position=p,GlobalPosition=p,ButtonIndex=MouseButton.Left,Pressed=down};
            root.PushInput(e,true);
        }
        async Task Click(string name)
        {
            Vector2 p=await ButtonPoint(name);Move(p);
            Need(root.GuiGetHoveredControl()==Button(name),name+" not actual hover");
            Press(p,true);Press(p,false);await Frame();
        }
        g.RecordLevel(2);g.RecordLevel(3);g.RecordLevel(4);h.Sync();
        KeyPress(Key.G);await Frame();Need(!g.Paused && persisted==0,"battle key leaked");
        g.SetSafe(true);h.Sync();await Frame();
        Need(!g.Paused && h.RestPendingText.Contains("下次休整",StringComparison.Ordinal),
            "ordinary break forcibly opened, or did not explain that pending rewards survive");
        var open=await ButtonPoint("OpenRewards");Move(open);
        Need(root.GuiGetHoveredControl()==Button("OpenRewards"),"reward opener not actual hover");
        Press(open,true);await Frame();
        Need(!g.Paused && g.Offer==null && persisted==0,"opening on down froze time or consumed RNG");
        Vector2 outside=new(2,root.GetVisibleRect().Size.Y/2);Move(outside);Press(outside,false);await Frame();
        Need(!g.Paused && g.Offer==null && persisted==0,"drag-out mouse release failed to cancel");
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
        var carry=h.FindChild("RewardWindowHint",true,false) as Label;
        Need(carry!=null && !scroll!.IsAncestorOf(carry) && carry.IsVisibleInTree() &&
            carry.Text.Contains("下次休整",StringComparison.Ordinal) &&
            root.GetVisibleRect().Encloses(carry.GetGlobalRect()),
            "ordinary reward window does not explain that unclaimed rewards carry to the next safe break");
        Need(root.GetVisibleRect().Encloses(kicker.GetGlobalRect()),"the pause banner is clipped off-screen");
        string? startFocus=root.GuiGetFocusOwner()?.Name;
        Need(startFocus=="Bank","opening a reward should focus fixed controls, not jump-scroll to accept");
        var firstTitle=h.FindChildren("*","Label",true,false).OfType<Label>()
            .First(l=>l.Text==InkCards.Name(g.Offer!.Rows[0]));
        Need(scroll!.GetGlobalRect().Encloses(firstTitle.GetGlobalRect()),"opening reward hid the first card title");
        int DraftCopy() => h.FindChild("Reward0",true,false)!.FindChildren("*","Label",true,false)
            .OfType<Label>().Where(l=>l.IsVisibleInTree()).Sum(l=>l.Text.Length);
        int summaryChars=DraftCopy();
        var row0=g.Offer!.Rows[0];var cardPreview=V12BuildBook.Preview(sim.World.Manual,row0);
        bool AnyRewardLine(string value) => h.FindChild("Reward0",true,false)!.FindChildren("*","Label",true,false)
            .OfType<Label>().Any(l=>l.IsVisibleInTree() && l.Text==value);
        Need(!AnyRewardLine(cardPreview.Formation) && AnyRewardLine(cardPreview.Action),
            $"basic reward card repeats a full automatic build recipe; overview text chars={summaryChars}");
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
        int expandedChars=DraftCopy();
        Need(AnyRewardLine(cardPreview.Formation) && expandedChars>summaryChars && AnyRewardLine(cardPreview.Action),
            "Details does not recover the full, true rule projection");
        GD.Print($"V12 DRAFT CLARITY overviewChars={summaryChars} detailChars={expandedChars} slotActionAlwaysVisible=true");
        var headerAfter=h.FindChildren("*","Label",true,false).OfType<Label>()
            .First(l=>l.IsVisibleInTree() && l.Text.Contains("休整已停表",StringComparison.Ordinal));
        Need(headerAfter.GetGlobalRect().Position==headerBefore &&
             root.GetVisibleRect().Encloses(Button("Bank").GetGlobalRect()),
            "card scrolling moved the fixed title or its Close control");
        int id=g.Offer!.Rows[0],before=sim.World.Manual.RankOf(id);
        int revision=persisted,remaining=g.Pending;
        Vector2 accept=await ButtonPoint("Take1");Move(accept);
        Need(root.GuiGetHoveredControl()==Button("Take1"),"reward confirm not actual hover");
        Press(accept,true);await Frame();
        Need(g.Pending==remaining && g.Resolved==0 && persisted==revision,"mouse down committed a reward");
        Move(outside);Press(outside,false);await Frame();
        Need(g.Pending==remaining && g.Resolved==0 && persisted==revision,"cancelled click committed a reward");
        await Click("Take1");
        Need(g.Pending==1&&!g.Paused&&sim.World.Manual.RankOf(id)==before+1,"click did not acquire selected row");
        KeyPress(Key.G);await Frame();Need(g.Page==V12GrowthPage.Rewards,"shortcut to next separately earned offer");
        await Click("Refresh");Need(g.Offer!.Refreshed && Button("Refresh").Disabled,"one free refresh");
        var rows=(int[])g.Offer.Rows.Clone();
        KeyPress(Key.Escape);await Frame();Need(!g.Paused,"defer failed");
        KeyPress(Key.G);await Frame();Need(g.Offer!.Rows.SequenceEqual(rows),"reopening re-rolled");
        KeyPress(Key.Key2);await Frame();Need(g.Pending==0 && !g.Paused,"keyboard choice failed");
        KeyPress(Key.Tab);await Frame();Need(g.Page==V12GrowthPage.Book,"book opening");
        var readingCopy=Button("CloseBook");
        KeyPress(Key.Escape);await Frame();KeyPress(Key.Tab);await Frame();
        Need(ReferenceEquals(readingCopy,Button("CloseBook")) && root.GuiGetFocusOwner()==readingCopy,
            "unchanged sword book rebuilt every Control on repeated Tab / Esc or lost keyboard focus");
        int priorRank=sim.World.Manual.RankOf(0),priorEdit=persisted;
        var priorSlot=sim.World.Manual.EquippedSlot(0);
        var firstPreview=h.FindChild("PreviewAction",true,false);
        var destination=Button("DestDash");
        await Click("Card0");await Click("DestDash");
        Need(ReferenceEquals(readingCopy,Button("CloseBook")) &&
             ReferenceEquals(firstPreview,h.FindChild("PreviewAction",true,false)) &&
             ReferenceEquals(destination,Button("DestDash")) &&
             root.GuiGetFocusOwner()==destination && destination.Text.StartsWith("●",StringComparison.Ordinal),
             "reading a card or inspecting a new slot rebuilt modal nodes or broke focus");
        Need(sim.World.Manual.EquippedSlot(0)==priorSlot && persisted==priorEdit &&
             !Button("Equip").Disabled &&
             h.FindChild("PreviewAction",true,false) is Label dashAction &&
                 dashAction.Text==V12BuildBook.Preview(sim.World.Manual,0,ActionSlot.Dash).Action,
             "trial slot preview secretly edited setup or showed an old slot action");
        await Click("Equip");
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
        var restModel=new V12GrowthRun(19);
        for(int lv=2;lv<=6;lv++)restModel.RecordLevel(lv);
        restModel.SetSafe(true);
        while(restModel.Pending>0)
        {
            Need(restModel.OpenRewards(V12GrowthService.Catalog(sim.World.Manual,restModel)) && restModel.Skip(),
                "earn test shards through the normal three skip operations");
        }
        var hero=sim.World.Hero;hero.Hp=hero.MaxHp;hero.Intent=hero.MaxIntent;
        h.Bind(restModel,sim,()=>{});KeyPress(Key.Tab);await Frame();
        Need(restModel.Shards==3 && Button("Breathe").Disabled && Button("Breathe").Text.Contains("已满"),
            "full resources falsely offer a spendable heal");
        KeyPress(Key.Escape);hero.Hp-=20;KeyPress(Key.Tab);await Frame();
        Need(!Button("Breathe").Disabled,"injured player with three shards cannot breathe");
        await Click("Breathe");
        Need(restModel.Shards==0 && hero.Hp==hero.MaxHp && Button("Breathe").Disabled,
            "actual treatment does not update resource, payout and available action together");
        KeyPress(Key.Escape);await Frame();
        // Purposefully a screenshot-free HUD fixture: the wave director validates a
        // structurally legal boundary from the real plan. This doesn't claim wave combat was played here.
        var lastSim=new CombatSimulation();lastSim.World.Manual.BeginCards(SwordSchool.Thunder);
        var last=new V12GrowthRun(97);
        last.RecordLevel(2);last.RecordLevel(3);last.RecordLevel(4);last.SetSafe(true);
        void LoadBoundary(int wave)
        {
            var plan=new V12TidePlan(wave,97);
            lastSim.V12TideRestore(new(97,wave,plan.Total,plan.Total,0,6000,600,false,plan.Total,plan.Total,plan.Total+1,0));
            h.Bind(last,lastSim,()=>{});
        }
        LoadBoundary(4);
        Need(lastSim.V12TideCanChallenge && h.RestPendingText.Contains("提前决战",StringComparison.Ordinal)
            && !h.RestPendingText.Contains("最后",StringComparison.Ordinal),
            "optional early challenge appears to end the regular reward route");
        KeyPress(Key.G);await Frame();
        Need(h.FindChild("RewardWindowHint",true,false) is Label early && early.IsVisibleInTree() &&
            early.Text.Contains("若提前决战",StringComparison.Ordinal),
            "optional early final consequence absent from the draft");
        KeyPress(Key.Escape);await Frame();
        LoadBoundary(CombatSimulation.V12TideWaves-1);
        KeyPress(Key.G);await Frame();
        var closing=h.FindChild("RewardWindowHint",true,false) as Label;
        Need(h.RestPendingText.Contains("最后",StringComparison.Ordinal),
            "outside the menu, final rest suggests another reward window");
        Need(last.Paused && closing?.IsVisibleInTree()==true &&
            closing.Text.Contains("最后",StringComparison.Ordinal) && !closing.Text.Contains("下次休整",StringComparison.Ordinal) &&
            root.GetVisibleRect().Encloses(closing.GetGlobalRect()),
            "final tide reward window incorrectly promises another break");
        KeyPress(Key.Escape);await Frame();
        Need(lastSim.V12TideAdvance(),"final warning fixture did not start the general");
        last.SetSafe(false);h.Sync();await Frame();KeyPress(Key.G);KeyPress(Key.Tab);await Frame();
        Need(h.CombatPendingText.Contains("决战",StringComparison.Ordinal) &&
            !h.CombatPendingText.Contains("下次休整",StringComparison.Ordinal) &&
            h.TerminalPendingText.Contains("2 次",StringComparison.Ordinal),
            "final fight/recap projections do not distinguish unclaimed opportunities");
        Need(!last.Paused && !Button("OpenRewards").IsVisibleInTree() && last.Pending==2 && last.Resolved==0,
            "terminal wave exposed a reward operation or spent pending rewards");
        GD.Print($"V12 GROWTH HUD CHECKS PASS view={root.GetVisibleRect().Size} actual-choice-rank={sim.World.Manual.RankOf(id)} accepted-actions={persisted}");
        stage.RemoveChild(h);h.Free();
    }
}
