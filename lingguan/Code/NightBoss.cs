using Godot;

public partial class Game
{
    // One signal per physical event. Optional receivers draw and play the cue;
    // neither receiver should alter the commitment, cost, victim or damage.
    enum NightCue { Wind, Impact, Phase, Break, Kill, Light, Heavy }
    enum NightMove { None, Sweep, Hook, Seal }
    partial void NightEvent(NightCue cue,Foe f,NightMove move);
    partial void NightFx(NightCue cue,Foe f,NightMove move);
    partial void NightCritical(Foe f);

    sealed partial class Foe
    {
        public NightMove SnowOrder=NightMove.None;
        public bool SnowPhase=false;
        public int SnowPhaseStart=0;
        public int BraceRemaining=0;
    }

    static NightMove SnowMove(Foe f)=>f.SnowOrder;
    static bool SnowSecond(Foe f)=>f.SnowPhase;
    static int SnowBrace(Foe f)=>f.BraceRemaining;

    // Wind is authoritative. An interpolated render may approach the next
    // tick, not perform a hit. Keep the last committed move through recovery.
    static float SnowProgress(Foe f,float ahead=0)
    {
        if(SnowMove(f)==NightMove.None)return 0;
        if(f.Wind<=0)return 1;
        float hz=Math.Max(1,Engine.PhysicsTicksPerSecond);
        float span=MathF.Ceiling(f.WindLength*hz-.00001f)/hz;
        float real=Math.Clamp(ahead,0,1f/hz);
        return Math.Clamp((f.WindLength-f.Wind+real)/span,0,.99999f);
    }

    // Phase changes are sampled at commitment, never during a live warning.
    // First stanza: sweep, hook, sweep, seal. At half life the seal becomes
    // the downbeat and leads directly into the hook, then the wide return.
    static EnemyIntent SnowIntent(Foe f)
    {
        if(!SnowSecond(f) && f.Hp>f.Max*.5f)return WardenIntent(f);
        int beat=SnowSecond(f)?(f.Pattern-f.SnowPhaseStart)%3:0;
        return WardenIntent(f,beat switch {0=>3,1=>1,_=>0});
    }

    void SnowWind(Foe f)
    {
        f.SnowOrder=f.Mark.Round?NightMove.Seal:f.Mark.HalfArc<1?NightMove.Hook:NightMove.Sweep;
        if(!SnowSecond(f) && f.Hp<=f.Max*.5f)
        {
            f.SnowPhase=true;
            f.SnowPhaseStart=f.Pattern;
            TellSnow(NightCue.Phase,f);
        }
        TellSnow(NightCue.Wind,f);
    }

    void SnowRelease(Foe f,bool through)
    {
        // A clean side step already opens a finishing sweep/seal. The hook
        // normally chains; only a deliberate through-dodge breaks that chain.
        if(f.Hp>0 && through && SnowMove(f)==NightMove.Hook)
        {
            f.Delay=1.05f;
            OpenCounter(f,.86f);
        }
        TellSnow(NightCue.Impact,f);
        if(f.Hp>0 && f.OpenTime>0)TellSnow(NightCue.Break,f);
    }

    void TellSnow(NightCue cue,Foe f)
    {
        var move=SnowMove(f);
        if(swordTape || campaignCheck)
            GD.Print(FormattableString.Invariant(
                $"NIGHT t={clockTick} cue={cue} move={move} ord={f.Ordinal} p={(SnowSecond(f)?2:1)} brace={SnowBrace(f)} hp={f.Hp:F1} hero={hp:F1} wind={f.WindLength:F3}"));
        NightEvent(cue,f,move);
        NightFx(cue,f,move);
    }
}
