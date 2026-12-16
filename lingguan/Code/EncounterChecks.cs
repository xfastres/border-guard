using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // --road-check. Use real posed enemies, warning meshes, damage and movement.
    // No altered player DPS, synthetic collision callback, or hidden second hit.
    void CheckEncounterTactics()
    {
        ResetSword();
        ClearField();
        const float dt=1/60f;
        camera.Position=Eye;
        Foe Put(Enemy kind,int battle,int slot,int seed)
        {
            int region=(battle-1)/10;
            var f=MakeFoe(kind,V.Zero,false,EncounterHealth(kind,battle,region,slot));
            Arrive(f,Road.Watch,slot);
            ArmEncounter(f,battle,region,seed);
            var post=f.Position;
            Advance(f,dt);Hurt(f,1,V.Right);
            Demand(post==f.Position && f.Wind==0 && f.Hp==f.Max && f.Life==0,
                "posted company started fighting");
            f.Post=null;f.Arrival=f.Delay=0;
            f.Position=V.Zero;f.Angle=0;
            foes.Add(f);
            return f;
        }

        int fired=0,openings=0;
        var roles=new HashSet<EnemyRole>();
        foreach(var kind in new[]{Enemy.Wolf,Enemy.Soldier,Enemy.Mage,Enemy.General})
        foreach(int battle in new[]{10,20,30})
        foreach(int seed in new[]{0,1})
        foreach(bool dodgeOut in new[]{false,true})
        {
            var f=Put(kind,battle,0,seed);
            roles.Add(f.Plan.Role);
            f.Pattern=seed;
            hp=PlayerHealth;invulnerable=0;protection=Protection.None;
            hero.Position=V.Right*(f.Boss?2f:kind==Enemy.Mage?4f:1.1f);
            gait=V.Zero;
            Advance(f,dt);
            var m=f.Mark;
            var recovery=f.Intent.Rest;
            Demand(f.Wind>.39f && m.Contains(hero.Position) && m.Contains(m.Center) &&
                !m.Contains(m.Center+m.Forward*(m.Radius+.002f)) && m.Radius<=Range(f),
                "counterplay/geometry window");
            Demand(f.Warning?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial paint &&
                f.Warning.Position==m.Center+V.Up*.010f &&
                (float)paint.GetShaderParameter("half_arc")==m.HalfArc &&
                (float)paint.GetShaderParameter("radius")==m.Radius,
                "warning disagrees with the committed footprint");

            // A phase change and a hard turn during the wind-up must NOT retarget.
            f.Hp=f.Max*.41f;
            gait=V.Forward*Speed;
            if(dodgeOut)hero.Position=m.Center+m.Forward*(m.Radius+.06f);
            for(int i=0;i<90 && !f.Fired;i++)
            {
                Demand(hp==PlayerHealth,"hit before release");
                Advance(f,dt);
                Demand(f.Mark==m && f.Position==V.Zero,"turn or phase dragged the committed ink");
            }
            Demand(f.Fired && f.Warning==null && f.Delay>=recovery &&
                   (dodgeOut?hp==PlayerHealth:hp<PlayerHealth),"missing/phantom release");
            fired++;
            if(f.OpenTime>0)
            {
                Demand(dodgeOut,"normal hit opened counter reward");
                float life=f.Hp;
                Hurt(f,2,V.Right);
                Demand(f.OpenTime>0,"passive damage spent counter reward");
                Hurt(f,8,V.Right,Light);
                Hurt(f,8,V.Right,Light);
                Demand(f.OpenTime==0 && Math.Abs(f.Hp-(life-20))<.001f,
                    "counter reward must boost one physical hit only");
                openings++;
            }
            ClearField();
        }
        Demand(roles.Count==7 && fired==48 && openings>=6,"campaign roles or counter windows missing");

        // Intercept a steady runner, never chase a player after commitment.
        var seer=Put(Enemy.Mage,18,0,0);
        hero.Position=V.Right*3;hp=PlayerHealth;gait=V.Left*Speed;
        Advance(seer,dt);
        var predicted=seer.Mark;
        Demand(seer.Plan.Role==EnemyRole.Seer && !predicted.Contains(hero.Position) &&
            predicted.Contains(hero.Position+gait*seer.WindLength),"running through every omen is free");
        gait=V.Right*Speed;
        while(seer.Wind>0)Advance(seer,dt);
        Demand(seer.Mark==predicted && hp==PlayerHealth && seer.OpenTime>0,"seer dragged a committed mark");
        ClearField();
        // Same posted actors: the flank moves while its front rank advances,
        // and is immediately vulnerable if the player goes to meet it.
        hero.Position=gait=V.Zero;
        var front=Put(Enemy.Wolf,3,0,0);front.Position=V.Left*3.7f;
        var scout=Put(Enemy.Soldier,3,2,0);
        scout.Position=V.Left*8.4f;
        var from=scout.Position;
        for(int i=0;i<40;i++)Advance(scout,dt);
        Demand(scout.Position.Length()>6.7f && Math.Abs(scout.Position.Z-from.Z)>.65f &&
            scout.GaitTravel.Length()>0 && scout.Wind==0,"rear rank charging into the lead");
        Hurt(scout,8,V.Left,Light);
        Demand(scout.Hp==scout.Max-8,"wing hidden damage immunity");
        front.Hp=0;
        var range=scout.Position.Length();
        for(int i=0;i<60;i++)Advance(scout,dt);
        Demand(scout.Position.Length()<range-1.25f,"flank waiting on a dead vanguard");
        ClearField();
        // Reservations are based on release time, not just on start time.
        var first=Put(Enemy.Mage,18,0,0);
        var second=Put(Enemy.Wolf,18,1,0);
        var third=Put(Enemy.Soldier,18,2,0);
        first.Position=V.Right*4;second.Position=V.Left;third.Position=V.Back;
        first.WindLength=1;first.Wind=.51f;
        Demand(!CanCommit(second,.48f),"two threats can resolve on top of one another");
        first.Wind=.06f;
        Demand(CanCommit(second,.53f),"different pressure lanes blocked each other");
        second.WindLength=.8f;second.Wind=.51f;
        Demand(!CanCommit(third,.95f),"third simultaneous floor mark");
        // Stationary player, live clocks and crowd solver. No boosted life,
        // altered attack values, or invulnerability. Check that a seven-body
        // group pressures earlier without stacking unwinnable deadlines.
        int Pressure(int battle,params Enemy[] lineup)
        {
            ResetSword();
            ClearField();
            hero.Position=cameraFocus=V.Zero;camera.Position=Eye;
            for(int i=0;i<lineup.Length;i++)
            {
                var f=Put(lineup[i],battle,i,3);
                float direction=Mathf.Tau*i/lineup.Length;
                f.Position=Flat(direction)*(f.Kind==Enemy.Mage?6.3f:3.6f);
                f.Angle=direction+Mathf.Pi;
                f.Arrival=.44f+.12f*i;
            }
            int peak=0,last=-120,minGap=120,attacks=0,tick=0;
            while(phase==Phase.Battle && tick++<50*60)
            {
                Step(dt,V.Zero,V.Right,false,false,0);
                peak=Math.Max(peak,foes.Count(f=>f.Wind>0));
                foreach(var f in foes)
                {
                    if(!f.Fired)continue;
                    Demand(f.Mark.Round || f.Position==f.Mark.Center,"moving release in crowd");
                    minGap=Math.Min(minGap,tick-last);
                    last=tick;attacks++;
                }
            }
            Demand(hp<=0 && attacks>0 && peak<=(battle<4?1:2) &&
                   minGap>=20 && tick>=60*7,"unreadable or inert company");
            GD.Print($"TACTICS company={battle} idle_ticks={tick} attacks={attacks} peak={peak} min_gap={minGap}");
            return tick;
        }
        int early=Pressure(1,Enemy.Wolf,Enemy.Wolf,Enemy.Soldier);
        int late=Pressure(25,Enemy.Mage,Enemy.Soldier,Enemy.Wolf,Enemy.Soldier,Enemy.Soldier,Enemy.Wolf,Enemy.Wolf);
        Demand(late<early,"late group does not pressure the player");
        ResetSword();
        CheckFirstHunt();
        GD.Print($"TACTICS PASS roles={roles.Count} releases={fired} counter_windows={openings} pressure_slots=2");
    }
}
