using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

/// <summary>
/// The current world pointer drives continuous fire. Optional edge snapshots preserve each
/// command's own world point and dash input when a frame or hitstop postpones dispatch.
/// RecallHeldDuringHitstop is newly accrued held time only, consumed once by this tick.
/// </summary>
public readonly record struct V12SwordInput(Vector2 AimWorld=default, Vector2 Move=default,
    bool FirePressed=false, bool FireHeld=false, bool RecallPressed=false, bool RecallHeld=false,
    bool SteerPressed=false, bool DashPressed=false, bool BurstPressed=false,
    Vector2? FireAim=null, Vector2? RecallAim=null, Vector2? SteerAim=null,
    Vector2? DashAim=null, Vector2? BurstAim=null, float RecallHeldDuringHitstop=0f,
    Vector2? DashMove=null, IReadOnlyList<V12SwordCommand>? Commands=null, float? RecallHeldSeconds=null);

public readonly record struct V12SwordCommand(ActionSlot Slot, Vector2 Aim, Vector2 Move=default, bool RecallAll=false);

/// <summary>Automation may request one command. It cannot mutate blades, timers, health or sword intent.</summary>
public readonly record struct V12SwordIntent(ActionSlot Slot, Vector2 Target, bool All=false);
public enum V12BladePhase { Ready, Outgoing, Hover, Anchored, Returning }
public sealed class V12Blade
{
    public int Id { get; }
    public V12BladePhase Phase { get; internal set; }
    public Vector2 Pos { get; internal set; }
    public Vector2 Target { get; internal set; }
    public Vector2 Dir { get; internal set; } = Vector2.Right;
    public Vector2 Previous { get; internal set; }
    public long ActionId { get; internal set; }
    public ActionSlot Slot { get; internal set; }
    public bool Automatic { get; internal set; }
    internal readonly HashSet<int> Paid = new();
    internal V12Blade(int id) => Id=id;
    internal void Leg(V12BladePhase phase, Vector2 from, Vector2 target, ActionSlot slot, bool auto, long serial)
    {
        Phase=phase; Previous=Pos=from; Target=target; Slot=slot; Automatic=auto; ActionId=serial;
        if (target.DistanceSquaredTo(from)>.01f) Dir=(target-from).Normalized();
        Paid.Clear();
    }
}

public sealed class V12SwordRack
{
    public const int MaxCapacity=12;
    private readonly List<V12Blade> _blades = new(MaxCapacity);
    public IReadOnlyList<V12Blade> Blades => _blades;
    public int Capacity => _blades.Count;
    public int Ready => Count(V12BladePhase.Ready);
    public int Roaming => Count(V12BladePhase.Outgoing)+Count(V12BladePhase.Hover);
    public int Anchored => Count(V12BladePhase.Anchored);
    public int Returning => Count(V12BladePhase.Returning);
    public bool FireLatched { get; internal set; }
    public float LongRecallProgress { get; internal set; }
    public long LastActionId { get; internal set; }
    public int Catches { get; internal set; }
    private int Count(V12BladePhase phase)
    {
        int result=0;
        foreach (var b in _blades) if (b.Phase==phase) result++;
        return result;
    }
    public V12SwordRack() => SetCapacity(1);
    // In a live run capacity only grows. Recalling or equipping something never erases a deployed blade.
    public void SetCapacity(int capacity)
    {
        capacity=Math.Clamp(capacity,1,MaxCapacity);
        while (_blades.Count<capacity) _blades.Add(new V12Blade(_blades.Count));
    }
    internal void Reset(int capacity,Vector2 hand,bool newRun)
    {
        if(newRun) { _blades.Clear(); LastActionId=0; Catches=0; }
        SetCapacity(capacity); FireLatched=false; LongRecallProgress=0;
        foreach(var b in _blades) b.Leg(V12BladePhase.Ready,hand,hand,ActionSlot.Light,false,0);
    }
    public bool Pin(int swordId,Vector2 point)
    {
        if ((uint)swordId >= (uint)_blades.Count || !point.IsFinite()) return false;
        var b=_blades[swordId];
        if (b.Phase is not (V12BladePhase.Outgoing or V12BladePhase.Hover)) return false;
        b.Pos=point; b.Target=point; b.Phase=V12BladePhase.Anchored; return true;
    }
}
