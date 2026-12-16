using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Feed the pair through the same sentry wake, actor clocks, collision and
    // player controls as a normal skirmish. No edits to stats or protection.
    enum HuntAnswer { Stand, Walk, Dodge, Intercept }
    void CheckFirstHunt()
    {
        const float dt=1/60f;
        int previous=CampaignBattle;
        foreach(int seed in new[]{42,-1717})
        foreach(var answer in Enum.GetValues<HuntAnswer>())
        {
            ResetSword();ClearField();
            hero.Position=cameraFocus=V.Zero;camera.Position=Eye;
            CampaignBattle=3;
            Foe Place(int slot,V at)
            {
                var f=MakeFoe(Enemy.Wolf,at,false,EncounterHealth(Enemy.Wolf,3,0,slot));
                Arrive(f,Road.Escort,slot);ArmEncounter(f,3,0,seed);
                f.Home=f.Position=at;
                f.Angle=MathF.Atan2(-at.Z,-at.X);
                sentries.Add(f);
                return f;
            }
            var toward=seed>0?V.Left:V.Right;
            var near=Place(seed>0?0:1,V.Forward*2.41f);
            var rear=Place(1-near.Ordinal,toward*3.28f);
            BeginSkirmish();
            for(int i=0;i<44 && rear.Wind<=0;i++)Step(dt,V.Zero,toward,false,false,0);
            var m=rear.Mark;
            Demand(rear.Wind>.58f && near.Wind<=0 && rear.Arrival==0 && m.RiftHalf>0 &&
                m.Contains(hero.Position) && m.Radius>5 && rear.Warning!=null,"W3 pair never called a ranged cross while the first wolf advanced");
            var middle=m.Center+m.Forward*3;
            Demand(m.Contains(middle+V.Back*(m.RiftHalf-.005f)) &&
                !m.Contains(middle+V.Back*(m.RiftHalf+.005f)) &&
                m.Contains(m.Center+m.Forward*(m.Radius-.004f)) &&
                !m.Contains(m.Center+m.Forward*(m.Radius+.004f)) &&
                !m.Contains(m.Center+m.Forward*(m.Radius-.01f)+V.Back*.33f) &&
                rear.Warning?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial paint &&
                (float)paint.GetShaderParameter("rift_half")==m.RiftHalf &&
                (float)paint.GetShaderParameter("radius")==m.Radius,"rift warning lost its rounded tip or side");
            var crack=FrostCrack(m);
            var points=crack.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Demand(points.Length>=24 && points.All(p=>m.Contains(p+m.Center)),"crack outside the commit");
            crack.Free();
            var warning=rear.Warning!;
            int releases=0;
            bool crouched=false;
            for(int i=0;i<49;i++)
            {
                int press=answer==HuntAnswer.Dodge && i==32?Evade:answer==HuntAnswer.Intercept && i==13?Crush:0;
                var move=answer==HuntAnswer.Walk && i>=13?V.Back:V.Zero;
                Step(dt,move,toward,false,false,press);
                crouched|=rear.Coat?.Cell is >=16 and <=19;
                Demand(m==rear.Mark && (near.Wind<=0 || rear.Wind<=0),"frost line retargeted or second deadline");
                if(i==13)Demand(near.Position!=near.Home,"first wolf stood outside the fight");
                if(rear.Fired)
                {
                    releases++;
                    Demand(rear.Coat?.Cell==20 && crouched,"ground broke before the wolf's strike");
                }
                if(releases==0)Demand(hp==PlayerHealth,"unannounced cross hit");
            }
            if(answer==HuntAnswer.Intercept)
                Demand(rear.Hp<=0 && !foes.Contains(rear) && releases==0 &&
                    rear.Wind==0 && rear.Warning==null && warning.IsQueuedForDeletion() && hp==PlayerHealth,"slain wolf still owns a hazard");
            else
                Demand(releases==1 && rear.Warning==null && NextIntent(rear).Radius<=1.65f &&
                    hp==PlayerHealth-(answer==HuntAnswer.Stand?16:0) &&
                    (rear.OpenTime>0)==(answer!=HuntAnswer.Stand),"first frost contact or punish failed");
            if(answer==HuntAnswer.Walk)
            {
                // A whiffed tail is a real, planted recovery step on the
                // frozen cast line. It brings the open wolf into reach,
                // not another active hit or a longer counter countdown.
                float life=hp,open=rear.OpenTime;
                int pattern=rear.Pattern;
                float driven=0;
                for(int i=0;i<18;i++)
                {
                    Step(dt,V.Zero,toward,false,false,0);
                    driven+=rear.GaitTravel.Dot(m.Forward);
                }
                Demand(driven>.86f && driven<2f && rear.Mark==m && rear.Pattern==pattern &&
                    Math.Abs(rear.OpenTime-(open-18*dt))<.005f && hp==life,
                    "missed rift did not commit a planted recovery step");
                GD.Print($"RIFT RECOVERY seed={seed} committed={driven:F2} open={rear.OpenTime:F2}");
            }
            GD.Print($"RIFT test seed={seed} answer={answer} releases={releases} hp={hp} kill={rear.Hp<=0}");
        }
        CampaignBattle=previous;
        ResetSword();
    }
}
