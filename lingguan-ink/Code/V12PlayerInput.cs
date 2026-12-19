using System.Collections.Generic;
using Godot;

namespace LingguanInk;

[System.Flags]
internal enum V12InputKey : ushort
{
    None=0, J=1, LeftMouse=2, K=4, RightMouse=8, E=16, Space=32, Q=64
}

// Tracks physical gestures before the fixed-step loop. Catch-up and hitstop may
// delay payment, but neither is allowed to manufacture extra pressed time.
internal sealed class V12PlayerInput
{
    internal const ulong RecallThresholdMicros=CombatSimulation.V12FullRecallMicros;
    internal const int MaxCommands=64;
    private const V12InputKey Fire=V12InputKey.J|V12InputKey.LeftMouse;
    private const V12InputKey Recall=V12InputKey.K|V12InputKey.RightMouse;
    private readonly List<V12SwordCommand> _pending=new(12);
    private V12InputKey _down,_blocked;
    private ulong? _recallStart;
    private Vector2 _recallAim;
    private bool _recallCommitted;

    internal bool FireHeld => (Active&Fire)!=0;
    internal bool RecallHeld => (Active&Recall)!=0;
    internal bool HasBlockedKeys => _blocked!=0;
    private V12InputKey Active => _down&~_blocked;

    internal void Boundary(V12InputKey currentlyDown)
    {
        _down|=currentlyDown;
        _blocked=_down;
        ClearGestures();
    }

    internal void ReconcileBlocked(V12InputKey physicallyHeld)
    {
        var released=_blocked&~physicallyHeld;
        _down&=~released;
        _blocked&=~released;
    }

    internal void FocusLost()
    {
        _down=_blocked=0;
        ClearGestures();
    }

    private void ClearGestures()
    {
        _pending.Clear();
        _recallStart=null;
        _recallCommitted=false;
    }

    internal float RecallSeconds(ulong now) => _recallStart is ulong start && !_recallCommitted && now>=start
        ? (now-start)/1_000_000f : 0f;

    private void Add(V12SwordCommand command)
    {
        if(_pending.Count<MaxCommands) _pending.Add(command);
    }

    private void ReleaseMatureRecall(ulong now)
    {
        if(_recallStart is not ulong start || _recallCommitted || now<start || now-start<RecallThresholdMicros) return;
        // A threshold reached between two events chronologically precedes the later event.
        Add(new(ActionSlot.Heavy,_recallAim,RecallAll:true));
        _recallCommitted=true;
    }

    internal void Observe(V12InputKey key,bool down,ulong now,bool playing,Vector2 aim,Vector2 move,bool acceptPress=true)
    {
        var before=Active;
        if(playing) ReleaseMatureRecall(now);
        bool changed=((_down&key)!=0)!=down;
        if(down)
        {
            _down|=key;
            if(changed&&!acceptPress)_blocked|=key;
        }
        else { _down&=~key; _blocked&=~key; }
        if(!playing || !changed) return;
        var after=Active;
        if((key&Recall)!=0)
        {
            if((before&Recall)==0 && (after&Recall)!=0)
            { _recallStart=now; _recallAim=aim; _recallCommitted=false; }
            else if((before&Recall)!=0 && (after&Recall)==0)
            {
                if(_recallStart.HasValue && !_recallCommitted) Add(new(ActionSlot.Heavy,_recallAim));
                _recallStart=null;_recallCommitted=false;
            }
            return;
        }
        if(!down || (after&key)==0) return;
        if((key&Fire)!=0)
        {
            if((before&Fire)==0) Add(new(ActionSlot.Light,aim));
            return;
        }
        var slot=key switch
        {
            V12InputKey.E=>ActionSlot.Flying,
            V12InputKey.Space=>ActionSlot.Dash,
            _=>ActionSlot.Ultimate
        };
        Add(new(slot,aim,move));
    }

    internal V12SwordCommand[] Take(ulong now,bool playing)
    {
        if(playing) ReleaseMatureRecall(now);
        if(_pending.Count==0) return System.Array.Empty<V12SwordCommand>();
        var result=_pending.ToArray();
        _pending.Clear();
        return result;
    }

    internal static IReadOnlyList<V12SwordCommand>? Append(IReadOnlyList<V12SwordCommand>? a,IReadOnlyList<V12SwordCommand>? b)
    {
        if(a is null || a.Count==0) return b;
        if(b is null || b.Count==0) return a;
        if(a.Count==0) return b;
        int limit=System.Math.Min(MaxCommands,a.Count+b.Count);
        var result=new V12SwordCommand[limit];
        for(int i=0;i<limit;i++) result[i]=i<a.Count?a[i]:b[i-a.Count];
        return result;
    }
}
