using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Alert, not a damage circle. The body already stands in the world.
    // Its existing Arrival clock now controls readiness, never visibility.
    Shader? companyInk;
    void StartSeal(Foe f)
    {
        float width=f.Boss?2.8f:1.82f;
        var material=new ShaderMaterial
        {
            Shader=companyInk ??= GD.Load<Shader>("res://art/Sword16/Company.gdshader"),
            RenderPriority=-2
        };
        material.SetShaderParameter("role",(float)f.Kind);
        material.SetShaderParameter("salt",.30f*f.Ordinal);
        material.SetShaderParameter("remaining",f.Arrival);
        material.SetShaderParameter("span",width);
        var sign=new MeshInstance3D
        {
            Position=f.Home+V.Up*.018f,
            Mesh=new PlaneMesh {Size=Vector2.One*width,Material=material},
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(sign);
        f.Sigil=sign;
        if(swordTape)GD.Print($"ENTRY stage={road} t={clockTick} ord={f.Ordinal} kind={f.Kind} ink=open at={f.Home}");
    }

    static void RemoveSeal(Foe f)
    {
        if(f.Sigil is not { } sign)return;
        sign.Hide();
        sign.QueueFree();
        f.Sigil=null;
    }

    void AdvanceSeal(Foe f)
    {
        if(f.Arrival<=0 && (simple || f.Wind>0 || f.Life>=.115f))
        {
            RemoveSeal(f);
            return;
        }
        if(f.Sigil?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial paint)
            paint.SetShaderParameter("remaining",f.Arrival>0?f.Arrival:-.001f-f.Life);
    }

    // The non-Road practice scene still has its historical reveal.
    float EntryFade(Foe f)=>FrostRoad?0:1-Mathf.SmoothStep(0,.22f,f.Life);

    // Listen / ready / engage. Do not run a hidden version of Approach:
    // watches have no victim, no combat time and cannot start a wind-up.
    // Chest and weapon motion settle before the first real walking step.
    void HoldPost(Foe f,float dt)
    {
        f.WatchAge+=dt;
        float rhythm=f.WatchAge*(f.Boss?2.48f:f.Kind==Enemy.Wolf?4.17f:3.09f)+1.81f*f.Ordinal;
        float rest=f.Post.HasValue?1:Mathf.SmoothStep(0,.42f,f.Arrival);
        float lift=rest*MathF.Sin(rhythm);
        if(f.Coat is { } wolf)
        {
            // A small scenting turn on planted paws; never run in place.
            wolf.Yaw=f.Angle+.09f*rest*MathF.Sin(rhythm*.54f);
            wolf.Heading=WolfDir(wolf.Yaw);
            PaintWolf(f,wolf);
            f.Body.Scale=new V(1-.008f*lift,1+.032f*lift,1);
        }
        else if(f.Blade is { } guard)
        {
            PaintGuard(f,guard);
            f.Body.Scale=new V(1-.008f*lift,1+.017f*lift,1);
        }
        else
        {
            // LanternPose uses WatchAge+Life so silk never resets at F.
            ShowEnemy(f);
            if(f.Boss && f.Body.MaterialOverride is ShaderMaterial ink)
            {
                ink.SetShaderParameter("movement",new Vector2(.13f*lift,.45f*lift));
                ink.SetShaderParameter("cast_limb",new Vector4(.023f*lift,
                    .042f*rest*MathF.Sin(rhythm-.43f),1,1));
            }
        }
        f.Body.Transparency=0;
        f.Body.Modulate=new Color(1-.15f*rest,1-.095f*rest,1-.035f*rest);
    }
}
