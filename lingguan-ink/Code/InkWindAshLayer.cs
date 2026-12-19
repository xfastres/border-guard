using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// A single ground-composited, co-moving dust body per true manual K, no combat writes.
public partial class InkWindAshLayer : Node2D
{
    private struct Cloud
    {
        internal Vector2 Center, Direction;
        internal float Phase;
        internal int Count;
    }

    internal readonly record struct DustFrame(Vector2 Origin,Vector2 Forward,Vector2 Side,
        float Axial,float Lateral,float Phase,int Motes)
    {
        internal Vector2 Point(float x,float y)=>Origin+Forward*(x*Axial)+Side*(y*Lateral);
        internal Vector2 Relative(Vector2 point)
        {
            var d=point-Origin;
            return new Vector2(d.Dot(Forward)/Axial,d.Dot(Side)/Lateral);
        }
    }

    private readonly Dictionary<Volley,Cloud> _clouds=new(4);
    private readonly Vector2[] _mesh=new Vector2[4];
    private readonly Color[] _keys=new Color[4];
    private readonly Vector2[] _uv=[new(0,0),new(1,0),new(1,1),new(0,1)];
    private ImageTexture? _white;
    private CombatSimulation? _sim;
    private Func<WaveProjectile,bool>? _owns;

    public InkWindAshLayer(){ZIndex=-1;}

    public override void _Ready()
    {
        using var blank=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        blank.Fill(Colors.White);
        _white=ImageTexture.CreateFromImage(blank);
        var dust=new Shader{Code=DustShader};
        Material=new ShaderMaterial{Shader=dust};
    }

    internal void Bind(CombatSimulation sim,Func<WaveProjectile,bool> owned)
    {
        _sim=sim;_owns=owned;_clouds.Clear();
    }
    internal bool Owns(WaveProjectile wave)=>_owns?.Invoke(wave)==true;
    public override void _ExitTree(){_sim=null;_owns=null;_clouds.Clear();}

    internal static DustFrame MakeDust(Vector2 center,Vector2 forward,float commonRadius,float phase,bool low)
    {
        float t=Mathf.Clamp(phase,0,1);
        float rise=Mathf.SmoothStep(0,.18f,t);
        float axial=Mathf.Min(commonRadius*.56f,40f)*Mathf.Lerp(.86f,1f,rise);
        float across=Mathf.Min(commonRadius*.44f,34f)*Mathf.Lerp(.89f,1f,rise);
        float lift=Mathf.Min(commonRadius*.108f,12f)*Mathf.Lerp(.76f,1f,rise);
        float clamp=Mathf.Min(1,commonRadius*.687f/(new Vector2(axial,across).Length()+lift));
        // Even the native polygon corners fit inside the old safe visual fraction.
        return new DustFrame(center+Vector2.Up*(lift*clamp),forward,forward.Orthogonal(),
            axial*clamp,across*clamp,t,low?2:4);
    }

    // Exact mathematical base alpha for verification of red intersections.
    // The shader's internal highlights may only dim this base by a bounded factor.
    internal static float MaskAlpha(Vector2 q,float t)
    {
        float twist=5.3f*q.X-11f*t;
        float swept=q.Y-(.12f*Mathf.Sin(twist)+.045f*Mathf.Sin(2f*twist+1f))*(.94f-.3f*q.X);
        float a=1f-new Vector2((q.X-.02f)/.84f,(swept+.01f)/.66f).Length();
        float b=1f-new Vector2((q.X-.35f)/.55f,(swept-.05f)/.73f).Length();
        float c=1f-new Vector2((q.X+.52f)/.435f,(swept+.09f)/.315f).Length();
        float field=Mathf.Max(a,Mathf.Max(b,c));
        float froth=.075f*Mathf.Sin(12.7f*q.X+9.1f*q.Y+17f*t)*Mathf.Sin(8.6f*q.Y-11f*t)
                   +.045f*Mathf.Sin(24.9f*q.X-15.3f*q.Y+10f*t);
        float edge=1f-Mathf.SmoothStep(.89f,1f,Mathf.Max(Mathf.Abs(q.X),Mathf.Abs(q.Y)));
        return Mathf.SmoothStep(-.045f,.36f,field+froth)*(.50f+.19f*Mathf.Clamp(field,0,1))
            *(1f-Mathf.SmoothStep(.76f,.997f,t))*edge;
    }

    private void DrawDust(DustFrame plume)
    {
        _mesh[0]=plume.Point(-1,-1);_mesh[1]=plume.Point(1,-1);
        _mesh[2]=plume.Point(1,1);_mesh[3]=plume.Point(-1,1);
        var key=new Color(plume.Phase,plume.Motes==4?1f:0f,0,1);
        Array.Fill(_keys,key);
        DrawPolygon(_mesh,_keys,_uv,_white);
    }

