using Godot;
using V=Godot.Vector3;

public partial class Game
{
    void CheckRain()
    {
        const float dt=1f/60;
        bool old=simple, digits=figures;
        int probes=0,cases=0,empty=0,edges=0;
        Foe Place(Enemy kind,V pin,bool arriving=false)
        {
            Spawn(kind);
            var f=foes[^1];
            f.Position=pin;f.Delay=99;
            if(!arriving)
            {
                RemoveSeal(f);
                f.Arrival=0;f.Node.Show();f.Body.Show();
            }
            return f;
        }
        void Fresh()
        {
            ResetSword();ClearField();hero.Position=V.Zero;
            Demand(!raining && !shelter.Quad.Visible && !falls.Any(p=>p.Quad.Visible),
                "prior rain leaked across a new route");
        }
        foreach(bool quiet in new[]{false,true})
        {
            simple=quiet;figures=!quiet;
            foreach(bool dodge in new[]{false,true})
            {
                Fresh();
                var wolf=Place(Enemy.Wolf,V.Left*3);
                var spirit=Place(Enemy.Mage,V.Back*3);
                var inside=Place(Enemy.General,V.Right*6.69f);
                var outside=Place(Enemy.Soldier,V.Left*6.71f);
                var pending=Place(Enemy.Soldier,V.Forward*4,true);
                Step(dt,V.Zero,V.Right,false,false,Skill);
                Demand(skillCd==7 && skillUses==1 && protection==Protection.Skill && invulnerable==.18f &&
                    shelter.Quad.Visible && rainTotal==65+105+128 && paidDrops==3 && kills==2 &&
                    wolf.Hp==65-128 && spirit.Hp==105-128 && inside.Hp==inside.Max-128 &&
                    outside.Hp==outside.Max && pending.Hp==pending.Max,
                    "wrong cast, late/extra victim, or display used lethal overkill as health lost");
                var ordinals=new[]{wolf.Ordinal,spirit.Ordinal,inside.Ordinal};
                Demand(falls.Take(paidDrops).All(c=>c.Quad.Visible) &&
                    falls.Take(paidDrops).Select(c=>c.Ordinal).SequenceEqual(ordinals) &&
                    falls.Skip(paidDrops).All(c=>!c.Quad.Visible),"missing, stale or duplicated impact");
                for(int n=1;n<=13;n++)
                {
                    Step(dt,V.Zero,V.Right,false,false,dodge && n==1 ? Evade : Skill);
                    bool active=!dodge && n<=10;
                    Demand(shelter.Quad.Visible==active && skillUses==1 && paidDrops==3 &&
                        falls.Count(c=>c.Quad.Visible)==(n<=11?3:0),
                        "rain was refreshed by cooldown input, a dodge, or stale guard");
                    var before=(skillCd,invulnerable,protection,paidDrops,rainTotal,inside.Hp,hp);
                    SampleRain(loom!,dt*.53f,false);
                    Demand(before==(skillCd,invulnerable,protection,paidDrops,rainTotal,inside.Hp,hp),
                        "rain projection mutated gameplay");
                    probes++;
                }
                cases++;
            }
            Fresh();
            var far=Place(Enemy.Soldier,V.Left*7);
            Step(dt,V.Zero,V.Right,false,false,Skill);
            Demand(skillUses==1 && paidDrops==0 && rainTotal==0 && far.Hp==far.Max &&
                shelter.Quad.Visible && !falls.Any(c=>c.Quad.Visible),"empty ward painted a collision");
            empty++;

            // 1.04 s is 63 ticks. Finish one actual General release on each
            // side of the ward's last protected step, never set hero HP back.
            foreach(bool protectedHit in new[]{false,true})
            {
                Fresh();
                var boss=Place(Enemy.General,V.Right*3.7f);
                boss.Pattern=2;
                BeginThreat(boss,hero.Position,1.04f);
                int press=protectedHit?53:52;
                var original=boss.Mark;
                for(int n=1;n<=63;n++)
                {
                    Step(dt,V.Zero,V.Right,false,false,n==press?Skill:0);
                    Demand(boss.Mark==original && boss.Fired==(n==63) &&
                        hp==(n==63&&!protectedHit?333:400),"ward changed a warning, release or health");
                }
                Demand(shelter.Quad.Visible==protectedHit && original.Contains(hero.Position) &&
                    paidDrops==1 && rainTotal==128 && boss.Hp==boss.Max-128,
                    "guard sign outlived protection, or rain paid the wrong target");
                edges++;
            }
        }
        GD.Print($"LOOM RAIN casts={cases} empty={empty} edges={edges} projected={probes}");
        simple=old;figures=digits;ResetSword();
    }
}
