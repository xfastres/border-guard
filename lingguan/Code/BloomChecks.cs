using static Bloom;

internal static class BloomChecks
{
    // Uses the shipping draft, contact and persistence code. No Godot scene or
    // real player profile is involved, including when called via --campaign-check.
    public static void Run()
    {
        static void Require(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Bloom: "+message);
        }

        for(int seed=-16;seed<16;seed++)
        for(int school=0;school<3;school++)
        {
            var run=new Bloom(Math.Abs(seed)%5);
            int silver=12, spends=0;
            for(int battle=1;battle<30;battle++)
            {
                var deck=run.Deal(seed,battle);
                Require(deck.Length==3 && deck.Distinct().Count()==3,"duplicate rewards");
                Require(deck.SequenceEqual(run.Deal(seed,battle)),"reroll by re-entry");
                Require(deck.Select(c=>run.Price(c,battle)).Min()==0,"no exit");
                if(battle==29)Require(deck[2]==Card.Tea && run.Price(deck[2],battle)==0,"throne lock");
                if(battle is 1 or 10 or 20)Require(deck.All(c=>run.Price(c,battle)==0),"paid milestone");
                int index=battle==1?school:(int)((uint)(battle+seed)%2);
                var pick=deck[index];
                if(run.Price(pick,battle)>silver)pick=deck[2];
                silver-=run.Price(pick,battle);spends+=run.Price(pick,battle);
                Require(silver>=0,"debt");
                run.Take(pick);
                Require(run.School==school,"lost school");
                run.Contact(false,false);
                string saved=run.Encode();
                var resumed=Bloom.Decode(saved);
                Require(resumed?.Encode()==saved,"checkpoint");
                run=resumed!;
                silver+=16;
            }
            Require(spends>0,"unspent silver");
        }

        var purse=new Bloom();
        purse.Take(Card.Jade);
        Require(purse.Price(Card.Gather,5)==12,"hidden toll at fifth stop");
        purse.Take(Card.Gather);
        Require(purse.Price(Card.Gather,5)==22 && purse.Price(Card.Whet,5)==12,
            "specializing should cost more than learning");
        purse.Take(Card.Gather);
        Require(purse.Price(Card.Gather,26)==40 && purse.Price(Card.Tea,26)==0,
            "preserve a free exit even at late ranks");
        var storm=new Bloom();
        storm.Take(Card.Storm);
        Require(!storm.Contact(false,false).Lightning && !storm.Contact(true,false).Lightning,
            "lightning too soon");
        Require(!storm.Contact(false,false,false).Lightning && storm.Sparks==2,
            "no living recipient should preserve a ready bolt");
        var copy=Bloom.Decode(storm.Encode())!;
        Require(copy.Contact(false,false).Lightning && copy.Sparks==0,"stored third strike");
        copy.Take(Card.Gather);
        copy.Take(Card.Return);
        copy.Contact(true,false);
        Require(copy.RainDamage>128,"K should prime E");
        copy.ReleaseRain(0);
        Require(copy.Charge==1 && !copy.Primed,"a miss should not spend a charge");
        copy.ReleaseRain(2);
        Require(copy.Charge==0 && copy.Primed,"E to sword hand-off");
        Require(copy.BladeBonus(false) > 0,"primed blade damage");
        copy.Contact(false,false);
        Require(!copy.Primed,"never consume twice");
        Require(Bloom.Decode("1|broken")==null && Bloom.Decode(copy.Encode()+"|0")==null,"unsafe run");
        foreach(int tier in Enumerable.Range(0,5))
        {
            var plain=new Bloom(tier);
            Require(plain.RainDamage==128 && plain.RainRadius==6.7f,"plain opening drifted");
            Require((Bloom.Decode(plain.Encode(),Vow.Focus)!=null)==(tier>0),"unequal vow access");
            Require(Bloom.Decode(plain.Encode(),(Vow)9)==null,"unknown vow encoded");
            if(tier==0)continue;
            foreach(Vow vow in new[]{Vow.Focus,Vow.Spread})
            {
                var variant=new Bloom(tier,vow);
                Require(variant.RainCooldown==plain.RainCooldown && variant.RestHealth==plain.RestHealth &&
                    variant.Deal(901,2).SequenceEqual(plain.Deal(901,2)),"opening changed economy or cadence");
                var state=Bloom.Decode(variant.Encode(),vow);
                Require(state?.Opening==vow && state.Encode()==plain.Encode(),"vow altered v1 draft state");
                Require(Bloom.Decode(variant.Encode())?.Opening==Vow.Plain,"old state picked a new vow");
            }
        }
        var memory=new Lineage(0,"");
        var id=new string('a',32);
        var firstLoss=memory.Bank(id,1);
        Require(firstLoss.Tier==1 && new Bloom(firstLoss.Tier).Deal(99,2)[0]==Card.Torrent &&
             !new Bloom().Deal(99,2).Contains(Card.Torrent),"early sidegrade");
        var earned=memory.Bank(id,10);
        Require(earned.Ash>0 && earned.Bank(id,10)==earned,"duplicate settlement");
        Require(Lineage.Parse(earned.Encode())==earned && Lineage.Parse("2|999|oops")==null,"unsafe lineage");
    }
}
