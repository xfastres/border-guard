using System;
using System.Globalization;
using System.Linq;
using Godot;

namespace LingguanInk;

internal sealed partial class V12HomeLayer
{
    private enum ArchiveView { Index, Codex, Achievements, History }
    private static readonly V12HomeSite ArchiveSite=new("archive","藏经阁档案","剑诀图鉴、成就和历练战史",Vector2.Zero,default);
    private static readonly (string Title,string Hint)[] ArchiveGoals=[
        ("破关","首次通关"),("百斩","本命剑累计命中百次"),
        ("剑心初明","在悟道台参悟一条实战剑理"),("六庭重明","六处设施皆已修复")];
    private Button _archiveButton=null!;
    private Button? _archiveFingerButton;
    private int _archiveFinger=-1;
    private Vector2 _archiveFingerStart;
    private ArchiveView _archiveView;
    private int _archivePage;
    private const int CodexPageSize=7;

    private void OpenArchive()
    {
        if(Active && !_busy && _site==null && _store!=null) OpenSiteDialog(ArchiveSite);
    }

    private Button? ArchiveAt(Vector2 at)
    {
        static bool Hit(Button b,Vector2 p)=>!b.Disabled&&b.IsVisibleInTree()&&b.GetGlobalRect().HasPoint(p);
        if(_site==null)return Hit(_archiveButton,at)?_archiveButton:null;
        if(_site.Key is not ("archive" or "library"))return null;
        if(Hit(_closeSite,at))return _closeSite;
        if(!_scroll.GetGlobalRect().HasPoint(at))return null;
        foreach(var child in _items.GetChildren())
            if(child is Button b && b.Name.ToString().StartsWith("Archive",StringComparison.Ordinal) && Hit(b,at))return b;
        return null;
    }

    private bool ArchiveTouch(InputEvent e)
    {
        switch(e)
        {
            // Godot also generates mouse events from screen taps. A tap is committed only
            // by the paired raw finger events below, not by both input representations.
            case InputEventMouseButton {Device:-1,ButtonIndex:MouseButton.Left} mouse:
                return _archiveFinger>=0 || ArchiveAt(mouse.Position)!=null;
            case InputEventScreenTouch t when t.Pressed && _archiveFinger<0:
                _archiveFingerButton=ArchiveAt(t.Position);
                if(_archiveFingerButton==null)return false;
                _archiveFinger=t.Index;_archiveFingerStart=t.Position;
                return true;
            case InputEventScreenDrag d when d.Index==_archiveFinger:
                if(d.Position.DistanceSquaredTo(_archiveFingerStart)>100)_archiveFingerButton=null;
                if(_archiveFingerButton==null && _site!=null)_scroll.ScrollVertical-=(int)d.Relative.Y;
                return true;
            case InputEventScreenTouch t when !t.Pressed && t.Index==_archiveFinger:
                var button=_archiveFingerButton;
                _archiveFinger=-1;_archiveFingerButton=null;
                if(!t.Canceled && t.Position.DistanceSquaredTo(_archiveFingerStart)<=100 &&
                    button!=null && GodotObject.IsInstanceValid(button) && ReferenceEquals(button,ArchiveAt(t.Position)))
                    button.EmitSignal(BaseButton.SignalName.Pressed);
                return true;
            default: return false;
        }
    }

    private void ResetArchiveFinger(){_archiveFinger=-1;_archiveFingerButton=null;}

    private bool ScrollArchive(Key key)
    {
        if(_archiveView==ArchiveView.Index || _site?.Key is not ("archive" or "library"))return false;
        int page=Math.Max(32,(int)_scroll.Size.Y-26);
        switch(key)
        {
            case Key.Pageup: _scroll.ScrollVertical-=page;return true;
            case Key.Pagedown: _scroll.ScrollVertical+=page;return true;
            case Key.Home: _scroll.ScrollVertical=0;return true;
            case Key.End: _scroll.ScrollVertical=(int)_scroll.GetVScrollBar().MaxValue;return true;
            default: return false;
        }
    }

    private void SwitchArchive(ArchiveView view)
    {
        _archiveView=view;_archivePage=0;RenderSite();
    }

    private Button ArchiveButton(string text,Action action,string focusId)
    {
        var b=AddButton(text,action,focusId);
        b.CustomMinimumSize=new(0,44);
        return b;
    }

