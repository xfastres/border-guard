using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // The knife carrier is authored at the actual camera pitch. Only the
    // overhead route uses these pages; no inherited arena pose is discarded.
    readonly Texture2D[] soldiers=new Texture2D[4];
    sealed class GuardClip(float angle,int firstStep)
    {
        public float Yaw=angle,Beat=firstStep;
        public int Cell=29,Heading=WolfDir(angle);
        public bool Reverse;
        public Vector2 Weight=Vector2.Zero;
        public readonly bool[] Planted=new bool[2],Released=new bool[2];
        public readonly Vector2[] Pin=new Vector2[2],Offset=new Vector2[2];
    }

    void LoadGuard()
    {
        ulong start=Time.GetTicksUsec();
        for(int page=0;page<soldiers.Length;page++)
        {
            var art=GD.Load<Texture2D>($"res://art/Ragged/Inkbrush/assets/pack{page}.png");
            var size=RaggedInk.Sizes[page];
            if(art==null || art.GetWidth()!=size.X || art.GetHeight()!=size.Y)
                throw new InvalidOperationException("Incomplete guard page "+page);
            soldiers[page]=art;
        }
        if(swordTape || swordVerifying)
            GD.Print($"GUARD load_us={Time.GetTicksUsec()-start} pages=4 native=16 poses=1024");
    }

    static readonly int[] LiftGuard=[36,16,37,17,38,18,39,19];
    static readonly int[] DriveGuard=[32,40,33,41,42,34,43,44];
    static readonly int[] RecoverGuard=[20,45,21,46,22,47,35];

    // Read only the real simulation. A short clash pause holds both the
    // drawing and the countdown. No animation timer can trigger a hit.
    static void TrackGuard(Foe f,GuardClip c,V step,float dt)
    {
        if(f.Wind>0 || f.ReleaseTime>=.13f)
        {
            float facing=MathF.Atan2(f.Mark.Forward.Z,f.Mark.Forward.X);
            int remaining=(int)MathF.Ceiling(f.Wind/dt);
            if(f.Wind<=0)
            {
                c.Yaw=facing;
                int beat=(int)MathF.Round((.24f-f.ReleaseTime)*60);
                c.Cell=RecoverGuard[Math.Clamp(beat,0,6)];
                c.Beat=8;
            }
            else if(remaining<=8)
            {
                c.Yaw=facing;
                c.Cell=DriveGuard[Math.Clamp(8-remaining,0,7)];
            }
            else
            {
                c.Yaw+=Math.Clamp(Mathf.AngleDifference(c.Yaw,facing),-11.2f*dt,11.2f*dt);
                int age=(int)MathF.Round((f.WindLength-f.Wind)*60);
                // Draw the weight back over the nearest loaded foot before
                // raising the sword. The attacking hand never changes.
                if(age<6 && c.Cell<16 && Math.Abs(8-c.Cell)>1)c.Cell+=Math.Sign(8-c.Cell);
                else c.Cell=LiftGuard[Math.Clamp((age-6)/2,0,7)];
            }
        }
        else if(f.Stun>0)
        {
            c.Cell=c.Cell<16 || c.Cell==35?63:f.Recoil>.076f?23:f.Recoil>.031f?30:31;
            c.Beat=8;
        }
        else if(step.LengthSquared()>.0000001f)
        {
            float toward=Flat(f.Angle).Dot(step.Normalized());
            if(toward<-.23f)c.Reverse=true;
            else if(toward>.18f)c.Reverse=false;
            float bearing=MathF.Atan2(step.Z,step.X)+(c.Reverse?Mathf.Pi:0);
            c.Yaw+=Math.Clamp(Mathf.AngleDifference(c.Yaw,bearing),-9.4f*dt,9.4f*dt);
            c.Beat=(c.Beat+step.Length()*(c.Reverse?-1:1)/(WindPixel*4.1f)+16)%16;
            c.Cell=(int)MathF.Floor(c.Beat+.5f)&15;
        }
        else
        {
            c.Cell=29;
            c.Yaw+=Math.Clamp(Mathf.AngleDifference(c.Yaw,f.Angle),-8.6f*dt,8.6f*dt);
        }
        c.Heading=WolfDir(c.Yaw);
    }

    static float GuardArc(int cell)=>cell switch
    {
        42=>.16f,34=>.39f,43=>.67f,44=>.89f,20=>1,
        45=>.82f,21=>.58f,46=>.32f,22=>.14f,60=>.57f,61=>.33f,62=>.14f,
        _=>0
    };

    // The sixteen silhouettes never roll as a substitute for leg motion.
    // During the actual sweep, reconcile only the remaining +/-11.25 deg
    // with the *locked* danger. Project about the blade plane, not the
    // boot plane: tall art otherwise swings off target at intermediate yaws.
    void PaintGuard(Foe f,GuardClip c)
    {
        int row=c.Heading,k=c.Cell;
        var mark=RaggedInk.Pose(row,k);
        float amount=GuardArc(k);
        float residual=amount*Mathf.AngleDifference((4-row)*(Mathf.Pi/8),c.Yaw);
        float cs=MathF.Cos(residual),sn=MathF.Sin(residual);
        var roll=new Basis(new V(cs,-sn*RimePitch,0),new V(sn/RimePitch,cs,0),V.Back);
        float plane=RaggedInk.Pose(row,20).Height*.46947156f;
        var comp=new Vector2(-sn*plane/RimePitch,(1-cs)*plane);
        var half=mark.Tile.Size*.5f;
        f.Body.Basis=camera.Basis*roll;
        f.Body.Texture=soldiers[row>>2];
        f.Body.FlipH=false;
        f.Body.RegionRect=mark.Tile;
        f.Body.Offset=new Vector2(half.X-mark.Anchor.X+comp.X,mark.Anchor.Y-half.Y-comp.Y);
        f.Body.PixelSize=WindPixel;
        var origin=new Vector2(f.Position.X,f.Position.Z);
        int k0=(int)MathF.Floor(c.Beat)&15;
        float between=c.Beat-MathF.Floor(c.Beat);
        var lower=k<16?RaggedInk.Pose(row,k0):mark;
        var upper=k<16?RaggedInk.Pose(row,(k0+1)&15):mark;

        // After crowd separation, pin the supported shoe. The local
        // compensation is removed at the floor under both braced feet.
        for(int j=0;j<2;j++)
        {
            var sole=new Vector2(mark.Feet[2*j],mark.Feet[2*j+1]/RimePitch);
            var ground=origin+sole*WindPixel;
            var raw=new Vector2(lower.Feet[2*j],lower.Feet[2*j+1]).Lerp(
                new Vector2(upper.Feet[2*j],upper.Feet[2*j+1]),between);
            var trace=origin+new Vector2(raw.X,raw.Y/RimePitch)*WindPixel;
            float lift=k<16?Mathf.Lerp(lower.Air[j],upper.Air[j],between):mark.Air[j];
            // Keep the same sole between atlas samples. Only the swinging
            // pixels bridge the gap to the next real drawing; never slide both.
            bool planted=k<16 && mark.Air[j]<.01f;
            var residue=CarryPawn(ground,trace,planted,19f,ref c.Pin[j],ref c.Planted[j],ref c.Released[j],ref lift);
            c.Weight[j]=lift;
            c.Offset[j]=new Vector2(residue.X,residue.Y*RimePitch)/WindPixel-comp;
        }
        ((Footing)f.Node).GuardInk(mark,c.Offset,c.Yaw,c.Weight);
        PaintNightGuard(f,c,mark);
        if(f.Body.MaterialOverride is ShaderMaterial wash)
        {
            wash.SetShaderParameter("reaction",simple || f.Hp<=0?0f:
                Mathf.SmoothStep(.015f,.064f,f.Flash));
            wash.SetShaderParameter("from_x",f.HitFrom.X);
        }
    }

    bool ReadGuard(Foe f,GuardClip c,Vector2 pointer)
    {
        var mark=RaggedInk.Pose(c.Heading,c.Cell);
        var uv=ProjectionInk.On(f.Body,camera.GlobalBasis.Z).Uv(Ground(pointer))*f.Body.RegionRect.Size
            -((Footing)f.Node).PaperMargin;
        var left=uv-mark.Anchor-new Vector2(mark.Feet.X,mark.Feet.Y)-c.Offset[0];
        var right=uv-mark.Anchor-new Vector2(mark.Feet.Z,mark.Feet.W)-c.Offset[1];
        int near=left.LengthSquared()<=right.LengthSquared()?0:1;
        float gap=(near==0?left:right).Length();
        var offset=c.Offset[near]*(1-Mathf.SmoothStep(4.5f,17.5f+.92f*c.Offset[near].Length(),gap));
        return RaggedInk.Covered(c.Heading,mark,uv-offset);
    }

    // Killed while loading, descending or recovering: take the closest
    // dropped-arm drawing, NEVER step through cell 20 as if a hit fired.
    static int GuardDrop(int cell)=>cell switch
    {
        <16=>63,63 or 29 or 36 or 30 or 47 or 35=>31,23=>30,
        16=>36,37=>16,17=>37,38=>54,18=>53,39 or 19 or 32 or 40=>52,33=>40,
        41 or 42 or 34=>57,43 or 44=>60,
        20=>45,45=>21,21=>46,46=>22,22=>47,
        >=52 and <=55 or 57 or 58 or 60 or 61=>cell+1,
        _=>24
    };
    static readonly int[] FoldGuard=[25,48,26,49,50,27,51,28];

    void FallGuard(Foe f,GuardClip c)
    {
        int start=c.Cell;
        Animate(f.Node,.55f,t=>
        {
            int age=(int)(t*33);
            if(age<8)
            {
                int dropped=start;
                for(int j=0;j<=age;j++)dropped=GuardDrop(dropped);
                c.Cell=dropped;
            }
            else c.Cell=FoldGuard[Math.Clamp((age-8)/2,0,7)];
            PaintGuard(f,c);
            if(t>.38f)f.Body.RenderPriority=1;
            CoverEnemy(f,t<=.38f && f.Body.RenderPriority>body.RenderPriority);
            f.Body.Transparency=Mathf.SmoothStep(.48f,.98f,t);
        });
    }
}
