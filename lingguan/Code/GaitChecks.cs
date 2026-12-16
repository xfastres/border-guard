using Godot;
using V=Godot.Vector3;

public partial class Game
{
    bool roadGait,roadWarden;
    int gaitRouteIndex;
    static readonly V[] WalkProof=[
        new(-14,0,0),new(-4,0,0),new(-4,0,-4.8f),new(-4,0,4.8f),
        new(-14,0,4.8f),new(-14,0,-4.8f)
    ];
    V lastHeroGait;
    Vector2 CameraPlane(V at)=>new(camera.GlobalBasis.X.Dot(at),-camera.GlobalBasis.Y.Dot(at));

    Vector2 PrintPixel(Sprite3D drawing,Vector2 inTile)
    {
        var pixel=inTile-drawing.RegionRect.Size*.5f;
        pixel.Y=-pixel.Y;
        pixel+=drawing.Offset;
        if(drawing.FlipH)pixel.X=-pixel.X;
        return CameraPlane(drawing.ToGlobal(new V(pixel.X,pixel.Y,0)*drawing.PixelSize))*(720f/14);
    }

    // Runtime QA reads the exact atlas landmarks + installed offsets and the
    // same two independently composed General shoes used by the drawing.
    Vector2[] DrawnPrints(Foe f)
    {
        if(f.Blade is { } g)
        {
            var q=RaggedInk.Pose(g.Heading,g.Cell);
            return [
                PrintPixel(f.Body,q.Anchor+new Vector2(q.Feet.X,q.Feet.Y)+g.Offset[0]),
                PrintPixel(f.Body,q.Anchor+new Vector2(q.Feet.Z,q.Feet.W)+g.Offset[1])
            ];
        }
        if(f.Coat is { } w)
        {
            var q=WolfGlyphs.Poses[w.Heading][w.Cell];
            return [
                PrintPixel(f.Body,WolfPivot+new Vector2(q.Front.X,q.Front.Y)+w.Offset[0]),
                PrintPixel(f.Body,WolfPivot+new Vector2(q.Front.Z,q.Front.W)+w.Offset[1]),
                PrintPixel(f.Body,WolfPivot+new Vector2(q.Hind.X,q.Hind.Y)+w.Offset[2]),
                PrintPixel(f.Body,WolfPivot+new Vector2(q.Hind.Z,q.Hind.W)+w.Offset[3])
            ];
        }
        if(f.Boss)
        {
            var m=((Footing)f.Node).LoadSample;
            return [PrintPixel(f.Body,m.DrawA),PrintPixel(f.Body,m.DrawB)];
        }
        return [];
    }

    static bool Grounded(Foe f,int j)=>
        f.Blade is { } g ? g.Weight[j]<.01f :
        f.Coat is { } w ? w.Weight[j]<.01f :
        f.Boss && ((Footing)f.Node).LoadSample.Air[j]<.01f;

    static float AheadOfPartner(Vector2[] p,Vector2 axis)
    {
        if(p.Length==2)return (p[0]-p[1]).Dot(axis);
        return .5f*(p[0]+p[3]-p[1]-p[2]).Dot(axis);
    }

    Vector2[] HeroPrints()
    {
        var stage=loom!;
        return [PrintPixel(body,stage.Left),PrintPixel(body,stage.Right)];
    }

