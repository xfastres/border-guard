using System;
using System.Collections.Generic;

namespace LingguanInk;

// Volatile sandbox allocation: exchanging a form never deletes its learned rank.
// Stage validates the WHOLE proposed book, not an intermediate slot removal.
internal sealed class V13SwapBook
{
    private readonly V13School[] _active=new V13School[5];
    private readonly Dictionary<(ActionSlot,V13School),int> _learned=new();
    private readonly V13School _starter;
    private V13School[]? _preview;
    internal string Text {get;private set;}="";
    internal bool Pending=>_preview!=null;
    internal V13SwapBook(V13School starter)
    {
        _starter=starter;
        foreach(ActionSlot slot in Enum.GetValues<ActionSlot>()){
            _active[(int)slot]=starter; Learn(slot,starter);
        }
    }
    internal V13School Form(ActionSlot slot)=>_active[(int)slot];
    internal IEnumerable<V13School> Known(ActionSlot slot)
    {
        yield return V13School.Common;
        foreach(var form in Enum.GetValues<V13School>())
            if(form!=V13School.Common&&Rank(slot,form)>0)yield return form;
    }
    internal bool FireEligible(bool proposed=false)
    {
        var f=proposed?_preview??_active:_active;
        return f[(int)ActionSlot.Dash]==V13School.Randeng&&f[(int)ActionSlot.Heavy]==V13School.Minglei&&Supplies(V13School.Minglei,f);
    }
    internal int Rank(ActionSlot slot,V13School form)=>_learned.GetValueOrDefault((slot,form));
    internal void Learn(ActionSlot slot,V13School form)=>_learned[(slot,form)]=Rank(slot,form)+1;
    internal int FormCells(ActionSlot slot)=>Form(slot)==_starter || Form(slot)==V13School.Common ? 0 : 1;
    internal static bool Supplies(V13School school,IReadOnlyList<V13School> f)
    {
        bool has(ActionSlot s)=>f[(int)s]==school;
        return school switch {
            V13School.Minglei=>has(ActionSlot.Light)||has(ActionSlot.Dash)||has(ActionSlot.Flying),
            V13School.Randeng=>has(ActionSlot.Light)||has(ActionSlot.Dash)||has(ActionSlot.Flying)||has(ActionSlot.Ultimate),
            V13School.Huifeng=>has(ActionSlot.Light)||has(ActionSlot.Flying),
            _=>true
        };
    }
    internal string ChangeImpact(ActionSlot slot,V13School form)
    {
        var proposed=(V13School[])_active.Clone();proposed[(int)slot]=form;
        bool rightFalls=!Supplies(proposed[(int)ActionSlot.Heavy],proposed);
        bool qFalls=proposed[(int)ActionSlot.Ultimate]==V13School.Huifeng&&!Supplies(V13School.Huifeng,proposed);
        if(rightFalls&&qFalls)return "；右键和 Q 将回退到通用动作";
        if(rightFalls)return "；右键将回退到通用重斩";
        return qFalls?"；Q 将回退到通用爆发":"";
    }
    internal bool Stage(bool safe,bool teaching, params (ActionSlot Slot,V13School School)[] changes)
    {
        Cancel(); if(!safe||changes.Length==0)return false;
        var next=(V13School[])_active.Clone();
        var slots=new HashSet<ActionSlot>();
        foreach(var (slot,form) in changes){
            if(!Enum.IsDefined(slot)||!Enum.IsDefined(form)||!slots.Add(slot)||
                (!teaching && form!=V13School.Common && Rank(slot,form)==0))return false;
            next[(int)slot]=form;
        }
        var detail=new List<string>();
        foreach(var (slot,form) in changes)
            detail.Add($"{Key(slot)}：{Name(_active[(int)slot])} → {Name(form)}");
        var right=next[(int)ActionSlot.Heavy];
        if(!Supplies(right,next)){
            next[(int)ActionSlot.Heavy]=V13School.Common;
            detail.Add($"最后来源将消失：{Response(right)} → 通用重斩；原诀与阶数保留。");
        }else if(next[(int)ActionSlot.Heavy]==V13School.Duanyue) detail.Add("保留右键架剑。");
        else if(right==V13School.Minglei ||right==V13School.Randeng)detail.Add("仍有来源，保留右键。");
        if(next[(int)ActionSlot.Ultimate]==V13School.Huifeng&&!Supplies(V13School.Huifeng,next))
        {
            next[(int)ActionSlot.Ultimate]=V13School.Common;
            detail.Add("最后蓄剑来源将消失：Q 万剑归宗 → 通用爆发；原诀与阶数保留。");
        }
        Text=string.Join("；",detail); _preview=next; return true;
    }
    internal bool Commit(bool safe,Action<ActionSlot,V13School> apply)
    {
        if(!safe||_preview==null)return false;
        var next=_preview;
        for(int i=0;i<5;i++)if(next[i]!=_active[i]){
            apply((ActionSlot)i,next[i]); _active[i]=next[i];
            if(next[i]!=V13School.Common && Rank((ActionSlot)i,next[i])==0)Learn((ActionSlot)i,next[i]);
        }
        Cancel(); return true;
    }
    internal void Cancel(){_preview=null;Text="";}
    internal static string Name(V13School school)=>school switch{
        V13School.Duanyue=>"断岳",V13School.Huifeng=>"回锋",V13School.Minglei=>"鸣雷",V13School.Randeng=>"燃灯",_=>"通用"};
    internal static string Key(ActionSlot s)=>s switch{
        ActionSlot.Light=>"左键",ActionSlot.Heavy=>"右键",ActionSlot.Dash=>"身法",ActionSlot.Flying=>"E",_=>"Q"};
    private static string Response(V13School s)=>s switch{V13School.Minglei=>"爆网",V13School.Randeng=>"吞焰",_=>"回身"};
}
