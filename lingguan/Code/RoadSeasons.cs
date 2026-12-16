using Godot;
using V=Godot.Vector3;

public partial class Game
{
    ShaderMaterial? roadRelief;
    int roadSeason;
    bool bloodPassage;
    float canalGuide=1;
    // The cyan line is the old battle's communication, not a wet edge.
    // Leave the bronze water lip in view and extinguish only this pigment.
    void PaintCanalGuide(float strength)
    {
        if(lane==null || strength==canalGuide)return;
        canalGuide=strength;
        lane.SetShaderParameter("canal_guide",strength);
    }
    void ResetCanalGuide()
    {
        bool active=CampaignBattle<20 || (CampaignBattle==20 && road is Road.Arch or Road.General);
        PaintCanalGuide(active?1f:0f);
    }

    // One western landing belongs to both districts. Install it at the
    // W20 approach, so the gate can close without new world art at the heel.
    void PaintBloodPassage()
    {
        if(!CampaignActive || lane==null)return;
        bool next=CampaignBattle>=20;
        if(next==bloodPassage)return;
        bloodPassage=next;
        lane.SetShaderParameter("blood_passage",next?1f:0f);
        lane.SetShaderParameter("blood_sill",ExitStone(1).X);
        roadRelief?.SetShaderParameter("blood_passage",next?1f:0f);
        roadRelief?.SetShaderParameter("blood_sill",ExitStone(1).X);
        foreach(var edge in sluiceBanks)edge.Visible=roadSeason!=1 || next;
    }
    readonly List<MeshInstance3D> roadBeacons=new();
    readonly Mesh?[] roadCarvings=new Mesh?[3];
    MeshInstance3D? brokenWall;
    readonly List<MeshInstance3D> sluiceBanks=new();

    // Both selectable spillways and the far court are cut from one course.
    // Pass gate x, court x, |z| and the half-width of the water sheet.
    const float CanalGateX=-2.35f,CanalCourtX=-13.05f,CanalSideZ=3.05f,CanalBankZ=1.75f;
    void SetCanalChoice(bool active)
    {
        lane?.SetShaderParameter("canal_choice",active?1f:0f);
    }
    void SetCanalCourse(int course)
    {
        lane?.SetShaderParameter("canal_course",(float)Math.Sign(course));
    }

    // Called on a chapter boundary or a restart, never from the frame loop.
    // Both are per-run material instances; the old action-review and tower
    // scenes may retain shared slate textures, not mutable chapter state.
    void SetRoadSeason(int region)
    {
        roadSeason=Math.Clamp(region,0,2);
        lane?.SetShaderParameter("road_season",(float)roadSeason);
        roadRelief?.SetShaderParameter("road_season",(float)roadSeason);
        lane?.SetShaderParameter("canal_sites",new Vector4(CanalGateX,CanalCourtX,CanalSideZ,CanalBankZ));
        SetCanalChoice(false);
        SetCanalCourse(0);
        // The west sill and its two brass lantern posts are the same
        // threshold in both districts, not a pair of replaceable backdrops.
        foreach(var post in roadBeacons)
            post.Mesh=roadCarvings[post.Position.X<0 && roadSeason==2?1:roadSeason];
        if(brokenWall!=null)brokenWall.Visible=roadSeason!=0;
        foreach(var edge in sluiceBanks)edge.Visible=roadSeason!=1 || bloodPassage;
    }

    // No collision, targeting or combat callbacks. Keep every profile behind
    // the playable silhouette, even from the foreground at a 62-degree tilt.
    void InstallRoadBeacons(ShaderMaterial stone)
    {
        for(int j=0;j<roadCarvings.Length;j++)roadCarvings[j]=CarveBeacon(j);
        foreach(var (x,z,size) in new[]{
            (-20.86f,-3.32f,1.16f),(-20.86f,2.34f,1.16f),
            (20.86f,-3.32f,1.16f),(20.86f,2.34f,1.16f),
            (-7.72f,7.27f,.84f),(16.38f,7.27f,.82f)})
        {
            var post=new MeshInstance3D {
                Name="Beacon"+roadBeacons.Count,MaterialOverride=stone,Position=new V(x,0,z),
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Scale=V.One*size
            };
            AddChild(post);
            roadBeacons.Add(post);
            if(!swordVerifying)continue;
            foreach(var shape in roadCarvings)
            {
                post.Mesh=shape;
                CheckRoadRelief(post,"Gate beacon");
            }
        }
        SetRoadSeason(roadSeason);
        if(swordVerifying)GD.Print($"LOOM LANDMARKS profiles={roadCarvings.Length} anchors={roadBeacons.Count}");
    }

