using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Fixed-step input on the game's own pose, not a parallel animation.
    void CheckNorthChamber()
    {
        const float dt=1f/60;
        var rig=loom!;
        var aim=new V(.19f,0,-.98f).Normalized();
        float worst=0;
        int seen=0;
        foreach(bool held in new[]{true,false})
        {
            ResetSword();
            foreach(var f in foes){f.Arrival=100;f.Stun=100;}
            var taps=new[]{0,12,30,46};
            var contacts=new List<int>(4);
            float high=0f;
            for(int t=0;t<=55;t++)
            {
                if(!held && taps.Contains(t))CaptureBlade(Cut,aim);
                var input=ReadBattleAim(held,false,false,aim,queued);
                queued=0;
                Step(dt,V.Zero,input.Aim,input.Held,false,input.Commands,input.Gesture,input.HeavyGesture);
                float edge=(rig.Tip-rig.Hand).Angle();
                if(rig.Action=="attack3")high=edge;
                if(rig.Action=="attack4" && rig.SampleTime<=rig.Marks[3].Draw+dt*.58 && !sword.Contact)
                {
                    Demand(rig.Face==LoomStage.Look.Up && Math.Abs(rig.Tip.DistanceTo(rig.Hand)-110)<.18f,
                        "north handoff lost its heading or stretched the blade");
                    worst=Math.Max(worst,MathF.Abs(Mathf.AngleDifference(high,edge)));
                    seen++;
                }
                if(sword.Contact)contacts.Add(t);
            }
            Demand(contacts.SequenceEqual(new[]{4,18,36,54}),"north handoff changed the held/tap hit clock");
        }
        Demand(seen>=4 && worst<.32f,"the north guard snapped sideways before committing the last cut");
        foreach(bool explicitHeavy in new[]{false,true})
        {
            ResetSword();
            foreach(var f in foes){f.Arrival=100;f.Stun=100;}
            for(int t=0;t<=48;t++)
                Step(dt,V.Zero,aim,true,false,explicitHeavy && t==46?Crush:0);
            Demand(sword.Started && sword.Rank==4 && sword.Heavy==explicitHeavy &&
                rig.HoldsNorthGuard!=explicitHeavy,"an explicit heavy borrowed the linked north guard");
            if(explicitHeavy)continue;
            Step(dt,V.Zero,aim,false,false,Evade);
            Demand(!rig.HoldsNorthGuard && rig.Action=="dash" && !sword.Contact,
                "the interrupted guard survived the dodge");
            for(int t=0;t<12;t++)Step(dt,V.Zero,aim,false,false,0);
            Step(dt,V.Zero,aim,false,false,Crush);
            Demand(sword.Heavy && sword.Started && !rig.HoldsNorthGuard,
                "a fresh heavy started from an interrupted guard");
        }
        foreach(bool turned in new[]{false,true})
        {
            ResetSword();
            foreach(var f in foes){f.Arrival=100;f.Stun=100;}
            for(int t=0;t<=48;t++)
                Step(dt,V.Zero,turned && t>=48?V.Right:aim,turned || t<37,false,0);
            if(!turned)
            {
                Demand(rig.Action=="idle" && !rig.HoldsNorthGuard,"a released chain retained the north guard");
                Step(dt,V.Zero,aim,false,false,Cut);
            }
            Demand(sword.Started && sword.Rank==4 && !rig.HoldsNorthGuard,
                "a new heading or a fresh fourth cut used the linked north guard");
        }
        GD.Print(FormattableString.Invariant(
            $"LOOM CHAMBER guards={seen} reversal_deg={Mathf.RadToDeg(worst):F2} cancel=1 crush=2 branches=2"));
    }
}
