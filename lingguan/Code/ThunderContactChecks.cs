using Godot;
using V=Godot.Vector3;
using Card=Bloom.Card;

public partial class Game
{
    // Controlled contact assertions, separate from the actual W3 playback:
    // a fourth input, lethal direct hit and warning arriving mid-fade.
    Foe ThunderDummy(Enemy kind,V delta,float? life=null)
    {
        V goal=hero.Position+delta;
        var f=MakeFoe(kind,goal,false,life);
        Arrive(f);RemoveSeal(f);
        f.Position=goal;f.Arrival=0;f.Delay=f.Stun=90;
        foes.Add(f);
        return f;
    }

    void CheckThunderContacts()
    {
        const float dt=1f/60;
        foreach(bool heavy in new[]{false,true})
        {
            ResetSword();ClearField();
            bloom.Take(Card.Storm);bloom.Take(Card.Resonance);
            // A saved two-contact charge entering this exercise. The
            // swipes answering it below go through the real animation clock.
            bloom.Contact(false,false);bloom.Contact(false,false);
            var front=ThunderDummy(heavy?Enemy.Wolf:Enemy.General,V.Right*1.82f);
            var flank=ThunderDummy(Enemy.Soldier,new V(2.10f,0,3.5f),300);
            var last=ThunderDummy(Enemy.Soldier,new V(4.50f,0,3.5f),300);
            var hits=new List<(int Rank,Foe Foe,float Damage)>();
            void NoteArc(HitEvent h)
            {
                if(h.Attack==null)hits.Add((sword.Rank,h.Victim,h.Damage));
            }
            Hit+=NoteArc;
            try
            {
                for(int t=0;t<95;t++)
                {
                    Step(dt,V.Zero,V.Right,!heavy,false,t==0 && heavy?Crush:0,V.Right);
                    if(sword.Contact && sword.Rank==4)break;
                }
            }
            finally {Hit-=NoteArc;}
            Demand(sword.Contact && sword.Rank==4 && sword.Heavy==heavy,"clock did not commit the expected strong stroke");
            Demand(hits.All(h=>h.Damage==34),"missing inherited +10 even without extra recipient");
            var strong=hits.Where(h=>h.Rank==4).Select(h=>h.Foe).ToArray();
            if(heavy)
                Demand(front.Hp<=0 && bloom.Sparks==0 && strong.SequenceEqual(new[]{flank,last}),
                    "lethal K lost its legal nearby fallback or paid the corpse");
            else
            {
                Demand(hits.Where(h=>h.Rank==1).Select(h=>h.Foe).SequenceEqual(new[]{front,flank}),
                    "normal first strike should retain the old two-target cap and +10");
                Demand(strong.SequenceEqual(new[]{front,flank,last}),"true fourth strike did not relay exactly once");
            }
            GD.Print($"THUNDER CONTACT PASS strong={(heavy?"lethal-K":"fourth")} ranks={string.Join(",",hits.Select(h=>h.Rank))} dealt={bloom.BoltDamage}");
        }
    }

    void CheckRelayPriority()
    {
        ResetSword();ClearField();
        var mage=ThunderDummy(Enemy.Mage,new V(5,0,-2));
        V from=hero.Position+new V(2,0,1), to=from+V.Right*4.4f;
        int baseline=effects.Count;
        bool oldVerifying=swordVerifying, oldSimple=simple;
        swordVerifying=false;simple=false;
        try
        {
            BloomTrace(from,to,1,relay:true);
            var tail=effects.Skip(baseline).ToArray();
            Demand(tail.Length==4 && tail.All(x=>x.Node is MeshInstance3D m &&
                m.Mesh.SurfaceGetMaterial(0).RenderPriority==-2),"relay missing its low-priority same-frame brush");
            // The warning touches a quarter of the link, not the feet,
            // end, or midpoint sampled by ordinary BloomTrace().
            BeginThreat(mage,from+V.Right*.79f+V.Back*1.78f,1);
            Demand(mage.Warning!=null && RelayCrossesWarning(from,to),"arc can cross a live red zone");
            BloomTrace(from,to,1,relay:true);
            Demand(effects.Count==baseline+tail.Length,"red zone did not suppress a new extra link");
            foreach(var e in tail)e.Update(.125f);
            Demand(tail.All(e=>!e.Node.Visible),"extra link stayed over a newly started warning");
            mage.Wind=0;mage.Warning?.QueueFree();mage.Warning=null;
            simple=true;
            BloomTrace(from,to,1,relay:true);
            Demand(effects.Count==baseline+tail.Length,"low FX unexpectedly drew an extra link");
        }
        finally {swordVerifying=oldVerifying;simple=oldSimple;}
        GD.Print("THUNDER WARNING PASS clean air / active danger / later danger / low FX");
    }
}
