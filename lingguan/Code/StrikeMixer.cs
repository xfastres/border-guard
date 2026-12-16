using Godot;

public partial class Game
{
    // A release and a paid impact are the only two close-combat players.
    // Body, edge and plate are mixed once at load, not stacked per victim.
    // A charm borrowing Rise/Turn still goes through its own existing voice.
    AudioStreamPlayer edgeAir=null!,edgeContact=null!;
    readonly Dictionary<Cue,AudioStreamWav[]> contactTakes=new();
    float warningCueAt=float.NegativeInfinity,airDry,contactDry;
    const float AirRoomDb=4.8f, ContactRoomDb=5.9f, RainRoomDb=3.7f, AccentRoomDb=3.5f;

    // Only the short warning phrase owns this space, not the entire attack
    // wind-up. Keep the warning, release, hurt, feet, room tone and UI dry.
    static float WarningRoom(float age)=>1-Mathf.SmoothStep(.310f,.450f,age);
    float CurrentScoreRoom=>WarningRoom(elapsed-warningCueAt);

    void CueWarningRoom()
    {
        warningCueAt=elapsed;
        RefreshScoreRoom(); // catch tails already playing on this same tick
    }
    void RefreshScoreRoom()
    {
        if(warningCueAt==float.NegativeInfinity)return;
        if(phase!=Phase.Battle || !(score[Cue.Arc].Playing || score[Cue.Disc].Playing))
        {
            ResetScoreRoom();
            return;
        }
        float room=CurrentScoreRoom;
        ApplyScoreRoom(room);
        if(room<=0)warningCueAt=float.NegativeInfinity;
    }
    void ResetScoreRoom()
    {
        warningCueAt=float.NegativeInfinity;
        ApplyScoreRoom(0);
    }
    void ApplyScoreRoom(float room)
    {
        if(SnowSlice)nightSeal.VolumeDb=nightSealDb-room*ContactRoomDb;
        edgeAir.VolumeDb=airDry-room*AirRoomDb;
        edgeContact.VolumeDb=contactDry-room*ContactRoomDb;
        score[Cue.Rain].VolumeDb=RoadLevel(Cue.Rain)-room*RainRoomDb;
        for(int i=0;i<articulations.Length;i++)
            articulations[i].VolumeDb=accentDry[i]-room*AccentRoomDb;
    }

    void PrepareStrikeMix()
    {
        edgeAir=new AudioStreamPlayer {MaxPolyphony=1};
        edgeContact=new AudioStreamPlayer {MaxPolyphony=1};
        AddChild(edgeAir);AddChild(edgeContact);
        byte[] Dry(Cue cue)=>((AudioStreamWav)score[cue].Stream).Data;
        var plate=StrikeVoices.Synthesize(StrikeVoices.Shell);
        var edge=StrikeVoices.Synthesize(StrikeVoices.Silk);
        var split=StrikeVoices.Synthesize(StrikeVoices.Split);
        var crowd=StrikeVoices.Synthesize(StrikeVoices.Crowd);
        var rasp=Dry(Cue.Scale);
        foreach(var id in new[]{Cue.Hide,Cue.Turn,Cue.Thrum,Cue.Finish,Cue.Heavy})
        {
            var dry=Dry(id);
            var returnStroke=id is Cue.Finish or Cue.Heavy?split:null;
            contactTakes.Add(id,[
                PressTake(id,dry,edge,null,returnStroke),
                PressTake(id,dry,crowd,null,returnStroke),
                PressTake(id,dry,plate,rasp,returnStroke)
            ]);
        }
        // The jade pendant borrows Turn outside PlayContact. Use the
        // filtered single-hit version rather than its old gliding dry cue.
        score[Cue.Turn].Stream=contactTakes[Cue.Turn][0];
        score[Cue.Hurt].Stream=new AudioStreamWav
        {
            MixRate=StrikeVoices.Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,
            Data=StrikeVoices.Synthesize(StrikeVoices.Wound)
        };
        score[Cue.Rain].Stream=new AudioStreamWav
        {
            MixRate=StrikeVoices.Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,
            Data=StrikeVoices.Synthesize(StrikeVoices.Rain)
        };
        foreach(var cue in new[]{Cue.Fold,Cue.Drop,Cue.Press})
            score[cue].Stream=PressTake(cue,Dry(cue),[]);
    }

