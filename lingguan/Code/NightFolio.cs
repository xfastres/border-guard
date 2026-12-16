using Godot;

// A portrait is built from UV-cut original parts, each with its own pivot.
// The camera still sees one silhouette for Y sorting and hero relief. Native
// AnimationPlayer curves change the joints, not UVs of a flattened painting.
internal sealed class NightFolio
{
    public readonly SubViewport Page;
    public readonly Node2D Sheet=new() {Name="Sheet"};
    public readonly AnimationPlayer Player=new(){Name="Loom"};
    public readonly Dictionary<string,Node2D> Joints=new();
    readonly Dictionary<string,Vector2> places=new();
    readonly AnimationLibrary library=new();
    readonly Vector2 margin;
    readonly Color neutral=Colors.White;

    public NightFolio(Node3D actor,Vector2I source,Vector2I pad)
    {
        margin=(Vector2)pad;
        Page=new SubViewport {
            Name="MovingPaint",Size=source+pad*2,Disable3D=true,World2D=new World2D(),
            RenderTargetUpdateMode=SubViewport.UpdateMode.WhenVisible,TransparentBg=true
        };
        actor.AddChild(Page);
        Page.AddChild(Sheet);
        Sheet.Position=margin;
        Sheet.AddChild(Player);
        Player.RootNode=new NodePath("..");
        Player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        Player.AddAnimationLibrary("",library);
    }

    public Node2D Joint(string key,Vector2 rest,string? childOf=null)
    {
        var bone=new Node2D {Name=key};
        (childOf==null?Sheet:Joints[childOf]).AddChild(bone);
        bone.Position=rest-(childOf==null?Vector2.Zero:places[childOf]);
        places.Add(key,rest);Joints.Add(key,bone);
        return bone;
    }

    public void Piece(string key,Texture2D art,int order,string name,
        Vector2 uvOffset,params Vector2[] polygon)
    {
        if(Geometry2D.TriangulatePolygon(polygon).Length<3)
            throw new InvalidOperationException("Self-intersecting original piece: "+name);
        var texelExtent=art.GetSize();
        var uv=polygon.Select(p=>p+uvOffset).ToArray();
        if(uv.Any(p=>p.X<0 || p.Y<0 || p.X>texelExtent.X || p.Y>texelExtent.Y))
            throw new InvalidOperationException("Original piece exceeds source: "+name);
        var cut=new Polygon2D {
            Name=name,Texture=art,Polygon=polygon.Select(q=>q-places[key]).ToArray(),
            UV=uv,ZIndex=order,Antialiased=true,Color=neutral
        };
        Joints[key].AddChild(cut);
    }

    public Vector2 Rest(string joint)=>places[joint];
    public string Path(string joint)=>Sheet.GetPathTo(Joints[joint]).ToString();

    public Animation Add(string action,float length)
    {
        var clip=new Animation {ResourceName=action,Length=length};
        // Every joint is reset explicitly; choosing another clip cannot
        // retain a pose from the last spell, recovery, guard break or defeat.
        foreach(var (joint,bone) in Joints)
        {
            PoseLattice.Points(clip,Path(joint),[0],bone.Position);
            PoseLattice.Turns(clip,Path(joint),[0],0);
        }
        library.AddAnimation(action,clip);
        return clip;
    }

    public void Sample(string clip,double age)
    {
        if(Player.AssignedAnimation.ToString()!=clip || !Player.IsPlaying())Player.Play(clip);
        Player.Seek(age,true,true);
    }

    public void ApplyTo(Sprite3D target)
    {
        target.Texture=Page.GetTexture();
        target.RegionRect=new Rect2(Vector2.Zero,Page.Size);
        if(target.MaterialOverride is ShaderMaterial material)
        {
            material.SetShaderParameter("folio_border",margin);
            material.SetShaderParameter("atlas",target.Texture);
        }
    }

    public void Pin(string key,Vector2 origin)
    {
        Joints[key].GlobalPosition=margin+origin;
    }

    // Fit a rigid illustrated leg section between two points. Preserve the
    // cross-section and texture thickness while the silhouette is foreshortened.
    public void Link(string key,Vector2 at,Vector2 toe,Vector2 restToe)
    {
        var node=Joints[key];
        var rest=restToe-places[key];
        var next=toe-at;
        if(rest.LengthSquared()<.01f || next.LengthSquared()<.01f)return;
        var m=rest.Normalized();
        var n=next.Normalized();
        var r=new Vector2(-n.Y,n.X);
        float stretch=Math.Clamp(next.Length()/rest.Length(),.48f,1.46f);
        var x=stretch*n*m.X-r*m.Y;
        var y=stretch*n*m.Y+r*m.X;
        node.Transform=new Transform2D(x,y,at);
    }
}
