using Godot;

// Project each sole onto the paving through the active camera. A lean, hit or flip
// changes screen-space foot positions without moving the combat collision root.
public partial class Footing : Node3D
{
    [Export] public Sprite3D Figure { get; set; } = null!;
    [Export] public Sprite3D Mirror { get; set; } = null!;
    [Export] public MeshInstance3D Contact { get; set; } = null!;
    Texture2D? atlas;
    ShaderMaterial wash = null!;
    MeshInstance3D? left, right;
    // Sole positions sampled from actual art. frame11/12 reach their lowest
    // alpha at the tip of the sword, NOT a shoe; don't place a foot there.
    static readonly (Vector2 a,Vector2 b)[] Soles=[
        (new(186,412),new(316,451)), (new(204,407),new(344,451)),
        (new(199,414),new(324,450)), (new(163,451),new(338,388)),
        (new(205,387),new(338,451)), (new(186,451),new(332,390)),
        (new(175,450),new(307,388)), (new(187,451),new(340,419)),
        (new(193,390),new(330,451)), (new(161,449),new(312,392)),
        (new(174,412),new(336,357)), (new(220,421),new(319,404)),
        (new(202,451),new(336,392)), (new(194,451),new(311,398)),
        (new(197,411),new(313,450)), (new(194,411),new(319,451))
    ];
    int poseIndex;
    Vector2 rearStep,frontStep,shoeLift;
    internal Vector4 InkSoles {get;private set;}
    internal Vector4 InkMotion {get;private set;}
    bool retinue;
    internal Vector4 InkTile {get;private set;}
    Vector2 heelA,heelB;
    internal Vector2 PaperMargin;
    public void UseEnemy(int kind)
    {
        retinue=true;
        var r=Figure.RegionRect;
        // Local pixel positions in the four existing Demons.png regions.
        // Mage hovers; no painted boot exists under the lantern.
        (heelA,heelB)=kind switch
        {
            0=>(new Vector2(163,484),new Vector2(508,463)),
            1=>(new Vector2(119,431),new Vector2(576,417)),
            3=>(new Vector2(68,554),new Vector2(513,574)),
            _=>(Vector2.Zero,Vector2.Zero)
        };
        wash.Shader=GD.Load<Shader>("res://art/Sword16/Retinue.gdshader");
        wash.SetShaderParameter("sheet",new Vector4(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y));
        wash.SetShaderParameter("heels",new Vector4(heelA.X,heelA.Y,heelB.X,heelB.Y));
        wash.SetShaderParameter("unit_kind",(float)kind);
    }
    public void ShiftEnemy(Vector2 step,Vector2 lift,bool wolf)
    {
        if(!retinue || heelA==Vector2.Zero)return;
        shoeLift=lift;
        float drop=wolf?2:6;
        rearStep=new Vector2(step.X,Math.Min(drop,step.Y)-11*lift.X);
        frontStep=new Vector2(-step.X,Math.Min(drop,-step.Y)-10*lift.Y);
        wash.SetShaderParameter("offsets",new Vector4(rearStep.X,rearStep.Y,frontStep.X,frontStep.Y));
    }
    bool walkingInk, driftingSpirit;
    internal void HoverShadow(float load)
    {
        driftingSpirit=true;
        // The base is still on the floor; the floating page has a softer,
        // broader shadow and does not copy a false pair of boot reflections.
        float size=1+.12f*load;
        Contact.Scale=new Vector3(.62f*size,1,.54f*size);
    }
    internal void GuardInk(RaggedInk.Track mark,Vector2[] delta,float yaw,Vector2 groundLift)
    {
        if(!walkingInk)
        {
            walkingInk=true;
            wash.SetShaderParameter("paw_paint",2f);
            Contact.Scale=new Vector3(.51f,1,.47f);
        }
        Contact.Rotation=new Vector3(0,-yaw,0);
        var a=mark.Tile;
        heelA=mark.Anchor+new Vector2(mark.Feet.X,mark.Feet.Y);
        heelB=mark.Anchor+new Vector2(mark.Feet.Z,mark.Feet.W);
        rearStep=delta[0];frontStep=delta[1];shoeLift=groundLift;
        wash.SetShaderParameter("sheet",new Vector4(a.Position.X,a.Position.Y,a.Size.X,a.Size.Y));
        wash.SetShaderParameter("heels",new Vector4(heelA.X,heelA.Y,heelB.X,heelB.Y));
        wash.SetShaderParameter("offsets",new Vector4(rearStep.X,rearStep.Y,frontStep.X,frontStep.Y));
        wash.SetShaderParameter("bruise_center",(mark.Heart+mark.Anchor)/a.Size);
    }
    MeshInstance3D[]? fourFeet;
    readonly Vector2[] paws=new Vector2[4];
    Vector4 pawLift;
    internal void PawInk(int x,int y,Vector4 a,Vector4 b,Vector4 lifted,Vector2[] delta,float yaw)
    {
        if(fourFeet==null)
        {
            if(left==null || right==null)throw new InvalidOperationException("Missing contact nodes");
            MeshInstance3D Extra(MeshInstance3D src)
            {
                var p=new MeshInstance3D{Mesh=src.Mesh,CastShadow=src.CastShadow};
                AddChild(p);return p;
            }
            fourFeet=[left,right,Extra(left),Extra(right)];
            wash.SetShaderParameter("paw_paint",1f);
            Contact.Scale=new Vector3(.62f,1,.58f);
        }
        Contact.Rotation=new Vector3(0,-yaw,0);
        var pivot=new Vector4(72,80,72,80);
        a+=pivot;b+=pivot;
        paws[0]=new Vector2(a.X,a.Y)+delta[0];paws[1]=new Vector2(a.Z,a.W)+delta[1];
        paws[2]=new Vector2(b.X,b.Y)+delta[2];paws[3]=new Vector2(b.Z,b.W)+delta[3];
        pawLift=lifted;
        Vector4 Pair(int i)=>new(delta[i].X,delta[i].Y,delta[i+1].X,delta[i+1].Y);
        wash.SetShaderParameter("sheet",new Vector4(x,y,144,144));
        wash.SetShaderParameter("heels",a);
        wash.SetShaderParameter("trailing",b);
        wash.SetShaderParameter("offsets",Pair(0));
        wash.SetShaderParameter("hind_offsets",Pair(2));
    }
    public void UseSword()
    {
        wash.Shader=GD.Load<Shader>("res://art/Sword16/Silk.gdshader");
        Contact.Scale=new Vector3(.79f,1,.75f);
    }
    internal void WindStep(Vector4 tile,Vector2 r,Vector2 l,Vector2 air,float mark,float side)
    {
        poseIndex=0;
        InkTile=tile;
        heelA=r;heelB=l;shoeLift=air;
        InkMotion=InkSoles=Vector4.Zero;
        wash.SetShaderParameter("ink_tile",tile);
        wash.SetShaderParameter("impact",mark);
        wash.SetShaderParameter("impact_side",side);
    }
    public void SwordStep(int pose,Vector2 offset,Vector2 lift,float motion,float phase,float turn,
        float follow,float hit,float side)
    {
        if(InkTile.Z>0)
        {
            InkTile=Vector4.Zero;
            wash.SetShaderParameter("ink_tile",InkTile);
        }
        poseIndex=pose;
        rearStep=frontStep=shoeLift=Vector2.Zero;
        if(pose==1)
        {
            shoeLift=lift;
            rearStep=new Vector2(offset.X,Math.Clamp(offset.Y-7*lift.X,-12.3f,12.3f));
            frontStep=new Vector2(-offset.X,Math.Clamp(-offset.Y-8*lift.Y,-12.3f,12.3f));
        }
        InkSoles=new Vector4(rearStep.X,rearStep.Y,frontStep.X,frontStep.Y)/512f;
        InkMotion=new Vector4(motion,phase,turn,follow);
        wash.SetShaderParameter("shoe",rearStep/512);
        wash.SetShaderParameter("front_shoe",frontStep/512);
        wash.SetShaderParameter("follow",follow);
        wash.SetShaderParameter("impact",hit);
        wash.SetShaderParameter("impact_side",side);
        wash.SetShaderParameter("motion",motion);
        wash.SetShaderParameter("phase",phase);
        wash.SetShaderParameter("turn",turn);
    }