    private void ArchiveIndex()
    {
        ArchiveButton("剑诀图鉴",()=>SwitchArchive(ArchiveView.Codex),"ArchiveCodex");
        ArchiveButton("成就",()=>SwitchArchive(ArchiveView.Achievements),"ArchiveAchievements");
        ArchiveButton("历练战史",()=>SwitchArchive(ArchiveView.History),"ArchiveHistory");
    }

    private void FillArchive(V12MetaProfile profile)
    {
        _siteTitle.Text=_archiveView switch
        {
            ArchiveView.Codex=>"剑诀图鉴",
            ArchiveView.Achievements=>"成就",
            ArchiveView.History=>"历练战史",
            _=>"藏经阁档案"
        };
        if(_archiveView==ArchiveView.Index){ArchiveIndex();return;}
        ArchiveButton("回档案目录",()=>SwitchArchive(ArchiveView.Index),"ArchiveBack");
        switch(_archiveView)
        {
            case ArchiveView.Codex: DrawCodex(profile);break;
            case ArchiveView.Achievements: DrawAchievements(profile);break;
            case ArchiveView.History: DrawHistory(profile);break;
        }
    }

    private void ArchivePageButtons(int count,bool history)
    {
        _archivePage=Math.Clamp(_archivePage,0,count-1);
        void Move(int delta,string button)
        {
            _archivePage=Math.Clamp(_archivePage+delta,0,count-1);
            RenderSite(preferredFocus:button);
        }
        if(count<=1)return;
        ArchiveButton(history?"更新一局":"上一页",()=>Move(-1,"ArchivePrevious"),"ArchivePrevious").Disabled=_archivePage==0;
        ArchiveButton(history?"更早一局":"下一页",()=>Move(1,"ArchiveNext"),"ArchiveNext").Disabled=_archivePage==count-1;
    }

    private static int CardId(string key)=>key.StartsWith("card-",StringComparison.Ordinal) &&
        int.TryParse(key.AsSpan(5),NumberStyles.None,CultureInfo.InvariantCulture,out int id) &&
        (uint)id<InkCards.RewardCount?id:-1;

    private void DrawCodex(V12MetaProfile p)
    {
        AddCopy($"已记录 {p.LearnedVerses.Length} 剑诀 · {p.Discoveries.Length} 条实战剑理 · {p.NamedArts.Count} 卷藏谱",Jade);
        if(p.LearnedVerses.Length==0)AddCopy("尚未习得剑诀。下山习得的剑诀，会在完成一潮或结算后记入图鉴。");
        if(p.Discoveries.Length==0)AddCopy("尚无实战剑理。回剑、御剑改向和剑诀联动命中可留下实证。");
        var cards=p.LearnedVerses.OrderBy(key=>CardId(key)<0?int.MaxValue:CardId(key))
            .ThenBy(key=>key,StringComparer.Ordinal).ToArray();
        var rules=p.Discoveries.Order(StringComparer.Ordinal).ToArray();
        int total=cards.Length+rules.Length;
        if(total==0){DrawUnlocks();return;}
        int pages=(total+CodexPageSize-1)/CodexPageSize;
        ArchivePageButtons(pages,false);
        AddCopy($"图鉴 · 第 {_archivePage+1}/{pages} 页",Jade);
        int start=_archivePage*CodexPageSize,end=Math.Min(total,start+CodexPageSize);
        for(int i=start;i<end;i++)
        {
            if(i<cards.Length)
            {
                int id=CardId(cards[i]);
                AddCopy(id>=0?$"剑诀 · {InkCards.Name(id)}　{V12BuildBook.Verb(id)}":
                    $"旧图鉴条目 · {cards[i]}　此版无对应剑诀说明。");
                continue;
            }
            string rule=rules[i-cards.Length];
            string name=p.NamedArts.TryGetValue(rule,out var titled)?$" · 自题「{titled}」":"";
            AddCopy($"剑理 · {V12MetaStore.DiscoveryName(rule)}　{(p.Studied.Contains(rule)?"已参悟":"已发现")}{name}");
        }
        DrawUnlocks();
    }