    static AudioStreamWav PressTake(Cue cue,byte[] original,byte[] grain,byte[]? rasp=null,
        byte[]? returnStroke=null)
    {
        // Source window (ms), pole, unfiltered body, target RMS. Third
        // return is a very short rasp, the fourth leaves room for the floor.
        var (ms,pole,body,rms)=cue switch
        {
            Cue.Hide=>(155,.088f,.22f,.044f),
            Cue.Turn=>(174,.097f,.17f,.042f),
            Cue.Thrum=>(87,.184f,.018f,.060f),
            Cue.Finish=>(270,.068f,.24f,.060f),
            Cue.Heavy=>(308,.062f,.31f,.068f),
            Cue.Fold=>(96,.195f,.078f,.030f),
            Cue.Drop=>(196,.062f,.24f,.040f),
            Cue.Press=>(216,.057f,.28f,.047f),
            _=>throw new ArgumentOutOfRangeException(nameof(cue))
        };
        bool plate=rasp!=null;
        int size=StrikeVoices.Rate*(plate?Math.Max(ms,170):ms)/1000;
        var wave=new float[size];
        float low=0,lower=0,peak=0,energy=0,round=0,drag=0;
        static float Read(byte[] pcm,int i)=>2*i+1<pcm.Length?
            unchecked((short)(pcm[2*i]|pcm[2*i+1]<<8))/32768f:0;
        for(int i=0;i<size;i++)
        {
            float x=Read(original,i);
            // High-pass twice on the dry track only. The plate tail has
            // separate damped modes; the combined sample is never pitched
            // down over time to simulate "weight".
            low+=pole*(x-low);
            lower+=pole*(x-low-lower);
            float y=body*x+(1-body)*(x-low-lower);
            y+=Read(grain,i)*(plate?1.53f:cue==Cue.Thrum?1.18f:.84f);
            if(rasp!=null)y+=Read(rasp,i)*.66f;
            // The final hit can meet the falling air in the first 20 ms.
            // Ease just that transient; do not blunt the warnings or tail.
            if(returnStroke!=null)
            {
                round+=.32f*(y-round);
                float edgeSoftness=.66f*Math.Clamp((.033f*StrikeVoices.Rate-i)/(.014f*StrikeVoices.Rate),0,1);
                drag+=.37f*(Read(returnStroke,i)-drag);
                y+=edgeSoftness*(round-y)+drag*1.52f;
            }
            float tail=Math.Min(1,(size-1-i)/264f);
            wave[i]=y*tail*tail;
            peak=Math.Max(peak,Math.Abs(wave[i]));
            energy+=wave[i]*wave[i];
        }
        float gain=Math.Min(.37f/Math.Max(.001f,peak),rms/MathF.Sqrt(Math.Max(1e-8f,energy/size)));
        var data=new byte[2*size];
        for(int i=0;i<size;i++)
        {
            int sample=(int)MathF.Round(wave[i]*32767f*gain);
            data[2*i]=unchecked((byte)sample);
            data[2*i+1]=unchecked((byte)(sample>>8));
        }
        return new AudioStreamWav
        {
            MixRate=StrikeVoices.Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=data
        };
    }

    AudioStreamPlayer? ScoreLane(Cue cue,string origin)
    {
        var source=score[cue];
        if(!FrostRoad)return source;
        if(cue==Cue.Rain)
        {
            if(SnowSlice)source.Stream=NightVoice("cast",NightTimbre.Voice.Flight);
            source.VolumeDb=RoadLevel(cue)-RainRoomDb*CurrentScoreRoom;
        }
        if(origin==nameof(PlayAir))
        {
            edgeAir.Stream=SnowSlice
                ?NightVoice("air",NightTimbre.Voice.Air,sword.Heavy?5:sword.Rank)
                :source.Stream;
            airDry=source.VolumeDb;
            edgeAir.VolumeDb=airDry-AirRoomDb*CurrentScoreRoom;
            return edgeAir;
        }
        if(origin!=nameof(PlayContact))return source;
        // Scale is an authored component of the exact plated take above.
        // Count the event for the paired contact, never replay a third voice.
        if(cue==Cue.Scale)return null;
        int take=stroke.Armour?2:stroke.Count>1?1:0;
        edgeContact.Stream=SnowSlice
            ?NightVoice("contact",StrikeSurface(),stroke.Heavy?5:stroke.Rank)
            :contactTakes[cue][take];
        contactDry=source.VolumeDb-(ThreatNear(stroke.Point)?1.7f:0);
        edgeContact.VolumeDb=contactDry-ContactRoomDb*CurrentScoreRoom;
        if(swordTape)GD.Print($"ARTICULATION t={clockTick} cue={cue} material={take}");
        return edgeContact;
    }
}
