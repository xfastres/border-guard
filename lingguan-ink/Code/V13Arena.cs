using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal enum V13School { Duanyue, Huifeng, Minglei, Randeng, Common }
internal abstract class V13Form(V13Arena arena)
{
    protected V13Arena A { get; } = arena;
    internal abstract bool Act(ActionSlot slot, V13Gesture edge, Vector2 dir);
    internal virtual void Tick(float dt) { }
    internal virtual bool Block(V12Hazard h, Vector2 push, float amount) => false;
    internal virtual void Cancel() { }
    internal virtual void Remove(ActionSlot slot) { }
    internal virtual void Draw(CanvasItem canvas, bool mono) { }
    internal virtual int Objects => 0;
}
internal readonly record struct V13Mark(Vector2 From, Vector2 To, float Width, float Remaining, V13School School, bool Ring);

internal sealed class V13Arena
{
    internal const float Dt = 1f/60f;
    internal CombatSimulation Sim { get; } = new(true);
    internal CombatWorld World => Sim.World;
    internal HeroState Hero => World.Hero;
    internal int Seed { get; }
    internal V13School Starter { get; }
    internal bool ModeB { get; }
    internal bool Mature { get; }
    private bool _mono;
    internal bool Mono
    {
        get=>_mono;
        set{_mono=value;World.ShowNumbers=!value;}
    }
    internal bool FireLink { get; set; }
    internal bool Safe { get; private set; }
    internal int TickIndex { get; private set; }
    internal int ActiveTicks { get; private set; }
    internal Vector2 Aim { get; private set; } = Vector2.Right;
    internal float DamageDealt { get; private set; }
    internal float DamageTaken { get; private set; }
    internal int Hits { get; private set; }
    internal int Blocks { get; private set; }
    internal int EmptyPresses { get; private set; }
    internal int[] Accepted { get; } = new int[5];
    internal int[] LastHitAt { get; } = new int[5];
    internal int[] LastAcceptedAt { get; } = new int[5];
    internal readonly List<V13Mark> Marks = new(128);
    private readonly V13School[] _loadout = new V13School[5];
    private readonly V13Form[] _forms;
    private readonly float[] _locks = new float[5];
    private readonly List<V13InputCommand> _commands = new(24);
    private readonly Dictionary<EnemyState,(float end,float factor)> _slows = new();
    private readonly List<(EnemyState enemy,float speed)> _speedRestore = new(64);
    private readonly List<EnemyState> _expired = new(64);
    private Vector2 _move;
    private float _shortGuardUntil = -1;
    internal int PeakObjects { get; private set; }
    internal int PeakEnemies { get; private set; }
    internal int LiveEnemies { get { int n=0;foreach(var e in World.Enemies)if(!e.Dead)n++;return n; } }
    internal int ObjectCount
    {
        get { int n=Marks.Count; foreach(var f in _forms)n+=f.Objects; return n; }
    }
    internal V13Arena(int seed,V13School school,bool modeB=false,bool mature=false)
    {
        Seed=seed;Starter=school;ModeB=modeB;Mature=mature;
        Array.Fill(_loadout,school);
        _forms=[new V13Duanyue(this),new V13Huifeng(this),new V13Minglei(this),new V13Randeng(this),new V13CommonForm(this)];
        var clock=new V12SessionClock();
        Sim.V12Configure(clock,seed);clock.Begin();
        Sim.Invincible=false;Sim.Assist=false;Sim.AutoSlash=false;Sim.AutoFlying=false;
        Hero.CritChance=0;Hero.Intent=55;
        Sim.V13ProofArena=this;
        Sim.V12DispatchActions=Dispatch;
        Sim.V12BeforeEnemies=BeforeEnemies;
        Sim.V12DamageSample=(_,hp)=>DamageTaken+=hp;
    }
    internal V13Form Form(V13School s) => _forms[(int)s];
    internal V13School Form(ActionSlot slot) => _loadout[(int)slot];
    internal bool Reconfigure(ActionSlot slot,V13School school)
    {
        if(!Safe)return false;
        var old=Form(slot);
        if(old==school)return true;
        Form(old).Remove(slot); _loadout[(int)slot]=school; CancelInput();return true;
    }
    internal void SetSafe(bool safe) { if(Safe!=safe)CancelInput();Safe=safe; }
    internal void CancelInput() { _commands.Clear();_shortGuardUntil=-1;foreach(var f in _forms) f.Cancel(); }
    internal bool CanAccept => !Safe&&!World.GameOver&&!World.Victory&&World.HitstopTimer<=0;
    internal void SetAim(Vector2 value) { if(value.IsFinite()&&value.LengthSquared()>.001f)Aim=value.Normalized(); }
    internal void Tick(Vector2 move,IReadOnlyList<V13InputCommand> ordered)
    {
        if(Safe||World.GameOver||World.Victory)return;
        if(move.IsFinite())_move=move.LimitLength(1);else _move=Vector2.Zero;
        for(int i=0;i<ordered.Count;i++)
        {
            var c=ordered[i];
            if(c.Gesture==V13Gesture.Held && !CanAccept)continue;
            _commands.Add(c);
        }
        TickIndex++;
        Sim.Step(1d/60,new InputFrame{Move=_move,AimDir=Aim,AimWorld=Hero.Pos+Aim*320});
        foreach(var item in _speedRestore)item.enemy.Speed=item.speed;
        _speedRestore.Clear();
        int live=0;foreach(var e in World.Enemies)if(!e.Dead)live++;
        PeakEnemies=Math.Max(PeakEnemies,live);
        PeakObjects=Math.Max(PeakObjects,ObjectCount);
        // No run XP, deck, material, or archive in the playtest.
        World.XpOrbs.Clear();
    }
    private void Dispatch(float dt,InputFrame input)
    {
        ActiveTicks++;
        for(int i=0;i<5;i++)_locks[i]=Math.Max(0,_locks[i]-dt);
        for(int i=0;i<_commands.Count&&!World.GameOver;i++)
        {
            var c=_commands[i];
            int slot=(int)c.Slot;if((uint)slot>=5)continue;
            Vector2 direction=c.Direction.IsFinite()&&!c.Direction.IsZeroApprox()?c.Direction.Normalized():Aim;
            var form=Form(Form(c.Slot));
            if(c.Slot==ActionSlot.Dash)
            {
                if(c.Gesture!=V13Gesture.Press)continue;
                Vector2 ray=_move.IsZeroApprox()?direction:_move.Normalized();
                if(Sim.V13Dash(ray))
                {
                    Accepted[slot]++;LastAcceptedAt[slot]=TickIndex;
                    ((V13Duanyue)Form(V13School.Duanyue)).BreakStance();
                    if(!ModeB)form.Act(c.Slot,c.Gesture,ray);
                }
                else EmptyPresses++;
                continue;
            }
            if(ModeB&&(c.Slot==ActionSlot.Flying||c.Slot==ActionSlot.Ultimate))continue;
            if(form.Act(c.Slot,c.Gesture,direction))
            {
                LastAcceptedAt[slot]=TickIndex;
                Accepted[slot]++;
                // Existing Z trace from actual threat and base dodge; no extra input.
                if(c.Slot==ActionSlot.Light)Sim.V13UseCounter(direction);
            }
            else if(c.Gesture==V13Gesture.Press&&!Ready(c.Slot)) { }
            else if(c.Gesture==V13Gesture.Press &&
                    ((c.Slot==ActionSlot.Heavy&&Form(c.Slot) is V13School.Minglei or V13School.Randeng)||
                     c.Slot==ActionSlot.Ultimate)) EmptyPresses++;
        }
        _commands.Clear();
    }
    private void BeforeEnemies()
    {
        foreach(var f in _forms)f.Tick(Dt);
        for(int i=Marks.Count-1;i>=0;i--)
        {
            var item=Marks[i];
            if(item.Remaining<=Dt)Marks.RemoveAt(i);
            else Marks[i]=item with {Remaining=item.Remaining-Dt};
        }
        foreach(var pair in _slows)
        {
            if(pair.Key.Dead||pair.Value.end<=World.ElapsedTime){_expired.Add(pair.Key);continue;}
            _speedRestore.Add((pair.Key,pair.Key.Speed));pair.Key.Speed*=pair.Value.factor;
        }
        foreach(var enemy in _expired)_slows.Remove(enemy);
        _expired.Clear();
    }
    internal bool TryBlock(V12Hazard hazard,Vector2 push,float amount)
    {
        if(hazard==V12Hazard.CrowdContact && World.ElapsedTime<_shortGuardUntil){ Blocks++;return true; }
        if(hazard is not (V12Hazard.Charge or V12Hazard.GroundSlam or V12Hazard.Volley or V12Hazard.Archer))return false;
        bool blocked=World.ElapsedTime<_shortGuardUntil || Form(Form(ActionSlot.Heavy)).Block(hazard,push,amount);
        if(blocked)Blocks++;
        return blocked;
    }
    internal float WalkScale => (_forms[(int)V13School.Duanyue] as V13Duanyue)?.WalkScale??1f;
    internal void Guard(float seconds)=>_shortGuardUntil=Math.Max(_shortGuardUntil,World.ElapsedTime+Math.Clamp(seconds,0,.3f));
    internal EnemyState Spawn(EnemyKind kind,Vector2 pos)=>Sim.V13Spawn(kind,pos);
    internal bool Ready(ActionSlot slot)=>_locks[(int)slot]<=Dt*.05f;
    internal float Cooldown(ActionSlot slot)=>_locks[(int)slot];
    internal void Lock(ActionSlot slot,float seconds)=>_locks[(int)slot]=Math.Max(_locks[(int)slot],seconds);
    internal bool Spend(float n)
    {
        if(n<0||!float.IsFinite(n)||Hero.Intent+0.0001f<n)return false;
        Hero.Intent=Math.Max(0,Hero.Intent-n);return true;
    }
    internal void Lunge(Vector2 dir,float distance)
    {
        if(dir.IsFinite()&&float.IsFinite(distance))Hero.Pos+=dir.Normalized()*Math.Clamp(distance,0,300);
    }
    internal void Pose(Vector2 dir,float seconds) => Sim.V13Pose(dir,seconds);
    internal void Slow(EnemyState enemy,float seconds,float factor)
    {
        float duration=World.ElapsedTime+Math.Clamp(seconds,0,5);
        float slow=Math.Clamp(factor,.40f,1f);
        if(_slows.TryGetValue(enemy,out var prior))
            _slows[enemy]=(Math.Max(prior.end,duration),Math.Min(prior.factor,slow));
        else _slows[enemy]=(duration,slow);
    }
    internal bool Hit(EnemyState e,float damage,Vector2 direction,ActionSlot slot,bool gain=true)
    {
        float before=e.Hp;
        if(!Sim.V13Hit(e,damage*Hero.DamageMult,direction,slot,gain&&slot!=ActionSlot.Ultimate))return false;
        Hits++;DamageDealt+=Math.Min(before,before-e.Hp);LastHitAt[(int)slot]=TickIndex;
        return true;
    }
    internal int Cut(Vector2 origin,Vector2 dir,float radius,float halfAngle,float damage,ActionSlot slot)
    {
        if(dir.IsZeroApprox())dir=Aim;
        dir=dir.Normalized();
        float cos=Mathf.Cos(halfAngle);
        int n=0;
        foreach(var e in World.Enemies)
        {
            if(e.Dead)continue;
            var delta=e.Pos-origin;
            float r=radius+e.Radius;
            if(delta.LengthSquared()>r*r)continue;
            if(delta.LengthSquared()>e.Radius*e.Radius&&delta.Normalized().Dot(dir)<cos)continue;
            if(Hit(e,damage,delta.IsZeroApprox()?dir:delta.Normalized(),slot))n++;
        }
        return n;
    }
    internal int Line(Vector2 from,Vector2 to,float width,float damage,ActionSlot slot)
    {
        var leg=to-from;
        float ls=leg.LengthSquared();int n=0;
        foreach(var e in World.Enemies)
        {
            if(e.Dead)continue;
            var offset=e.Pos-from;
            var nearest=ls>.0001f?leg*Math.Clamp(offset.Dot(leg)/ls,0,1):Vector2.Zero;
            float r=width+e.Radius;
            if(offset.DistanceSquaredTo(nearest)<=r*r&&Hit(e,damage,leg.Normalized(),slot))n++;
        }
        return n;
    }
    internal void Stroke(Vector2 from,Vector2 to,float width,float seconds,V13School school=V13School.Duanyue)
    {
        if(Marks.Count>=140)Marks.RemoveAt(0);
        Marks.Add(new(from,to,width,seconds,school,false));
    }
    internal void Ring(Vector2 center,float radius,float seconds,V13School school)
    {
        if(Marks.Count>=140)Marks.RemoveAt(0);
        Marks.Add(new(center,center,radius,seconds,school,true));
    }
    internal bool BurnCrossing(Vector2 from,Vector2 to)=>FireLink&&Form(V13School.Randeng) is V13Randeng f&&f.BurnCrossing(from,to);
    internal static Color Ink(V13School s,bool mono) => mono?new(.93f,.93f,.93f):s switch
    {
        V13School.Duanyue=>new(1f,.73f,.48f),
        V13School.Huifeng=>new(.64f,1f,.88f),
        V13School.Minglei=>new(.62f,.80f,1f),
        V13School.Randeng=>new(1f,.46f,.24f),
        _=>new(.89f,.88f,.78f)
    };
    private sealed class V13CommonForm(V13Arena arena):V13Form(arena)
    {
        internal override bool Act(ActionSlot slot,V13Gesture edge,Vector2 dir)
        {
            if(edge!=V13Gesture.Press||!A.Ready(slot))return false;
            if(slot is not (ActionSlot.Light or ActionSlot.Heavy or ActionSlot.Flying or ActionSlot.Ultimate))return false;
            if(slot==ActionSlot.Ultimate&&!A.Spend(55))return false;
            bool light=slot==ActionSlot.Light;
            float r=light?117:164;float angle=light?.95f:1.35f;
            A.Pose(dir,.2f); A.Cut(A.Hero.Pos,dir,r,angle,light?42:71,slot);
            A.Stroke(A.Hero.Pos,A.Hero.Pos+dir*r,4,.18f,V13School.Common);
            A.Lock(slot,light?.32f:.55f);return true;
        }
    }
}
