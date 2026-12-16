using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // --road-check only: proof must come through the real release callback.
    // No harness positions or health overrides are available to FrostPilot.
    void CheckCloseBlade()
    {
        const float dt=1f/60;
        int samples=0;
        for(int d=0;d<8;d++)
        for(int rank=1;rank<=4;rank++)
        {
            ResetSword();
            V ray=WindRay(d);
            V side=new(-ray.Z,0,ray.X);
            int at=rank switch {1=>4,2=>18,3=>36,_=>54};
            int press=rank switch {1=>0,2=>14,3=>32,_=>48};
            int i=0;
            foreach(var f in foes)
            {
                f.Arrival=0;f.Stun=f.Delay=100;
                f.Position=new V(2+i++*2,0,-4);
            }
            var front=foes[0];var rear=foes[2];var flank=foes[3];
            for(int t=0;t<at;t++)
            {
                if(t==press)
                {
                    front.Position=hero.Position+ray*.89f;
                    rear.Position=hero.Position-ray*.89f;
                    flank.Position=hero.Position+side*.89f;
                }
                if(t==at-1 && d%2!=0)
                {
                    // A turning player absorbs a genuine earlier enemy release.
                    BeginThreat(rear,hero.Position,dt*.5f);
                }
                Step(dt,V.Zero,t==press?ray:-ray,true,false,0);
                Demand(front.Hp==front.Max && rear.Hp==rear.Max &&
                    flank.Hp==flank.Max,"damage before committed release");
            }
            if(d%2!=0)Demand(hp==PlayerHealth-16 && bruise>0,"missing interruption fixture");
            Step(dt,V.Zero,-ray,true,false,0);
            Demand(sword.Contact && sword.Rank==rank && loom!.Action==Cuts[rank] &&
                facing.Dot(ray)>.999f && loom.Face==LoomStage.Heading(ray),"mid-cut aim rebound");
            Demand(front.Hp<front.Max && rear.Hp==rear.Max,"close blade hit the wrong side "+d+" / "+rank);
            Demand((flank.Hp<flank.Max)==(rank<3),"return and final cuts must stay inside their shoulders");
            Demand(stroke.Count==(rank<3?2:1),"side contact duplicated");
            Demand(stroke.Point.DistanceTo(hero.Position)<=.91f,"close glint overshoot");
            samples++;
        }
        // Hold forward under the same stationary, committed General. Crossing
        // his foot axis before release leaves the opponent behind the blade.
        foreach(float start in new[]{.63f,1.48f})
        {
            ResetSword();ClearField();
            Spawn(Enemy.General);
            var f=foes.Single();f.Arrival=0;f.Position=hero.Position+V.Right*start;
            BeginThreat(f,hero.Position,.87f);
            var anchor=f.Mark;
            for(int i=0;i<=16;i++)Step(dt,V.Right,V.Right,i>=12,false,0);
            float remaining=f.Position.X-hero.Position.X;
            Demand(f.Mark==anchor && f.Wind>0 && sword.Contact,"boss mark moved or contact late");
            Demand((remaining>0)==(start>1) && Math.Abs(remaining)>.17f,"not across the planned axis");
            Demand((f.Hp<f.Max)==(remaining>0),"boss hit after crossing through");
            if(remaining>0)Demand(stroke.Point.X>hero.Position.X,"close spark appeared behind hero");
        }
        GD.Print($"REACH PASS {samples} octant/stroke sets, interrupted turns and both sides of boss axis");
    }
}
