using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk;

// Owns presentation and movement between runs; stores no durable values. The coordinator owns
// transition and the actual trial fight. Trial results MUST originate from observed combat.
internal sealed partial class V12HomeLayer : CanvasLayer
{
    internal event Action<bool>? DepartRequested;
    internal event Action? TrialRequested;
    internal event Action? ResumeRequested;
    internal bool Active {get; private set;}
    internal V12HomeWalk Walker {get;private set;}=new();
    internal string? OpenSite => _site?.Key;
    private V12MetaStore? _store;
    private Control _screen=null!;
    private Node2D _world=null!;
    private V12HomeAvatar _avatar=null!;
    private readonly Dictionary<string,V12HomeLandmark> _marks=new();
    private Label _headline=null!,_headerTitle=null!,_prompt=null!,_flash=null!,_dialogMsg=null!;
    private PanelContainer _header=null!;
    private VBoxContainer _headerStack=null!;
    private HBoxContainer _headerRow=null!;
    private bool _compactHeader;
    private Button _departButton=null!;
    private PanelContainer _panel=null!;
    private ScrollContainer _scroll=null!;
    private Label _siteTitle=null!;
    private Button _closeSite=null!;
    private VBoxContainer _items=null!;
    private V12HomeSite? _site, _hintedSite;
    private bool _resume, _busy, _hasHint, _restoreFlashHint;
    private bool RestartFirstTide => _resume && _store?.Active?.Wave == 0;
    private Rect2 _last;
    private float _flashSecs;
    private static readonly Color Paper=new("e4e2ce"),Gold=new("e5c383"),Jade=new("b1ccbd");
    private static readonly string[] SchoolNames={"回锋","鸣雷","燃灯"};

