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
    string _notice=""; bool _wasSafe, _dirty=true, _showOverview, _revealPreview; int _lastPending=-1; V12GrowthPage _lastPage=(V12GrowthPage)(-1);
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
        _growth=growth;_sim=sim;_changed=onChanged;_pageChanged=onPageChanged;_commit=commit;_selected=-1;_target=ActionSlot.Light;_notice="";_details=false;_showOverview=false;_revealPreview=false;_dirty=true;Sync();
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
        bool reveal=_revealPreview;
        _showOverview=false;_revealPreview=false;
        bool samePage=page==_lastPage && !overview;
        var oldFocus=GetViewport().GuiGetFocusOwner();
        string? prefer=samePage && oldFocus!=null && _window.IsAncestorOf(oldFocus)?oldFocus.Name.ToString():null;
        int oldScroll=samePage?_scroll.ScrollVertical:0;
        int ticket=++_renderTicket;
        _dirty=false;_wasSafe=safe;_lastPage=page;_lastPending=pending;
        _bar.Visible=safe && page==V12GrowthPage.Closed;_window.Visible=_veil.Visible=safe && page!=V12GrowthPage.Closed;
        _open.Text=pending>0 ? $"待领 {pending} 次 · 领诀 [G]":"暂无待领剑诀";_open.Disabled=pending==0;
        if(!_window.Visible)return;
        foreach(var parent in new[]{_header,_body})
            foreach(var child in parent.GetChildren()) {parent.RemoveChild(child);child.QueueFree();}
        if(page==V12GrowthPage.Rewards)Rewards();else Book();
        if(_notice!="") LabelLine(_body,_notice,16,InkUiTheme.VermilionRim);
        // Rebuilds occur on deliberate edits only; assign a focus cycle entirely inside
        // the modal so a keyboard user cannot end up on controls behind the veil.
        var buttons=_window.FindChildren("*","Button",true,false).OfType<Button>().Where(b=>!b.Disabled)
            .OrderBy(b=>b.Name=="Details"?1:0).ToArray();
        for(int i=0;i<buttons.Length;i++)
        {
            var b=buttons[i];
            b.FocusNext=b.GetPathTo(buttons[(i+1)%buttons.Length]);
            b.FocusPrevious=b.GetPathTo(buttons[(i+buttons.Length-1)%buttons.Length]);
        }
        // Put initial focus in the fixed controls: jumping to an accept/card button
        // on opening would immediately scroll past the choices' names and rule copy.
        string initial=page==V12GrowthPage.Rewards?"Bank":"CloseBook";
        var next=buttons.FirstOrDefault(b=>StringComparer.Ordinal.Equals(b.Name.ToString(),prefer)) ??
            (prefer=="Refresh"?buttons.FirstOrDefault(b=>b.Name=="Details"):null) ??
            buttons.FirstOrDefault(b=>b.Name==initial) ?? buttons.FirstOrDefault();
        Callable.From(()=>{
            if(ticket!=_renderTicket||!IsVisibleInTree()||!_window.Visible)return;
            _scroll.ScrollVertical=oldScroll;
            if(next!=null && GodotObject.IsInstanceValid(next))next.GrabFocus();
            if(reveal && _body.FindChild("PreviewAction",true,false) is Control action)
                _scroll.EnsureControlVisible(action);
        }).CallDeferred();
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
        Heading(offer.Major?"剑境突破 · 再铸一柄":"静水参悟 · 三择其一",
            $"第 {offer.Number} 悟　/　待领 {g.Pending}　·　休整已停表");
        if(offer.Major)LabelLine(_header,"实战已见证新的剑理。本次任选一诀，剑匣承载再增一柄。",16,InkUiTheme.JadeAccent);
        LabelLine(_header,RewardWindowText,15,LastRewardWindow?InkUiTheme.TitleGold:InkUiTheme.XuanWhite).Name="RewardWindowHint";
        var line=new HBoxContainer();line.AddThemeConstantOverride("separation",10);_body.AddChild(line);
        for(int i=0;i<offer.Rows.Length;i++)
        {
            int index=i,id=offer.Rows[i];var tile=new PanelContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
            tile.AddThemeStyleboxOverride("panel",InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg,InkUiTheme.BrassDim,1,3,10,10));
            line.AddChild(tile);var col=Column(tile,"Reward"+i);
            LabelLine(col,i==0?"壹 · 应谱":i==1?"贰 · 游历":(InkCards.IsSurprise(id)||id==InkMetaRewardPool.VigilReward)?"叁 · 奇遇":"叁 · 机缘",14,InkUiTheme.MutedInk);
            LabelLine(col,Title(id),24,InkCards.IsCard(id)?SwordManual.SchoolCore(InkCards.School(id)):InkUiTheme.BrassBright);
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
                ShowPreview(col,preview);
                if(_details && InkCards.IsCard(id))LabelLine(col,V12BuildBook.Links(m,id),14,InkUiTheme.MutedInk);
            }
            else LabelLine(col,Copy(id),17,InkUiTheme.XuanWhite);
            string blocked=V12GrowthService.OfferBlockReason(m,id,g);
            if(blocked.Length>0)LabelLine(col,blocked,15,InkUiTheme.VermilionRim);
            var top=MakeButton(col,$"领悟 [{i+1}]","Take"+(i+1),()=>ChooseRow(index));
            top.CustomMinimumSize=new Vector2(0,38);top.Disabled=blocked.Length>0;
            var ban=MakeButton(col,"本局排除","Exclude"+(i+1),()=>Act(()=>g.Banish(V12GrowthService.Catalog(m,g),id)));
            ban.Disabled=id>=100||g.ExclusionsRemaining==0;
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
    static void ShowPreview(Control parent,V12CardPreview preview,bool book=false)
    {
        // Pinning is not a cosmetic modifier: the overview must show how to retrieve
        // the player's only sword without requiring them to expand the rule details.
        bool pins=preview.Action.Contains("长按 K",StringComparison.Ordinal);
        var action=LabelLine(parent,preview.Action,16,pins?InkUiTheme.TitleGold:InkUiTheme.XuanWhite);
        if(book)action.Name="PreviewAction";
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
        var chips=new HFlowContainer();_body.AddChild(chips);
        foreach(int id in owned)MakeButton(chips,$"{(_selected==id?"◆ ":"")}{InkCards.Name(id)} {m.RankOf(id)}重","Card"+id,()=>{
            _selected=id;_target=m.EquippedSlot(id)??V12BuildBook.PreferredSlot(id);_dirty=true;Sync();
        });
        if(_selected>=0)
        {
            var at=m.EquippedSlot(_selected);
            var preview=V12BuildBook.Preview(m,_selected,_target);
            var destinations=new HFlowContainer();_body.AddChild(destinations);
            foreach(var s in Slots)
                MakeButton(destinations,(_target==s?"● ":"")+V12GrowthService.SlotName(s),"Dest"+s,()=>{
                    _target=s;_dirty=true;_revealPreview=true;Sync();
                });
            LabelLine(_body,$"试装 · {V12GrowthService.SlotName(_target)}（尚未换槽）",17,InkUiTheme.TitleGold);
            ShowPreview(_body,preview,book:true);
            var ops=new HFlowContainer();_body.AddChild(ops);
            var equip=MakeButton(ops,"装入此槽","Equip",()=>Act(()=>m.MoveCard(_selected,_target),"此槽已满，原配置保留。"));
            equip.Disabled=at==_target||preview.Slot!=_target;
            var store=MakeButton(ops,"收入备选","Unequip",()=>Act(()=>m.MoveCard(_selected,null)));store.Disabled=at==null;
            int pos=at is {} current?m.EquippedCards(current).ToList().IndexOf(_selected):-1;
            var left=MakeButton(ops,"顺序前移","Earlier",()=>Act(()=>m.MoveCard(_selected,at,pos-1)));left.Disabled=pos<=0;
            var right=MakeButton(ops,"顺序后移","Later",()=>Act(()=>m.MoveCard(_selected,at,pos+1)));right.Disabled=at==null||pos>=m.EquippedCards(at.Value).Count-1;
        }
        var footer=Row(_body);
        var breathe=MakeButton(footer,$"调息 · 3 灵砂（现有 {g.Shards}）","Breathe",()=>Act(()=>V12GrowthService.Breathe(g,_sim.World.Hero),"气血和剑势已满。"));
        breathe.Disabled=g.Shards<3;
        MakeButton(footer,$"领诀（{g.Pending}）","GoRewards",OpenRewards).Disabled=g.Pending==0;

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
    static Button MakeButton(Control parent,string text,string name,Action pressed)
    {
        // Keep pointer cancellation: pressing down prepares the control; releasing
        // outside cancels, rather than revealing a draft or buying by mouse-down.
        var b=new Button{Name=name,Text=text,CustomMinimumSize=new Vector2(0,32),MouseFilter=MouseFilterEnum.Stop,
            FocusMode=FocusModeEnum.All,ActionMode=BaseButton.ActionModeEnum.Release};
        b.AddThemeFontOverride("font",InkUiTheme.BodyFont());b.AddThemeFontSizeOverride("font_size",16);
        b.AddThemeColorOverride("font_color",InkUiTheme.XuanWhite);
        b.AddThemeStyleboxOverride("normal",InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg,InkUiTheme.BrassDim,1,3,8,4));
        b.AddThemeStyleboxOverride("hover",InkUiTheme.MakeFlatBox(InkUiTheme.InkCardHoverBg,InkUiTheme.BrassBright,1,3,8,4));
        b.Pressed+=pressed;parent.AddChild(b);return b;
    }
}
