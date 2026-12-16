using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Only the formal route uses the authored quadruped. The historical
    // arena remains independently reproducible from its original atlas.
    const float RimePitch=.8829476f; // projected ground Z at the 62-degree camera
    static readonly Vector2 WolfPivot=new(72,80);
    readonly Texture2D[] houndPages=new Texture2D[4];

    sealed class Hound(float angle,float stride)
    {
        public float Yaw=angle,Beat=stride;
        public int Cell=29,Heading=WolfDir(angle);
        public bool Reverse;
        public Vector4 Weight=Vector4.Zero;
        public readonly Vector2[] Pin=new Vector2[4];
        public readonly Vector2[] Offset=new Vector2[4];
        public readonly bool[] Planted=new bool[4],Released=new bool[4];
    }

    static int WolfDir(float yaw)=>(4-(int)MathF.Floor(yaw*(8/MathF.PI)+.5f))&15;

    void HoundReady()
    {
        ulong start=Time.GetTicksUsec();
        for(int i=0;i<houndPages.Length;i++)
        {
            var sheet=GD.Load<Texture2D>($"res://art/Rime/Inkbrush/assets/pack{i}.png");
            if(sheet==null || sheet.GetWidth()!=1728 || sheet.GetHeight()!=1728)
                throw new InvalidOperationException("Missing or incomplete wolf page "+i);
            houndPages[i]=sheet;
        }
        if(swordTape || swordVerifying)
            GD.Print($"HOUND load_us={Time.GetTicksUsec()-start} pages=4 native=16 poses=576");
    }

    // Select by distance actually travelled, never the video index or the
    // crowd/knockback displacement. Reverse a stride rather than facing
    // away while withdrawing. Circling may lead the chest, NOT the hitbox.
    void TrackWolf(Foe f,Hound c,V step,float dt)
    {
        if(f.Wind>0 || f.ReleaseTime>=.13f)
        {
            float held=MathF.Atan2(f.Mark.Forward.Z,f.Mark.Forward.X);
            if(f.Wind>0)
            {
                int remaining=(int)MathF.Ceiling(f.Wind/dt);
                float age=f.WindLength-f.Wind;
                // Never overshoot the committed direction on release.
                c.Yaw+=Math.Clamp(Mathf.AngleDifference(c.Yaw,held),-11.2f*dt,11.2f*dt);
                if(remaining<=3)
                {
                    c.Yaw=held;
                    c.Cell=35-remaining; // rear legs drive, forepaws leave the ground
                }
                else if(age<.082f && c.Cell<16 && c.Cell!=4 && c.Cell!=10)
                {
                    int settle=c.Cell<7 || c.Cell>13?4:10;
                    int diff=((settle-c.Cell+24)&15)-8;
                    c.Cell=(c.Cell+Math.Sign(diff))&15;
                }
                else c.Cell=16+Math.Clamp((int)(age*7.5f),0,3);
            }
            else
            {
                c.Yaw=held;
                var spent=.24f-f.ReleaseTime;
                c.Cell=spent<.028f?20:spent<.062f?21:spent<.091f?22:35;
                c.Beat=4;
            }
        }
        else if(f.Stun>0)
        {
            c.Cell=f.Recoil>.076f?23:f.Recoil>.031f?30:31;
        }
        else if(step.LengthSquared()>.0000001f)
        {
            float travelYaw=MathF.Atan2(step.Z,step.X);
            float along=Flat(f.Angle).Dot(step.Normalized());
            if(along<-.23f)c.Reverse=true;
            else if(along>.18f)c.Reverse=false;
            if(c.Reverse)travelYaw+=Mathf.Pi;
            c.Yaw+=Math.Clamp(Mathf.AngleDifference(c.Yaw,travelYaw),-dt*9.4f,dt*9.4f);
            c.Beat=(c.Beat+step.Length()*(c.Reverse?-1:1)/(WindPixel*5.1f)+16)%16;
            c.Cell=(int)MathF.Floor(c.Beat+.5f)&15;
        }
        else
        {
            c.Cell=29;
            c.Yaw+=Math.Clamp(Mathf.AngleDifference(c.Yaw,f.Angle),-dt*8.6f,dt*8.6f);
        }
        c.Heading=WolfDir(c.Yaw);
    }

    // At a heading boundary the remainder is rotated on the floor plane,
    // not by twisting a front-view animal into an overhead silhouette.
    void PaintWolf(Foe f,Hound c)
    {
        int row=c.Heading,k=c.Cell,slot=(row&3)*36+k;
        int x=(slot%12)*144,y=(slot/12)*144;
        float residual=c.Yaw-(4-row)*(Mathf.Pi/8);
        float cs=MathF.Cos(residual),sn=MathF.Sin(residual);
        var roll=new Basis(new V(cs,-sn*RimePitch,0),new V(sn/RimePitch,cs,0),V.Back);
        f.Body.Basis=camera.Basis*roll;
        f.Body.Texture=houndPages[row/4];
        f.Body.FlipH=false;
        f.Body.RegionRect=new Rect2(x,y,144,144);
        f.Body.Offset=new Vector2(0,8);
        f.Body.PixelSize=WindPixel;
        var mark=WolfGlyphs.Poses[row][k];
        var actor=(Footing)f.Node;
        var root=new Vector2(f.Position.X,f.Position.Z);
        int k0=(int)MathF.Floor(c.Beat)&15;
        float fraction=c.Beat-MathF.Floor(c.Beat);
        var prev=k<16?WolfGlyphs.Poses[row][k0]:mark;
        var next=k<16?WolfGlyphs.Poses[row][(k0+1)&15]:mark;

        // The shader only corrects the last few source pixels around a
        // LOAD-BEARING paw. Never delay the root or stretch a leg to catch it.
        void Plant(Vector4 pair,int j)
        {
            int at=(j&1)*2;
            var foot=new Vector2(pair[at],pair[at+1]);
            var before=j<2?prev.Front:prev.Hind;
            var after=j<2?next.Front:next.Hind;
            var target=new Vector2(before[at],before[at+1]).Lerp(
                new Vector2(after[at],after[at+1]),fraction);
            Vector2 World(Vector2 p)
            {
                float z=p.Y/RimePitch;
                return root+new Vector2(cs*p.X-sn*z,sn*p.X+cs*z)*WindPixel;
            }
            float lift=k<16?Mathf.Lerp(prev.Lift[j],next.Lift[j],fraction):mark.Lift[j];
            // Mid-transfer drawings 07/15 were fully suspended. Keep the
            // trailing rear paw of the outgoing diagonal on the paving for
            // that beat, so two true diagonal steps read at normal speed.
            bool tail=k==7 && j==3 || k==15 && j==2;
            bool down=k<16 && (mark.Lift[j]<.01f || tail);
            if(tail)target.Y+=1.4f;
            var drift=CarryPawn(World(foot),World(target),down,23f,ref c.Pin[j],ref c.Planted[j],ref c.Released[j],ref lift);
            c.Weight[j]=lift;
            c.Offset[j]=new Vector2(cs*drift.X+sn*drift.Y,(-sn*drift.X+cs*drift.Y)*RimePitch)/WindPixel;
        }
        Plant(mark.Front,0);Plant(mark.Front,1);
        Plant(mark.Hind,2);Plant(mark.Hind,3);
        actor.PawInk(x,y,mark.Front,mark.Hind,c.Weight,c.Offset,c.Yaw);
        if(f.Body.MaterialOverride is ShaderMaterial wash)
        {
            wash.SetShaderParameter("reaction",simple || k is >=24 and <=28?0f:
                Mathf.SmoothStep(.015f,.064f,f.Flash));
            wash.SetShaderParameter("from_x",f.HitFrom.X);
        }
    }

    // The square page is mostly transparent around the back and head.
    // Test the visible ink, not an old standing rectangle or cast shadow.
    bool ReadWolf(Foe f,Hound c,Vector2 pointer)
    {
        var projected=ProjectionInk.On(f.Body,camera.GlobalBasis.Z);
        var pixel=projected.Uv(Ground(pointer))*144;
        if(WolfMask.Covered(c.Heading,c.Cell,pixel))return true;
        // A planted contact may be corrected by a few pixels after separation.
        // Test that small patch in its original unshifted coordinates.
        var part=WolfGlyphs.Poses[c.Heading][c.Cell];
        for(int j=0;j<4;j++)
        {
            if(c.Offset[j]==Vector2.Zero)continue;
            var pair=j<2?part.Front:part.Hind;
            var toe=new Vector2(pair[(j&1)*2],pair[(j&1)*2+1])+WolfPivot;
            float range=(pixel-toe-c.Offset[j]).Length();
            float weight=1-Mathf.SmoothStep(4.5f,17.5f+.92f*c.Offset[j].Length(),range);
            if(weight>0 && WolfMask.Covered(c.Heading,c.Cell,pixel-c.Offset[j]*weight))return true;
        }
        return false;
    }
}
