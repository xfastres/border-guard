using Godot;
using Tone=NightTimbre.Voice;

public partial class Game
{
    // One shared mixer, not a player per victim. No calls to gameplay rng or
    // particle noise; pauses, low FX and warning ducking cannot move a seed.
    sealed class NightTake
    {
        readonly AudioStreamWav[] waves=new AudioStreamWav[NightTimbre.Takes];
        readonly uint initial;
        uint state;
        int last=-1;
        public NightTake(Tone voice,int style)
        {
            state=initial=unchecked(0x4b97b1abu+185037u*(uint)voice+343u*(uint)style);
            for(int i=0;i<waves.Length;i++)waves[i]=new AudioStreamWav
            {
                MixRate=NightTimbre.Rate, Format=AudioStreamWav.FormatEnum.Format16Bits,
                Data=NightTimbre.Print(voice,style,i)
            };
        }
        public void Reset(){state=initial;last=-1;}
        public AudioStreamWav Draw(out int choice)
        {
            state^=state<<13;state^=state>>17;state^=state<<5;
            choice=(int)(state%(uint)(last<0?waves.Length:waves.Length-1));
            if(last>=0 && choice>=last)choice++;
            last=choice;
            return waves[choice];
        }
    }

    readonly Dictionary<(Tone,int),NightTake> nightSamples=new();
    AudioStreamPlayer nightSeal=null!;
    float nightSealDb,nightSealUntil;
    float nightTouched=float.NegativeInfinity;
    Tone nightSurface;
    int nightAccentPriority;

    void OpenNightScore()
    {
        foreach(var voice in Enum.GetValues<Tone>())
        {
            int styles=voice<=Tone.Plate?5:1;
            for(int i=1;i<=styles;i++)nightSamples[(voice,i)]=new(voice,i);
        }
        nightSeal=new AudioStreamPlayer { MaxPolyphony=1 };
        AddChild(nightSeal);
        Hit+=HearNightSurface;
        OpenNightPicture();
    }
    void HearNightSurface(HitEvent h)
    {
        if(h.Attack==null || h.Damage<=0)return;
        var f=h.Victim;
        // A crowd pays a single voice. Armour wins over bone over cloth,
        // even if the general wasn't the nearest victim of this stroke.
        Tone surface=f.Boss?Tone.Plate:f.Kind==Enemy.Mage?Tone.Bone:Tone.Cloth;
        if(nightTouched!=elapsed || surface>nightSurface)nightSurface=surface;
        nightTouched=elapsed;
    }
    void QuietNightScore(bool reset)
    {
        nightSeal.Stop();nightSealUntil=0;nightAccentPriority=0;
        nightTouched=float.NegativeInfinity;
        if(reset){nightWeightAt=float.NegativeInfinity;foreach(var sample in nightSamples.Values)sample.Reset();}
    }
    AudioStreamWav NightVoice(string lane,Tone voice,int style=1)
    {
        var sound=nightSamples[(voice,style)].Draw(out int take);
        if(swordTape)GD.Print($"NIGHT-AUDIO {lane} {voice}{style} take={take} t={clockTick}");
        return sound;
    }
    Tone StrikeSurface()=>stroke.Armour?Tone.Plate:
        nightTouched==elapsed && nightSurface>=Tone.Bone?nightSurface:
        stroke.Count>1?Tone.Crowd:Tone.Cloth;
    void RingNightSeal(Tone voice)
    {
        if(paused || muted || swordVerifying)return;
        int priority=voice switch {Tone.Crown=>4,Tone.Last=>3,Tone.Breach=>2,_=>1};
        if(elapsed<nightSealUntil && priority<=nightAccentPriority)return;
        nightAccentPriority=priority;
        nightSealUntil=elapsed+(voice is Tone.Last or Tone.Crown?.30f:.14f);
        nightSeal.Stream=NightVoice("seal",voice);
        nightSealDb=voice==Tone.Link?-6.8f:-3.7f;
        nightSeal.VolumeDb=nightSealDb-ContactRoomDb*CurrentScoreRoom;
        nightSeal.Play();
    }
}
