using Godot;
using V=Godot.Vector3;

public partial class Game
{
    void SetDressing()
    {
        var rubble=GD.Load<Texture2D>("res://art/rubble.png");
        var lamp=GD.Load<Texture2D>("res://art/lantern.png");
        void Prop(Texture2D art,V point,float width)
        {
            float pixel=width/art.GetWidth();
            AddChild(new Sprite3D {
                Texture=art,PixelSize=pixel,Offset=new Vector2(0,art.GetHeight()*.43f),
                Rotation=camera.Rotation,Position=point,Modulate=new Color(.72f,.81f,.89f),
                RenderPriority=-4
            });
        }
        foreach(int side in new[]{-1,1})
        {
            for(int i=-2;i<=2;i++)
            {
                Prop(rubble,new V(i*6.8f+side*.57f,0,side*10.3f),3.9f+i*.16f);
                if(i!=0)Prop(lamp,new V(i*6.8f,0,side*9.9f),1.44f);
            }
            for(int i=-1;i<=1;i++)Prop(lamp,new V(side*16.3f,0,6.3f*i),1.28f);
        }
    }

    readonly record struct Steel(int Frame,int Rank,bool Heavy,V Point,int Count,bool Armour)
    {
        public bool Final=>Rank==(Frame==0?4:3);
        public bool Ground=>Count>0 && Final;
    }
    int LastStroke=>FrostRoad?4:3;
    Steel stroke;
    static V ContactPatch(Foe f,V axis)=>f.Position-axis*Pad(f)*.60f;
    // Return -1 for a miss, 0 for a direct hit, or the position along
    // the side of the visible cut where the opponent's shoulder was caught.
    // The old omnidirectional test is retained only for the regression room.
    static float MatchCut(float distance,float front,float lateral,float radius,
        float cosine,float shoulder,bool directed)
    {
        if(distance>radius+shoulder)return -1.0f;
        if(front>=distance*cosine)return 0.0f;
        if(distance>1.03f)return -1.0f;
        if(!directed)return 0.0f;
        float sine=MathF.Sqrt(1.0f-cosine*cosine);
        float side=MathF.Abs(lateral);
        float along=front*cosine+side*sine;
        // Shoulder contact is bounded by both the target footprint and
        // a real length along the sword. No invisible sweep under the hilt.
        float t=Math.Clamp((1.03f-distance)/.27f,0.0f,1.0f);
        float u=Math.Clamp((along-.19f)/.19f,0.0f,1.0f);
        float reach=shoulder*(t*t*(3.0f-2.0f*t))*(u*u*(3.0f-2.0f*u));
        if(along<=.19f || side*cosine-front*sine>reach)return -1.0f;
        return along;
    }