    public override void _Draw()
    {
        if(_sim==null||_owns==null||_white==null)return;
        var w=_sim.World;_clouds.Clear();
        foreach(var wave in w.Waves)
        {
            if(!Owns(wave)||wave.Volley==null||wave.Duration<=0||wave.Age>=wave.Duration)continue;
            _clouds.TryGetValue(wave.Volley,out var q);q.Center+=wave.Pos;q.Direction+=wave.Dir;
            q.Phase+=wave.Age/wave.Duration;q.Count++;_clouds[wave.Volley]=q;
        }
        foreach(var (volley,q) in _clouds)
        {
            Vector2 center=q.Center/q.Count,forward=q.Direction.Normalized();
            float common=float.MaxValue;
            foreach(var wave in w.Waves)
                if(ReferenceEquals(wave.Volley,volley)&&Owns(wave))
                    common=Mathf.Min(common,wave.Radius-wave.Pos.DistanceTo(center));
            if(!center.IsFinite()||!forward.IsFinite()||forward.LengthSquared()<.9f||
                common<35f||!float.IsFinite(common)||common==float.MaxValue)continue;
            DrawDust(MakeDust(center,forward,common,q.Phase/q.Count,w.LowVfx));
        }
    }

    // Native CanvasItem shader on one tiny translucent polygon. UV drives owned, continuously
    // advected internal folds: no per-frame images, halo, strokes, external sprite or screen bloom.
    private const string DustShader="""
        shader_type canvas_item;
        render_mode unshaded, blend_mix;
        varying vec2 dust_params;
        void vertex(){ dust_params=COLOR.rg; }
        void fragment(){
            float t=dust_params.x;
            vec2 p=UV*2.0-1.0;
            float twist=5.3*p.x-11.0*t;
            float swept=p.y-(.12*sin(twist)+.045*sin(2.0*twist+1.0))*(.94-.3*p.x);
            float a=1.0-length(vec2((p.x-.02)/.84,(swept+.01)/.66));
            float b=1.0-length(vec2((p.x-.35)/.55,(swept-.05)/.73));
            float c=1.0-length(vec2((p.x+.52)/.435,(swept+.09)/.315));
            float field=max(a,max(b,c));
            float froth=.075*sin(12.7*p.x+9.1*p.y+17.0*t)*sin(8.6*p.y-11.0*t)
                        +.045*sin(24.9*p.x-15.3*p.y+10.0*t);
            float edge=1.0-smoothstep(.89,1.0,max(abs(p.x),abs(p.y)));
            float fade=1.0-smoothstep(.76,.997,t);
            float mask=smoothstep(-.045,.36,field+froth)*(.50+.19*clamp(field,0.,1.))*fade*edge;
            float shear=6.8*swept+4.3*p.x-13.0*t+.66*sin(8.2*p.x+5.1*t);
            float rib=.57*sin(shear)+.24*sin(1.58*shear-5.8*p.x)+.12*sin(19.0*swept-11.0*p.x);
            float veil=smoothstep(-.47,.70,rib);
            float filament=smoothstep(.52,.91,rib+.24*froth)*(1.0-smoothstep(.38,.82,abs(swept)));
            vec3 stain=mix(vec3(.305,.368,.389),vec3(.775,.807,.790),veil);
            stain=mix(stain,vec3(.865,.875,.823),filament*.56);
            // PixelFX Whirlpool: wind the streaks more tightly near the eye.
            // Work inside the existing mask so this never paints extra attack range.
            vec2 q=(p-vec2(.08,0.0))*vec2(1.0,1.13);
            float rho=max(length(q),.07);
            float turn=1.72*log(rho)+6.283185*t;
            vec2 axis=vec2(cos(turn),-sin(turn));
            float arm=abs(dot(q/rho,axis));
            float band=smoothstep(.12,.28,rho)*(1.0-smoothstep(.66,.89,rho));
            float curl=smoothstep(.80,.99,arm)*band;
            stain=mix(stain,vec3(.13,.21,.25),.82*(1.0-smoothstep(.10,.28,rho)));
            stain=mix(stain,vec3(.78,.94,.91),.92*curl);
            float grit=0.0;
            for(int i=0;i<4;i++){
                if(i>=2 && dust_params.y<.5){break;}
                float j=float(i);
                float orbit=12.4*t+j*1.77;
                vec2 mote=vec2(.20-.18*j+.26*cos(orbit),.53*sin(orbit));
                vec2 d=(p-mote)*vec2(.93,1.20);
                float grain=abs(d.x+.20*d.y)+abs(d.y-.15*d.x);
                grit=max(grit,(1.0-smoothstep(.023,.055,grain))*fade*edge);
            }
            COLOR=vec4(mix(stain,vec3(.792,.759,.655),grit*.41),max(mask*(.72+.28*veil),grit*.48));
        }
        """;
}
