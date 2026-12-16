using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // The open brush follows the REAL ward. Falling strokes are snapshots of
    // individual losses on this cast, including an immediately defeated foe.
    // No inferred hits from proximity, no collision, RNG or animation cues.
    const float RainSpan=.192f, RainPixels=720f/14;
    sealed class RainCard(ShaderMaterial ink,MeshInstance3D quad)
    {
        public readonly ShaderMaterial Ink=ink;
        public readonly MeshInstance3D Quad=quad;
        public V Foot;
        public float Flank, Height;
        public int Ordinal;
    }
    Shader rainArt=null!;
    RainCard shelter=null!;
    readonly List<RainCard> falls=new();
    int paidDrops,rainTotal;
    double rainStart;
    bool raining,rainReport;

    RainCard NewRain(string id,bool ward)
    {
        var pigment=new ShaderMaterial { Shader=rainArt,RenderPriority=9 };
        pigment.SetShaderParameter("shape",ward ? 0f : 1f);
        var card=new MeshInstance3D
        {
            Name=id,Mesh=new QuadMesh { Size=Vector2.One*(96/RainPixels) },
            Rotation=camera.Rotation,MaterialOverride=pigment,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            Visible=false
        };
        AddChild(card);
        return new RainCard(pigment,card);
    }
    void OpenRain()
    {
        rainArt=GD.Load<Shader>("res://art/Loom/PineRain.gdshader")
            ?? throw new InvalidOperationException("Missing rain art");
        shelter=NewRain("RainGuard",true);
        for(int i=0;i<Entries.Length;i++)falls.Add(NewRain($"RainPoint{i}",false));
    }
    void ResetRain()
    {
        raining=rainReport=false;
        paidDrops=rainTotal=0;
        shelter.Quad.Hide();
        foreach(var drop in falls)drop.Quad.Hide();
    }

    void BeginRain(float dt)
    {
        ResetRain();
        // Entry precedes AdvanceLoom. t=0 is this same committed frame.
        rainStart=loomTime+dt;
        raining=rainReport=true;
    }
    void MarkRain(Foe f,float loss)
    {
        if(loss<=0)return;
        if(paidDrops==falls.Count)falls.Add(NewRain($"RainPoint{paidDrops}",false));
        var drop=falls[paidDrops++];
        drop.Foot=f.Position;
        drop.Height=f.Boss ? 1.45f : f.Kind==Enemy.Wolf ? .66f : .91f;
        drop.Flank=f.Position.X<hero.Position.X ? -1 : 1;
        drop.Ordinal=f.Ordinal;
        int dealt=Mathf.RoundToInt(loss);
        int paid=Mathf.RoundToInt(Math.Min(loss,f.Hp+loss));
        rainTotal+=paid;
        if(swordTape && !wallPass)GD.Print(
            $"RAIN-HIT t={clockTick} cast={skillUses} ord={drop.Ordinal} dealt={dealt} paid={paid} fatal={f.Hp<=0}");
    }

    static void RainPhase(RainCard glyph,float progress,bool pressed,bool low)
    {
        glyph.Ink.SetShaderParameter("phase",progress);
        glyph.Ink.SetShaderParameter("restraint",pressed?1f:0f);
        glyph.Ink.SetShaderParameter("sparse",low?1f:0f);
        if(!glyph.Quad.Visible)glyph.Quad.Show();
    }

    void SampleRain(LoomStage layer,double ahead,bool commit)
    {
        if(!raining)return;
        var age=(float)Math.Max(0,loomTime+ahead-rainStart);
        var up=camera.GlobalBasis.Y;
        var side=camera.GlobalBasis.X;
        var center=hero.Position+up*.96f;
        // Do not grant a new bit of immunity. A dodge, defeat or the natural
        // expiry of Protection.Skill removes these curls immediately.
        bool ward=protection==Protection.Skill && invulnerable>0 && hp>0 && phase==Phase.Battle;
        if(ward)
        {
            var palm=(layer.OpenHand-new Vector2(256,LoomStage.Pivot))*.5f+Vector2.Down*(RainPixels*.96f);
            shelter.Quad.Position=center;
            shelter.Ink.SetShaderParameter("palm",palm);
            shelter.Ink.SetShaderParameter("flank",palm.X<0 ? -1f : 1f);
            RainPhase(shelter,Math.Clamp(age/.18f,0,1),ThreatNear(hero.Position),simple);
        }
        else shelter.Quad.Hide();
        for(int i=0;i<paidDrops;i++)
        {
            var drop=falls[i];
            if(age>=RainSpan){drop.Quad.Hide();continue;}
            var point=drop.Foot+up*drop.Height;
            var diff=center-point;
            var mask=new Vector2(diff.Dot(side),-diff.Dot(up))*RainPixels;
            drop.Quad.Position=point;
            drop.Ink.SetShaderParameter("occluder",mask);
            drop.Ink.SetShaderParameter("flank",drop.Flank);
            RainPhase(drop,age/RainSpan,ThreatNear(drop.Foot),simple);
        }
        if(!commit)return;
        if(rainReport)
        {
            rainReport=false;
            if(swordTape && !wallPass)GD.Print(
                $"RAIN-CAST t={clockTick} cast={skillUses} guard={ward} hits={paidDrops} paid={rainTotal} low={simple}");
        }
        if(age>=RainSpan && !ward)raining=false;
    }
}
