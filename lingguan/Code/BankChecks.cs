using Godot;
using V=Godot.Vector3;

public partial class Game
{
    bool bankTake,bankAdvance;
    static V BankStride(int tick,bool advance)=>advance && tick is >=40 and <=55 ? V.Right : V.Zero;
    const int BankCast=63;

    // Only the optional real-journey A/B recordings use these commands.
    // Both deliberately save E at the outpost, decline the merchant and
    // walk in through the normal gate. Neither changes positions or stats.
    void BankPilot(float dt)
    {
        int n=roadAge+1;
        var move=BankStride(n,bankAdvance);
        int button=n==BankCast ? Skill : 0;
        Step(dt,move,V.Right,false,false,button);
        if(swordTape && !wallPass)GD.Print(FormattableString.Invariant(
            $"BANK t={clockTick} n={n} walk={move.X:0} key={button} x={hero.Position.X:F4} z={hero.Position.Z:F4} left={foes.Count}"));
    }

    // Headless transaction tests. Separate reset of each chamber is confined
    // to --road-check; each actual film starts at the outpost with zero gold.
    void CheckCinderBank()
    {
        const float dt=1f/60;
        int blank=0,stood=0,close=0,late=0,resolve=0;
        foreach(bool escort in new[]{false,true})
        foreach(int input in new[]{0,1,2,3})
        {
            ResetSword();
            if(escort)
            {
                Disband(foes);
                hero.Position=Fork;
                RoadPack(Road.Escort);
            }
            var spirit=foes.Single(q=>q.Kind==Enemy.Mage);
            var camp=road;
            Demand(foes.Count==5 && spirit.Home.DistanceTo(hero.Position)>7.75f &&
                spirit.Home.DistanceTo(hero.Position)<8.25f,"wrong bank or displaced spirit");
            int end=input==0 ? 1 : input==3 ? 90 : BankCast;
            int direction=escort?1:-1;
            for(int n=1;n<=end;n++)
            {
                var move=BankStride(n,input==2)*direction;
                Step(dt,move,V.Right*direction,false,false,n==end ? Skill:0);
            }
            Demand(skillUses==1 && hp==PlayerHealth && paidDrops==kills && gold==4*kills,
                "unexpected strike, loot or skill during approach");
            if(input==0)
            {
                Demand(kills==0 && road==camp && foes.All(q=>q.Arrival>0),
                    "early E landed during the alert");
                blank++;
            }
            else if(input==2)
            {
                Demand(kills==5 && foes.Count==0 && road==(escort?Road.Arch:Road.Stall),
                    "approach did not preserve an earned five-hit E");
                close++;
            }
            else
            {
                Demand(kills==4 && road==camp && foes.Count==1 && foes[0]==spirit &&
                    spirit.Hp==spirit.Max,"stationary E bypassed the outward spell");
                if(input==1)stood++;else late++;
                bool warned=false;
                for(int n=0;n<104 && !spirit.Fired;n++)
                {
                    if(spirit.Wind>0)
                    {
                        warned=true;
                        Demand(spirit.Mark.Round && spirit.Mark.Contains(hero.Position) &&
                            spirit.Position.DistanceTo(hero.Position)>6.7f &&
                            spirit.Position.DistanceTo(hero.Position)<7.8f,
                            "caster did not occupy the real gap between the two reaches");
                    }
                    Step(dt,V.Zero,V.Right*direction,false,false,0);
                }
                Demand(warned && spirit.Fired && hp==PlayerHealth-23,
                    "leftover caster was cosmetic or failed to release");
                resolve++;
            }
        }
        GD.Print($"LOOM BANK blank={blank} still={stood} step={close} late={late} release={resolve}");
        ResetSword();
    }
}
