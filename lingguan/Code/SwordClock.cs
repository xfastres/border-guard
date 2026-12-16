using V = Godot.Vector3;

// One 60 Hz clock drives both the authored sprite and the only damage event.
// 16 hand-off images: first cut, rising return, downward finisher, settle.
// Durations add up to 148 ticks (2.467 s), including the held contact drawings.
internal sealed class SwordClock : IStrokeClock
{
    static readonly int[] Duration = [11,5,10,8, 11,5,12,9, 12,5,12,9, 10,8,10,11];
    int offset, next=1, grace, relax;
    int buffer; // One follow-up per gesture, never a queue of stale mouse clicks.
    bool running;
    V? queuedAim;
    public V? StartAim {get; private set;}
    public int Frame {get; private set;}=1;
    public int Rank {get; private set;}
    public bool Heavy {get; private set;}
    public bool Started {get; private set;}
    public bool Contact {get; private set;}
    public bool Active => running;
    public bool Sweeping => running && Frame==Rank*4-2 && offset==1;
    public bool Winding => running && Frame<Rank*4-1;
    public float FramePhase => offset/(float)Duration[Frame-1];

    public void DropBuffer()
    {
        buffer=0;
        queuedAim=StartAim=null;
    }

    public void Finish()
    {
        if(Winding)Evade();
        DropBuffer();
    }

    public void Evade()
    {
        // Only an actual release spends a rank; a released miss counts too.
        running=false; DropBuffer(); Frame=1; offset=0; relax=0;
        Heavy=Started=Contact=false; grace=17;
    }

    public void Tick(bool held, bool tap, bool heavy, V? gesture=null,double elapsed=1.0/60)
    {
        Started=Contact=false;
        StartAim=null;
        if((heavy && buffer!=2) || (tap && buffer==0))
        {
            buffer=heavy?2:1;
            queuedAim=gesture;
        }
        if(running && offset>=Duration[Frame-1])
        {
            offset=0;
            if(Frame==4 || Frame==8 || Frame==16)
            {
                running=false;
                grace=17;
                relax=Frame switch {4=>13,8=>17,_=>0};
            }
            else Frame++;
        }
        if(!running)
        {
            if(grace==0) next=1;
            else grace--;
            if(buffer==0 && !held)
            {
                Frame=relax>13?13:relax>8?14:relax>4?15:relax>0?16:1;
                if(relax>0)relax--;
                Heavy=false;
                return;
            }
            StartAim=queuedAim;
            queuedAim=null;
            Heavy=buffer==2;
            Rank=Heavy?3:next;
            buffer=0;relax=0;
            Frame=1+(Rank-1)*4;
            offset=0;running=Started=true;
        }
        if(Frame==Rank*4-1 && offset==0)
        {
            Contact=true;
            next=Rank%3+1;
        }
        offset++;
    }
}
