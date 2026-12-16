using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // --road-check: active wind, immutable footprint and actual health path.
    void CheckTwinFlood()
    {
        ResetSword();ClearField();
        int runs=0;
        const float dt=1/60f;
        foreach(int bank in new[]{-1,1})
        foreach(int outcome in new[]{0,1,2,3})
        {
            var boss=FloodFixture(bank);
            hp=PlayerHealth;invulnerable=0;protection=Protection.None;
            hero.Position=boss.Position+V.Right*2;
            Advance(boss,dt);
            Demand(boss.Wind>.6f && !boss.Mark.Round && boss.Mark.Contains(hero.Position),
                "first flood stroke did not announce");
            var fixedX=hero.Position.X;
            hero.Position+=V.Right*6;
            for(int i=0;i<100 && !boss.Fired;i++)Advance(boss,dt);
            Demand(boss.Fired && hp==PlayerHealth && boss.OpenTime==0,"miss opened before tide");
            for(int i=0;i<60 && boss.Wind<=0;i++)Advance(boss,dt);
            var m=boss.Mark;
            var land=m.Center+V.Back*bank*1.75f;
            Demand(boss.Wind>.85f && m.Bank==bank && m.Round &&
                m.Center==new V(fixedX,0,0) && !m.Contains(land) &&
                m.Contains(land-V.Back*bank*.002f) && !m.Contains(land+V.Back*bank*.002f) &&
                m.Contains(m.Center) && !m.Contains(m.Center+V.Left*(m.Radius+.01f)),
                "second stroke tracked or crossed the dry bank");
            Demand(boss.Warning?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial paint &&
                (float)paint.GetShaderParameter("bank")==bank &&
                (float)paint.GetShaderParameter("dry_line")==1.75f,
                "wrong flood side in the warning material");
            if(outcome==0)
            {
                var splash=TideRipple(m);
                try
                {
                    Demand(splash.Mesh.GetSurfaceCount()==2,"tide impact lost its chord");
                    for(int j=0;j<2;j++)
                    {
                        var vertices=splash.Mesh.SurfaceGetArrays(j)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        Demand(vertices.Length>=4 && vertices.All(v=>v.Z*bank<=1.7501f &&
                            v.Length()<=m.Radius+.001f),"impact advertised damage on dry ground");
                    }
                }
                finally{splash.Free();}
            }
            hero.Position=outcome==1?land:m.Center;
            for(int i=0;i<100 && !boss.Fired;i++)
            {
                if(boss.Wind<.10f && outcome>=2)Protect(outcome==2?Protection.Dodge:Protection.Skill,.18f);
                Demand(m==boss.Mark && hp==PlayerHealth,"moved tide or premature hit");
                Advance(boss,dt);
            }
            Demand(boss.Fired && boss.Warning==null && hp==PlayerHealth-(outcome==0?67:0) &&
                boss.Breached==(outcome==2),"flood outcome, skill granted dodge, or stale geometry");
            float before=boss.Hp;
            Hurt(boss,20,V.Left,Light);Hurt(boss,20,V.Left,Light);Hurt(boss,3,V.Left);
            float expected=outcome switch {1=>48,2=>59,_=>43};
            Demand(Math.Abs(before-boss.Hp-expected)<.01f,"tide opening leaked to passive hits or failed to chain");
            if(outcome==2)
            {
                for(int i=0;i<83;i++)Advance(boss,dt);
                Demand(!boss.Breached && boss.OpenTime==0,"tide breach did not expire");
            }
            ClearField();runs++;
        }
        foreach(int bank in new[]{-1,1})
        foreach(bool early in new[]{false,true})CheckTideFootwork(bank,early);
        ResetSword();
        GD.Print($"FLOOD PASS banks=2 sequences={runs} chord=1.75");
    }

    Foe FloodFixture(int bank)
    {
        var boss=MakeFoe(Enemy.General,V.Zero,false,3600);
        Arrive(boss,Road.General,0);
        ArmEncounter(boss,20,1,6121);
        boss.Plan=boss.Plan with {Bank=bank};
        boss.Post=null;boss.Position=V.Left*13;boss.Angle=0;
        boss.Arrival=boss.Delay=0;foes.Add(boss);
        hero.Position=boss.Position+V.Right*2;
        cameraFocus=RoadView(hero.Position);camera.Position=cameraFocus+Eye;
        return boss;
    }

    // Live step controls. Walking to the selected bank must be enough on
    // its own; spending an early dash back through the water is not.
    void CheckTideFootwork(int bank,bool early)
    {
        const float dt=1/60f;
        ResetSword();ClearField();
        var boss=FloodFixture(bank);
        var dry=V.Back*bank;
        int hits=0,casts=0;
        bool tried=false;
        for(int t=0;t<186 && casts<2;t++)
        {
            var move=t<28?dry:V.Zero;
            bool dashNow=early && !tried && boss.Mark.Bank!=0 && boss.Wind is >0 and <.72f;
            if(dashNow){move=-dry;tried=true;}
            var life=hp;
            Step(dt,move,V.Left,false,false,dashNow?Evade:0);
            if(hp<life)hits++;
            if(boss.Fired)casts++;
        }
        float remaining=PlayerHealth-(early?67:0);
        Demand(casts==2 && tried==early && hits==(early?1:0) && hp==remaining &&
            boss.Mark.Contains(hero.Position)==early && !boss.Breached &&
            (early?boss.OpenTime==0:boss.OpenTime>0),"walking or mistimed tide evasion");
        for(int t=0;t<32;t++)
        {
            var aim=hero.Position.DirectionTo(boss.Position);
            Step(dt,!early && t<10?aim:V.Zero,aim,false,false,!early && t==10?Crush:0);
            Demand(!boss.Fired && hp==remaining,"tide hit a second time");
        }
        if(!early)Demand(Math.Abs(boss.Max-boss.Hp-142.5f)<.01f && boss.OpenTime==0,
            "dry bank did not allow one heavy counter");
        GD.Print($"FLOOD steps bank={bank} early={early} hits={hits} left={hp} counter={boss.Max-boss.Hp}");
    }
}
