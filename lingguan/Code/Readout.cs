using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Screen-plane units after the actual 62-degree projection. Each
    // reservation includes the remaining flight, not just one baseline.
    readonly record struct ReadSlot(float X,float Y,float W,float H);
    static ReadSlot ReadInk(float x,float y,float width,int size,float age)
    {
        float ageLift=.73f*MathF.Sqrt(age)-.28f*age*age;
        float left=.5f*MathF.Max(0,.48f-ageLift);
        float w=.00455f*width+.068f;
        float h=.0091f*size+.055f;
        return new ReadSlot(x,y+left,w+.235f*(1-age),h+left);
    }
    // Search only at birth. Moving existing labels or re-solving per
    // frame would make the recipient seem to change while the camera moves.
    static Vector2 ChooseReadout(float x,float y,float side,float footX,float footY,
                               float playerX,float playerY,bool general,float width,int size,
                               ReadOnlySpan<ReadSlot> busy)
    {
        var self=ReadInk(0,0,width,size,0);
        float floor=-5.04f+self.H-self.Y;
        float cap=5.36f-self.H-self.Y;
        float preferred=Math.Clamp(y,floor,cap);
        float lateral=MathF.Abs(x-footX);
        float best=float.MaxValue;
        float chosenX=x,chosenY=preferred;
        for(int row=0;row<6;row++)
        for(int column=0;column<4;column++)
        for(int flip=0;flip<2;flip++)
        {
            float tilt=flip==0?side:-side;
            float offset=column==0?lateral:column==1?.95f:column==2?(general?1.36f:1.04f):(general?1.69f:1.16f);
            float u=footX+tilt*offset;
            float v=Math.Clamp(preferred+(row==0?0:row==1?.60f:row==2?-.60f:row==3?1.10f:row==4?-1.10f:1.56f),floor,cap);
            float cost=MathF.Abs(v-preferred)+MathF.Abs(offset-lateral)+flip*.80f;
            if(cost>=best)continue;
            // Do not place a clipped label across the General's face,
            // or across the hero's upper body when damage is exchanged.
            float cy=v+self.Y;
            float ink=self.W-.235f;
            if(MathF.Abs(u+tilt*.18f-playerX)<.63f+ink && MathF.Abs(cy-playerY-.94f)<.98f+self.H)cost+=1000;
            if(general && MathF.Abs(u-footX)<.995f+ink && v<footY+2.90f)cost+=105;
            foreach(var prior in busy)
            {
                float dx=prior.W+self.W-MathF.Abs(u-prior.X);
                float dy=prior.H+self.H-MathF.Abs(cy-prior.Y);
                if(dx>0 && dy>0)cost+=12+680*MathF.Min(dx,dy);
            }
            if(cost>=best)continue;
            best=cost;chosenX=u;chosenY=v;
            if(best==0)return new Vector2(chosenX,chosenY);
        }
        return new Vector2(chosenX,chosenY);
    }

    (V Point,float Side) PlaceReadout(V seed,Foe? victim,string text,int size,float side,Font font)
    {
        var across=camera.GlobalBasis.X;
        var up=camera.GlobalBasis.Y;
        Vector2 Project(V p)
        {
            var delta=p-cameraFocus;
            return new Vector2(delta.Dot(across),delta.Dot(up));
        }
        float Measure(string value,int px)=>font.GetStringSize(value,HorizontalAlignment.Left,-1,px).X;
        // The cap bounds work per impact, not total displayed numbers.
        Span<ReadSlot> busy=stackalloc ReadSlot[12];
        int count=0;
        for(int i=effects.Count-1;i>=0 && count<busy.Length;i--)
        {
            var e=effects[i];
            if(e.Node is not Label3D prior || e.Age>=e.Length*.84f)continue;
            var at=Project(prior.Position);
            busy[count++]=ReadInk(at.X,at.Y,Measure(prior.Text,prior.FontSize),prior.FontSize/2,e.Age/e.Length);
        }
        var initial=Project(seed);
        var actor=Project(victim?.Position??hero.Position);
        var player=Project(hero.Position);
        var to=ChooseReadout(initial.X,initial.Y,side,actor.X,actor.Y,player.X,player.Y,
            victim is {Boss:true},Measure(text,size*2),size,busy[..count]);
        var point=seed+across*(to.X-initial.X)+up*(to.Y-initial.Y);
        if(swordTape && !wallPass)
            GD.Print(FormattableString.Invariant(
                $"READOUT t={clockTick} text={text} x={to.X:F3} y={to.Y:F3} footx={actor.X:F3} footy={actor.Y:F3} size={size}"));
        return (point,to.X>=actor.X?1f:-1f);
    }

    void DismissFigures()
    {
        // Do not strip the independent milky-blue dodge/ward acknowledgement.
        for(int i=effects.Count-1;i>=0;i--)
        {
            if(effects[i].Node is not Label3D tag || tag.Text.Length==0 || !char.IsDigit(tag.Text[^1]))continue;
            tag.Hide();tag.QueueFree();effects.RemoveAt(i);
        }
    }
}