    public override void _Ready()
    {
        left = GetNodeOrNull<MeshInstance3D>("Heel0");
        right = GetNodeOrNull<MeshInstance3D>("Heel1");
        wash = (ShaderMaterial)Figure.MaterialOverride;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (atlas != Figure.Texture)
        {
            atlas = Figure.Texture;
            Mirror.Texture = atlas;
            wash.SetShaderParameter("atlas", atlas);
            ((ShaderMaterial)Mirror.MaterialOverride).SetShaderParameter("atlas", atlas);
        }
        var tint = Figure.Modulate;
        tint.A *= 1 - Figure.Transparency;
        wash.SetShaderParameter("tint", tint);
        wash.RenderPriority = Figure.RenderPriority;
        Mirror.RegionRect = Figure.RegionRect;
        Mirror.PixelSize = Figure.PixelSize;
        Mirror.Offset = Figure.Offset;
        Mirror.FlipH = Figure.FlipH;
        Mirror.Scale = Figure.Scale;
        Mirror.Position = new Vector3(Figure.Position.X, 0, Figure.Position.Z);
        Contact.Position = Mirror.Position + new Vector3(.035f, .022f, .045f);
        Contact.Transparency = Figure.Transparency;
        Mirror.Visible = !walkingInk && !driftingSpirit && fourFeet==null && !march.IndependentLeg && Figure.Transparency < .55f;
        if(fourFeet!=null)
        {
            var eye=GetViewport().GetCamera3D();
            if(eye==null)return;
            for(int i=0;i<fourFeet.Length;i++)Place(fourFeet[i],paws[i],eye,pawLift[i]);
            return;
        }
        if (left == null || right == null)
        {
            wash.SetShaderParameter("gust", Figure.RegionRect.Position.X == 512 && Figure.RegionRect.Position.Y > 0 ? 1f : 0f);
            return;
        }
        var region = Figure.RegionRect;
        // Offsets along the atlas, relative to the start of the active pose.
        var (a, b) = (int)region.Position.X switch
        {
            5 => (new Vector2(185,563), new Vector2(417,553)),
            606 => (new Vector2(127,524), new Vector2(127,524)),
            488 => (new Vector2(90,519), new Vector2(504,471)),
            690 => (new Vector2(163,486), new Vector2(494,465)),
            620 => (default(Vector2), default(Vector2)),
            0 when region.Position.Y < 100 => (new Vector2(84,559), new Vector2(514,576)),
            0 when region.Position.Y > 700 => (new Vector2(120,432), new Vector2(555,421)),
            _ => (new Vector2(86,582), new Vector2(435,571))
        };
        if(poseIndex>0)
        {
            (a,b)=Soles[poseIndex-1];a+=rearStep;b+=frontStep;
        }
        if(InkTile.Z>0)(a,b)=(heelA,heelB);
        if(retinue)
        {
            a=heelA+rearStep;
            b=heelB+frontStep;
        }
        var camera = GetViewport().GetCamera3D();
        if (camera == null) return;
        Place(left,a,camera,shoeLift.X);
        Place(right,b==a?Vector2.Zero:b,camera,shoeLift.Y);
    }

    void Place(MeshInstance3D mesh, Vector2 uv, Camera3D camera,float lift)
    {
        mesh.Visible = uv != Vector2.Zero;
        if (!mesh.Visible) return;
        var local = uv + PaperMargin - Figure.RegionRect.Size * .5f;
        local.Y *= -1;
        local += Figure.Offset;
        if (Figure.FlipH) local.X = -local.X;
        Vector3 foot = Figure.ToGlobal(new Vector3(local.X, local.Y, 0) * Figure.PixelSize);
        var uvScreen=camera.UnprojectPosition(foot);
        var origin=camera.ProjectRayOrigin(uvScreen);
        var ray=camera.ProjectRayNormal(uvScreen);
        mesh.GlobalPosition = origin + ray * ((.03f - origin.Y) / ray.Y);
        mesh.Scale = Vector3.One * (fourFeet!=null ? .316f:walkingInk ? .338f:InkTile.Z>0 ? .73414f:Figure.PixelSize * (poseIndex>0?142:203));
        mesh.Transparency = 1-(1-Figure.Transparency)*(1-.84f*lift);
    }
}
