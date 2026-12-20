using System;
using System.Linq;
using Godot;

namespace LingguanInk;

// Lightweight safe-period HUD. Model operations are guarded independently of this view,
// so scripting an accept key during combat cannot claim a reward. No gameplay clock in UI.
public partial class V12GrowthHud : Control
{
    V12GrowthRun? _growth; CombatSimulation? _sim; Action? _changed, _pageChanged;
    Func<Func<bool>,bool>? _commit;
    HBoxContainer _bar=null!; PanelContainer _window=null!; ColorRect _veil=null!;
    VBoxContainer _body=null!,_header=null!; Button _open=null!;
    ScrollContainer _scroll=null!; Label _saveWarning=null!; int _renderTicket;
    public Func<string>? SaveIssue {get;set;}
    int _selected=-1; ActionSlot _target=ActionSlot.Light; bool _details;
    string _notice=""; bool _wasSafe, _dirty=true, _showOverview; int _lastPending=-1; V12GrowthPage _lastPage=(V12GrowthPage)(-1);
    static readonly ActionSlot[] Slots=[ActionSlot.Light,ActionSlot.Heavy,ActionSlot.Flying,ActionSlot.Dash,ActionSlot.Ultimate];
    static readonly string[] Keys=["J","K","E","空格","Q"];

    // The existing wave director decides whether another safe break is possible.
    // This projection only tells the truth about the current pending ledger.
    private bool LastRewardWindow => _sim?.V12TideWave == CombatSimulation.V12TideWaves - 1;
    private bool FinalFight => _sim?.V12TideWave == CombatSimulation.V12TideWaves;
    private string RewardWindowText => LastRewardWindow
        ? "决战前最后一次领诀；未领机会不会带回洞府。"
        : _sim?.V12TideCanChallenge == true
            ? "普通潮可暂存；若提前决战，请先领诀。"
            : "普通潮暂存后，可在下次休整继续领取。";

    internal string RestPendingText => _growth is not { Pending: > 0 } ? "" : LastRewardWindow
        ? "最后一次领诀 [G] · 决战后未领不带回"
        : _sim?.V12TideCanChallenge == true
            ? "可先领诀 [G] · 提前决战后不能再领"
            : "未领剑诀留到下次休整";
    internal string CombatPendingText => _growth is not { Pending: > 0 } growth ? "" : FinalFight
        ? $"剑诀未领 ×{growth.Pending} · 决战期间无法领取"
        : $"剑诀待领 ×{growth.Pending} · 下次休整领取";
    internal string TerminalPendingText => _growth is not { Pending: > 0 } growth ? "" :
        $"本局另有 {growth.Pending} 次剑诀未领，不带回洞府。";

