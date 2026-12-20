using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal static class V13ProbePressure
{
    private const int Seed=40513;
    private static readonly V13School[] Presets={V13School.Minglei,V13School.Randeng,V13School.Duanyue,V13School.Huifeng};
    internal static void Run()
    {
        V13TestStanding.Run(Seed);
        foreach(bool b in new[]{true,false})foreach(var s in Presets)
            Pressure(s,b);
        // D probe taps the same route, directors and UI commit functions as the playable
        // scene. The pilot has no extra resources, damage, health or immunity.
        Mini(V13School.Duanyue,0);
        Mini(V13School.Duanyue,1);
        Mini(V13School.Huifeng,0);
        Mini(V13School.Minglei,0,true,out var fire,out var extended);
        Mini(V13School.Minglei,0,false,out var control,out var unlearnedDamage);
        V13Replay.Check(fire>0&&extended>0&&control==0&&unlearnedDamage==0,"real three-tide choice did not change along-fire damage");
    }
    private static (Vector2,float) Target(V13Arena a)
    {
        Vector2 dir=a.Aim;float best=float.PositiveInfinity;
        foreach(var e in a.World.Enemies){
            if(e.Dead)continue;
            Vector2 delta=e.Pos-a.Hero.Pos;float dst=delta.LengthSquared();
            if(dst<best){best=dst;dir=delta.IsZeroApprox()?Vector2.Right:delta.Normalized();}
        }
        return(dir,Mathf.Sqrt(best));
    }
    private static Vector2 Pilot(V13Arena a,int t,List<V13InputCommand> batch,ref bool held)
    {
        batch.Clear();
        var (ray,distance)=Target(a);
        if(float.IsPositiveInfinity(distance)){
            if(held)batch.Add(new(ActionSlot.Light,V13Gesture.Release,ray));
            held=false;return Vector2.Zero;
        }
        var school=a.Form(ActionSlot.Light);
        void edge(ActionSlot slot,V13Gesture g)=>batch.Add(new(slot,g,ray));
        int age=t%45;
        if(school==V13School.Duanyue){
            if(age==0)edge(ActionSlot.Light,V13Gesture.Press);
            if(age==36)edge(ActionSlot.Light,V13Gesture.Release);
            else edge(ActionSlot.Light,V13Gesture.Held);
        }else {
            edge(ActionSlot.Light,held?V13Gesture.Held:V13Gesture.Press);
            held=true;
        }
        if(school==V13School.Duanyue){
            foreach(var e in a.World.Enemies)if(!e.Dead&&e.TelegraphTimer>0&&e.TelegraphTimer<.15f&&distance<140){
                edge(ActionSlot.Heavy,V13Gesture.Press);break;}
        }else if(t%91==35)edge(ActionSlot.Heavy,V13Gesture.Press);
        if(!a.ModeB){
            if(t%14==0 && distance<370)edge(ActionSlot.Flying,V13Gesture.Press);
            if(t%45==12 && distance<260) edge(ActionSlot.Ultimate,V13Gesture.Press);
        }
        var desired=school switch {V13School.Duanyue=>98f,V13School.Huifeng=>210f,V13School.Minglei=>154f,_=>104f};
        var move=distance>desired+50 ? ray : distance<desired ? -ray*.77f+ray.Orthogonal()*.48f : ray.Orthogonal()*.66f;
        if(a.Ready(ActionSlot.Dash)&&t%73==17&&distance<96)edge(ActionSlot.Dash,V13Gesture.Press);
        if(!a.Sim.V12TideActive && t>=3600&&t<3680)move=Vector2.Down;
        a.SetAim(ray);return move;
    }
    private static void Pressure(V13School school,bool b)
    {
        var x=new V13Arena(Seed,school,b);
        var y=new V13Arena(Seed,school,b){Mono=true};
        var cmd=new List<V13InputCommand>(10);
        bool held=false;
        int afterRelocate=-1,hitAtMove=0,gap=0,lastAccepted=-1,prev=0;
        for(int t=0;t<V13Scenario.Length && !x.World.GameOver;t++){
            V13Scenario.BeforeTick(x);V13Scenario.BeforeTick(y);
            var move=Pilot(x,t,cmd,ref held);y.SetAim(x.Aim);
            if(t==3680)hitAtMove=x.Hits;
            x.Tick(move,cmd);y.Tick(move,cmd);
            if(t>=3680 && afterRelocate<0 && x.Hits>hitAtMove)afterRelocate=t-3680;
            if(x.Accepted[0]>prev){
                if(lastAccepted>=0)gap=Math.Max(gap,x.ActiveTicks-lastAccepted);
                prev=x.Accepted[0];lastAccepted=x.ActiveTicks;
            }
            Same(x,y,t);
        }
        V13Replay.Check(x.Hits>0 && x.PeakEnemies>0,"real pressure pilot landed no hits "+school);
        GD.Print($"V13 PRESSURE seed={Seed} mode={(b?"B":"C")} school={school} ticks={x.TickIndex} died={x.World.GameOver} hit={x.Hits} kills={x.World.KillCount} hp={x.Hero.Hp:F1} taken={x.DamageTaken:F1} empty={x.EmptyPresses} peakEnemy={x.PeakEnemies} peakObjects={x.PeakObjects} longestAcceptedLightGapActiveTicks={gap} relocationToAnyHit={afterRelocate} color/mono=per-tick");
    }
    private static void Same(V13Arena a,V13Arena b,int t)
    {
        bool eq=a.World.GameOver==b.World.GameOver && a.Hero.Hp==b.Hero.Hp && a.Hero.Intent==b.Hero.Intent &&
            a.Hero.Pos==b.Hero.Pos && a.Hero.Vel==b.Hero.Vel && a.World.KillCount==b.World.KillCount &&
            a.Hits==b.Hits&&a.DamageDealt==b.DamageDealt&&a.DamageTaken==b.DamageTaken&&
            a.ObjectCount==b.ObjectCount&&a.World.Enemies.Count==b.World.Enemies.Count;
        for(int i=0;eq&&i<5;i++)eq=a.Accepted[i]==b.Accepted[i]&&a.Cooldown((ActionSlot)i)==b.Cooldown((ActionSlot)i);
        for(int i=0;eq&&i<a.World.Enemies.Count;i++){
            var x=a.World.Enemies[i];var y=b.World.Enemies[i];
            eq=x.Id==y.Id&&x.Dead==y.Dead&&x.Hp==y.Hp&&x.Pos==y.Pos&&x.Vel==y.Vel&&
                x.ChargeTimer==y.ChargeTimer&&x.TelegraphTimer==y.TelegraphTimer&&x.BurnTimer==y.BurnTimer;
        }
        if(!eq)throw new InvalidOperationException($"Color/mono diverged {a.Starter} at {t}");
    }
    private static void Mini(V13School s,int selected)=>Mini(s,selected,true,out _,out _);
    private static void Mini(V13School s,int selected,bool learnFire,out int fire,out float extended)
    {
        var a=new V13Arena(Seed,s);
        var d=new V13Swap(a,Seed,s);
        var cmd=new List<V13InputCommand>(10);
        bool held=false;
        for(int i=0;i<60*240 && !a.World.GameOver && !d.Complete;i++){
            if(d.Safe){
                int t=a.TickIndex;int wave=d.Wave;held=false;
                V13Replay.Check(d.Cards.Count==3 && d.Preview(selected),"real tide no three-card offer");
                var before=d.Form(ActionSlot.Light); d.Cancel();
                if(s==V13School.Minglei&&wave==2)
                {
                    V13Replay.Check(d.PreviewForm(ActionSlot.Heavy,V13School.Common)&&d.Confirm()&&
                        !d.Cards[0].Contains("雷火交点")&&!a.FireLink&&d.Form(ActionSlot.Dash)==V13School.Randeng,"cannot earn dead fusion");
                    V13Replay.Check(d.PreviewForm(ActionSlot.Heavy,V13School.Minglei)&&d.Confirm()&&d.Cards[0].Contains("雷火交点"),
                        "restore response without overwriting fire dash");
                }
                if(s==V13School.Huifeng&&wave==2)
                {
                    V13Replay.Check(d.Cards[0].Contains("右键和 Q")&&d.Preview(0)&&
                       !d.PreviewText.Contains("应对不变")&&d.PreviewText.Contains("通用爆发"),"reward and detailed fallback disagree");
                    d.Cancel();
                }
                bool declineFire=s==V13School.Minglei&&wave==2&&!learnFire;
                if(!declineFire)V13Replay.Check(d.Form(ActionSlot.Light)==before&&d.Preview(selected)&&d.Confirm()&&!d.Confirm(),"real tide rollback/confirmation");
                if(s==V13School.Huifeng&&wave==2)
                {
                    V13Replay.Check(d.Form(ActionSlot.Heavy)==V13School.Common&&d.Form(ActionSlot.Ultimate)==V13School.Common&&
                        d.Rank(ActionSlot.Ultimate,V13School.Huifeng)==1,"last blade source must fall back in both slots");
                    V13Replay.Check(d.PreviewForm(ActionSlot.Light,V13School.Huifeng),"earned form preview after already claiming the reward");
                    string kept=d.PreviewText;
                    V13Replay.Check(!d.Preview(1)&&d.HasPreview&&d.PreviewText==kept&&!d.Advance(),
                        "irrelevant digit must not cancel equipment confirmation or silently advance");
                    V13Replay.Check(d.Confirm()&&d.Form(ActionSlot.Ultimate)==V13School.Common&&
                        d.PreviewForm(ActionSlot.Ultimate,V13School.Huifeng)&&d.Confirm()&&d.Form(ActionSlot.Heavy)==V13School.Common&&
                        d.PreviewForm(ActionSlot.Light,V13School.Duanyue)&&d.Confirm()&&d.Form(ActionSlot.Ultimate)==V13School.Common,"re-equip learned Q without changing unrelated response");
                }
                if(s==V13School.Minglei&&wave==2&&learnFire)
                {
                    V13Replay.Check(a.FireLink&&d.PreviewForm(ActionSlot.Heavy,V13School.Common) &&
                        d.PreviewText.Contains("雷火交点暂停")&&d.Confirm()&&!a.FireLink,"equipped link becomes dormant");
                    V13Replay.Check(d.PreviewForm(ActionSlot.Heavy,V13School.Minglei)&&d.Confirm()&&a.FireLink&&d.Form(ActionSlot.Dash)==V13School.Randeng,
                        "restore actual link while keeping fire dash");
                }
                for(int j=0;j<90;j++){d.BeforeTick();a.Tick(Vector2.Right,cmd);d.AfterTick();}
                V13Replay.Check(a.TickIndex==t&&d.Wave==wave&&d.Advance()&&d.Wave==wave+1,"study stops clock then advances real tide");
                continue;
            }
            d.BeforeTick();
            var move=Pilot(a,i,cmd,ref held);
            if(s==V13School.Minglei&&d.Wave==3)
            {
                var (ray,distance)=Target(a);
                var thunder=(V13Minglei)a.Form(V13School.Minglei);
                var flame=(V13Randeng)a.Form(V13School.Randeng);
                cmd.RemoveAll(c=>c.Slot==ActionSlot.Dash||c.Slot==ActionSlot.Heavy);
                if(distance<320&&thunder.LinkCount>0&&i%63==13&&a.Hero.DashCooldown<=0)
                {
                    cmd.Add(new(ActionSlot.Dash,V13Gesture.Press,ray));move=ray;
                }
                if(thunder.LinkCount>0&&i%63==34&&flame.Objects>0)
                    cmd.Add(new(ActionSlot.Heavy,V13Gesture.Press,ray));
            }
            a.Tick(move,cmd);d.AfterTick();
        }
        fire=((V13Minglei)a.Form(V13School.Minglei)).FireReactions;
        extended=((V13Randeng)a.Form(V13School.Randeng)).CrossingDamage;
        GD.Print($"V13 D REAL seed={Seed} start={s} option={selected} tide={d.Wave} earnedChoices={d.Choices} complete={d.Complete} dead={a.World.GameOver} hp={a.Hero.Hp:F1} kills={a.World.KillCount} fixedTicks={a.TickIndex} fireLearned={learnFire} dash={a.Accepted[2]} fire={fire} extensionDamage={extended:F1}");
        V13Replay.Check(d.Complete&&d.Choices==2,"did not complete real three-wave pilot "+s+" option="+selected);
    }
}
