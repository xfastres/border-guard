// Plain .NET so the same state machine is exercised by Godot and Tests/check-bloom.py.
// A contact is one successful swing, not one hit per target, effect or damage event.
internal sealed class Bloom
{
    internal enum Card
    {
        Jade,Storm,Lantern,
        Gather,Return,Cull,Flare,Reed,Ripple,Ferry,Grace,Resonance,Whet,
        Crane,Moon,Breath,Twin,Deluge,Ember,Torrent,Tea
    }
    internal enum Vow { Focus=0, Spread=1, Plain=2 }
    internal readonly record struct Pulse(bool Lightning,bool Shard,bool Crane,int Recovery);

    readonly int[] ranks=new int[(int)Card.Tea];
    public int this[Card card]=>card==Card.Tea ? 0 : ranks[(int)card];
    public int School {get;private set;}=-1;
    public int Sparks {get;private set;}
    public int Charge {get;private set;}
    public bool Primed {get;private set;}
    int petals,heals;
    public int Tier {get;private set;}
    public const float PlainRadius=6.7f;
    public Vow Opening {get;}
    public static bool AllowsVow(int tier,Vow vow)=>vow==Vow.Plain || tier>=1 && (vow is Vow.Focus or Vow.Spread);
    public Bloom(int tier=0,Vow vow=Vow.Plain)
    {
        if(!AllowsVow(tier,vow))throw new ArgumentOutOfRangeException(nameof(vow));
        Tier=tier;
        Opening=vow;
    }
    public float RainRadius=>Opening switch {Vow.Focus=>4.7f,Vow.Spread=>8.2f,_=>PlainRadius};
    public int RainPercent=>Opening switch {Vow.Focus=>128,Vow.Spread=>78,_=>100};

    public int Price(Card card,int battle)
    {
        if(card==Card.Tea || battle is 1 or 10 or 20)return 0;
        // New techniques stay in reach; specializing spends saved silver.
        // The same quote feeds the card, lock and transaction.
        int regional=battle<10 ? 12 : battle<20 ? 16 : 20;
        return regional+10*this[card];
    }

    // No draw-order dependency on combat, UI refresh or prior choices rejected.
    public Card[] Deal(int seed,int battle)
    {
        if(battle==1)return [Card.Jade,Card.Storm,Card.Lantern];
        if(battle==10)return [Card.Crane,Card.Moon,Card.Breath];
        if(battle==20)return [Card.Twin,Card.Deluge,Card.Ember];
        var available=Enumerable.Range((int)Card.Gather,(int)Card.Crane-(int)Card.Gather)
            .Select(i=>(Card)i).Where(c=>this[c]<3).ToList();
        // At most 26 normal rewards versus 30 ranks, so two distinct choices
        // always remain. A malformed checkpoint must not bypass the pool bound.
        if(available.Count<2)throw new InvalidOperationException("Insufficient bloom choices");
        var draw=new Random(unchecked(seed*317+7919*battle));
        var first=available[draw.Next(available.Count)];
        available.Remove(first);
        var second=available[draw.Next(available.Count)];
        if(battle==2 && Tier>=1)first=Card.Torrent;
        return [first,second,Card.Tea];
    }

    public void Take(Card card)
    {
        heals=0;
        if(card==Card.Tea)return;
        ranks[(int)card]++;
        if((int)card<3)School=(int)card;
    }

    public int BladeBonus(bool heavy)
        =>(heavy ? 16*this[Card.Reed]+48*this[Card.Twin] : 3*this[Card.Whet])
        +(Primed ? 18*this[Card.Return] : 0);
    public int RainDamage=>((128+Charge*(8*(this[Card.Gather]+this[Card.Torrent])+
        (School==2 ? 24+12*this[Card.Resonance] : 0))+76*this[Card.Deluge])*RainPercent+50)/100;
    public int BoltDamage=>24+(School==1 ? 10*this[Card.Resonance] : 0);
    public bool StormRelay(bool heavy,bool final)=>School==1 && this[Card.Resonance]>0 && (heavy || final);
    public float RainRecovery=>.5f*this[Card.Ripple];
    public float RainCooldown=>7f-1.6f*this[Card.Moon]-(Tier>=4 ? .45f : 0);
    public int RestHealth=>Tier>=2 ? 55 : 40;
    public int CampHealth=>16*this[Card.Breath];