    void ContactSword(Impact attack)
    {
        bool heavy=attack==Heavy;
        int n=sword.Rank;
        bool final=n==LastStroke;
        float radius=heavy?3.34f:final?2.95f:n==3?2.45f:2.61f;
        float cosine=n switch {1=>.03f,2=>-.026f,_=>.42f};
        float damage=heavy?114:final?94:n==3?45:n==2?52:Light.Damage;
        V p=hero.Position, point=p;
        var across=new V(-facing.Z,0,facing.X);
        float nearest=float.PositiveInfinity;
        int count=0;
        bool armour=false;
        Foe? echo=null;
        if(SnowSlice)NightStartCut();
        foreach(var f in foes)
        {
            if(f.Hp<=0 || f.Arrival>0)continue;
            if(SnowSlice && (f.Post.HasValue || f.Position.DistanceSquaredTo(Limits(f.Position))>.000001f))continue;
            V d=f.Position-p;
            float distance=d.Length();
            float lateral=d.Dot(across);
            float forward=d.Dot(facing);
            float meet=MatchCut(distance,forward,lateral,radius,cosine,Pad(f)*.63f,FrostRoad);
            if(FrostRoad && swordTape && distance<1.25f)
            {
                string outcome=meet<0?"clear":meet==0?"core":"shoulder";
                GD.Print($"NEAR t={clockTick} rank={n} point={p} foe={f.Position} k={f.Ordinal} front={forward:F3} side={lateral:F3} contact={outcome}");
            }
            if(meet<0)continue;
            var axis=d.LengthSquared()<.0001f?facing:d/distance;
            var at=ContactPatch(f,axis);
            if(FrostRoad)
            {
                // Hold the flash on the cut side of a grazing hit. When a
                // locked boss straddles our feet, do not put it behind us.
                at=meet>0 ? p+(facing*cosine+across*(MathF.Sqrt(1-cosine*cosine)*MathF.Sign(lateral)))*meet
                    : f.Position-axis*MathF.Min(Pad(f)*.60f,distance*.54f);
            }
            count++;
            if(d.LengthSquared()<nearest)
            {
                nearest=d.LengthSquared();
                point=at;
                armour=f.Boss;echo=f;
            }
            float paid=FrostRoad && CampaignActive ? BuildBladeDamage(f,damage,heavy) : damage;
            float before=f.Hp;
            Hurt(f,paid,axis,attack,FrostRoad?at:null);
            if(SnowSlice)NightSawSwordHit(f,before);
        }
        if(FrostRoad && echo!=null && (heavy || final))EchoMark(echo);
        if(FrostRoad && CampaignActive && echo!=null)BuildSwordContact(echo,heavy,final);
        stroke=new Steel(sword.Frame,n,heavy,point,count,armour);
        if(count>0)
        {
            impactTicks=SnowSlice?SnowHold(final):final?3:2;
            if(FrostRoad)ContactImpulse();
            else if(!simple)shake=heavy ? .075f:final ? .060f:n==2 ? .040f:n==3 ? .031f:.025f;
            PlayContact();
        }
        if(swordTape)GD.Print($"STEEL t={clockTick} rank={n} pose={stroke.Frame} count={count} heavy={heavy} foot={point} ground={stroke.Ground} {(FrostRoad?"brakeNext":"stop")}={impactTicks}");
    }
    void ThreatAftermath(Danger m,Foe f)
    {
        if(m.RiftHalf>0){BreakRift(m);return;}
        if(f.Boss)Note(m.Round?Cue.Slam:Cue.Sweep);
        else if(f.Position.DistanceSquaredTo(hero.Position)<11)Note(Cue.Claw);
        if(swordVerifying)return;
        // Same center and extent on impact; an open line, never a new fill.
        float angle=MathF.Atan2(m.Forward.Z,m.Forward.X);
        var edge=m.Bank!=0?TideRipple(m):Band(m.Center+V.Up*.038f,m.Radius,angle-m.HalfArc,
            m.HalfArc*2,.078f,new Color("ef895c"));
        var fade=FadeTransient(edge);
        Animate(edge,.127f,t=>fade.Set(t*t));
        if(!simple)
        {
            var at=m.Round?m.Center:f.Position+m.Forward*(m.Radius*.73f);
            Scatter(at,m.Forward,f.Boss?8:3,new Color("bd634c"));
        }
    }
    void Scatter(V p,V impulse,int count,Color accent)
    {
        for(int k=0;k<count && effects.Count<108;k++)
        {
            float bias=noise.NextSingle();
            var side=new V(impulse.Z,0,-impulse.X);
            var velocity=impulse*(.27f+.81f*bias)+side*(noise.NextSingle()-.50f)*1.18f;
            var spot=new MeshInstance3D {
                Position=p,Mesh=new BoxMesh { Size=new V(.028f,.029f,.13f+.13f*bias) },
                Rotation=new V(.28f,MathF.Atan2(velocity.X,velocity.Z),.15f),
                MaterialOverride=Ink(k%3==0?new Color("ddded3"):accent)
            };
            Animate(spot,.13f+bias*.087f,t=>{
                spot.Position=p+velocity*(1-(1-t)*(1-t))+V.Up*(.48f*t-.34f*t*t);
                spot.Scale=V.One*(1-t*t);
            });
        }
    }
    void StoneTouch(V p,V impulse,bool heavy)
    {
        if(effects.Count>=84)return;
        var axis=new V(impulse.X,0,impulse.Z).Normalized();
        if(axis==V.Zero)return;
        var side=new V(-axis.Z,0,axis.X);
        var mesh=new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles,Ink(Colors.White,false));
        int strokes=heavy?4:2;
        var pigment=new Color(heavy?"b2a082":"758793");
        for(int i=0;i<strokes;i++)
        {
            float d=(i-(strokes-1)*.5f)*.094f;
            var slit=side*d+axis*(.12f+.72f*Math.Abs(d));
            var tail=slit+(axis+side*(d*1.85f))*(heavy?.45f:.24f);
            mesh.SurfaceSetColor(new Color(pigment,heavy?.42f:.32f));
            mesh.SurfaceAddVertex(slit-side*.026f);
            mesh.SurfaceAddVertex(slit+side*.021f);
            mesh.SurfaceSetColor(new Color(pigment,0));
            mesh.SurfaceAddVertex(tail);
        }
        mesh.SurfaceEnd();
        var scuff=new MeshInstance3D
        {
            Position=new V(p.X,.024f,p.Z),Mesh=mesh,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
        var fade=FadeTransient(scuff);
        Animate(scuff,heavy?.153f:.095f,t=>fade.Set(t*t));
    }

