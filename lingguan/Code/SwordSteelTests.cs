using Godot;
using V = Godot.Vector3;

public partial class Game
{
    void CheckSteel()
    {
        const float dt=1/60f;
        // The same route, facing and clock must yield no burst on a miss,
        // one grounded finisher on a connection, and no duplicate while held.
        duel=true;
        foreach(bool miss in new[] {true,false})
        {
            ResetSword();
            var target=foes.Single();
            target.Arrival=0;
            target.Position=V.Back*(miss?6f:2.23f);
            target.Angle=Mathf.Pi*.5f;
            target.Delay=200;target.Stun=200;
            V expected=target.Position-V.Back*Pad(target)*.60f;
            float hp0=target.Hp;
            int release=0,pulses=0;
            for(int i=0;i<148;i++)
            {
                Step(dt,V.Zero,V.Back,true,false,0);
                if(!sword.Contact)
                {
                    Demand(stroke.Rank==0,"stale contact on a later tick");
                    continue;
                }
                int rank=++release;
                Demand(stroke.Rank==rank && stroke.Frame==sword.Frame,"mark off authored pose");
                Demand(stroke.Count==(miss?0:1),"wrong contact count");
                Demand(impactTicks==(miss?0:rank==3?3:2),"wrong stop duration");
                if(!miss)Demand(stroke.Point.DistanceTo(expected)<.0001f,"ground burst missed the target");
                if(stroke.Ground)pulses++;
            }
            int impacts=Played(Cue.Hide)+Played(Cue.Turn)+Played(Cue.Finish);
            Demand(Played(Cue.Cross)==1 && Played(Cue.Rise)==1 && Played(Cue.Drop)==1,
                "a missing or repeated travel cue");
            Demand(impacts==(miss?0:3) && Played(Cue.Scale)==(miss?0:3),
                "armour or body sound on the wrong contact");
            Demand(release==3 && pulses==(miss?0:1),"impact on a whiff or missing finish");
            Demand(hp0-target.Hp==(miss?0:Light.Damage+52+94),"light chain damage changed");
            GD.Print($"SWORD steel miss={miss} trail={release} grounded={pulses} hp={hp0}->{target.Hp}");
        }
        ResetSword();
        var boss=foes.Single();boss.Arrival=0;
        boss.Position=V.Right*1.83f;boss.Delay=boss.Stun=100;
        for(int t=0;t<=17;t++)Step(dt,V.Zero,V.Right,false,false,t==0?Crush:0);
        Demand(boss.Hp==BossHealth-114 && stroke.Heavy && stroke.Ground,"heavy distinction");
        Demand(Played(Cue.Press)==1 && Played(Cue.Heavy)==1 && Played(Cue.Scale)==1,
            "heavy shares the wrong layer");
        ResetSword();
        Step(dt,V.Zero,V.Back,false,false,Cut);
        Step(dt,V.Right,V.Right,false,false,Evade);
        for(int i=0;i<35;i++)Step(dt,V.Zero,V.Back,false,false,0);
        Demand(Played(Cue.Cross)==0 && Played(Cue.Hide)==0 && Played(Cue.Dodge)==1,
            "pre-release cancellation emitted a hit");
        GD.Print("SWORD score held=3 whiff=0 heavy=1 pre-cancel=0");
        duel=false;ResetSword();
    }
}