    // Profiles run from the foot to the crown. Each course has its own
    // pigment; alpha encodes lit paper/coal (60) or mineral/lacquer (99)
    // in the opaque Weathered material, never transparent geometry.
    readonly record struct Course(float Height,float Radius,string Pigment,float Lean=0);
    static readonly Course[][] BeaconProfiles={
        // Frost: vermilion lamp, double bronze rim, snow on a tiled hood.
        new Course[]{
            new(.00f,.62f,"1c243199"),new(.12f,.62f,"1c243199"),
            new(.22f,.53f,"626e7899"),new(.30f,.53f,"242e3b99"),
            new(.37f,.40f,"73838b99"),new(.93f,.37f,"34444f99"),
            new(1.00f,.48f,"25273599"),new(1.06f,.48f,"c48e5499"),
            new(1.13f,.39f,"663d2c99"),new(1.58f,.39f,"ee693e60"),
            new(1.64f,.52f,"7d291c99"),new(1.69f,.63f,"ce854699"),
            new(1.76f,.63f,"27303999"),new(1.86f,.40f,"505b6599"),
            new(1.99f,.18f,"9caeb099"),new(2.03f,.14f,"36252299"),
            new(2.10f,.14f,"c5844299"),new(2.26f,0f,"e5b06d99")
        },
        // Copper: a much taller, four-faced stele with a squared bird cap.
        new Course[]{
            new(.00f,.63f,"171b2699"),new(.17f,.63f,"24263299"),
            new(.25f,.48f,"6c6a6499"),new(.33f,.51f,"b77a4199"),
            new(.40f,.45f,"31241799"),new(1.66f,.40f,"71352e99"),
            new(1.70f,.45f,"ac795099"),new(1.74f,.61f,"2e303699"),
            new(1.81f,.63f,"be864799"),new(1.87f,.60f,"372b2699"),
            new(1.96f,.48f,"bd935299"),new(2.00f,.44f,"70513a99"),
            new(2.01f,.40f,"edb87699"),new(2.04f,.18f,"40475099"),
            new(2.12f,.15f,"a87a5099"),new(2.17f,0f,"ecc78f99")
        },
        // Inner court: a flared black iron bowl and windblown flame.
        new Course[]{
            new(.00f,.62f,"23222c99"),new(.16f,.62f,"25243299"),
            new(.22f,.48f,"73605899"),new(.31f,.42f,"332a3099"),
            new(.46f,.41f,"7c373199"),new(.57f,.37f,"49313299"),
            new(.63f,.39f,"d2934d99"),new(1.00f,.58f,"66424099"),
            new(1.07f,.64f,"37262c99"),new(1.12f,.64f,"dc994f99"),
            new(1.17f,.59f,"803a2099"),new(1.14f,.49f,"271a2099"),
            new(1.16f,.43f,"ae452460"),new(1.37f,.34f,"ec5e2760",.05f),
            new(1.56f,.20f,"ffc14f60",-.015f),new(1.77f,.11f,"ff923160",.12f),
            new(2.08f,0f,"f56b2160",.08f)
        }
    };

    static ImmediateMesh CarveBeacon(int region)
    {
        var mesh=new ImmediateMesh();
        var rows=BeaconProfiles[region];
        int n=region==1?4:8;
        V Corner(Course row,int index)
        {
            float a=(index+.5f)*Mathf.Tau/n;
            return new V(row.Lean+row.Radius*MathF.Cos(a),row.Height,row.Radius*MathF.Sin(a));
        }
        void Face(V a,V b,V c)
        {
            mesh.SurfaceSetNormal((b-a).Cross(c-a).Normalized());
            mesh.SurfaceAddVertex(a);
            mesh.SurfaceAddVertex(b);
            mesh.SurfaceAddVertex(c);
        }
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        for(int j=1;j<rows.Length;j++)
        {
            var low=rows[j-1];
            var top=rows[j];
            mesh.SurfaceSetColor(new Color(top.Pigment));
            for(int k=0;k<n;k++)
            {
                var a=Corner(low,k);
                var b=Corner(top,k);
                var c=Corner(top,k+1);
                var d=Corner(low,k+1);
                if(top.Radius>0)Face(a,b,c);
                Face(a,c,d);
            }
        }
        mesh.SurfaceEnd();
        return mesh;
    }
}