    void CheckSignedGait()
    {
        const float dt=1f/60f;
        int heroRuns=0,foeRuns=0;
        foreach(var axis in new[]{V.Left,V.Right,V.Forward,V.Back})
        {
            ResetSword();
            Disband(foes);
            road=Road.Approach;
            hero.Position=-axis*5.2f;
            int sign=0,passing=0;
            float high=0,low=0;
            for(int n=0;n<97;n++)
            {
                Step(dt,axis,axis,false,false,0);
                if(n<14 || loom!.Action!="run")continue;
                float lead=AheadOfPartner(HeroPrints(),CameraPlane(axis).Normalized());
                if(Math.Abs(lead)<=2)continue;
                high=Math.Max(lead,high);low=Math.Min(lead,low);
                int next=Math.Sign(lead);
                if(sign!=0 && next!=sign)passing++;
                sign=next;
            }
            Demand(passing>=4 && high>4 && low< -4,"hero source curves do not pass through the solved boots");
            Step(dt,axis,axis,false,false,Evade);
            Demand(loom!.Action=="dash","a dash played the walk clip");
            for(int i=0;i<15;i++)Step(dt,V.Zero,axis,false,false,0);
            Step(dt,V.Zero,axis,false,false,Cut);
            Demand(loom!.Action.StartsWith("attack",StringComparison.Ordinal),"an attack played the walk clip");
            heroRuns++;
        }

        foreach(var species in new[]{Enemy.Soldier,Enemy.Wolf})
        foreach(var axis in new[]{V.Left,V.Right,V.Forward,V.Back})
        {
            ResetSword();ClearField();
            Spawn(species);
            var f=foes.Single();
            RemoveSeal(f);f.Arrival=0;
            f.Position=-axis*4.15f;
            hero.Position=axis*5.1f;
            f.Angle=MathF.Atan2(axis.Z,axis.X);
            if(f.Blade is { } g){g.Yaw=f.Angle;g.Beat=0;}
            if(f.Coat is { } w){w.Yaw=f.Angle;w.Beat=0;}
            int sign=0,passing=0,loads=0;
            var priorWorld=DrawnPrints(f);
            for(int n=0;n<100;n++)
            {
                Approach(f,dt);
                if(f.Wind>0)break;
                if(f.Blade is { } guard)PaintGuard(f,guard);
                if(f.Coat is { } wolf)PaintWolf(f,wolf);
                var actual=DrawnPrints(f);
                if(n>=5)
                {
                    float lead=AheadOfPartner(actual,CameraPlane(axis).Normalized());
                    if(Math.Abs(lead)>4)
                    {
                        int next=Math.Sign(lead);
                        if(sign!=0 && next!=sign)passing++;
                        sign=next;
                    }
                    bool hasGround=false;
                    for(int j=0;j<actual.Length;j++)
                    {
                        if(!Grounded(f,j))continue;
                        hasGround=true;
                        if(actual[j].DistanceSquaredTo(priorWorld[j])<.030f)loads++;
                    }
                    Demand(hasGround,"the pack was skating without a grounded sole");
                }
                priorWorld=actual;
            }
            Demand(passing>=4 && loads>=32,"retinue ran without changing visible lead or planting");
            foeRuns++;
        }

        ResetSword();ClearField();Spawn(Enemy.Mage);
        var lamp=foes.Single();RemoveSeal(lamp);lamp.Arrival=0;
        lamp.Position=V.Left*5;
        hero.Position=V.Right*5.12f;
        lamp.Angle=0;
        for(int n=0;n<30;n++)Approach(lamp,dt);
        var lag=lamp.HoverLag.Length();
        var shader=(ShaderMaterial)lamp.Body.MaterialOverride;
        Demand(lag>1f && (float)shader.GetShaderParameter("wisp_air")>16,
            "carrier did not glide above its own shadow");
        // Stop the same actor with its installed rig; no footfall is created.
        lamp.Stun=.9f;
        for(int n=0;n<36;n++)Approach(lamp,dt);
        Demand(lamp.HoverLag.Length()<lag*.15f && DrawnPrints(lamp).Length==0,
            "the floated lamp did not settle on stopping");
        GD.Print($"GAIT PASS hero={heroRuns} footed={foeRuns} hover=1");
        ResetSword();
    }

    // Optional full-road QA take. Only the same input vectors/commands used
    // by a real player change; no scripted spawn, position, invulnerability,
    // camera zoom, enemy timing or hand-selected pose.
    bool GaitDetour(float dt)
    {
        if(road==Road.Watch && roadAge<155)
        {
            var d=roadAge<37?V.Left:roadAge<75?V.Forward:roadAge<113?V.Right:V.Back;
            Step(dt,d,d,false,false,0);return true;
        }
        if(road==Road.Stall && gaitRouteIndex<WalkProof.Length)
        {
            // The real open cobbled lane after the first encounter has room
            // for two unbroken cycles in every cardinal view. Walk there.
            var delta=WalkProof[gaitRouteIndex]-hero.Position;
            if(delta.LengthSquared()<.19f && ++gaitRouteIndex>=WalkProof.Length)return false;
            var direction=(WalkProof[gaitRouteIndex]-hero.Position).Normalized();
            Step(dt,direction,direction,false,false,0);return true;
        }
        if(road==Road.Escort && roadAge<126)
        {
            var d=roadAge<68?V.Left:V.Zero;
            Step(dt,d,V.Right,false,false,0);return true;
        }
        if(road==Road.General && roadAge<160)
        {
            var d=roadAge<68?V.Left:V.Zero;
            Step(dt,d,V.Right,false,false,0);return true;
        }
        return false;
    }

