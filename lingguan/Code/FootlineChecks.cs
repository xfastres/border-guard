using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Headless rehearsal only. Use real Step, including Advance, crowd
    // resolution, and sorting. A shot surviving Advance alone is insufficient:
    // the solver runs between the wound and the rendering pose.
    void CheckFootline()
    {
        const float dt=1f/60;
        int cases=0;
        var attacks=new (Enemy Kind,int Pattern,float Tell,float Loss)[] {
            (Enemy.Soldier,0,.52f,16), (Enemy.Wolf,0,.52f,16),
            (Enemy.Mage,0,1.12f,23), (Enemy.General,0,.87f,67),
            (Enemy.General,2,1.04f,67)
        };
        foreach(var (kind,pattern,tell,loss) in attacks)
        foreach(bool safe in new[]{false,true})
        foreach(bool first in new[]{false,true})
        {
            ResetSword();
            ClearField();
            Spawn(kind);Spawn(Enemy.Soldier);
            var attacker=foes[0];var peer=foes[1];
            if(!first)foes.Reverse();
            foreach(var mob in foes)
            {
                RemoveSeal(mob);
                mob.Arrival=0;mob.Life=1;mob.Delay=8;
                mob.Node.Show();mob.Body.Show();
            }
            peer.Stun=5;
            var center=Outpost;
            attacker.Pattern=pattern;attacker.Angle=0;
            attacker.Position=center;
            peer.Position=center+V.Back*2.65f;
            bool circle=Circle(attacker);
            BeginThreat(attacker,center+V.Right*(safe && circle?Range(attacker)+.3f:1.08f),tell);
            var mark=attacker.Mark;
            var foot=center+(safe && !circle?V.Left*.23f:V.Zero);
            hero.Position=foot;
            Demand(mark.Contains(foot)!=safe,"bad release fixture");
            int ticks=0;
            while(attacker.Wind>0 && ticks++<72)
            {
                // A second body crowded into the release, in either solver
                // order. This stress fixture is never used for the movie.
                if(attacker.Wind<=dt)peer.Position=center+V.Back*.23f;
                Step(dt,V.Zero,V.Right,false,false,0);
                Demand(hero.Position==foot && attacker.Position==center &&
                    attacker.Mark==mark,"solver moved the committed blow");
                if(attacker.Wind>0)Demand(!attacker.Fired && hp==PlayerHealth,"early hit");
            }
            float life=PlayerHealth-(safe?0:loss);
            Demand(attacker.Fired && attacker.Pattern==pattern+1 && hp==life,
                "wrong victim, release or damage");
            Demand(attacker.Body.Position==V.Zero && peer.Position.DistanceTo(center)>.24f,
                "displaced drawing or frozen second actor");
            if(kind==Enemy.Soldier)Demand(attacker.Blade?.Cell==20,"guard missed release pose");
            if(kind==Enemy.Wolf)Demand(attacker.Coat?.Cell==20,"wolf missed release pose");
            Step(dt,V.Zero,V.Right,false,false,0);
            Demand(!attacker.Fired && hp==life && attacker.Position.DistanceTo(center)>.01f,
                "held into recovery or damaged twice");
            cases++;
        }
        GD.Print($"FOOTLINE PASS {cases} crowded shots, both orders, inside and outside, recovery unpinned");
    }
}
