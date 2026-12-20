using System;
using System.Linq;
using Godot;

namespace LingguanInk;

// An earned *loadout*, never a run checkpoint. The archive does not supply HP, materials,
// level, sword capacity, wave number, RNG or any trial reward; even the rack is standardized.
internal sealed class V12HomeRehearsal
{
    internal const int PracticeSeed=97;
    internal string Name { get; }
    private readonly V12BuildSnapshot _book;
    private V12HomeRehearsal(string name,V12BuildSnapshot book){Name=name;_book=book;}

    internal static V12HomeRehearsal? Read(V12MetaStore store,string id,out string why)
    {
        var p=store.Profile;
        if(!store.Readable || store.Active!=null || !p.Facilities.TryGetValue("arena",out var arena) || arena<=0)
        {why="结束历练并修好演武场后可复练。";return null;}
        if(!p.NamedArts.TryGetValue(id,out var name))
        {why="先给这条剑理题名存谱。";return null;}
        var page=store.GetArtSource(id);
        if(page?.PracticeBook is not {} snapshot)
        {why="只留有旧摘要，不能还原剑诀顺序；实战再次印证后可复练。";return null;}
        if(!SwordManual.V12IsValidBuild(snapshot)){why="此谱无法完整还原，未替换成默认起手。";return null;}
        // Capture a deep copy. Do not carry last command, paid chains or burst history
        // into a new comparison trial, even if a historical recorder once wrote these.
        var fresh=new V12BuildSnapshot(snapshot.Version,(int[])snapshot.Ranks.Clone(),
            Array.ConvertAll(snapshot.Slots,row=>(int[])row.Clone()),-1,[0,0,0],0);
        why=(page.PracticeSourceRun!=page.SourceRun?$"另次实证（种子 {page.PracticeSeed}） · ":"")+"同场同靶 · 只复原剑诀与摆位，不带上局战力，不产试印。";
        return new(name,fresh);
    }

    private string? _progress;
    private (int R,int S,int C) _counts;
    internal string Progress(V12MetaTrial t)
    {
        var counts=(t.PaidReturnHits,t.PaidSteerHits,t.PaidChainHits);
        if(_progress==null || counts!=_counts)
        {
            _counts=counts;
            _progress=$"复练《{Name}》　回剑命中 {counts.Item1}　改向 {counts.Item2}　联动 {counts.Item3}　Esc 归府 · 不产试印";
        }
        return _progress;
    }
    internal bool Apply(V12Run run) => run.Practice && run.Sim.World.Manual.V12RestoreBuild(_book);
}

internal sealed partial class V12HomeLayer
{
    internal event Action<V12HomeRehearsal>? RehearsalRequested;

    // A stale panel cannot rehearse a different book than the one shown. Reload is read-only.
    private void RequestRehearsal(string id,long generation)
    {
        if(!Active||_busy||_store==null||StorageBlocked)return;
        if(!_store.Reload(V12Run.ValidateCheckpoint)||_store.QuoteGeneration!=generation||_store.Active!=null)
        {
            _storageNotice=NoticeFor(_store);_resume=_store.Active!=null;
            ShowDepartureAction();RefreshProfile();RenderSite(rememberScroll:true);
            Tell("档案已变化或暂不可读，未开始复练。请重新选择。");return;
        }
        var request=V12HomeRehearsal.Read(_store,id,out var why);
        if(request==null){Tell(why);return;}
        if(RehearsalRequested==null){Tell("隔离演武尚未接通，未改变剑谱。");return;}
        _busy=true;RehearsalRequested.Invoke(request);if(Active){_busy=false;Tell("未能装入此谱，仍在洞府。");}
    }

    internal void ReturnFromRehearsal(string name,V12MetaTrial evidence)
    {
        // No RecordTrial, research, book save, profile write or regular receipt.
        if(_store==null)return;
        if(!Active)Enter(_store,_store.Active!=null);
        Tell($"《{name}》复练结束：回剑命中 {evidence.PaidReturnHits}，改向 {evidence.PaidSteerHits}，联动 {evidence.PaidChainHits}。未计战绩与资源。");
    }

    private void AddArenaRehearsals(V12MetaProfile p,long generation)
    {
        if(p.NamedArts.Count==0){AddCopy("在藏经阁给实战剑理题名，此处可换谱对练。");return;}
        var ids=p.NamedArts.Keys.Order(StringComparer.Ordinal).ToArray();
        var menu=List(ids.Select(id=>"《"+p.NamedArts[id]+"》 · "+V12MetaStore.DiscoveryName(id)).ToArray(),allowLongTitles:true);
        menu.Name="ArenaBook";
        var help=LabelOf("",15,Jade,true);_items.AddChild(help);
        var start=AddButton("复练选中剑谱",()=>RequestRehearsal(ids[menu.Selected],generation),"ArenaRehearsal");
        void Preview(int i){
            var selected=V12HomeRehearsal.Read(_store!,ids[i],out var text);start.Disabled=selected==null;
            help.Text=text;
        }
        menu.ItemSelected+=i=>{Preview((int)i);SetSiteTabOrder();};Preview(menu.Selected);
    }
}