    void PaintHit(HitEvent hit)
    {
        if(swordVerifying && !inspectReadout)return;
        int n=hit.Attack==null?0:sword.Rank;
        var f=hit.Victim;
        // Do not anchor a frost hit three metres above a target at a high angle.
        var patch=FrostRoad && hit.Attack!=null ? hit.Point:ContactPatch(f,hit.Direction);
        var point=patch+camera.GlobalBasis.Y*(f.Boss?1.21f:.68f);
        bool heavy=hit.Attack==Heavy;
        bool priority=ThreatNear(f.Position);
        int particles=heavy?10:n==LastStroke?8:n==0?3:4;
        // Paint a short pressure wake onto the real contact, not a
        // second bright disc or a mock swing at a nearby target.
        if(FrostRoad && !simple && !priority && hit.Attack!=null)
            StoneTouch(patch,hit.Direction,heavy || n==LastStroke);
        if(FrostRoad && !simple && hit.Attack!=null)
            WriteContact(point,hit.Direction,n,heavy,f.Boss,priority,f.Ordinal);
        else if(!simple)Scatter(point,hit.Direction,priority?Math.Min(3,particles):particles,
            new Color(n==0?"9fbfcb":n==LastStroke?"e5ad77":f.Boss?"b0c7d4":"ba8069"));
        if(!figures)return;
        int lane=f.HitLane++%3;
        float side=f.Position.X-hero.Position.X>=0?1:-1;
        var start=f.Position+V.Right*side*(.40f+lane*.21f)
            +camera.GlobalBasis.Y*(f.Boss?2.95f+lane*.27f:1.62f+lane*.22f);
        var hue=new Color(heavy?"ffaa68":n==LastStroke?"f8cc8d":n switch {1=>"ebeadc",2=>"bfdad9",3=>"d7d8be",_=>"a5c8dc"});
        int size=FrostRoad ? heavy?34:n==LastStroke?30:n==2?23:n==0?22:20
            :heavy?37:n==LastStroke?32:n==2?27:n==0?25:23;
        Floating(start,Mathf.RoundToInt(hit.Damage).ToString(),hue,size,side,.48f,f);
    }
    void Receive(float damage,Protection source,Foe enemy)
    {
        if(damage>0)
        {
            Note(Cue.Hurt);
            bruise=.21f;
            if(FrostRoad)loomPain=loomTime;
            var away=enemy.Position.DirectionTo(hero.Position);
            if(FrostRoad)StartImpulse(away,enemy.Boss?3.6f:2.1f,enemy.Boss?.129f:.095f);
            hitSide=away.X;
            heroForce=away*(enemy.Boss?5.4f:2.6f);
        }
        else if(source is Protection.Dodge or Protection.Skill)Note(Cue.Veil);
        if((swordVerifying && !inspectReadout) || damage>0&&!figures)return;
        string text=damage>0?"-"+Mathf.RoundToInt(damage):
            source==Protection.Dodge?"闪避":source==Protection.Skill?"万剑":"◇";
        Floating(hero.Position+camera.GlobalBasis.Y*1.92f-V.Right*.62f,
            text,new Color(damage>0?"ff8768":"a2d4d0"),damage>0?33:23,-1,.51f);
    }
    void Floating(V start,string text,Color color,int size,float side,float span,Foe? recipient=null)
    {
        var across=camera.GlobalBasis.X;
        var up=camera.GlobalBasis.Y;
        var font=Text("LifeText").GetThemeDefaultFont();
        if(FrostRoad)
            (start,side)=PlaceReadout(start,recipient,text,size,side,font);
        else
        {
            // Keep the numbers with their own recipient; only move out of a
            // collision with a higher-priority foreground silhouette or fresh text.
            var center=hero.Position+up*.94f;
            for(int i=0;i<3;i++)
            {
                bool Overlaps(V diff,float x,float y)=>Math.Abs(diff.Dot(across))<x && Math.Abs(diff.Dot(up))<y;
                if(!Overlaps(start-center,.75f,1.02f) && !effects.Any(e=>e.Node is Label3D l &&
                    e.Age<.34f && Overlaps(l.Position-start,.90f,.49f)))break;
                start+=up*.38f+across*(side*.15f);
            }
            float height=(start-cameraFocus).Dot(up);
            start-=up*(height-Math.Clamp(height,-5.1f,5.28f));
        }
        var label=new Label3D {
            Text=text,Position=start,Rotation=camera.Rotation,
            Font=font,FontSize=size*2,
            PixelSize=.0091f,OutlineSize=6,Modulate=color,NoDepthTest=true,RenderPriority=20
        };
        Animate(label,span,t=>{
            label.Position=start+V.Right*side*(t*.42f)+up*(.73f*MathF.Sqrt(t)-.28f*t*t);
            label.Scale=V.One*(1+.16f*MathF.Exp(-15*t));
            float fade=1-Mathf.SmoothStep(.55f,1,t);
            if(FrostRoad)
            {
                // If the player sprints away, let the number leave rather
                // than glue it to a HUD border or drag it to another foe.
                float edge=MathF.Abs((label.Position-cameraFocus).Dot(up))+.0091f*size;
                fade*=1-Mathf.SmoothStep(5.34f,5.53f,edge);
                label.OutlineModulate=new Color(.022f,.026f,.034f,fade);
            }
            label.Modulate=new Color(color,fade);
        });
    }
}
