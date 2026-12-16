using Godot;
using V = Godot.Vector3;

public partial class Game
{
    bool crossing, fullDepth;

    // Invert the two projected edges of the current drawing. A world point
    // anywhere along the same orthographic ray resolves to the same page UV.
    // No viewport, camera-follow offsets, character positions or peak height
    // are baked into this transform. Offset is Y-up; artwork rows run down.
    readonly record struct ProjectionInk(Vector4 Across,Vector4 Down)
    {
        static Vector4 Row(V edge,V origin,float pivot)
            =>new(edge.X,edge.Y,edge.Z,pivot-edge.Dot(origin));
        public static ProjectionInk On(Sprite3D drawing,V ray)
        {
            var axes=drawing.GlobalBasis;
            var size=drawing.RegionRect.Size;
            var x=axes.X*(drawing.PixelSize*size.X);
            var y=-axes.Y*(drawing.PixelSize*size.Y);
            var d=x.Dot(y.Cross(ray));
            if(Math.Abs(d)<.000001f)return default;
            var offset=drawing.Offset;
            return new(Row(y.Cross(ray)/d,drawing.GlobalPosition,.5f-offset.X/size.X),
                       Row(ray.Cross(x)/d,drawing.GlobalPosition,.5f+offset.Y/size.Y));
        }
        public Vector2 Uv(V point)
        {
            var p=new Vector4(point.X,point.Y,point.Z,1);
            return new(Across.Dot(p),Down.Dot(p));
        }
        public bool Overlaps(Sprite3D other)
        {
            if(Across==Vector4.Zero || Down==Vector4.Zero)return false;
            // Only an early-out. The fragment pass uses the live deformed alpha,
            // not either rectangle, for the actual silhouette intersection.
            var basis=other.GlobalBasis;
            var x=basis.X*other.PixelSize;
            var y=basis.Y*other.PixelSize;
            var half=other.RegionRect.Size*.5f;
            var offset=other.Offset;
            var c=Uv(other.GlobalPosition+x*(other.FlipH?-offset.X:offset.X)+y*offset.Y);
            var dx=new Vector4(x.X,x.Y,x.Z,0)*half.X;
            var dy=new Vector4(y.X,y.Y,y.Z,0)*half.Y;
            float rx=Math.Abs(Across.Dot(dx))+Math.Abs(Across.Dot(dy));
            float ry=Math.Abs(Down.Dot(dx))+Math.Abs(Down.Dot(dy));
            return c.X+rx>0 && c.X-rx<1 && c.Y+ry>0 && c.Y-ry<1;
        }
    }

    void CoverEnemy(Foe f,bool inFront)
    {
        if(f.Body.MaterialOverride is not ShaderMaterial paint)return;
        var ink=ProjectionInk.On(body,camera.GlobalBasis.Z);
        if(fullDepth || !inFront || (!FrostRoad && f.Arrival>0) || !body.Visible || !ink.Overlaps(f.Body))
        {
            paint.SetShaderParameter("hero_relief",0f);
            return;
        }
        var actor=(Footing)hero;
        paint.SetShaderParameter("hero_page",body.Texture);
        paint.SetShaderParameter("hero_tile",actor.InkTile);
        paint.SetShaderParameter("hero_u",ink.Across);
        paint.SetShaderParameter("hero_v",ink.Down);
        paint.SetShaderParameter("hero_soles",actor.InkSoles);
        paint.SetShaderParameter("hero_motion",actor.InkMotion);
        // The live knot tracks a turn or a crouch; the canvas still supplies
        // the actual visible hairs and sleeves, not a marker at the root.
        if(FrostRoad && loom is { } stage && stage.Action.Length>0)
            paint.SetShaderParameter("hero_knot",stage.Nape/body.RegionRect.Size);
        // Ease in the local colour cue. Never change the foreground alpha.
        float relief=Mathf.SmoothStep(0f,.135f,f.Position.Z-hero.Position.Z);
        paint.SetShaderParameter("hero_relief",relief);
    }

    void CrossingTape(out V move,out V aim,out bool held,out int commands)
    {
        move=V.Zero;aim=V.Back;held=false;commands=0;
        var foe=foes.FirstOrDefault(q=>q.Boss);
        if(foe==null)return;
        aim=hero.Position.DirectionTo(foe.Position);
        var offset=clockTick switch {
            <107=>V.Back*1.55f, <221=>V.Forward*1.66f,
            <286=>V.Right*5.45f+V.Forward*1.66f, <435=>V.Forward*1.76f,
            <568=>V.Back*1.66f, <668=>V.Left*5.45f+V.Back*1.66f,
            <790=>V.Forward*1.6f, _=>V.Back*1.55f };
        var delta=foe.Position+offset-hero.Position;
        if(delta.LengthSquared()>.041f)move=delta.Normalized();
        if(clockTick is 107 or 435 or 790){commands=Evade;move=clockTick==107?V.Forward:V.Back;}
        if(clockTick is 68 or 148 or 175 or 378 or 476 or 705 or 834)commands=Cut;
    }

    void TraceDepth()
    {
        if(clockTick%3!=0 && !sword.Contact)return;
        var foe=foes.FirstOrDefault(q=>q.Boss);
        if(foe==null || foe.Arrival>0)return;
        var ink=ProjectionInk.On(body,camera.GlobalBasis.Z);
        string order=foe.Body.RenderPriority>body.RenderPriority?"behind":"front";
        GD.Print($"DEPTH t={clockTick} view={order} intersect={ink.Overlaps(foe.Body)} hero={hero.Position} boss={foe.Position} cam={cameraFocus} frame={sword.Frame} hp={hp}");
    }
}
