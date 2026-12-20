using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static LingguanInk.V13School;
using static LingguanInk.ActionSlot;

namespace LingguanInk;

internal static class V13TestSwap
{
    internal static void Run(){
        void need(bool ok,string label)=>V13Replay.Check(ok,"D/"+label);
        var a=new V13Arena(557,Minglei);
        var b=new V13SwapBook(Minglei);
        foreach(var s in new[]{Light,Dash,Flying})b.Learn(s,Huifeng);
        b.Learn(Heavy,Minglei);
        need(b.Rank(Heavy,Minglei)==2 && b.FormCells(Heavy)==0,"native free/rank");
        a.SetSafe(true);
        bool Stage(params (ActionSlot,V13School)[] c)=>b.Stage(a.Safe,false,c);
        bool Apply()=>b.Commit(a.Safe,(s,f)=>a.Reconfigure(s,f));
        float q=a.Hero.Intent;a.Lock(Light,.82f);
        need(Stage((Light,Huifeng))&&Apply()&&b.Form(Heavy)==Minglei&&b.FormCells(Light)==1,"Dash/E remain valid sources");
        need(Stage((Dash,Huifeng))&&Apply()&&b.Form(Heavy)==Minglei,"E alone is still valid");
        need(Stage((Flying,Huifeng))&&b.Text.Contains("通用重斩")&&b.Form(Heavy)==Minglei,"last source previews fallback");
        b.Cancel();
        need(b.Form(Flying)==Minglei&&a.Form(Flying)==Minglei&&b.Rank(Heavy,Minglei)==2,"cancel keeps castable source and rank");
        need(Stage((Flying,Huifeng))&&Apply()&&a.Form(Heavy)==Common&&a.Form(Flying)==Huifeng&&b.Rank(Heavy,Minglei)==2,"confirmed fallback never deletes old learning");
        need(Stage((Light,Minglei))&&Apply()&&a.Form(Heavy)==Common,"source restored without silently changing response");
        need(Stage((Heavy,Minglei))&&Apply()&&a.Form(Heavy)==Minglei&&b.Rank(Heavy,Minglei)==2,"owner restores learned response");
        need(a.Hero.Intent==q && a.Cooldown(Light)==.82f,"no free gauge/cooldown");
        need(!Stage((Ultimate,Randeng))&&!Stage((Light,Minglei),(Light,Huifeng)),"wrong slot / duplicate slot rejected");
        need(Stage((Flying,Minglei),(Light,Huifeng))&&Apply()&&a.Form(Heavy)==Minglei,"one atomic exchange checks final sources");
        a.SetSafe(false);
        need(!Stage((Light,Minglei))&&!a.Reconfigure(Light,Minglei),"combat blocks form switch");
        var draft=new V13SwapDraft(143,Duanyue);
        var ordinary=new List<V13TestCard>{new(1),new(2,V13TestRole.Evolve),new(3,V13TestRole.Break),
            new(4,V13TestRole.Break),new(5),new(6),new(7,Surprise:true),new(8,Form:Duanyue)};
        for(int i=1;i<=3;i++){
            var rows=draft.Open(ordinary);
            need(rows.Length==3 && rows.Distinct().Count()==3 && rows[0]==3 && draft.Ordinal==i,"break wins; consistent tie "+i);
            var same=draft.Copy();draft.Stash();
            need(draft.Open(ordinary).SequenceEqual(rows)&&same.Open(ordinary).SequenceEqual(rows),"stash/snapshot preserved hand");
            need(draft.Refresh(ordinary)&&same.Refresh(ordinary)&&!draft.Refresh(ordinary)&&draft.Ordinal==i&&
                 draft.Open(ordinary).SequenceEqual(same.Open(ordinary)),"one deterministic refresh, no ordinal increment");
            need(draft.Finish(null)&&!draft.Finish(null),"decline counts once");
        }
        var extended=new List<V13TestCard>(ordinary){new(11,Form:Huifeng),new(12,Form:Randeng),new(13,Form:Minglei,Usable:false)};
        var ban=draft.Copy();ban.Ban(11);ban.Ban(12);
        need(ban.Open(extended)[0]==3&&ban.Reason.Length>0&&!ban.ShownForeign,"no illegal or excluded fallback");
        var fourth=draft.Open(extended);
        need(fourth[0]==11&&fourth.Length==3&&fourth.Distinct().Count()==3&&draft.ShownForeign,"fourth > breakthrough > evolution > ordinary");
        var gold=new V13SwapDraft(1,Duanyue);
        var noOther=new List<V13TestCard>{new(1),new(2),new(3),new(4),new(5),new(6)};
        for(int i=0;i<3;i++){gold.Open(noOther);need(gold.Finish(null),"decline advances surprise witness");}
        noOther[5]=new(6,Form:Huifeng,Surprise:true);
        need(gold.Open(noOther)[0]==6&&gold.ShownForeign&&gold.Misses==0&&gold.Reason.Length==0,
            "the only immediate foreign shape is a surprise yet due fourth");
        var prior=new V13SwapDraft(123,Duanyue);
        var early=new List<V13TestCard>{new(3,V13TestRole.Break),new(11,Form:Huifeng),new(6)};
        prior.Open(early);need(prior.ShownForeign,"foreign on any row counts when displayed");
        prior.Refresh(ordinary);prior.Finish(null);
        for(int i=0;i<2;i++){prior.Open(ordinary);prior.Finish(null);}
        need(prior.Copy().Open(extended)[0]==3,"early display + decline/refresh do not force a second guarantee");
        GD.Print("V13 D snapshot: source rollback/confirm/rank/cooldown, 4th draft priority + exclusions, stash, replayed refresh, decline tested in RAM");
    }
}
