using Godot;

public partial class Game
{
    static readonly Vector2I GuardBorder=new(25,19);
    sealed class GuardPaint(NightFolio rig,int heading,RaggedInk.Track basePose)
    {
        public readonly NightFolio Rig=rig;
        public readonly int Heading=heading;
        public readonly RaggedInk.Track Base=basePose;
        public bool Active;
        public float FirstStun;
        public Vector2 PlantedLeft,PlantedRight;
        public string Clip="ready";
        public double Age;
    }
    sealed partial class Foe
    {
        public GuardPaint? GuardPaper;
    }

    // One living portrait at a time. The hooked snow elite stays in the
    // real roster with its existing footing, pickup alpha and danger rules.
    void PaintNightGuard(Foe f,GuardClip c,RaggedInk.Track mark)
    {
        if(!AuthoredNight)return;
        var feet=(Footing)f.Node;
        bool wind=f.Plan.Role==EnemyRole.Hook && f.Plan.Battle==4 && f.Arrival<=0 &&
            (f.Wind>0 || f.ReleaseTime>.116f);
        bool wound=!wind && f.Arrival<=0 && f.Stun>0;
        int dir=wind?WolfDir(MathF.Atan2(f.Mark.Forward.Z,f.Mark.Forward.X)):c.Heading;
        bool show=f.Hp>0 && (wind || wound) && dir is 4 or 12;
        if(!show)
        {
            if(f.GuardPaper is {Active:true} old)
            {
                old.Active=false;
                old.Rig.Page.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
                feet.PaperMargin=Vector2.Zero;
                ((ShaderMaterial)f.Body.MaterialOverride!).SetShaderParameter("folio_alive",0f);
            }
            return;
        }
        var paper=f.GuardPaper;
        if(paper==null || paper.Heading!=dir)
        {
            paper?.Rig.Page.QueueFree();
            var rest=RaggedInk.Pose(dir,29);
            var rig=GuardRig(f,dir,rest);
            paper=f.GuardPaper=new GuardPaint(rig,dir,rest);
        }
        if(wound && (!paper.Active || paper.Clip!="wound" || f.Stun>paper.FirstStun))
            paper.FirstStun=f.Stun;
        paper.Active=true;
        paper.Clip=wound?"wound":"hook";
        float ticks=Engine.PhysicsTicksPerSecond;
        float span=MathF.Ceiling(f.WindLength*ticks-.00001f)/ticks;
        paper.Age=wound
            ?Math.Clamp(.24*(1-f.Stun/Math.Max(.001f,paper.FirstStun)),0,.24)
            :f.Wind>0 ? Math.Clamp((f.WindLength-f.Wind)/Math.Max(.01f,span),0,.99999f)
            : 1+Math.Clamp(.24-f.ReleaseTime,0,.125);
        paper.Rig.Page.RenderTargetUpdateMode=SubViewport.UpdateMode.WhenVisible;
        paper.Rig.Page.Size=(Vector2I)mark.Tile.Size+2*GuardBorder;
        feet.PaperMargin=(Vector2)GuardBorder;
        paper.Rig.Sheet.Position=(Vector2)GuardBorder+mark.Anchor-paper.Base.Anchor;
        paper.Rig.Sample(paper.Clip,paper.Age);
        void MatchBoot(string name,int leg,Vector2 at,Vector2 from)
        {
            var p=paper.Rig.Joints[name];
            p.Position=paper.Base.Anchor+at+c.Offset[leg];
            // Preserve the hinge at the shin: only retarget the support
            // card, not the actor's root or guarded hit position.
            if(p.Position.DistanceTo(from+paper.Base.Anchor)>25f)
                p.Position=from+paper.Base.Anchor+(p.Position-from-paper.Base.Anchor).LimitLength(25);
        }
        MatchBoot("BackKnee",0,new Vector2(mark.Feet.X,mark.Feet.Y),new Vector2(paper.Base.Feet.X,paper.Base.Feet.Y));
        MatchBoot("FrontKnee",1,new Vector2(mark.Feet.Z,mark.Feet.W),new Vector2(paper.Base.Feet.Z,paper.Base.Feet.W));
        paper.PlantedLeft=paper.Rig.Joints["BackKnee"].Position;
        paper.PlantedRight=paper.Rig.Joints["FrontKnee"].Position;
        paper.Rig.ApplyTo(f.Body);
        var ink=(ShaderMaterial)f.Body.MaterialOverride!;
        ink.SetShaderParameter("folio_size",mark.Tile.Size);
        ink.SetShaderParameter("folio_alive",1f);
    }

