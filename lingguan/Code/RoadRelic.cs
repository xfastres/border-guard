using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Campaign occupation and the outermost edge of the paint share this
    // world radius. The marker is not a body, a tower, or a damage zone.
    const float RoadRelicRadius=1.80f;
    MeshInstance3D? relicPlaque;
    ShaderMaterial? relicStroke;

    void PositionRoadRelic(V point,int region,float progress,bool contested)
    {
        if(relicPlaque==null || relicStroke==null)
        {
            relicStroke=new ShaderMaterial {
                Shader=GD.Load<Shader>("res://art/Sword16/RoadRelic.gdshader")
                    ?? throw new InvalidOperationException("Missing road relic brush"),
                // Behind both the amber arrival ink (-2) and danger (-1).
                RenderPriority=-3
            };
            relicStroke.SetShaderParameter("radius",RoadRelicRadius);
            relicPlaque=new MeshInstance3D {
                Name="PilgrimSeal",
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                Mesh=new PlaneMesh {Size=Vector2.One*(2f*RoadRelicRadius),Material=relicStroke}
            };
            AddChild(relicPlaque);
        }
        relicPlaque.Position=new V(point.X,0,point.Z)+V.Up*.009f;
        relicStroke.SetShaderParameter("chapter",(float)Math.Clamp(region,0,2));
        relicStroke.SetShaderParameter("progress",Math.Clamp(progress,0f,1f));
        relicStroke.SetShaderParameter("contested",contested?1f:0f);
        relicPlaque.Show();
    }

    void HideRoadRelic()=>relicPlaque?.Hide();
}
