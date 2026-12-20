using System;
using System.Collections.Generic;

namespace LingguanInk;

// Mini D uses the actual three first tide plans, arrival callbacks and clearance
// receipts. The two fixed choices never instantiate the game's reward/save/run classes.
internal sealed class V13Swap
{
    private readonly V13Arena _a;
    private readonly V13School _starter;
    private readonly V13SwapBook _book;
    private int _selection=-1;
    private bool _claimed,_fireLearned,_selectFire;
    private string _text="";
    internal int Wave=>_a.Sim.V12TideWave;
    internal bool Complete=>_a.Sim.V12TideSafe && Wave==3 && !_a.World.GameOver;
    internal bool Safe=>_a.Sim.V12TideSafe && !Complete && !_a.World.GameOver;
    internal bool Fighting=>!_a.World.GameOver && !_a.Sim.V12TideSafe;
    internal bool Claimed=>_claimed;
    internal int Choices {get;private set;}
    internal string PreviewText=>_text;
    internal bool HasPreview=>_selection>=0;
    internal V13School Form(ActionSlot slot)=>_book.Form(slot);
    internal int Rank(ActionSlot slot,V13School school)=>_book.Rank(slot,school);
    internal IEnumerable<V13School> Known(ActionSlot slot)=>_book.Known(slot);
    private string LinkImpact => _fireLearned&&_book.FireEligible()!=_book.FireEligible(proposed:true)
        ? (_book.FireEligible(proposed:true)?"；雷火交点恢复。":"；雷火交点暂停，原诀保留。"):"";
    private V13School Alt=>_starter==V13School.Huifeng ? V13School.Duanyue : V13School.Huifeng;
    private bool FireRoute=>_starter==V13School.Minglei && _book.FireEligible();
    private bool FirstFire=>Wave==1 && _starter==V13School.Minglei;
    internal V13Swap(V13Arena arena,int seed,V13School starter)
    {
        _a=arena; _starter=starter; _book=new(starter);
        if(starter==V13School.Duanyue){
            // Authored demonstration starts with the cross-school fan while retaining charge.
            _a.SetSafe(true);
            _book.Stage(true,true,(ActionSlot.Flying,V13School.Huifeng));
            _book.Commit(true,(slot,school)=>_a.Reconfigure(slot,school));
        }
        _a.SetSafe(false); _a.Sim.V12TideBegin(seed);
        _a.Sim.V12WaveCleared=_a.Sim.V12TideAfterStep;
        _a.Sim.V12IsFinalWave=()=>Wave==3;
    }
    internal IReadOnlyList<string> Cards {
        get {
            if(!Safe||_claimed)return Array.Empty<string>();
            if(Wave==1)
                return new[]{FirstFire ? "换形 · 火痕身法｜留下火路，放弃身法产桩"+_book.ChangeImpact(ActionSlot.Dash,V13School.Randeng)+"。"
                       : $"换形 · {V13SwapBook.Name(Alt)}左键｜更换常攻"+_book.ChangeImpact(ActionSlot.Light,Alt)+"。",
                    "强化 · 研刃｜出手不变，所有命中伤害提高 15%。",
                    "强化 · 调息｜即时恢复 25 气血、15 剑势；不换招。"};
            return new[]{FireRoute
                       ? "联动 · 雷火交点｜爆网消耗一条相交火痕换沿痕打击，失去该段控场。"
                       : _starter==V13School.Duanyue
                         ? "联动 · 引敌穿阵｜E 换三角网，截住侧袭"+_book.ChangeImpact(ActionSlot.Flying,V13School.Minglei)+"。"
                         : $"换形 · 异派剑技｜E 改为{V13SwapBook.Name(Alt)}"+_book.ChangeImpact(ActionSlot.Flying,Alt)+"。",
                    "强化 · 再研刃｜出手不变，所有命中伤害提高 15%。",
                    "强化 · 调息｜即时恢复 25 气血、15 剑势；不换招。"};
        }
    }
    internal void BeforeTick(){if(Fighting)_a.Sim.V12TideBeforeStep();}
    internal void AfterTick()
    {
        if(!_a.Safe && _a.Sim.V12TideSafe){
            _a.SetSafe(true); Cancel();
        }
    }
    internal bool Preview(int index)
    {
        if(!Safe||_claimed||index<0||index>2)return false;
        Cancel();
        string text=Cards[index];
        if(index==0){
            if(Wave==1){
                var slot=FirstFire?ActionSlot.Dash:ActionSlot.Light;
                var school=FirstFire?V13School.Randeng:Alt;
                if(!_book.Stage(true,true,(slot,school)))return false;
            }else if(!FireRoute){
                var school=_starter==V13School.Duanyue ? V13School.Minglei : Alt;
                if(!_book.Stage(true,true,(ActionSlot.Flying,school)))return false;
            }
        }
        _selectFire=index==0&&Wave==2&&FireRoute;
        _selection=index; _text=text+" "+_book.Text+LinkImpact;return true;
    }
    internal bool PreviewForms(params (ActionSlot Slot,V13School School)[] changes)
    {
        Cancel(); if(!Safe || !_book.Stage(true,false,changes))return false;
        _selection=3; _text=_book.Text+LinkImpact;return true;
    }
    internal bool PreviewForm(ActionSlot slot,V13School form)=>PreviewForms((slot,form));
    internal void Cancel(){_selection=-1; _selectFire=false; _book.Cancel(); _text="";}
    internal bool Confirm()
    {
        if(!Safe||_selection<0||(_selection<3&&_claimed))return false;
        int pick=_selection;
        if(_selectFire&&!FireRoute)return false;
        if(_book.Pending && !_book.Commit(true,(s,f)=>_a.Reconfigure(s,f)))return false;
        if(pick!=3){
            if(pick==1)_a.Hero.DamageMult+=.15f;
            if(pick==2){_a.Hero.Hp=Math.Min(_a.Hero.MaxHp,_a.Hero.Hp+25); _a.Hero.Intent=Math.Min(_a.Hero.MaxIntent,_a.Hero.Intent+15);}
            if(_selectFire)_fireLearned=true;
            _claimed=true; Choices++;
        }
        _a.FireLink=_fireLearned&&_book.FireEligible();
        Cancel(); return true;
    }
    internal bool Advance()
    {
        if(!Safe||_selection!=-1||!_a.Sim.V12TideAdvance())return false;
        if(_a.Sim.V12Clock?.Continue(false)!=true)throw new InvalidOperationException("Cannot leave real safe tide clock");
        if(!_claimed)Choices++; // explicitly advancing without a card is one declined reward
        _claimed=false; Cancel(); _a.SetSafe(false);return true;
    }
}