    void SampleGuardInk(double ahead)
    {
        if(ahead<=0 || !AuthoredNight)return;
        foreach(var f in foes)
        {
            if(f.GuardPaper is not {Active:true} paper || f.Hp<=0)continue;
            double t=paper.Clip=="wound"?
                Math.Min(.24,paper.Age+.24*ahead/Math.Max(.001,paper.FirstStun)):
                f.Wind>0?Math.Min(.99999,paper.Age+ahead/Math.Max(.01,f.WindLength)):
                Math.Min(1.125,paper.Age+ahead);
            paper.Rig.Sample(paper.Clip,t);
            // Both support positions belong to the last physical ground
            // update. An extra display sample is not a second footfall.
            var left=paper.Rig.Joints["BackKnee"];
            var right=paper.Rig.Joints["FrontKnee"];
            left.Position=paper.PlantedLeft;
            right.Position=paper.PlantedRight;
        }
    }

    NightFolio GuardRig(Foe f,int dir,RaggedInk.Track mark)
    {
        var r=new NightFolio(f.Node,(Vector2I)mark.Tile.Size,GuardBorder);
        bool right=dir==4;
        Vector2 v(float x,float y)=>new(x,y);
        var paint=soldiers[dir>>2];
        r.Joint("Coat",right?v(48,48):v(54,44));
        r.Joint("Head",right?v(55,29):v(45,26),"Coat");
        r.Joint("Tail",right?v(36,25):v(55,22),"Coat");
        r.Joint("Arm",right?v(47,37):v(51,33),"Coat");
        r.Joint("Wrist",mark.Anchor+mark.Hand,"Arm");
        r.Joint("Steel",mark.Anchor+mark.Hand,"Wrist");
        r.Joint("BackKnee",mark.Anchor+v(mark.Feet.X,mark.Feet.Y));
        r.Joint("FrontKnee",mark.Anchor+v(mark.Feet.Z,mark.Feet.W));
        void Ink(string joint,string name,int z,params Vector2[] pts)=>r.Piece(joint,paint,z,name,mark.Tile.Position,pts);
        if(right)
        {
            Ink("Tail","OchreBanner",-4,v(1,7),v(22,6),v(28,17),v(42,13),v(47,27),v(35,38),v(13,29),v(1,22));
            Ink("Coat","SkirtAndMail",1,v(38,14),v(56,14),v(65,28),v(63,48),v(59,57),v(54,62),v(40,63),v(29,55),v(18,52),v(25,37));
            Ink("BackKnee","SkirtBootBack",0,v(37,53),v(58,51),v(65,63),v(64,84),v(59,93),v(36,96),v(29,83),v(25,70));
            Ink("FrontKnee","SkirtBootFront",2,v(28,55),v(48,57),v(54,72),v(49,82),v(42,96),v(26,95),v(20,87),v(24,77));
            Ink("Head","BoneVisor",7,v(45,18),v(53,9),v(62,10),v(69,17),v(69,29),v(65,36),v(52,39),v(44,31));
            Ink("Arm","KnifeBracer",4,v(40,29),v(55,29),v(66,41),v(71,59),v(66,70),v(51,69),v(46,58),v(43,48),v(36,40));
            Ink("Steel","Knife",5,v(63,62),v(88,64),v(102,65),v(102,75),v(88,76),v(70,71),v(62,71));
            Ink("Wrist","FingerClasp",6,v(54,58),v(64,58),v(72,62),v(73,70),v(66,76),v(56,74),v(53,67));
        }
        else
        {
            Ink("Tail","OchreBanner",-4,v(52,14),v(74,10),v(104,29),v(104,57),v(83,53),v(67,42),v(55,31));
            Ink("Coat","SkirtAndMail",1,v(41,13),v(59,13),v(67,28),v(67,43),v(73,51),v(61,61),v(47,53),v(44,48),v(36,42),v(40,31));
            Ink("BackKnee","SkirtBootBack",0,v(59,43),v(69,43),v(78,56),v(85,78),v(81,89),v(66,80),v(56,68),v(51,55));
            Ink("FrontKnee","SkirtBootFront",2,v(40,44),v(55,42),v(64,50),v(54,64),v(47,82),v(39,91),v(23,92),v(24,80),v(33,61));
            Ink("Head","BoneVisor",7,v(36,7),v(45,7),v(56,12),v(58,22),v(54,29),v(45,34),v(36,33),v(31,24),v(31,13));
            Ink("Arm","KnifeBracer",4,v(49,27),v(60,34),v(61,46),v(54,53),v(43,50),v(41,47),v(38,40),v(40,34));
            Ink("Steel","Knife",5,v(46,29),v(44,37),v(33,40),v(3,48),v(1,37),v(23,33),v(36,29));
            Ink("Wrist","FingerClasp",6,v(39,27),v(47,30),v(49,37),v(45,42),v(36,40),v(33,35),v(34,31));
        }
        var phase=new double[]{0,.055,.116,.185,.24};
        var wound=r.Add("wound",.24f);
        float sign=right?1:-1;
        var root=r.Joints["Coat"].Position;
        PoseLattice.Points(wound,"Coat",phase,root,root+v(-8*sign,5),root+v(-7*sign,8),root+v(-3*sign,5),root);
        PoseLattice.Turns(wound,"Coat",phase,0,-16*sign,-12*sign,-5*sign,0);
        PoseLattice.Turns(wound,r.Path("Head"),phase,0,8*sign,-1*sign,-7*sign,0);
        PoseLattice.Turns(wound,r.Path("Tail"),phase,0,8*sign,20*sign,6*sign,0);
        PoseLattice.Turns(wound,r.Path("Arm"),phase,0,-13*sign,-20*sign,-7*sign,0);
        PoseLattice.Turns(wound,r.Path("Steel"),phase,0,9*sign,20*sign,9*sign,0);

        var n=new double[]{0,.24,.50,.72,.88,1,1.044,1.125};
        var hook=r.Add("hook",1.125f);
        PoseLattice.Points(hook,"Coat",n,root,root+v(-2*sign,3),root+v(-4*sign,5),root+v(-4*sign,4),
            root+v(1*sign,4),root+v(7*sign,8),root+v(8*sign,8),root);
        PoseLattice.Turns(hook,"Coat",n,0,-6*sign,-13*sign,-16*sign,0,17*sign,18*sign,0);
        PoseLattice.Turns(hook,r.Path("Arm"),n,0,-8*sign,-26*sign,-34*sign,-20*sign,11*sign,18*sign,0);
        PoseLattice.Turns(hook,r.Path("Wrist"),n,0,-17*sign,-27*sign,-29*sign,-5*sign,17*sign,21*sign,0);
        PoseLattice.Turns(hook,r.Path("Steel"),n,0,-16*sign,-24*sign,-26*sign,-15*sign,-13*sign,-9*sign,0);
        PoseLattice.Turns(hook,r.Path("Tail"),n,0,3*sign,11*sign,14*sign,7*sign,-3*sign,-18*sign,0);
        return r;
    }
}