    bool WardenDetour(float dt)
    {
        if(!roadWarden || road!=Road.General || roadAge>=232)return false;
        var warden=foes.FirstOrDefault(f=>f.Boss && f.Hp>0);
        if(warden==null)return false;
        // Retreat down the existing stone lane, then give the opponent room
        // to walk. This enters through the normal gate and never writes
        // an enemy's transform, timer, trigger, speed, facing, or health.
        bool retreat=roadAge<68 || (hero.Position.X>-5 && warden.Wind<=0 &&
            warden.Position.X-hero.Position.X<5.55f);
        Step(dt,retreat?V.Left:V.Zero,V.Right,false,false,0);
        return true;
    }

    void GaitTrace(int tick)
    {
        if(!(roadGait || (roadWarden && road==Road.General)) || phase!=Phase.Battle)return;
        var rect=GetViewport().GetVisibleRect();
        var cameraAt=CameraPlane(camera.GlobalPosition)*(720f/14);
        Vector2 UV(Vector2 printed)=> (printed-cameraAt)/new Vector2(rect.Size.X/rect.Size.Y*720f,720f)+Vector2.One*.5f;
        void Sample(string role,ulong id,string task,string face,V at,V drive,Vector2[] shoes,int ground,float rise=0)
        {
            var pt=(camera.UnprojectPosition(at)-rect.Position)/rect.Size;
            var points=string.Join(":",shoes.Select(q=>
            {
                var uv=UV(q);
                return FormattableString.Invariant($"{uv.X:F5}/{uv.Y:F5}");
            }));
            var worldSoles=string.Join(":",shoes.Select(p=>
                FormattableString.Invariant($"{p.X:F5}/{p.Y:F5}")));
            var lead=shoes.Length>0?AheadOfPartner(shoes,CameraPlane(drive).Normalized()):0;
            GD.Print(FormattableString.Invariant(
                $"GAIT t={tick} stage={road} role={role} id={id} clip={task} face={face} x={pt.X:F5} y={pt.Y:F5} feet={points} world={worldSoles} load={ground} lead={lead:F4} pace={drive.Length():F4} dx={drive.X:F4} dz={drive.Z:F4} air={rise:F3}"));
        }
        var h=hero.Position;
        var velocity=(h-lastHeroGait)*60;
        lastHeroGait=h;
        Sample("Hero",hero.GetInstanceId(),loom!.Action,loom.Face.ToString(),h,velocity,HeroPrints(),
            (loom.Lift.Y<.01f?1:0)|(loom.Lift.X<.01f?2:0));
        foreach(var f in foes)
        {
            if(f.Arrival>0 || f.Hp<=0)continue;
            var soles=DrawnPrints(f);
            int contact=0;
            for(int j=0;j<soles.Length;j++)if(Grounded(f,j))contact|=1<<j;
            string clip=f.Wind>0 || f.ReleaseTime>.12f?"strike":
                f.Stun>0?"hit":f.Moving<.18f?"idle":f.Kind==Enemy.Mage?"hover":"run";
            var axis=f.GaitTravel*60;
            var face=LoomStage.Heading(f.Walking).ToString();
            float rise=f.Kind==Enemy.Mage?(float)((ShaderMaterial)f.Body.MaterialOverride).GetShaderParameter("wisp_air"):0;
            Sample(f.Kind.ToString(),f.Node.GetInstanceId(),clip,face,f.Position,axis,soles,contact,rise);
        }
    }
}
