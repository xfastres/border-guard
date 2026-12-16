using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // A GUI press reaches _Input but never _UnhandledInput. Field holds
    // start only on the latter; the release can arrive before physics.
    bool primaryField;
    int fieldButton;
    V fieldAim;
    V? lightKey,heavyKey,lightPoint,heavyPoint;
    V? dashGesture,dashHeavyGesture;
    V? evadeBearing;

    static V WalkAxis()=>new V(Axis(Key.D,Key.A),0,Axis(Key.S,Key.W)).Normalized();

    // Preserve the first Space / button chord, even if movement changes
    // before physics. If neutral, read travel or the field cursor on that tick.
    // No bearing survives a rejected dash.
    void QueueBattleCommand(int command)
    {
        if(FrostRoad && command==Evade && (queued&Evade)==0)
        {
            var chord=WalkAxis();
            if(chord.LengthSquared()>.01f)evadeBearing=chord;
        }
        queued|=command;
    }

    // Pin the movement chord at the edge, not the axis polled one tick
    // later. Holding J does not manufacture edges: it re-aims each cut.
    void CaptureBlade(int command,V axis)
    {
        queued|=command;
        if(axis.LengthSquared()<.01f)return;
        if(command==Cut)lightKey??=axis;
        if(command==Crush)heavyKey??=axis;
    }

    void SetFieldPress(MouseButton button,Vector2 point)
    {
        if(button!=MouseButton.Left && button!=MouseButton.Right)return;
        if(button==MouseButton.Left)
        {
            primaryField=true;
            if(!FrostRoad && fieldButton!=0)return;
        }
        int bit=button==MouseButton.Left?Cut:Crush;
        var dir=hero.Position.DirectionTo(Aim(point));
        if(dir.LengthSquared()<.01f)dir=look;
        if(FrostRoad)
        {
            fieldButton|=bit;
            if(bit==Cut)lightPoint??=dir;
            else heavyPoint??=dir;
        }
        else { fieldButton=bit;fieldAim=dir; }
    }

    void ClearBladeEdges()
    {
        fieldButton=0;
        lightKey=heavyKey=lightPoint=heavyPoint=null;
    }

    void ForgetBattleInput()
    {
        primaryField=false;
        queued=buffered=0;
        evadeBearing=null;
        ClearBladeEdges();
        dashGesture=dashHeavyGesture=null;
        sword.DropBuffer();
    }

    readonly record struct BattleAim(V Aim,bool Held,bool Assist,int Commands,V? Gesture,V? HeavyGesture);

    BattleAim ReadViewportBattleAim(bool key,bool left,bool overUi,Vector2 mouse,int commands,V travelAxis)
    {
        // A chord captured at Space is first. Otherwise a live walk wins.
        // Neutral Space uses the ground ray, not the cursor-to-enemy snap
        // or aim assist on J/K. An unusable pointer keeps the body bearing.
        if(FrostRoad && (commands&Evade)!=0 && !evadeBearing.HasValue && travelAxis==V.Zero)
        {
            bool field=!overUi && GetViewport().GetVisibleRect().HasPoint(mouse);
            var retreat=field?Ground(mouse)-hero.Position:V.Zero;
            // Ignore cursor jitter within 5 cm of our feet.
            evadeBearing=retreat.LengthSquared()>.0025f?retreat.Normalized():look;
        }
        var cursor=hero.Position.DirectionTo(Aim(mouse));
        return ReadBattleAim(key,left,overUi,cursor,commands,travelAxis);
    }

    BattleAim ReadBattleAim(bool key,bool left,bool overUi,V cursor,int commands,V travelAxis=default)
    {
        if(!left)primaryField=false;
        bool dragging=primaryField && !overUi;
        bool pointing=fieldButton!=0 || dragging;
        bool free=FrostRoad?!dragging:!pointing;
        V direction=!FrostRoad && fieldButton!=0?fieldAim:cursor;
        commands|=fieldButton;
        bool keyStroke=key || (commands&(Cut|Crush))!=0;
        bool directed=free && keyStroke && travelAxis.LengthSquared()>.01f;
        if(directed)direction=travelAxis.Normalized();
        else if(free && keyStroke &&
                Nearest(hero.Position) is { } near && hero.Position.DistanceTo(near.Position)<4.4f)
            direction=hero.Position.DirectionTo(near.Position);
        if(direction.LengthSquared()<.01f)direction=look;

        // An explicit pointer wins over a keyboard chord of the *same*
        // kind. Keep the other intent intact until cooldown resolution.
        V? gesture=(commands&Cut)!=0?lightPoint??(dragging?direction:lightKey)??direction:null;
        V? heavy=(commands&Crush)!=0?heavyPoint??(dragging?direction:heavyKey)??direction:null;
        gesture??=heavy;
        if(FrostRoad)
        {
            bool continuous=key || dragging;
            directed|=lightKey.HasValue || (!continuous && heavyKey.HasValue);
            // K can be cooling down. A live J/drag needs its own
            // current aim; accepted heavy strokes use HeavyGesture.
            if(!continuous || (commands&Cut)!=0)direction=gesture??direction;
        }
        ClearBladeEdges();
        return new BattleAim(direction,key || dragging,auto && !pointing && !directed,commands,gesture,heavy);
    }
}
