using Godot;

// Original one-shots. Render once when the road loads; no synthesis, imports,
// threads, buffers or game RNG in the hot path. None of these voices carries
// a hit, cooldown or rule: pause/reset can discard all of them safely.
internal static class StrikeVoices
{
    public const int Jade=0,Storm=1,Ember=2,Silk=3,Shell=4,Split=5,Crowd=6,Wound=7,Rain=8,Total=9;
    public const int Rate=24000;
    public static byte[] Synthesize(int id)
    {
        int count=id switch
        {
            Jade=>7488, Storm=>5520, Ember=>6672, Silk=>2880,
            Shell=>3984, Split=>6096, Crowd=>5088, Wound=>5280, Rain=>6912,
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        var samples=new float[count];
        float low=0,mid=0,peak=0,baseband=0,grain=0;
        uint seed=unchecked(0xb59a0d7bu+9137u*(uint)id);
        // A short rise prevents discontinuities even for late transients.
        static float Breath(float x,float fall,float rise=850f)=>
            x<=0?0:(1-MathF.Exp(-rise*x))*MathF.Exp(-fall*x);
        static float Sweep(float x,float freq,float fall)=>
            MathF.Sin(MathF.Tau*(freq*x+.5f*fall*x*x));
        for(int i=0;i<count;i++)
        {
            float t=(float)i/Rate;
            seed=unchecked(seed*1664525u+1013904223u);
            float raw=(seed>>8)*(1f/8388608f)-1;
            low+=.090f*(raw-low);
            mid+=.52f*(raw-mid);
            if(id is Split or Wound or Rain)
            {
                baseband+=.021f*(raw-baseband);
                grain+=.293f*(raw-grain);
            }
            float fiber=mid-low,air=raw-mid;
            float y=id switch
            {
                // A soft double reflection after the paid delayed strike.
                Jade=>.95f*fiber*Breath(t,68)
                    +.40f*Sweep(t,1066,-105)*Breath(t,26,343)
                    +.31f*Sweep(t-.047f,1599,-145)*Breath(t-.047f,19,168)
                    +.20f*Sweep(t-.091f,800,60)*Breath(t-.091f,21,138),
                // Three short fractures, no sustained bright ringing.
                Storm=>1.40f*(air+fiber*.41f)*Breath(t,92,2200)
                    +1.09f*fiber*Breath(t-.022f,69)
                    +.64f*mid*Breath(t-.048f,54)
                    +2.02f*low*Breath(t,19,103),
                // Draw inward, swallow and warm: a muffled inhalation.
                Ember=>1.18f*low*Breath(t,14,24)+.45f*fiber*Breath(t,41,32)
                    +.24f*Sweep(t,196,470)*Breath(t,16,43)
                    +.21f*Sweep(t-.073f,273,-612)*Breath(t-.073f,20,123),
                // Body transients on the cut, never on the wind-up. Switch
                // material instead of stacking the noise of every victim.
                Silk=>1.27f*fiber*Breath(t,68,1600)
                    +.75f*air*Breath(t-.006f,78)
                    +1.15f*low*Breath(t-.009f,34),
                // A closed plate gives a short bite followed by damped,
                // inharmonic wooden/lamellar modes. No descending drum note.
                Shell=>1.07f*fiber*Breath(t,105,2120)
                    +.61f*mid*Breath(t-.012f,45)
                    +.38f*Sweep(t-.004f,486,0)*Breath(t-.004f,48)
                    +.34f*Sweep(t-.011f,851,0)*Breath(t-.011f,30)
                    +.18f*Sweep(t-.013f,1423,0)*Breath(t-.013f,26)
                    +.16f*Sweep(t-.007f,2177,0)*Breath(t-.007f,64),
                // Stagger the boot's weight, the dragged return and the
                // grit at release. None is a pitch bend or a second strike.
                Split=>4.70f*(low-baseband)*Breath(t-.004f,27,230)
                    +1.03f*(grain-low)*Breath(t-.034f,15,54)
                    +.42f*fiber*Breath(t-.078f,22,165)
                    +.17f*(grain-low)*Breath(t-.128f,36,388),
                // The hero's own wound: a cloth catch, second impact and
                // exhale. Do not place a pitched drop on top of the enemy cut.
                Wound=>1.48f*low*Breath(t,46,1660)
                    +.68f*(grain-low)*Breath(t,83,965)
                    +.57f*grain*Breath(t-.014f,37,430)
                    +1.19f*low*Breath(t-.027f,21,73)
                    +.23f*fiber*Breath(t-.038f,23,71)
                    +.20f*Sweep(t-.002f,171,0)*Breath(t-.002f,61)
                    +.12f*Sweep(t-.006f,243,0)*Breath(t-.006f,51),
                // One cast: the lift and three uneven sheets of falling air,
                // not a ring per enemy. Damped reed beneath the brush, no
                // repeating bell on the impacts or tail past the next guard.
                Rain=>2.65f*(low-baseband)*Breath(t,17,104)
                    +1.42f*(grain-low)*Breath(t-.024f,51,555)
                    +1.26f*(grain-low)*Breath(t-.076f,42,417)
                    +.76f*fiber*Breath(t-.118f,42,448)
                    +.83f*(low-baseband)*Breath(t-.147f,26,137)
                    +.14f*Sweep(t-.034f,633,-715)*Breath(t-.034f,23,108)
                    +.12f*Sweep(t-.079f,824,-901)*Breath(t-.079f,30,132),
                _=>fiber*(Breath(t,64,1240)+.77f*Breath(t-.019f,53)
                        +.61f*Breath(t-.048f,47))
                    +1.66f*low*Breath(t-.024f,25)
            };
            float edge=Math.Min(1,(count-1-i)/216f);
            samples[i]=y*edge*edge;
            peak=Math.Max(peak,Math.Abs(samples[i]));
        }
        var data=new byte[2*count];
        float norm=(id is Jade or Storm or Ember?4800f:id==Wound?5540f:id==Rain?5240f:4050f)/Math.Max(.01f,peak);
        for(int i=0;i<count;i++)
        {
            int value=(int)MathF.Round(samples[i]*norm);
            data[2*i]=unchecked((byte)value);
            data[2*i+1]=unchecked((byte)(value>>8));
        }
        return data;
    }
}

public partial class Game
{
    readonly AudioStreamPlayer[] articulations=new AudioStreamPlayer[StrikeVoices.Ember+1];
    readonly float[] accentReady=new float[StrikeVoices.Ember+1];
    readonly float[] accentDry=new float[StrikeVoices.Ember+1];
    readonly int[] accentTake=new int[StrikeVoices.Ember+1];