    public override void _Ready()
    {
        Layer=45;ProcessMode=ProcessModeEnum.Always;
        _screen=new Control{Name="Compound",MouseFilter=Control.MouseFilterEnum.Stop};AddChild(_screen); _screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var bg=new ColorRect{Color=new("10191f"),MouseFilter=Control.MouseFilterEnum.Ignore};_screen.AddChild(bg);bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _world=new Node2D{Name="Court"}; _screen.AddChild(_world); _world.AddChild(new V12HomeGround());
        foreach(var s in V12HomeWalk.Sites){var n=new V12HomeLandmark{Site=s,Position=s.Foot,ZIndex=(int)s.Foot.Y};_world.AddChild(n);_marks.Add(s.Key,n);}
        _avatar=new V12HomeAvatar();_world.AddChild(_avatar);
        _header=Box(new("18252b"),new("506258"),8);_header.ZIndex=1000;_screen.AddChild(_header);
        _header.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _header.OffsetLeft=18;_header.OffsetRight=-18;_header.OffsetTop=15;_header.OffsetBottom=70;
        _headerStack=new VBoxContainer();_headerStack.AddThemeConstantOverride("separation",2);_header.AddChild(_headerStack);
        _headerRow=new HBoxContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill};_headerStack.AddChild(_headerRow);
        _headerTitle=LabelOf("归山　/　问剑别院",25,Gold);_headerRow.AddChild(_headerTitle);
        _headline=LabelOf("",18,Paper);_headline.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;
        _headline.HorizontalAlignment=HorizontalAlignment.Center;_headerRow.AddChild(_headline);
        _archiveButton=ButtonOf("H　档案",OpenArchive);_headerRow.AddChild(_archiveButton);
        _departButton=ButtonOf("R　沿用再战",()=>RequestDeparture(true));_headerRow.AddChild(_departButton);
        var foot=Box(new("18252b"),new("506258"),8);foot.ZIndex=1000;_screen.AddChild(foot);
        foot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);foot.OffsetLeft=18;foot.OffsetRight=-18;foot.OffsetTop=-76;foot.OffsetBottom=-12;
        var bottom=new VBoxContainer();bottom.AddThemeConstantOverride("separation",1);foot.AddChild(bottom);
        foot.GrowVertical=Control.GrowDirection.Begin;
        _prompt=LabelOf("",19,Paper,true);_prompt.HorizontalAlignment=HorizontalAlignment.Center;bottom.AddChild(_prompt);
        _flash=LabelOf("",15,Jade,true);_flash.HorizontalAlignment=HorizontalAlignment.Center;bottom.AddChild(_flash);
        _panel=Box(new("1a292f"),new("b19869"),16);_panel.Name="SiteDialog";_panel.ZIndex=1001;_screen.AddChild(_panel);
        var pane=new VBoxContainer();pane.AddThemeConstantOverride("separation",8);_panel.AddChild(pane);
        var header=new HBoxContainer();pane.AddChild(header);
        _siteTitle=LabelOf("",28,Gold);_siteTitle.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;header.AddChild(_siteTitle);
        _closeSite=ButtonOf("归庭　Esc",ClosePanel);_closeSite.Name="CloseSite";header.AddChild(_closeSite);
        _scroll=new ScrollContainer{Name="Details",HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            FollowFocus=true,FocusMode=Control.FocusModeEnum.None,SizeFlagsVertical=Control.SizeFlags.ExpandFill};
        pane.AddChild(_scroll);
        _scroll.GetVScrollBar().FocusMode=Control.FocusModeEnum.None;
        _items=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};_items.AddThemeConstantOverride("separation",8);_scroll.AddChild(_items);
        _dialogMsg=LabelOf("",16,Gold,true);_dialogMsg.Visible=false;pane.AddChild(_dialogMsg);
        _panel.Hide();Visible=false;SetProcess(false);SetProcessInput(false);
    }
    private static PanelContainer Box(Color fill,Color rim,int pad)
    {
        var n=new PanelContainer();
        var s=new StyleBoxFlat{BgColor=fill,BorderColor=rim,AntiAliasing=true};
        s.SetBorderWidthAll(1);s.SetCornerRadiusAll(3);
        s.ContentMarginLeft=pad;s.ContentMarginRight=pad;s.ContentMarginTop=pad*.48f;s.ContentMarginBottom=pad*.48f;
        n.AddThemeStyleboxOverride("panel",s);return n;
    }
    private static Label LabelOf(string text,int size,Color ink,bool wrap=false)
    {
        var l=new Label{Text=text,MouseFilter=Control.MouseFilterEnum.Ignore};
        if(wrap)l.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        l.AddThemeFontOverride("font",size>=22?InkUiTheme.TitleFont():InkUiTheme.BodyFont());l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",ink);
        return l;
    }
    private static Button ButtonOf(string text,Action action)
    {
        var b=new Button{Text=text,CustomMinimumSize=new(0,35),MouseDefaultCursorShape=Control.CursorShape.PointingHand};
        b.AddThemeFontOverride("font",InkUiTheme.BodyFont());b.AddThemeFontSizeOverride("font_size",17);b.AddThemeColorOverride("font_color",Paper);
        var rect=new StyleBoxFlat{BgColor=new("293940"),BorderColor=new("5c6e62"),ContentMarginLeft=10,ContentMarginRight=10};
        rect.SetBorderWidthAll(1);rect.SetCornerRadiusAll(3);b.AddThemeStyleboxOverride("normal",rect);
        var hover=(StyleBoxFlat)rect.Duplicate();hover.BgColor=new("375048");hover.BorderColor=Jade;b.AddThemeStyleboxOverride("hover",hover);
        var down=(StyleBoxFlat)rect.Duplicate();down.BgColor=new("1a2a29");b.AddThemeStyleboxOverride("pressed",down);
        b.Pressed+=action;return b;
    }
    private void LayoutNow()
    {
        Vector2 v=_screen.Size; if(v.X<1||v.Y<1)return;
        bool narrow=v.X<760;
        if(narrow!=_compactHeader)
        {
            _compactHeader=narrow;
            _header.OffsetBottom=narrow?98:70;
            _headerTitle.SizeFlagsHorizontal=narrow?Control.SizeFlags.ExpandFill:Control.SizeFlags.Fill;
            _headline.Reparent(narrow?(Node)_headerStack:_headerRow,false);
            if(!narrow)_headerRow.MoveChild(_headline,1);
            _headline.AutowrapMode=narrow?TextServer.AutowrapMode.WordSmart:TextServer.AutowrapMode.Off;
        }
        float reserved=narrow?194f:143f;
        _world.Scale=Vector2.One*Mathf.Max(.1f,Mathf.Min((v.X-28)/1030f,(v.Y-reserved)/634f));
        _world.Position=(v-new Vector2(1020,630)*_world.Scale.X)*.5f +new Vector2(0,narrow?4:-3);
        Vector2 sz=new(Mathf.Min(570,v.X-36),Mathf.Min(530,v.Y-75)); _panel.Size=sz; _panel.Position=(v-sz)*.5f;
        _last=new Rect2(Vector2.Zero,v);
    }
    internal void Enter(V12MetaStore meta,bool resumeAvailable=false)=>Enter(meta,resumeAvailable,NoticeFor(meta));
    internal void Enter(V12MetaStore meta,bool resumeAvailable,V12HomeStorageNotice notice)
    {
        _store=meta;_storageNotice=notice;_resume=resumeAvailable;_busy=false;Active=true;Visible=true;ResetArchiveFinger();
        SetProcess(true);SetProcessInput(true);_site=null;_panel.Hide();Walker=new();
        SetCourtyardActions(true);
        ShowDepartureAction();
        _flashSecs=0;_restoreFlashHint=true;
        RefreshProfile();LayoutNow();_avatar.UpdatePose(Walker,1f/60);UpdateHint();
    }
    internal void Leave()
    {Active=false;Visible=false;_site=null;_busy=false;SetProcess(false);SetProcessInput(false);Walker.Stop();ResetArchiveFinger();}
    internal void ReturnFromTrial(V12MetaTrial trial)
    {
        if(_store==null)return;
        if(StorageBlocked){Tell("存档不可写，演武未保存试印。");return;}
        bool ok=_store.RecordTrial(trial);
        var cultivation=_store.GetBreakthroughStatus(false);
        var sword=_store.GetBreakthroughStatus(true);
        string msg=ok
            ? "取得试印 1 枚。"+(cultivation.CanProceed||sword.CanProceed
                ? "去闭关室，可立即选择已满足的突破。"
                : "闭关还需修为或剑理；下山历练，结算后再来。")
            : _store.LastError;
        // The coordinator normally re-enters before delivering the battle receipt. Direct callers
        // still need to enter after a trial, but an already visible courtyard must retain its walker.
        if(!Active) Enter(_store,_resume);
        else RefreshProfile();
        Tell(msg);
    }
    private void RefreshProfile()
    {
        if(_store==null)return;
        var p=_store.Profile;
        _headline.Text=_storageNotice==V12HomeStorageNotice.Unreadable?"未读取存档　·　不显示进度":
            $"修仙 {p.CultivationRealm} 境　·　剑道 {p.SwordRealm} 境　｜　材料 {p.Materials}　·　感悟 {p.Insight}";
        foreach(var n in _marks.Values)
        {
            int rank=n.Site.Key=="gate"?1:_storageNotice==V12HomeStorageNotice.Unreadable?0:p.Facilities.GetValueOrDefault(n.Site.Key);
            if(n.Rank!=rank){n.Rank=rank;n.QueueRedraw();}
        }
    }
    private void UpdateHint()
    {
        var s=Walker.Near();
        if(!_hasHint || !ReferenceEquals(s,_hintedSite))
        {
            if(_hintedSite!=null) MarkNearby(_hintedSite,false);
            if(s!=null) MarkNearby(s,true);
            _prompt.Text=s==null?"WASD / 方向键　走访庭院，靠近石阶可查看设施":$"F　{s.Title}　｜　{s.Use}";
            _hintedSite=s;
            _hasHint=true;
        }
        if(_restoreFlashHint && _flashSecs<=0)
        {
            _flash.Text=_storageNotice!=V12HomeStorageNotice.Normal?StorageCopy():_resume
                ? (RestartFirstTide?"首潮尚未完成；沿用上次种子和剑式，从首潮重开。":"已留存波末安全点；山门与快速出发将续上次历练。")
                : "WASD 移动　·　F 交互　·　Esc 收起　·　R 不进设施即可再战";
            _restoreFlashHint=false;
        }
    }
    private void MarkNearby(V12HomeSite site,bool value)
    {
        var mark=_marks[site.Key];
        if(mark.Near==value)return;
        mark.Near=value;mark.QueueRedraw();
    }
    private void Tell(string text)
    {
        _flashSecs=5;_restoreFlashHint=true;_flash.Text=text;
        if(_site!=null){_dialogMsg.Text=text;_dialogMsg.Visible=!string.IsNullOrEmpty(text);}
    }
    public override void _Process(double delta)
    {
        if(!Active)return;
        if(_last.Size!=_screen.Size)LayoutNow();
        var dt=(float)Math.Min(.1,delta); _flashSecs=Mathf.Max(0f,_flashSecs-dt);
        if(_site==null&&!_busy)
        {
            static int K(Key a,Key b)=>Input.IsPhysicalKeyPressed(a)||Input.IsPhysicalKeyPressed(b)?1:0;
            Walker.Advance(new(K(Key.D,Key.Right)-K(Key.A,Key.Left),K(Key.S,Key.Down)-K(Key.W,Key.Up)),dt);
        }
        _avatar.UpdatePose(Walker,dt);UpdateHint();
    }
    public override void _Input(InputEvent e)
    {
        if(!Active||_busy)return;
        if(ArchiveTouch(e)){GetViewport().SetInputAsHandled();return;}
        if(e is not InputEventKey {Pressed:true,Echo:false} k)return;
        // Do not eat typing in the sword / notebook name field, nor focused buttons' Enter.
        Key key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
        if(_site!=null)
        {
            if(key==Key.Escape)ClosePanel();
            else if(!ScrollArchive(key))return;
        }
        else if(k.CtrlPressed || k.AltPressed || k.MetaPressed)return;
        else if(key==Key.F){TryUseNear();}
        else if(key==Key.H){OpenArchive();}
        else if(key==Key.R){RequestDeparture(true);}
        else return;
        GetViewport().SetInputAsHandled();
    }
    internal bool TryUseNear()
    {
        if(!Active||_busy||_site!=null||_store==null||Walker.Near() is not {} s)return false;
        OpenSiteDialog(s);
        return true;
    }
    private void OpenSiteDialog(V12HomeSite site)
    {
        Walker.Stop();_site=site;_archiveView=ArchiveView.Index;_archivePage=0;
        SetCourtyardActions(false);_panel.Show();RenderSite();
    }
    private void SetCourtyardActions(bool enabled)
    {
        var focus=enabled?Control.FocusModeEnum.All:Control.FocusModeEnum.None;
        _departButton.Disabled=_archiveButton.Disabled=!enabled;
        _departButton.FocusMode=_archiveButton.FocusMode=focus;
    }
    private void ClosePanel()
    {
        _site=null;_screen.GetViewport().GuiReleaseFocus();_panel.Hide();ResetArchiveFinger();
        SetCourtyardActions(true);
    }
    private void RequestDeparture(bool quick)
    {
        if(!Active||_busy)return;
        if(StorageBlocked){RequestStorageRecheck();return;}
        if(_resume){if(ResumeRequested==null){Tell("当前无法接回安全点，未开始新局。");return;}_busy=true;ResumeRequested.Invoke();}
        else{if(DepartRequested==null){Tell("尚未接通山门，未开始新局。");return;}_busy=true;DepartRequested.Invoke(quick && _store?.Profile.LastStarter!=null);}
        // Coordinator may reject a restore after a validation/IO error and leave us in the court.
        if(Active)_busy=false;
    }
    private void RequestTrial()
    {
        if(_busy||_store==null||StorageBlocked)return;
        if(TrialRequested==null){Tell("演武场尚未接通，未生成试印。");return;}
        _busy=true;TrialRequested.Invoke();if(Active)_busy=false;
    }
    private Button AddButton(string text,Action act,string? focusId=null)
    {var b=ButtonOf(text,act);if(focusId!=null)b.Name=focusId;_items.AddChild(b);return b;}
    private void AddCopy(string text,Color? c=null)=>_items.AddChild(LabelOf(text,17,c??Paper,true));
    private LineEdit NameField(string seed,string hint)
    {
        var e=new LineEdit{Text=seed,PlaceholderText=hint,MaxLength=24,CustomMinimumSize=new(0,36)};
        e.AddThemeFontOverride("font",InkUiTheme.BodyFont());e.AddThemeFontSizeOverride("font_size",17);
        _items.AddChild(e);return e;
    }
    private OptionButton List(string[] names,int pick=0,bool allowLongTitles=false)
    {
        var n=new OptionButton(); n.AddThemeFontOverride("font",InkUiTheme.BodyFont());n.AddThemeFontSizeOverride("font_size",17);n.GetPopup().AddThemeFontOverride("font",InkUiTheme.BodyFont());
        foreach(var nm in names)n.AddItem(nm);
        if(names.Length>0)n.Select(Math.Clamp(pick,0,names.Length-1));
        if(allowLongTitles)
        {
            // Editable titles may exceed a narrow window; they do not set the
            // modal's minimum width. Keep the original text searchable/readable.
            n.FitToLongestItem=false;
            n.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
            for(int i=0;i<names.Length;i++)n.SetItemTooltip(i,names[i]);
            void Hint(int i)=>n.TooltipText=i>=0?names[i]:"";
            n.ItemSelected+=i=>Hint((int)i);Hint(n.Selected);
        }
        _items.AddChild(n);return n;
    }
    private void Apply(Func<bool> run,string success,int? supportSelection=null)
    {
        if(!Active || _busy || _site==null || _store==null || StorageBlocked)return;
        bool ok=run(); string msg=ok?success:_store.LastError;
        bool conflict=!ok&&_store.HasQuoteConflict;
        var after=NoticeFor(_store);
        if(ok || conflict || after is V12HomeStorageNotice.Unreadable or V12HomeStorageNotice.ReadOnly or
            V12HomeStorageNotice.RecoveredBackupReadOnly)
        {
            _storageNotice=after;_resume=_store.Active!=null;
            ShowDepartureAction();RefreshProfile();
            RenderSite(rememberScroll:true,supportSelection:conflict?supportSelection:null);
        }
        Tell(msg);
    }
    private int _siteLayout;
    private void RenderSite(bool rememberScroll=false,int? supportSelection=null,string? preferredFocus=null)
    {
        string? previousFocus=preferredFocus??(rememberScroll?_screen.GetViewport().GuiGetFocusOwner()?.Name.ToString():null);
        int previousScroll=rememberScroll?_scroll.ScrollVertical:0;
        _scroll.ScrollVertical=previousScroll;
        _dialogMsg.Text="";_dialogMsg.Hide();
        FillSite(supportSelection);
        var tab=SetSiteTabOrder();
        int layout=++_siteLayout;
        var focus=previousFocus==null?_closeSite:tab.FirstOrDefault(c=>c.Name.ToString()==previousFocus)??_closeSite;
        // A replaced archive page lays out new children asynchronously. Focusing its
        // unlaid-out "next" button can scroll the new page past its own navigation.
        bool pageJump=preferredFocus!=null;
        var temporary=pageJump?_closeSite:focus;
        temporary.GrabFocus();
        var restore=Callable.From(()=>{
            if(!Active || _site==null || _siteLayout!=layout || !GodotObject.IsInstanceValid(focus) ||
                _screen.GetViewport().GuiGetFocusOwner()!=temporary)return;
            _scroll.ScrollVertical=previousScroll;
            if(pageJump)focus.GrabFocus();
            if(_scroll.IsAncestorOf(focus))_scroll.EnsureControlVisible(focus);
        });
        if(pageJump)GetTree().Connect(SceneTree.SignalName.ProcessFrame,restore,(uint)GodotObject.ConnectFlags.OneShot);
        else restore.CallDeferred();
    }

    private List<Control> SetSiteTabOrder()
    {
        // Prevent Tab from reaching the courtyard, while preserving native LineEdit/option editing.
        var tab=new List<Control>{_closeSite};
        foreach(var child in _items.GetChildren())
            if(child is Control {FocusMode:Control.FocusModeEnum.All} c && c is not BaseButton {Disabled:true})tab.Add(c);
        for(int i=0;i<tab.Count;i++)
        {
            tab[i].FocusNext=tab[i].GetPathTo(tab[(i+1)%tab.Count]);
            tab[i].FocusPrevious=tab[i].GetPathTo(tab[(i+tab.Count-1)%tab.Count]);
        }
        return tab;
    }
    private void FillSite(int? supportSelection)
    {
        if(_store==null||_site==null)return;
        foreach(var c in _items.GetChildren()){_items.RemoveChild(c);c.QueueFree();}
        var s=_site;var p=_store.Profile;int rank=p.Facilities.GetValueOrDefault(s.Key);
        _siteTitle.Text=s.Title;
        bool archives=s.Key is "archive" or "library";
        AddCopy(s.Use,Jade);
        if(_storageNotice!=V12HomeStorageNotice.Normal)AddCopy(StorageCopy(),Gold);
        // The shortcut has no path to workshops or legacy data. Valid read-only archives are inspectable.
        if((s.Key=="archive" || archives&&_archiveView!=ArchiveView.Index) &&
            _storageNotice!=V12HomeStorageNotice.Unreadable){FillArchive(p);return;}
        if(archives && _storageNotice!=V12HomeStorageNotice.Unreadable)ArchiveIndex();
        if(StorageBlocked)
        {
            AddButton("重新检查存档",RequestStorageRecheck,"RecheckStorage");return;
        }
        if(s.Key=="gate")
        {
            AddCopy(_resume
                ? (RestartFirstTide?"上次首潮没有完成。沿用原剑式和种子，从首潮重新迎战。":"有一局停在已完成波次的安全点。续行保留当时剑谱、已展示选项和进度，不会重抽。")
                : "下山后重新选择起手。研究、本命剑与庭院留下；本局临时剑谱不会直接带入。");
            AddButton(_resume?(RestartFirstTide?"重回首潮":"续上次安全点"):"下山　重新选式",()=>RequestDeparture(false),"ChooseStarter");
            if(!_resume && p.LastStarter.HasValue) AddButton("沿用上次配置　快速再战",()=>RequestDeparture(true));return;
        }
        if(_resume)
        {
            AddCopy(RestartFirstTide?"还有一局停在首潮。先从首潮续行，结算后才能建设、修行或试剑。":"此身尚在历练中。已完成波次的安全点仍保留；请先续行。战败或胜利归来后可以建设、修行或试剑。");
            AddButton(RestartFirstTide?"重回首潮":"续上次安全点",()=>RequestDeparture(false));return;
        }
        int cost=_store.BuildCost(s.Key);
        long quote=_store.QuoteGeneration;
        AddCopy($"建筑　{(rank==0?"遗址":rank==1?"已修复":"已扩建")}　｜　材料 {p.Materials}"+(cost>0?$"　·　{(rank==0?"修复":"扩建")}需要 {cost}":""));
        if(rank<V12MetaStore.FacilityMax)AddButton(rank==0?$"修复{s.Title}　{cost} 材料":$"扩建{s.Title}　{cost} 材料",()=>Apply(()=>_store.BuildFacility(s.Key,quote),$"{s.Title}已建成，庭院外观已改变。"),"BuildSite");
        if(rank==0){AddCopy(archives?"查档免费；修好藏经阁后可题名存谱。完成妖潮可得材料。":"完成妖潮可得材料。修复后才能使用这座设施。");return;}

        var ids=p.Discoveries.Order(StringComparer.Ordinal).ToArray();
        switch(s.Key)
        {
            case "dao":
                AddCopy($"已研悟 {p.Studied.Length} 条。只可研究亲手印证过的剑理。");
                var pending=ids.Where(id=>!p.Studied.Contains(id)).ToArray();
                if(pending.Length>0){var which=List(pending.Select(V12MetaStore.DiscoveryName).ToArray());AddButton("参悟所选剑理",()=>Apply(()=>_store.Study(pending[which.Selected]),"剑理已参悟。"));}
                else AddCopy(ids.Length==0?"尚无剑理。下山让收剑、改向或剑诀联动真正命中敌人，再回来。":"已有剑理皆已参悟；可在下一次历练中发现不同联动。");break;
            case "forge":
                AddCopy($"本命 · {p.CoreName}　｜　剑性淬炼 {p.CoreTemper} 阶　·　实战命中 {p.CoreHits}　击败 {p.CoreKills}");
                var sword=NameField(p.CoreName,"本命剑名（1～24字）");
                var inscription=List(SchoolNames,p.Inscription.HasValue?(int)p.Inscription.Value:0);
                AddButton("铸入所选铭刻",()=>Apply(()=>_store.Forge(sword.Text,(SwordSchool)inscription.Selected),"本命铭刻已保存。"));break;
            case "pool":
                AddCopy("过两潮后，辅剑多唤醒一把剑；不同剑性改变每潮的一次操作。");
                var supportInfo=LabelOf("",16,Jade,true);_items.AddChild(supportInfo);
                AddCopy("现有辅剑："+(p.Support is {} support?SchoolNames[(int)support]:"未装配")+"　｜　剑藏："+(p.Vault.Length==0?"无":string.Join("、",p.Vault.Select(v=>SchoolNames[(int)v])))+"。换已藏辅剑免费。");
                var choice=List(SchoolNames,supportSelection??(p.Support.HasValue?(int)p.Support.Value:0));
                var prices=SchoolNames.Select((_,i)=>_store.SupportCost((SwordSchool)i)).ToArray();
                var equip=AddButton("",()=>Apply(()=>_store.EquipSupport((SwordSchool)choice.Selected,quote),"下次出关的辅剑已换。",choice.Selected),"EquipSupport");
                void UpdateEquip(int i)
                {
                    supportInfo.Text=V12MetaSupportPulse.Description((SwordSchool)i);
                    equip.Text="将所选辅剑入匣"+(prices[i]>0?$"　{prices[i]} 材料":"　免费");
                    equip.Disabled=p.Support==(SwordSchool)i;
                }
                // Options and their dependent action may gain/lose eligibility on selection.
                choice.ItemSelected+=i=>{UpdateEquip((int)i);SetSiteTabOrder();};
                UpdateEquip(choice.Selected);break;
            case "library":
                AddCopy($"藏谱 {p.NamedArts.Count} 卷　·　历练 {p.Runs} 次 / 通关 {p.Wins} 次。命名留存的是发现，不是上局战力。");
                if(ids.Length>0)
                {
                    var scroll=List(ids.Select(id=>V12MetaStore.DiscoveryName(id)+(p.NamedArts.TryGetValue(id,out var own)?" · "+own:"")).ToArray(),allowLongTitles:true);
                    scroll.Name="LibraryBook";
                    var source=LabelOf("",16,Jade,true);_items.AddChild(source);
                    var rehearse=AddButton("在演武场复练此谱",()=>RequestRehearsal(ids[scroll.Selected],quote),"StudyRehearsal");
                    void SelectPage(int index)
                    {
                        var id=ids[index];
                        var page=_store.GetArtSource(id);
                        source.Text=page==null?"旧履历未记录当时剑谱；可以题名，不会补造出处。":
                            page.Exact?$"实证出处　种子 {page.Seed?.ToString()??"未记录"}　·　发现时剑谱：{page.Build}":
                            $"旧履历摘要　种子 {page.Seed?.ToString()??"未记录"}　·　结算时剑谱（非发现时）：{page.Build}";
                        var request=V12HomeRehearsal.Read(_store,id,out var reason);
                        rehearse.Disabled=request==null;source.Text+="\n"+reason;
                    }
                    scroll.ItemSelected+=i=>{SelectPage((int)i);SetSiteTabOrder();};SelectPage(scroll.Selected);
                    var name=NameField("","为选中的实战剑法题名");
                    AddButton("题名并存谱",()=>Apply(()=>_store.Research(ids[scroll.Selected],name.Text),"已存为个人剑谱。"));
                }else AddCopy("尚无可题名的实战发现；演武练习不计历练战绩。");break;
            case "arena":
                AddCopy($"左键 / J 发剑 {TrialLaunches} 次。右键 / K 收剑，使回程命中 {TrialReturns} 次；用 E 改向或触发剑诀联动，命中 {TrialFollowups} 次。达成后 Esc / F4 归府领印，不计历练击杀。");
                AddButton("入场试剑",RequestTrial);AddArenaRehearsals(p,quote);break;
            case "retreat":
                AddCopy($"持有试印：{p.TrialSeal}/1。试印只会按所选突破路线消耗。",Jade);
                AddRetreatTrack(false,quote);
                AddRetreatTrack(true,quote);
                AddCopy($"下次出发 · 妖潮阶位 {p.RegionTier}。同一片灵关，修仙突破后可以挑战更强的妖潮。");
                var tiers=Enumerable.Range(0,Math.Clamp(1+p.CultivationRealm,1,8)).ToArray();
                var region=List(tiers.Select(i=>i==0?"初阶 · 重访旧域":$"第 {i} 阶 · 进阶妖潮").ToArray(),p.RegionTier);
                AddButton("确认挑战阶位",()=>Apply(()=>_store.SetRegion(tiers[region.Selected]),"下次历练的妖潮阶位已保存。"));break;
        }
    }
}