    private void DrawUnlocks()
    {
        if(_store is not {} meta)return;
        var unlocks=meta.Unlocks;
        AddCopy("历练传承",Jade);
        AddCopy($"{(unlocks.VoltStarter?"已解锁":"未解锁")} · {V12MetaStore.UnlockName(V12MetaStore.VoltUnlockId)}　"+
            "通关至少一局，并在已结算的实战中以九霄雷剑命中。"+(unlocks.VoltStarter?"走到山门按 F，选「重新选式」。":""));
        AddCopy($"{(unlocks.VigilReward?"已解锁":"未解锁")} · {V12MetaStore.UnlockName(V12MetaStore.VigilUnlockId)}　"+
            $"先在已结算的实战中以焚天剑阵命中；解锁后，局内 {InkMetaRewardPool.VigilMinLevel} 级且持有两种燃灯诀才可抽到。");
    }

    private void DrawAchievements(V12MetaProfile p)
    {
        var achieved=p.Achievements;
        var goals=ArchiveGoals.Select(g=>g.Title).ToHashSet(StringComparer.Ordinal);
        int additional=achieved.Count(name=>!goals.Contains(name));
        AddCopy($"已达成 {achieved.Length}/{ArchiveGoals.Length+additional}",Jade);
        foreach(var (title,hint) in ArchiveGoals)
        {
            bool done=achieved.Contains(title,StringComparer.Ordinal);
            AddCopy($"{(done?"已达成":"未达成")} · {title}　{hint}",done?Gold:Paper);
        }
        foreach(string name in achieved.Where(name=>!goals.Contains(name)))AddCopy($"已达成 · {name}",Gold);
    }

    private void DrawHistory(V12MetaProfile p)
    {
        if(_store is {} meta && p.Runs==0 && p.BankedWaves==0 && !p.LegacyImported && !_resume && !StorageBlocked)
        {
            AddCopy($"如需保留旧水墨履历，请把副本放入候选存档目录的 {V12MetaStore.LegacyImportCopyFile}。只读导入，旧战力不会带入。");
            ArchiveButton("导入旧水墨履历副本",()=>Apply(meta.ImportLegacyCopy,"已导入旧水墨履历；副本未更动。"),"ArchiveImport");
        }
        if(p.History.Count==0){AddCopy("还没有历练战史。战败或通关结算后，此处会留下本局记录。");return;}
        ArchivePageButtons(p.History.Count,true);
        var run=p.History[_archivePage];
        var clock=TimeSpan.FromSeconds(run.Facts.ActiveSeconds);
        string time=$"{(int)clock.TotalMinutes:00}:{clock.Seconds:00}";
        string starter=run.VoltStarter?InkMetaContent.VoltName:run.Starter is {} school?SchoolNames[(int)school]:"未记录";
        AddCopy($"第 {_archivePage+1}/{p.History.Count} 条 · 最近历练在前 · 最多留存 20 局",Jade);
        AddCopy($"{(run.Won?"通关":"战败")} · {run.EndedUtc.ToLocalTime():yyyy-MM-dd HH:mm}　"+
            $"种子 {run.Seed?.ToString(CultureInfo.InvariantCulture)??"未记录"}　起手 {starter}",Gold);
        string waves=run.Waves>0 || run.RetainedGain!=null?$"完成 {run.Waves} 潮":"潮数未记录";
        AddCopy($"{waves} · 斩妖 {run.Facts.Kills} · 战斗用时 {time}");
        if(run.RetainedGain is {} gain)
        {
            AddCopy($"带回 {gain.Materials} 灵材 · {gain.Cultivation} 修为");
            AddCopy($"有效命中 {run.Facts.PaidHits} · 回剑命中 {run.Facts.ReturnHits} · 御剑命中 {run.Facts.SteerHits} · 联动命中 {run.Facts.ChainHits}");
        }
        else AddCopy("此条旧战史没有逐局留存明细。");
        AddCopy(run.NewDiscoveries.Length>0?"新剑理："+string.Join("、",run.NewDiscoveries.Select(V12MetaStore.DiscoveryName)):"本局未记录新剑理。");
        if(run.NewUnlocks.Length>0)AddCopy("本局解锁："+string.Join("、",run.NewUnlocks.Select(V12MetaStore.UnlockName)),Gold);
        AddCopy(string.IsNullOrWhiteSpace(run.BuildSummary)?"没有记录结算时的剑谱。":$"结算剑谱：{run.BuildSummary}");
        if(!string.IsNullOrWhiteSpace(run.PendingEvolution))AddCopy($"尚未进化：{run.PendingEvolution}");
        // High text lengths come from real history. Keep controls above the payload, and native touch scroll intact.
    }
}
