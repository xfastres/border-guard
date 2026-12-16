using Godot;
using V=Godot.Vector3;

// An impulse is scheduled by real damage, not proximity, VFX, or an armour
// sound. It never feeds the root, the damage clock or the next input window.
internal sealed partial class LoomStage
{
    readonly record struct Catch(double At,double Lag,double Coast,double Span,float Push,bool Low);
    Catch reaction;
    public double ArmAge {get;private set;}
    public float ArmPush {get;private set;}

    public void CatchStroke(double at,int rank,bool heavy,bool armour)
    {
        // Leave each return enough time to meet the following guard. The third
        // cut has a much faster turn at the waist than the rising second cut.
        var (lag,coast,span,push)=rank switch
        {
            1=>(.0138,.064,.136,2.8f),
            2=>(.013,.107,.182,3.4f),
            3=>(.010,.115,.171,2.4f),
            4=>(.023,.116,.205,6.4f),
            _=>throw new ArgumentOutOfRangeException(nameof(rank))
        };
        reaction=new(at,lag*(armour?1.16:1),coast,span,push*(armour?1.18f:1)*(heavy?1.06f:1),rank==4);
    }

    // Per-view arrays built once. The payload is local transforms, not a
    // second layer of drawn arms. No allocation at impact or per sample.
    sealed class Sleeves
    {
        readonly Bone2D[] pieces;
        readonly Transform2D[] local;
        public Sleeves(Bone2D[] chain)
        {
            pieces=chain;
            local=new Transform2D[chain.Length];
        }
        public void Read()
        {
            for(int i=0;i<pieces.Length;i++)local[i]=pieces[i].Transform;
        }
        public void Apply()
        {
            for(int i=0;i<pieces.Length;i++)pieces[i].Transform=local[i];
        }
    }

    void ApplyCatch(Shell view,double at,V aim)
    {
        ArmAge=at;
        ArmPush=0;
        double elapsed=at-reaction.At;
        var player=view.Player;
        if(elapsed<=0 || elapsed>=reaction.Span)
        {
            player.Seek(at,true,true);
            return;
        }
        // Phase never reverses or freezes: d(ArmAge)/dt >= .14. The lag
        // starts at zero on the contact, then smoothly returns to zero before
        // the next cut. Neither seek runs events; feet retain their own clock.
        double u=elapsed/reaction.Span;
        double x=Math.Clamp((elapsed-reaction.Coast)/(reaction.Span-reaction.Coast),0,1);
        double fade=1-x*x*(3-2*x);
        ArmAge-=reaction.Lag*(1-Math.Exp(-.86*elapsed/reaction.Lag))*fade;
        player.Seek(ArmAge,true,true);
        view.Cloth.Read();
        player.Seek(at,true,true);
        view.Cloth.Apply();
        // P(0)=P(1)=P'(0)=P'(1)=0, with a broad peak at u=.4.
        ArmPush=reaction.Push*(float)(u*u*(1-u)*(1-u)*(1-u)/.03456);
        // World-screen displacement, not mirrored local coordinates. The
        // fingers and blade share the same chain. The open arm counterbalances.
        var kick=new Vector2(-aim.X,-aim.Z*.77f+(reaction.Low ? .42f:.14f))*2*ArmPush;
        view.Ribs.GlobalPosition+=kick*.57f;
        view.Shoulder.GlobalPosition+=kick*.43f;
        view.Neck.GlobalPosition-=kick*.21f;
        view.FreeShoulder.GlobalPosition-=kick*.31f;
    }
}
