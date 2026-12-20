using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal sealed partial class V13Huifeng
{
    private readonly record struct Charge(ActionSlot Source, int Blades);
    private readonly List<Charge> _stock = new(6);
    private const int MaxStock=6;
    private int _burstRemaining;
    private float _nextPacket;
    private readonly List<Vector2> _tail=new(16);
    private readonly HashSet<int> _tailPaid=new();
    private bool _tracing;
    private float _tailLife;
    private const float TailRadius=16f;

    internal int Stored => _stock.Count;

    private bool Advanced(ActionSlot slot, Vector2 aim)
    {
        if (slot==ActionSlot.Dash)
        {
            // Shared dodge has already started, not teleported. Sample the
            // real body in Tick; the trace can't pass through a wall it hit.
            ClearTail();
            _tail.Add(A.Hero.Pos);
            _tracing=true;
            return true;
        }
        if (!A.Ready(slot)) return false;
        if (slot==ActionSlot.Flying)
        {
            // A fan from the hand, usable even with no returning light attack
            // equipped/in flight; E has no ability to "reload" Light.
            for(int i=-2;i<=2;i++)
                Send(slot,aim.Rotated(i*.305f),i*3f,236f, A.Mature ? 7 : 2,24f);
            A.Lock(slot,2.6f);
            A.Pose(aim,.18f);
            return true;
        }
        if (slot!=ActionSlot.Ultimate || _stock.Count<2 || _burstRemaining!=0 || !A.Spend(55f)) return false;
        // These are captured, previously paid bundles on the body, not free
        // missiles spawned by Q. Allow a fresh aim for each following launch.
        _burstRemaining=_stock.Count;
        A.Lock(slot,2.4f);
        EmitPacket(aim);
        A.Pose(aim,.12f);
        return true;
    }

    private void EmitPacket(Vector2 aim)
    {
        var charge=_stock[0];
        _stock.RemoveAt(0);
        _burstRemaining--;
        Send(ActionSlot.Ultimate,aim,0f,490f,charge.Blades,84f);
        _nextPacket=.14f;
    }

    private void AdvanceAdvanced(float dt)
    {
        if (_burstRemaining>0 && (_nextPacket-=dt)<=.0001f)
        {
            Vector2 aim=A.Aim;
            EmitPacket(aim.LengthSquared()>.001f ? aim.Normalized() : Vector2.Right);
        }
        if (_tail.Count==0) return;
        if (_tracing)
        {
            var now=A.Hero.Pos;
            if (now.DistanceSquaredTo(_tail[^1])>.01f) _tail.Add(now);
            if (A.Hero.DashTimer<=0f) { _tracing=false; _tailLife=.42f; }
        }
        else if ((_tailLife-=dt)<=0f) { ClearTail(); return; }
        for (int j=1;j<_tail.Count;j++)
        {
            var a=_tail[j-1]; var z=_tail[j];
            foreach (var e in A.World.Enemies)
                if (!e.Dead && e.Hp>0 && !_tailPaid.Contains(e.Id) && Touches(a,z,e.Pos,e.Radius+TailRadius)
                    && A.Hit(e,36f,a.DirectionTo(z),ActionSlot.Dash)) _tailPaid.Add(e.Id);
        }
    }

    private void ClearTail() { _tail.Clear(); _tailPaid.Clear(); _tracing=false; _tailLife=0f; }

    internal override void Draw(CanvasItem canvas,bool mono)
    {
        var bright= mono ? Colors.White : new Color(.82f,1f,.96f);
        var jade= mono ? new Color(.76f,.76f,.76f) : new Color(.32f,.89f,.79f);
        for(int j=1;j<_tail.Count;j++)
        {
            var a=_tail[j-1]; var z=_tail[j];
            canvas.DrawLine(a,z,new Color(jade,.33f),TailRadius*2,true);
            canvas.DrawCircle(z,TailRadius,new Color(jade,.33f));
            if (j==1) canvas.DrawCircle(a,TailRadius,new Color(jade,.33f));
        }
        // At-rest reserve stays on the hero. Never put a collectable/aimable
        // marker on the far end of the flight. These ticks indicate real stock.
        if (!A.ModeB && _stock.Count>0)
        {
            Vector2 side=A.Hero.AimDir.Orthogonal();
            Vector2 rear=A.Hero.Pos-A.Hero.AimDir*18f;
            for(int i=0;i<_stock.Count;i++)
            {
                Vector2 p=rear+side*((i-(_stock.Count-1)*.5f)*6f);
                canvas.DrawLine(p-A.Hero.AimDir*6,p+A.Hero.AimDir*6,bright,2f,true);
            }
        }
        foreach(var b in _live)
        {
            var axis=b.Dir; var side=axis.Orthogonal();
            var a=b.P-axis*b.HalfAxis; var z=b.P+axis*b.HalfAxis;
            // Identical collidable silhouette in both modes. Rounded ends, not
            // a glow outside the real edge or full-screen decorative beam.
            var rim= new Color(b.Back?bright:jade, mono ? .72f : .38f);
            canvas.DrawLine(a,z,rim,b.Radius*2,true);
            canvas.DrawCircle(a,b.Radius,rim);
            canvas.DrawCircle(z,b.Radius,rim);
            if (mono)
            {
                canvas.DrawLine(z-side*b.Radius*.56f,z+axis*(b.Radius*.72f),Colors.Black,2f,true);
                canvas.DrawLine(z+side*b.Radius*.56f,z+axis*(b.Radius*.72f),Colors.Black,2f,true);
                continue;
            }
            // Decorative swords never create extra hits, and all their strokes
            // fit inside the real capsule. Expanded light = four lanes × nine.
            for(int k=0;k<b.Blades;k++)
            {
                int cols=b.Blades>=5 ? 3 : b.Blades;
                int rows=(b.Blades+cols-1)/cols;
                float y=((k%cols)-(cols-1)*.5f)*(b.Radius*1.25f/Mathf.Max(1,cols-1));
                float x=((k/cols)-(rows-1)*.5f)*(b.HalfAxis*1.65f/Mathf.Max(1,rows-1));
                var mid=b.P+side*y+axis*x;
                var hilt=mid-axis*(rows>1?3.7f:6f);
                canvas.DrawLine(hilt,mid+axis*(rows>1?4.8f:8f),bright,1.7f,true);
                canvas.DrawLine(hilt-side*1.8f,hilt+side*1.8f,jade,1.4f,true);
            }
        }
    }
}
