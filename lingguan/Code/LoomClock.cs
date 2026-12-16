using Godot;
using V = Godot.Vector3;

// The old hand-off scene implements this same input edge contract, but
// the road uses real animation time. Never index a sprite for a live strike.
internal interface IStrokeClock
{
    V? StartAim { get; }
    int Frame { get; }
    int Rank { get; }
    bool Heavy { get; }
    bool Started { get; }
    bool Contact { get; }
    bool Active { get; }
    bool Sweeping { get; }
    bool Winding { get; }
    float FramePhase { get; }
    void DropBuffer();
    void Finish();
    void Evade();
    void Tick(bool held, bool tap, bool heavy, V? gesture=null, double elapsed=1.0/60);
}

// The marks live in the animation, not in a second timed damage table.
// Validate each of the three authored scenes before the first playable tick.
internal readonly record struct CutMark(double Length, double Draw, double Contact)
{
    public static CutMark Read(Animation clip)
    {
        if (!clip.HasMeta("draw") || !clip.HasMeta("contact"))
            throw new InvalidOperationException("Missing blade cues: "+clip.ResourceName);
        var m=new CutMark(Math.Round(clip.Length,6),clip.GetMeta("draw").AsDouble(),
            clip.GetMeta("contact").AsDouble());
        if (!double.IsFinite(m.Length+m.Draw+m.Contact) ||
            m.Draw<0 || m.Contact-m.Draw<.033 || m.Contact-m.Draw>.100001 || m.Contact>=m.Length)
            throw new InvalidOperationException("Invalid blade cues: "+clip.ResourceName);
        return m;
    }
}

internal sealed class LoomClock : IStrokeClock
{
    readonly CutMark[] rhythm;
    public LoomClock(CutMark[] table)
    {
        if(table.Length!=4)throw new ArgumentException("Four cut marks are required",nameof(table));
        rhythm=table;
    }

    int follow=1, pending;
    bool drawn, released;
    double grace, pendingAge;
    V? stored;
    public V? StartAim { get; private set; }
    public int Rank { get; private set; }
    public int Frame => 0;  // No discrete pose index on the road.
    public float FramePhase => Active ? (float)(Age/rhythm[Rank-1].Length) : 0;
    public bool Heavy { get; private set; }
    public bool Started { get; private set; }
    public bool Contact { get; private set; }
    public bool Active { get; private set; }
    public bool Sweeping { get; private set; }
    public bool Winding => Active && !released;
    public double Age { get; private set; }
    public bool Recovering => Active && Rank==4 && Age>.255;

    public double Project(double ahead)
    {
        if(!Active)return 0;
        // A render sample may approach a contact but may not expose its
        // follow-through before physics has accepted that hit or miss.
        double limit = released ? rhythm[Rank-1].Length : rhythm[Rank-1].Contact;
        return Math.Min(limit,Age+Math.Max(0.0,ahead));
    }

    public void DropBuffer()
    {
        pending=0;
        stored=StartAim=null;
    }

    public void Finish()
    {
        if(Active && !released)Evade();
        DropBuffer();
    }

    public void Evade()
    {
        DropBuffer();
        drawn=released=false;
        Active=Started=Contact=Sweeping=Heavy=false;
        Age=0;
        grace=.275;
    }

    public void Tick(bool held, bool tap, bool heavy, V? gesture=null, double elapsed=1.0/60)
        =>Advance(held,tap,heavy,gesture,elapsed,false,false);

    internal void SnowTick(bool held,bool tap,bool heavy,V? gesture,double elapsed,bool brace)
        =>Advance(held,tap,heavy,gesture,elapsed,true,brace);

    void Advance(bool held,bool tap,bool heavy,V? gesture,double elapsed,bool snow,bool brace)
    {
        // One buffered press and its own aim. Held input samples a new
        // heading only when the next cut actually begins.
        Started=Sweeping=Contact=false;
        StartAim=null;
        if(snow && pending!=0 && (pendingAge+=elapsed)>.1500001)DropBuffer();
        if(snow ? heavy || (tap && pending!=2) : (heavy && pending!=2) || (tap && pending==0))
        {
            pending=heavy?2:1;
            stored=gesture;
            pendingAge=0;
        }
        // Capture fresh commands, not a second copy of the last hit.
        if(brace)return;
        double carry=0;
        if (Active)
        {
            Age+=elapsed;
            double end=rhythm[Rank-1].Length;
            if(Age+.0000001>=end)
            {
                // Keep the fractional tail, e.g. 13.8 frames at 60 Hz.
                // Rounding each cut separately would drift across loops.
                carry=Math.Max(0.0,Age-end);
                grace=.275-carry;
                Active=false;
            }
        }
        else
        {
            grace-=elapsed;
            if(grace<=0)follow=1;
        }
        if(!Active)
        {
            Heavy=false;
            Age=0;
            if(!held && pending==0)return;
            Heavy=pending==2;
            Rank=Heavy?4:follow;
            StartAim=stored;
            stored=null;
            pending=0;
            Active=Started=true;
            drawn=released=false;
            Age=carry;
        }
        if(!drawn && Age+.0000001>=rhythm[Rank-1].Draw)
            drawn=Sweeping=true;
        if(!released && Age+.0000001>=rhythm[Rank-1].Contact)
        {
            released=Contact=true;
            // Cross the contact cue, even on a miss. Earlier cancels keep this cut.
            follow=Rank%4+1;
        }
    }
}
