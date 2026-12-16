using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // Two small screen-aligned ink strokes. Neither owns a target, a timer for
    // gameplay nor a callback. A killed target cannot complete a scheduled mark.
    const float EchoDelay=.23f, EchoTrace=.17f, CounterTrace=.20f;
    sealed class JadeStroke(ShaderMaterial pigment, MeshInstance3D carrier)
    {
        public readonly ShaderMaterial Ink=pigment;
        public readonly MeshInstance3D Plane=carrier;
    }
    JadeStroke jadeMark=null!, jadeStroke=null!;
    float markSide, strokeSide, strokeAge, strokeLength, strokeHeight;
    int strokeKind;
    V strokeFoot;
    void OpenJade()
    {
        var effect=GD.Load<Shader>("res://art/Loom/Jade.gdshader")
            ?? throw new InvalidOperationException("Missing jade ink");
        JadeStroke Make(string name)
        {
            var pigment=new ShaderMaterial { Shader=effect, RenderPriority=10 };
            var card=new MeshInstance3D
            {
                Name=name, Mesh=new QuadMesh { Size=Vector2.One*1.4f },
                Rotation=camera.Rotation, MaterialOverride=pigment,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                Visible=false
            };
            AddChild(card);
            return new JadeStroke(pigment,card);
        }
        jadeMark=Make("JadePromise");
        jadeStroke=Make("JadeAnswer");
    }
    void ResetJadeInk()
    {
        strokeLength=0;
        jadeMark.Plane.Hide();
        jadeStroke.Plane.Hide();
    }
    static float JadeHeight(Foe f)=>f.Boss ? 1.60f : f.Kind==Enemy.Wolf ? .64f : .98f;
    void MarkJade(Foe f)
    {
        // A sidestep by the player should not flip the mark over the target.
        markSide=f.Position.X>=hero.Position.X ? 1 : -1;
        SampleJade(0);
    }
    void JadeBloom(Foe victim,bool counter,float loss)
    {
        strokeAge=0;
        strokeLength=counter?CounterTrace:EchoTrace;
        strokeFoot=victim.Position;
        strokeHeight=JadeHeight(victim);
        strokeSide=counter ? (strokeFoot.X>=hero.Position.X ? 1 : -1) : markSide;
        strokeKind=counter ? 2 : 1;
        SampleJade(0);
        if(swordTape)
            GD.Print($"JADE t={clockTick} gem={jade} ord={victim.Ordinal} count={jadeHits} kind={strokeKind} dealt={Mathf.RoundToInt(loss)}");
    }
    void TickJade(float dt)
    {
        if(strokeLength<=0)return;
        strokeAge+=dt;
        if(strokeAge<strokeLength)return;
        strokeLength=0;
        jadeStroke.Plane.Hide();
    }
    void SampleJade(double ahead)
    {
        float delta=(float)ahead;
        if(SnowSlice && phase==Phase.Battle && NightLiveMark is { } marked)
        {
            float gather=Math.Clamp(1-(nightMarkEnd-roadClock-delta)/NightMarkDuration,0,.98f);
            PaintJade(jadeMark,marked.Position,JadeHeight(marked),markSide,0,gather);
        }
        else if(!SnowSlice && phase==Phase.Battle && echoTarget is {Hp:>0, Arrival:<=0} keeper && echoTimer>0)
        {
            // The closing hook waits for the real damage tick. A projection
            // may never show a strike before CampReturn admits that opponent.
            float gather=Math.Clamp(1f-(echoTimer-delta)/EchoDelay,0f,.98f);
            PaintJade(jadeMark,keeper.Position,JadeHeight(keeper),markSide,0,gather);
        }
        else if(jadeMark.Plane.Visible)jadeMark.Plane.Hide();
        if(strokeLength>0)
            PaintJade(jadeStroke,strokeFoot,strokeHeight,strokeSide,strokeKind,
                Math.Clamp((strokeAge+delta)/strokeLength,0f,1f));
    }
    void PaintJade(JadeStroke card,V foot,float height,float side,int kind,float progress)
    {
        var up=camera.GlobalBasis.Y;
        var across=camera.GlobalBasis.X;
        var pin=foot+up*height+across*(side*(height>1.3f ? .91f : .46f));
        // Camera is orthographic. Work in local ink units (72 per 1.4 m),
        // independent of window size. Cut around the player's chest and face.
        var relative=hero.Position+up*.93f-pin;
        var cutout=new Vector2(relative.Dot(across),-relative.Dot(up))*(72f/1.4f);
        card.Plane.Position=pin;
        card.Ink.SetShaderParameter("occluder",cutout);
        card.Ink.SetShaderParameter("phase",progress);
        card.Ink.SetShaderParameter("shape",(float)kind);
        card.Ink.SetShaderParameter("flank",side);
        card.Ink.SetShaderParameter("restraint",ThreatNear(foot)?1f:0f);
        card.Ink.SetShaderParameter("sparse",simple?1f:0f);
        if(!card.Plane.Visible)card.Plane.Show();
    }
}