    public Pulse Contact(bool heavy,bool final,bool canArc=true)
    {
        Primed=false;
        bool strong=heavy || final;
        // A finishing blow may leave no legal target for the bolt. Stay
        // visibly armed across travel rather than discharging into a corpse.
        bool bolt=School==1 && Sparks==2 && canArc;
        if(School==1)Sparks=bolt ? 0 : Math.Min(2,Sparks+1);
        bool shard=this[Card.Flare]>0 && ++petals>=5;
        if(shard)petals=0;
        if((strong || this[Card.Torrent]!=0) && (School==2 || this[Card.Gather]>0 || this[Card.Torrent]>0))
            Charge=Math.Min(3,Charge+1);
        int recovery=0;
        if(strong && heals<2 && this[Card.Grace]>0)
        {
            recovery=3*this[Card.Grace];
            heals++;
        }
        return new(bolt,shard,strong && this[Card.Crane]>0,recovery);
    }

    public void ReleaseRain(int hits)
    {
        if(hits<=0)return;
        Charge=0;
        Primed=this[Card.Return]>0;
    }

    public string Encode()=>string.Join("|","1",Tier,School,Sparks,Charge,Primed?1:0,petals,heals,
        string.Join(",",ranks));
    public static Bloom? Decode(string text,Vow vow=Vow.Plain)
    {
        var items=text.Split('|');
        if(items.Length!=9 || items[0]!="1")return null;
        int[] a=new int[7];
        for(int i=0;i<a.Length;i++)if(!int.TryParse(items[i+1],out a[i]))return null;
        if(a[0] is <0 or >4 || a[1] is <-1 or >2 || a[2] is <0 or >2 ||
           a[3] is <0 or >3 || a[4] is <0 or >1 || a[5] is <0 or >4 || a[6] is <0 or >2)return null;
        if((a[1]!=1 && a[2]!=0) || !AllowsVow(a[0],vow))return null;
        var run=new Bloom(a[0],vow){School=a[1],Sparks=a[2],Charge=a[3],Primed=a[4]!=0,petals=a[5],heals=a[6]};
        var raw=items[8].Split(',');
        if(raw.Length!=run.ranks.Length)return null;
        for(int i=0;i<raw.Length;i++)
        {
            if(!int.TryParse(raw[i],out int rank) || rank<0 ||
               rank>(i>=(int)Card.Gather && i<(int)Card.Crane ? 3 : 1))return null;
            run.ranks[i]=rank;
        }
        if(run.ranks.Take(3).Sum()!=(run.School<0 ? 0 : 1) || (run.School>=0 && run.ranks[run.School]!=1) ||
           run.ranks.Skip((int)Card.Crane).Take(3).Sum()>1 || run.ranks.Skip((int)Card.Twin).Take(3).Sum()>1 ||
           run.ranks.Skip((int)Card.Gather).Take(10).Sum()>26)return null;
        return run;
    }

    internal readonly record struct Lineage(int Ash,string Last)
    {
        public int Tier=>Ash switch {>=42=>4,>=20=>3,>=8=>2,>=1=>1,_=>0};
        public string Next=>Tier switch
        {
            0=>$"再得{1-Ash}解锁出征誓约",
            1=>$"再得{8-Ash}强化茶疗",
            2=>$"再得{20-Ash}解锁起行银钱",
            3=>$"再得{42-Ash}加快万剑回转",
            _=>"传承圆满"
        };
        public Lineage Bank(string id,int cleared)
        {
            if(Last==id || !Guid.TryParseExact(id,"N",out _))return this;
            int stages=Math.Clamp(cleared,0,30);
            return new(Math.Min(999999,Ash+stages+stages/10*2),id);
        }
        public string Encode()=>$"1|{Ash}|{Last}";
        public static Lineage? Parse(string text)
        {
            string[] fields=text.Trim().Split('|');
            if(fields.Length!=3 || fields[0]!="1" || !int.TryParse(fields[1],out int points) ||
               points is <0 or >999999 || !Guid.TryParseExact(fields[2],"N",out _))return null;
            return new Lineage(points,fields[2]);
        }
    }
}
