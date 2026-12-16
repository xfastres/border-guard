using Godot;

public partial class Game
{
    // Every cue has a purpose. Air follows the actual wind cue and starts
    // before contact. Hide/stone/armour require an actual released hit.
    enum Cue { Cross, Rise, Drop, Press, Hide, Turn, Finish, Heavy, Scale,
               Dodge, Rain, Hurt, Veil, Arc, Disc, Sweep, Slam, Court, Claw, SoleL, SoleR, DustL, DustR, Fold, Thrum }
    readonly Dictionary<Cue,AudioStreamPlayer> score=new();
    readonly Dictionary<Cue,int> voices=new();
    readonly Dictionary<Cue,float> nextVoice=new();

    void PrepareScore()
    {
        foreach(Cue cue in Enum.GetValues<Cue>())
        {
            bool foot=cue is Cue.SoleL or Cue.SoleR or Cue.DustL or Cue.DustR;
            if(!FrostRoad && (foot || cue is Cue.Fold or Cue.Thrum))continue;
            string file=cue.ToString().ToLowerInvariant();
            string bank=foot?"Tread":"InkSound";
            var sample=GD.Load<AudioStreamWav>($"res://art/{bank}/assets/{file}.wav")
                ?? throw new InvalidOperationException("Missing sound: "+file);
            if(sample.MixRate!=24000 || sample.Stereo ||
                sample.Format!=AudioStreamWav.FormatEnum.Format16Bits || sample.GetLength()<=.01)
                throw new InvalidOperationException("Bad sample format: "+file);
            var speaker=new AudioStreamPlayer
            {
                Stream=sample, MaxPolyphony=cue==Cue.Court?1:2, VolumeDb=FrostRoad?RoadLevel(cue):-1.5f
            };
            AddChild(speaker);
            score.Add(cue,speaker);
        }
        PrepareArticulations();
        if(swordVerifying)GD.Print($"SWORD score loaded={score.Count} PCM16 24k mono");
    }
    void ClearScore()
    {
        foreach(var (id,player) in score)
            if(id!=Cue.Court && player.Playing)player.Stop();
        QuietArticulations(true);
        voices.Clear();
        nextVoice.Clear();
    }
    void SyncScore()
    {
        if(swordVerifying)return;
        if(paused || muted)
        {
            QuietArticulations(false);
            foreach(var player in score.Values)
                if(player.Playing)player.Stop();
            return;
        }
        var court=score[Cue.Court];
        if(!court.Playing)court.Play();
    }
    int Played(Cue cue)=>voices.GetValueOrDefault(cue);
    // Echo and Riposte share two light textures. Stamp the caller at
    // compile time: a paid charm is not a second sword contact.
    void Note(Cue cue,[System.Runtime.CompilerServices.CallerMemberName] string origin="")
    {
        if(paused || muted)return;
        // Shared enemy clusters may land in the same instant. Only trim
        // their incidental sounds, never a hero release or a boss warning.
        float gap=cue switch { Cue.Claw=>.14f,Cue.Hurt=>.05f,Cue.Veil=>.078f,_=>0f };
        if(gap>0 && nextVoice.GetValueOrDefault(cue)>elapsed)return;
        nextVoice[cue]=elapsed+gap;
        int variation=Played(cue);
        voices[cue]=variation+1;
        if(swordVerifying)return;
        if(ScoreLane(cue,origin) is { } speaker)
        {
            // Vary repeat texture without changing timing, state or arena RNG.
            speaker.PitchScale=cue is Cue.Arc or Cue.Disc or Cue.Rain ? 1f :
                1f+.012f*(((variation*5+(int)cue*3)%7)-3);
            speaker.Play();
            if(FrostRoad && (cue is Cue.Arc or Cue.Disc))CueWarningRoom();
        }
        if(swordTape)GD.Print($"SCORE t={clockTick} cue={cue} take={variation} origin={origin}");
    }
    void PlayAir()
    {
        if(FrostRoad && sword.Rank==3 && !sword.Heavy)Note(Cue.Fold);
        else Note(sword.Heavy?Cue.Press:sword.Rank==LastStroke?Cue.Drop:sword.Rank==2?Cue.Rise:Cue.Cross);
    }
    void PlayContact()
    {
        if(stroke.Count==0)return;
        if(FrostRoad && stroke.Rank==3 && !stroke.Heavy)Note(Cue.Thrum);
        else Note(stroke.Heavy?Cue.Heavy:stroke.Final?Cue.Finish:stroke.Rank==2?Cue.Turn:Cue.Hide);
        if(stroke.Armour)Note(Cue.Scale);
    }
}