    public override void _Ready()
    {
        Name="V12GrowthHud"; MouseFilter=MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _bar=new HBoxContainer {Name="RestActions",Alignment=BoxContainer.AlignmentMode.Center,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(_bar); _bar.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        _bar.OffsetLeft=-235;_bar.OffsetRight=235;_bar.OffsetTop=-88;_bar.OffsetBottom=-44;
        _bar.AddThemeConstantOverride("separation",10);
        _open=MakeButton(_bar,"领取剑诀","OpenRewards",OpenRewards);
        MakeButton(_bar,"剑谱 [Tab]","OpenBook",OpenBook);
        _veil=new ColorRect {Name="StudyVeil",Color=new Color(.018f,.03f,.045f,.76f),MouseFilter=MouseFilterEnum.Stop,Visible=false};
        AddChild(_veil);_veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _window=new PanelContainer {Name="StudyWindow",MouseFilter=MouseFilterEnum.Stop,Visible=false};
        AddChild(_window); _window.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        void FitWindow()
        {
            var v=GetViewportRect().Size;bool small=v.X<1150 || v.Y<650;
            _window.AnchorLeft=small?.045f:.12f;_window.AnchorRight=1f-_window.AnchorLeft;
            _window.AnchorTop=small?.035f:.10f;_window.AnchorBottom=1f-_window.AnchorTop;
        }
        FitWindow();Resized+=FitWindow;
        _window.AddThemeStyleboxOverride("panel",InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg,InkUiTheme.BrassMid,2,5,24,18));
        var layout=Column(_window,"ModalLayout");
        _saveWarning=LabelLine(layout,"安全点写入失败。未确认的改动不会生效，请重试。",17,InkUiTheme.VermilionRim);
        _saveWarning.Name="SaveIssue";_saveWarning.Hide();
        _header=Column(layout,"FixedHeading");
        _scroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            FollowFocus=true,SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsVertical=SizeFlags.ExpandFill};
        layout.AddChild(_scroll);_body=Column(_scroll,"Contents");_body.AddThemeConstantOverride("separation",12);
        Sync();
    }
    public void Bind(V12GrowthRun growth,CombatSimulation sim,Action onChanged,Action? onPageChanged=null,
        Func<Func<bool>,bool>? commit=null)
    {
        _bookFocus=null;_growth=growth;_sim=sim;_changed=onChanged;_pageChanged=onPageChanged;_commit=commit;_selected=-1;_target=ActionSlot.Light;_notice="";_details=false;_showOverview=false;_dirty=true;Sync();
    }
    void Act(Func<bool> f,string failure="",bool persist=true,bool overviewOnSuccess=false)
    {
        if(_growth==null || _sim==null || !_growth.Safe) return;
        var previous=_growth.Page;
        bool useCommit=persist && _commit!=null, attempted=false, accepted=false;
        bool Mutate(){attempted=true;return accepted=f();}
        bool ok=useCommit?_commit!(Mutate):Mutate();
        if(ok)
        {
            _notice="";_dirty=true;
            if(overviewOnSuccess)_showOverview=true;
            if(persist && !useCommit)_changed?.Invoke();
            if(previous!=_growth.Page)_pageChanged?.Invoke();
        }
        else
        {
            _notice=useCommit && (!attempted || accepted)?"此次操作未保存，原状态保留。":failure;
            _dirty=true;
        }
        Sync();
    }
    // Opening reveals durable RNG only the first time; temporarily hiding a known
    // offer or reading the book must not do a synchronous file transaction.
    void OpenRewards() => Act(()=>_growth!.OpenRewards(V12GrowthService.Catalog(_sim!.World.Manual,_growth)),
        "尚未积下可领的剑诀。",persist:_growth?.HasBankedOffer==false);
    void OpenBook()=>Act(()=>_growth!.OpenBook(),persist:false);
    void ClosePage()=>Act(()=>{_growth!.Close();return true;},persist:false);
    void ChooseRow(int i)
    {
        if(_growth?.Offer is not {} offer || (uint)i>=offer.Rows.Length)return;
        int id=offer.Rows[i];
        string blocked=V12GrowthService.OfferBlockReason(_sim!.World.Manual,id,_growth);
        if(blocked.Length>0){_notice=blocked;_dirty=true;Sync();return;}
        Act(()=>V12GrowthService.Choose(_growth,_sim,id),"此诀暂无法领取，待领奖励未被消耗。");
    }
    public override void _Input(InputEvent e)
    {
        if(!IsVisibleInTree() || _growth?.Safe!=true || _sim==null || e is not InputEventKey k) return;
        // Godot defaults Space to ui_accept; here it is the combat dash, never a reward.
        // Enter remains available for deliberate keyboard activation of the focused control.
        if(_growth.Paused && k.Keycode==Key.Space)
        {
            GetViewport().SetInputAsHandled();return;
        }
        if(!k.Pressed || k.Echo || k.CtrlPressed || k.AltPressed || k.MetaPressed || k.ShiftPressed) return;
        switch(k.Keycode)
        {
            case Key.Escape when _growth.Paused: ClosePage();break;
            // Tab and Shift+Tab keep their normal focus traversal while a modal is open.
            case Key.Tab when !_growth.Paused: OpenBook();break;
            case Key.G: if(_growth.Pending==0)return;OpenRewards();break;
            case Key.Key1 or Key.Key2 or Key.Key3 when _growth.Page==V12GrowthPage.Rewards:
                ChooseRow(k.Keycode==Key.Key1?0:k.Keycode==Key.Key2?1:2);break;
            default:return;
        }
        GetViewport().SetInputAsHandled();
    }
    // Safe to call from the parent HUD. No per-frame text/Control allocation when unchanged.
    public void Sync()
    {
        if(_bar==null) return;
        bool safe=_growth?.Safe==true && _sim!=null;
        var page=safe?_growth!.Page:V12GrowthPage.Closed; int pending=_growth?.Pending??0;
        bool issue=safe && page!=V12GrowthPage.Closed && !string.IsNullOrEmpty(SaveIssue?.Invoke());
        if(_saveWarning.Visible!=issue) _saveWarning.Visible=issue;
        if(issue)
        {
            string detail=SaveIssue?.Invoke()??"";
            string label=detail.Contains("Esc",StringComparison.Ordinal)?detail:"安全点写入失败，原状态保留。解除占用后可重试。";
            if(_saveWarning.Text!=label)_saveWarning.Text=label;
        }
        if(!_dirty && safe==_wasSafe && page==_lastPage && pending==_lastPending)return;
        bool overview=_showOverview;
        _showOverview=false;
        bool reopenBook=page==V12GrowthPage.Book && _lastPage==V12GrowthPage.Closed;
        bool samePage=page==_lastPage && !overview;
        var oldFocus=GetViewport().GuiGetFocusOwner();
        string? prefer=samePage && oldFocus!=null && _window.IsAncestorOf(oldFocus)?oldFocus.Name.ToString():null;
        int oldScroll=samePage?_scroll.ScrollVertical:0;
        int ticket=++_renderTicket;
        _dirty=false;_wasSafe=safe;_lastPage=page;_lastPending=pending;
        _bar.Visible=safe && page==V12GrowthPage.Closed;_window.Visible=_veil.Visible=safe && page!=V12GrowthPage.Closed;
        _open.Text=pending>0 ? $"待领 {pending} 次 · 领诀 [G]":"暂无待领剑诀";_open.Disabled=pending==0;
        if(!safe)_bookFocus=null;
        if(!_window.Visible)return;
        // Reading after Esc is navigation, not a content edit. Keep the last book
        // tree (one tree total) only when every displayed dependency still matches.
        if(reopenBook && _bookFocus is {} focus && SameBook())
        {
            _scroll.ScrollVertical=0;
            // Opening the panel exposes its controls synchronously; always start at
            // the fixed heading, never carry focus across an intervening modal.
            focus.GrabFocus();
            return;
        }
        _bookFocus=null;
        foreach(var parent in new[]{_header,_body})
            foreach(var child in parent.GetChildren()) {parent.RemoveChild(child);child.QueueFree();}
        if(page==V12GrowthPage.Rewards)Rewards();else Book();
        if(_notice!="") LabelLine(_body,_notice,16,InkUiTheme.VermilionRim);
        var buttons=SetModalFocusCycle();
        // Put initial focus in the fixed controls: jumping to an accept/card button
        // on opening would immediately scroll past the choices' names and rule copy.
        string initial=page==V12GrowthPage.Rewards?"Bank":"CloseBook";
        var next=buttons.FirstOrDefault(b=>StringComparer.Ordinal.Equals(b.Name.ToString(),prefer)) ??
            (prefer=="Refresh"?buttons.FirstOrDefault(b=>b.Name=="Details"):null) ??
            buttons.FirstOrDefault(b=>b.Name==initial) ?? buttons.FirstOrDefault();
        if(page==V12GrowthPage.Book && next!=null)
        {
            _bookFocus=buttons.FirstOrDefault(b=>b.Name=="CloseBook");
            RecordBook();
        }
        Callable.From(()=>{
            if(ticket!=_renderTicket||!IsVisibleInTree()||!_window.Visible)return;
            _scroll.ScrollVertical=oldScroll;
            if(next!=null && GodotObject.IsInstanceValid(next))next.GrabFocus();
        }).CallDeferred();
    }
    // Keep keyboard navigation in the modal. Recompute only after controls are
    // rebuilt, or when an actual change enables/disables a preview action.
    Button[] SetModalFocusCycle()
    {
        var buttons=_window.FindChildren("*","Button",true,false).OfType<Button>().Where(b=>!b.Disabled)
            .OrderBy(b=>b.Name=="Details"?1:0).ToArray();
        for(int i=0;i<buttons.Length;i++)
        {
            var b=buttons[i];
            b.FocusNext=b.GetPathTo(buttons[(i+1)%buttons.Length]);
            b.FocusPrevious=b.GetPathTo(buttons[(i+buttons.Length-1)%buttons.Length]);
        }
        return buttons;
    }
    // Indexed by the fixed card/slot contracts; exact comparison, not a hash. No
    // allocations on navigation, no cache lifetime across Bind or leaving safety.
    Button? _bookFocus;
    readonly int[] _bookState=new int[InkCards.RewardCount+InkCards.SlotCount*InkCards.Capacity];
    bool _bookFull; int _bookSand,_bookOwed; string _bookNotice="";
    bool SameBook() => CompareBook(record:false);
    void RecordBook() => CompareBook(record:true);
    bool CompareBook(bool record)
    {
        var m=_sim!.World.Manual;var g=_growth!;var hero=_sim.World.Hero;
        bool full=hero.Hp>=hero.MaxHp && hero.Intent>=hero.MaxIntent;
        if(record){_bookFull=full;_bookSand=g.Shards;_bookOwed=g.Pending;_bookNotice=_notice;}
        else if(full!=_bookFull || g.Shards!=_bookSand || g.Pending!=_bookOwed || _bookNotice!=_notice)return false;
        int i=0;
        bool Match(int v)
        {
            if(record){_bookState[i++]=v;return true;}
            return _bookState[i++]==v;
        }
        for(int id=0;id<InkCards.RewardCount;id++) if(!Match(m.RankOf(id)))return false;
        foreach(var slot in Slots)
        {
            var cards=m.EquippedCards(slot);
            for(int j=0;j<InkCards.Capacity;j++)
                if(!Match(j<cards.Count?cards[j]:-1))return false;
        }
        return true;
    }
    void Heading(string title,string kicker)
    {
        var row=new HBoxContainer();_header.AddChild(row);
        var copy=Column(row,"HeadingCopy");
        LabelLine(copy,kicker,14,InkUiTheme.JadeAccent);
        LabelLine(copy,title,27,InkUiTheme.TitleGold);
        bool rewards=_growth!.Page==V12GrowthPage.Rewards;
        var tools=Column(row,"HeadingActions");
        var close=MakeButton(tools,rewards?"暂存 [Esc]":"合上 [Esc]",rewards?"Bank":"CloseBook",ClosePage);
        if(rewards)
        {
            // A fixed Back and Details never scroll the player away from card context.
            close.FocusEntered+=()=>_scroll.ScrollVertical=0;
            MakeButton(tools,_details?"收起规则":"查看完整规则","Details",()=>{_details=!_details;_dirty=true;Sync();});
        }
        else close.FocusEntered+=()=>_scroll.ScrollVertical=0;
        _header.AddChild(new HSeparator());
    }
    void Rewards()
    {
        var g=_growth!;var m=_sim!.World.Manual;
        if(g.Offer is not {} offer)return;
        Heading(offer.Major?"剑境突破 · 再铸一柄":"领悟一诀",
            $"三选一　·　待领 {g.Pending}　·　休整已停表");
        if(offer.Major)LabelLine(_header,"实战已见证新的剑理。本次任选一诀，剑匣承载再增一柄。",16,InkUiTheme.JadeAccent);
        LabelLine(_header,RewardWindowText,15,LastRewardWindow?InkUiTheme.TitleGold:InkUiTheme.XuanWhite).Name="RewardWindowHint";
        var line=new HBoxContainer();line.AddThemeConstantOverride("separation",10);_body.AddChild(line);
        for(int i=0;i<offer.Rows.Length;i++)
        {
            int index=i,id=offer.Rows[i];var tile=new PanelContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
            Color accent=InkCards.IsCard(id)?SwordManual.SchoolCore(InkCards.School(id)):InkUiTheme.BrassBright;
            var paper=InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg,accent.Darkened(.3f),1,3,10,10);
            paper.BorderWidthTop=3;tile.AddThemeStyleboxOverride("panel",paper);
            line.AddChild(tile);var col=Column(tile,"Reward"+i);
            LabelLine(col,i==0?"壹 · 推荐":i==1?"贰 · 随机":(InkCards.IsSurprise(id)||id==InkMetaRewardPool.VigilReward)?"叁 · 奇遇":"叁 · 机缘",14,InkUiTheme.MutedInk);
            LabelLine(col,Title(id),24,accent);
            if(InkCards.IsCard(id) || InkCards.IsSurprise(id))
            {
                var preview=V12BuildBook.Preview(m,id);
                if(InkCards.IsCard(id))
                {
                    string slot=preview.InReserve?"备选":preview.Slot is {} s?V12GrowthService.SlotName(s):"未装";
                    int rank=m.RankOf(id);
                    LabelLine(col,$"{slot} · {(rank==0?"新诀":$"{rank} → {rank+1} 重")}",15,InkUiTheme.JadeAccent);
                }
                else LabelLine(col,"本局剑理 · 不占槽",15,InkUiTheme.JadeAccent);
                ShowPreview(col,preview,full:_details);
                if(_details && InkCards.IsCard(id))LabelLine(col,V12BuildBook.Links(m,id),14,InkUiTheme.MutedInk);
            }
            else LabelLine(col,Copy(id),17,InkUiTheme.XuanWhite);
            string blocked=V12GrowthService.OfferBlockReason(m,id,g);
            if(blocked.Length>0)LabelLine(col,blocked,15,InkUiTheme.VermilionRim);
            var top=MakeButton(col,$"领悟 [{i+1}]","Take"+(i+1),()=>ChooseRow(index));
            top.CustomMinimumSize=new Vector2(0,38);top.Disabled=blocked.Length>0;
            // The beneficial action is the prominent seal. Excluding a card is a secondary choice.
            top.AddThemeStyleboxOverride("normal",InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg.Lerp(accent,.18f),accent,1,3,8,5));
            top.AddThemeStyleboxOverride("hover",InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg.Lerp(accent,.30f),accent.Lightened(.15f),2,3,8,5));
            var ban=MakeButton(col,"本局排除","Exclude"+(i+1),()=>Act(()=>g.Banish(V12GrowthService.Catalog(m,g),id)));
            ban.AddThemeColorOverride("font_color",InkUiTheme.MutedInk);
            ban.TooltipText="用掉一次排除，使这项不再出现在本局奖励里。";
            ban.Disabled=!g.CanBanish(id);
        }
        var actions=Row(_body);
        var refresh=MakeButton(actions,offer.Refreshed?"本次已刷新":"免费刷新一次","Refresh",
            ()=>Act(()=>g.Refresh(V12GrowthService.Catalog(m,g)),overviewOnSuccess:true));
        refresh.Disabled=offer.Refreshed;
        MakeButton(actions,"放弃换 1 灵砂","Skip",()=>Act(g.Skip));
        LabelLine(_body,$"本局可排除 {g.ExclusionsRemaining} 项。暂存不换牌、不重置刷新。",15,InkUiTheme.MutedInk);
    }
    static string Title(int id)=>id switch {V12GrowthRun.Sand=>"取砂",V12GrowthRun.Tonic=>"回春",V12GrowthRun.Intent=>"蓄势",InkMetaRewardPool.VigilReward=>InkMetaRewardPool.VigilName,_=>InkCards.Name(id)};
    static string Copy(int id)=>id switch {
        V12GrowthRun.Sand=>"收存 3 灵砂，可在剑谱中调息。",V12GrowthRun.Tonic=>"恢复 30 气血，留 1 灵砂。",
        V12GrowthRun.Intent=>"补回 35 剑势，留 1 灵砂。",
        InkMetaRewardPool.VigilReward=>"下次交战，敌人靠近时脚下亮起灯阵；阵内灼敌并为你回血（3.2秒，每局一次）。",_=>V12BuildBook.Verb(id)};
    static void ShowPreview(Control parent,V12CardPreview preview,bool full)
    {
        // Pinning is not a cosmetic modifier: the overview must show how to retrieve
        // the player's only sword without requiring them to expand the rule details.
        bool pins=preview.Action.Contains("长按 K",StringComparison.Ordinal);
        LabelLine(parent,preview.Action,16,pins?InkUiTheme.TitleGold:InkUiTheme.XuanWhite);
        if(!full)
        {
            if(preview.CompletesAuto)LabelLine(parent,"领悟后：自动剑阵成形",15,InkUiTheme.JadeAccent);
            if(preview.BreaksAuto)LabelLine(parent,"换装后：自动剑阵停止",15,InkUiTheme.VermilionRim);
            return;
        }
        if(preview.Link.Length>0)LabelLine(parent,preview.Link,14,InkUiTheme.MutedInk);
        if(preview.Formation.Length>0)LabelLine(parent,preview.Formation,14,InkUiTheme.JadeAccent);
    }
    void Book()
    {
        var g=_growth!;var m=_sim!.World.Manual;
        Heading("行囊剑谱","休整已停表　·　选诀 → 换槽 → 调整先后");
        LabelLine(_body,V12BuildBook.AutoHint(m),17,InkUiTheme.JadeAccent);
        var table=new GridContainer{Columns=2};
        table.AddThemeConstantOverride("h_separation",12);_body.AddChild(table);
        foreach(var s in Slots)
        {
            int k=Array.IndexOf(Slots,s);
            string names=string.Join(" → ",m.EquippedCards(s).Select(InkCards.Name));
            LabelLine(table,$"{Keys[k]}　{V12GrowthService.SlotName(s)}　　{(names.Length==0?"保留基础动作":names)}",17,InkUiTheme.XuanWhite);
        }
        var owned=Enumerable.Range(0,InkCards.CardCount).Where(id=>m.RankOf(id)>0).ToArray();
        if(!owned.Contains(_selected)) _selected=owned.FirstOrDefault(-1);
        if(_selected>=0) AddBookPreview(m,owned);
        var footer=Row(_body);
        var hero=_sim.World.Hero;
        bool full=hero.Hp>=hero.MaxHp && hero.Intent>=hero.MaxIntent;
        var breathe=MakeButton(footer,full?"调息 · 气血和剑势已满":$"调息 · 3 灵砂（现有 {g.Shards}）",
            "Breathe",()=>Act(()=>V12GrowthService.Breathe(g,hero),"气血和剑势已满。"));
        breathe.TooltipText="休整时恢复最多 24 气血与 24 剑势。";
        breathe.Disabled=full || g.Shards<3;
        MakeButton(footer,$"领诀（{g.Pending}）","GoRewards",OpenRewards).Disabled=g.Pending==0;

    }
    // A card/slot inspection is only a projection, not a gameplay transaction.
    // Reuse the live controls and focus, leaving actual changes on the guarded Act path.
    void AddBookPreview(SwordManual manual,int[] owned)
    {
        var chips=new HFlowContainer();_body.AddChild(chips);
        var slots=new HFlowContainer();
        var picks=new Button[owned.Length];
        var destinations=new Button[Slots.Length];
        int inspectTicket=0;
        Action<int,ActionSlot,bool> inspect=(_,_,_)=>{};
        for(int i=0;i<owned.Length;i++)
        {
            int id=owned[i];
            picks[i]=MakeButton(chips,"","Card"+id,()=>inspect(id,manual.EquippedSlot(id)??V12BuildBook.PreferredSlot(id),false));
        }
        _body.AddChild(slots);
        for(int i=0;i<Slots.Length;i++)
        {
            var slot=Slots[i];
            destinations[i]=MakeButton(slots,"","Dest"+slot,()=>inspect(_selected,slot,true));
        }
        var title=LabelLine(_body,"",17,InkUiTheme.TitleGold);
        var action=LabelLine(_body,"",16,InkUiTheme.XuanWhite);action.Name="PreviewAction";
        var link=LabelLine(_body,"",14,InkUiTheme.MutedInk);
        var formation=LabelLine(_body,"",14,InkUiTheme.JadeAccent);
        var ops=new HFlowContainer();_body.AddChild(ops);
        var equip=MakeButton(ops,"装入此槽","Equip",()=>Act(()=>manual.MoveCard(_selected,_target),"此槽已满，原配置保留。"));
        var store=MakeButton(ops,"收入备选","Unequip",()=>Act(()=>manual.MoveCard(_selected,null)));
        var left=MakeButton(ops,"顺序前移","Earlier",()=>Act(()=>MoveInPage(-1)));
        var right=MakeButton(ops,"顺序后移","Later",()=>Act(()=>MoveInPage(1)));
        inspect=Inspect;
        RenderSelection(true,true,false);

        void Inspect(int id,ActionSlot slot,bool reveal)
        {
            if(_growth is not {Safe:true, Page:V12GrowthPage.Book} || !_window.Visible)return;
            bool cardChanged=id!=_selected,slotChanged=slot!=_target;
            _selected=id;_target=slot;
            if(cardChanged||slotChanged)RenderSelection(cardChanged,slotChanged,true);
            if(!reveal)return;
            int render=_renderTicket,inspect=++inspectTicket;
            Callable.From(()=>{
                if(render==_renderTicket && inspect==inspectTicket && action.IsVisibleInTree())
                    _scroll.EnsureControlVisible(action);
            }).CallDeferred();
        }

        bool MoveInPage(int step)
        {
            if(manual.EquippedSlot(_selected) is not {} slot)return false;
            int pos=PositionInSlot(slot);
            return pos>=0 && manual.MoveCard(_selected,slot,pos+step);
        }
        int PositionInSlot(ActionSlot slot)
        {
            var cards=manual.EquippedCards(slot);
            for(int i=0;i<cards.Count;i++)if(cards[i]==_selected)return i;
            return -1;
        }
        void RenderSelection(bool cardChanged,bool slotChanged,bool fixFocus)
        {
            if(cardChanged)
                for(int i=0;i<picks.Length;i++)
                {
                    int id=owned[i];
                    picks[i].Text=$"{(_selected==id?"◆ ":"")}{InkCards.Name(id)} {manual.RankOf(id)}重";
                }
            if(slotChanged)
                for(int i=0;i<destinations.Length;i++)
                {
                    var slot=Slots[i];
                    destinations[i].Text=(_target==slot?"● ":"")+V12GrowthService.SlotName(slot);
                }
            var at=manual.EquippedSlot(_selected);
            var preview=V12BuildBook.Preview(manual,_selected,_target);
            title.Text=$"试装 · {V12GrowthService.SlotName(_target)}（尚未换槽）";
            action.Text=preview.Action;
            action.AddThemeColorOverride("font_color",preview.Action.Contains("长按 K",StringComparison.Ordinal)
                ?InkUiTheme.TitleGold:InkUiTheme.XuanWhite);
            link.Text=preview.Link;link.Visible=link.Text.Length>0;
            formation.Text=preview.Formation;formation.Visible=formation.Text.Length>0;
            int pos=at is {} current?PositionInSlot(current):-1;
            bool changed=Disable(equip,at==_target||preview.Slot!=_target);
            changed|=Disable(store,at==null);
            changed|=Disable(left,pos<=0);
            changed|=Disable(right,at==null||pos>=manual.EquippedCards(at.Value).Count-1);
            if(fixFocus && changed)SetModalFocusCycle();
        }
        static bool Disable(Button button,bool value)
        {
            if(button.Disabled==value)return false;
            button.Disabled=value;return true;
        }
    }
    static HFlowContainer Row(Control parent) {var row=new HFlowContainer();parent.AddChild(row);return row;}
    static VBoxContainer Column(Control parent,string name)
    {var col=new VBoxContainer{Name=name,SizeFlagsHorizontal=SizeFlags.ExpandFill};col.AddThemeConstantOverride("separation",6);parent.AddChild(col);return col;}
    static Label LabelLine(Control parent,string text,int size,Color color)
    {
        var node=new Label{Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart,SizeFlagsHorizontal=SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore};
        node.AddThemeFontOverride("font",size>=24?InkUiTheme.TitleFont():InkUiTheme.BodyFont());node.AddThemeFontSizeOverride("font_size",size);
        node.AddThemeColorOverride("font_color",color);parent.AddChild(node);return node;
    }
    // Theme resources are immutable after creation. Share them across the local
    // modal instead of rebuilding three native StyleBoxes per generated button.
    StyleBoxFlat? _buttonNormal,_buttonHover,_buttonFocus;
    Button MakeButton(Control parent,string text,string name,Action pressed)
    {
        // Keep pointer cancellation: pressing down prepares the control; releasing
        // outside cancels, rather than revealing a draft or buying by mouse-down.
        var b=new Button{Name=name,Text=text,CustomMinimumSize=new Vector2(0,32),MouseFilter=MouseFilterEnum.Stop,
            FocusMode=FocusModeEnum.All,ActionMode=BaseButton.ActionModeEnum.Release};
        b.AddThemeFontOverride("font",InkUiTheme.BodyFont());b.AddThemeFontSizeOverride("font_size",16);
        b.AddThemeColorOverride("font_color",InkUiTheme.XuanWhite);
        b.AddThemeStyleboxOverride("normal",_buttonNormal??=InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg,InkUiTheme.BrassDim,1,3,8,4));
        b.AddThemeStyleboxOverride("hover",_buttonHover??=InkUiTheme.MakeFlatBox(InkUiTheme.InkCardHoverBg,InkUiTheme.BrassBright,1,3,8,4));
        if(_buttonFocus==null)
        {
            _buttonFocus=InkUiTheme.MakeFlatBox(Colors.Transparent,InkUiTheme.XuanWhite,2,3,8,4);
            _buttonFocus.DrawCenter=false;
        }
        b.AddThemeStyleboxOverride("focus",_buttonFocus);
        b.Pressed+=pressed;parent.AddChild(b);return b;
    }
}