    void PrepareArticulations()
    {
        if(!FrostRoad)return;
        PrepareStrikeMix();
        if(SnowSlice)OpenNightScore();
        for(int i=0;i<articulations.Length;i++)
        {
            articulations[i]=new AudioStreamPlayer
            {
                MaxPolyphony=1,
                Stream=new AudioStreamWav
                {
                    MixRate=StrikeVoices.Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,
                    Data=StrikeVoices.Synthesize(i)
                }
            };
            AddChild(articulations[i]);
        }
    }
    void QuietArticulations(bool reset)
    {
        if(!FrostRoad)return;
        if(SnowSlice)QuietNightScore(reset);
        edgeAir.Stop();edgeContact.Stop();
        foreach(var source in articulations)
            if(source.Playing)source.Stop();
        ResetScoreRoom();
        if(!reset)return;
        Array.Clear(accentReady);Array.Clear(accentTake);
    }

    void PlayAccent(int id,float interval,float db,float pitch)
    {
        if(!FrostRoad || muted || paused || swordVerifying || elapsed<accentReady[id])return;
        accentReady[id]=elapsed+interval;
        var source=articulations[id];
        int take=accentTake[id]++;
        if(SnowSlice)source.Stream=NightVoice("school",id switch
        {
            0=>NightTimbre.Voice.Jade,1=>NightTimbre.Voice.Storm,_=>NightTimbre.Voice.Ember
        });
        // A co-trigger buys a different colour, not another 6 dB. The
        // warning pair remains on a separate, uncompressed voice budget.
        int overlapping=0;
        for(int j=0;j<articulations.Length;j++)
            if(j!=id && articulations[j].Playing)overlapping++;
        accentDry[id]=db-2.35f*overlapping;
        source.VolumeDb=accentDry[id]-AccentRoomDb*CurrentScoreRoom;
        source.PitchScale=pitch*(1+.011f*((take*3+id*5)%9-4));
        source.Play();
        if(swordTape)GD.Print($"ARTICULATION t={clockTick} voice={id} take={take}");
    }

    // 0: 回锋 1: 鸣雷 2: 燃灯. Called only from a real build activation.
    void PlayBuildAccent(int style,bool relayed=false)
    {
        if(style is <0 or >2)return;
        // The actual extra hop bends the same single crack lower. It does
        // not layer another bang over a nearby warning or a quiet setting.
        PlayAccent(style,style==StrikeVoices.Storm?.127f:.172f,-2.6f,relayed?.89f:1f);
    }
    static float RoadLevel(Cue cue)=>cue switch
    {
        Cue.Heavy=>-4.8f,Cue.Finish=>-3.6f,Cue.Thrum=>-3.3f,
        Cue.Hide or Cue.Turn=>-2.6f,Cue.Scale=>-7.1f,
        Cue.Cross or Cue.Fold or Cue.Rise=>-.35f,Cue.Drop or Cue.Press=>-2.1f,
        Cue.Arc or Cue.Disc=>1.5f,Cue.Hurt=>-.4f,
        _=>-1.5f
    };
}
