using Godot;

// Original Lost Lingguan folio: hand-registered parts from the owner's paint.
// All polygon coordinates refer to gate_warden.png (690x588) except the six
// articulated gait pieces, which use the verified warden-stride.png box map.
// The foot/root, viewpoint, telegraph and authored damage are not followed by
// any of these data tracks.
internal static class WardenBook
{
    static Vector2 V(float x,float y)=>new(x,y);
    public static NightFolio Rig(Node3D actor,Texture2D original,Texture2D gait)
    {
        var r=new NightFolio(actor,new(690,588),new(151,162));
        r.Joint("Hips",V(269,342));
        r.Joint("Chest",V(280,232),"Hips");
        r.Joint("Head",V(205,188),"Chest");
        r.Joint("Crest",V(276,125),"Head");
        r.Joint("Mantle",V(341,176),"Chest");
        r.Joint("FreeUpper",V(119,212),"Chest");
        r.Joint("FreeFore",V(88,279),"FreeUpper");
        r.Joint("Gauntlet",V(47,325),"FreeFore");
        r.Joint("GuardRear",V(122,188),"Chest");
        r.Joint("WeaponUpper",V(345,219),"Chest");
        r.Joint("GuardFront",V(338,172),"WeaponUpper");
        r.Joint("WeaponFore",V(410,268),"WeaponUpper");
        r.Joint("WeaponHand",V(445,351),"WeaponFore");
        r.Joint("Axe",V(445,351),"WeaponHand");
        r.Joint("Sash",V(261,333),"Hips");
        void Cut(string joint,int z,string part,params Vector2[] pts)
            =>r.Piece(joint,original,z,part,Vector2.Zero,pts);
        Cut("Mantle",-10,"WindCloak",
            V(334,117),V(380,59),V(500,38),V(690,50),V(690,348),V(564,324),
            V(497,311),V(468,282),V(436,271),V(429,206),V(395,157));
        Cut("FreeUpper",-6,"UnarmedPaddedUpper",
            V(91,202),V(157,198),V(186,237),V(141,279),V(93,302),V(68,262));
        Cut("FreeFore",-5,"UnarmedWristGuard",
            V(88,242),V(122,247),V(146,270),V(110,309),V(74,329),V(31,335),
            V(25,296),V(50,265));
        Cut("Gauntlet",-4,"OpenClaw",
            V(50,294),V(89,304),V(96,334),V(63,371),V(15,377),V(4,340),V(14,314));
        Cut("GuardRear",-3,"FarShoulder",
            V(97,144),V(147,155),V(166,182),V(160,240),V(129,262),V(91,229),V(71,210));
        // The true plate overlaps both the chest and the root of the upper arm.
        // The wide tabard closes the waist when either thigh takes the load.
        Cut("Chest",2,"Cuirass",
            V(119,206),V(175,186),V(264,144),V(296,134),V(346,156),V(361,213),
            V(383,250),V(365,302),V(319,343),V(239,359),V(160,333),V(128,288));
        Cut("Sash",3,"TornTabard",
            V(175,304),V(229,285),V(284,295),V(326,314),V(361,343),V(351,402),
            V(419,502),V(422,561),V(328,560),V(248,525),V(199,458),V(187,405),V(118,372));
        Cut("WeaponUpper",4,"HeavyUpper",
            V(302,190),V(378,160),V(430,180),V(439,222),V(450,268),V(425,299),
            V(381,288),V(348,260),V(321,238));
        Cut("WeaponFore",5,"ArticulatedBracer",
            V(386,238),V(434,219),V(454,252),V(476,324),V(472,368),V(436,369),
            V(402,340),V(391,308),V(380,270));
        Cut("Axe",7,"Haft",
            V(356,324),V(370,316),V(400,323),V(426,337),V(456,344),
            V(491,354),V(517,359),V(513,389),V(490,389),V(462,373),V(429,367),V(389,352),V(348,339));
        Cut("Axe",7,"Crescent",
            V(482,355),V(505,340),V(526,347),V(546,323),V(580,334),
            V(606,345),V(644,366),V(666,389),V(690,430),V(690,478),
            V(627,487),V(563,475),V(516,448),V(488,425),V(472,400));
        Cut("WeaponHand",8,"ClosedGrip",
            V(418,313),V(457,309),V(468,334),V(475,363),V(457,380),V(427,377),V(410,350));
        Cut("GuardFront",9,"ArticulatedPauldron",
            V(250,186),V(266,143),V(299,120),V(328,122),V(349,140),V(363,137),
            V(390,146),V(421,174),V(418,203),V(391,215),V(381,241),V(355,267),
            V(313,245),V(284,212));
        Cut("Head",10,"HornedFace",
            V(120,101),V(149,49),V(181,51),V(185,101),V(219,77),
            V(270,94),V(274,126),V(251,168),V(246,210),V(218,238),
            V(185,267),V(135,274),V(130,230),V(118,212));
        Cut("Crest",11,"LooseMane",
            V(151,137),V(177,95),V(202,65),V(233,49),V(287,31),V(345,21),V(392,27),
            V(403,59),V(373,104),V(324,126),V(287,141),V(250,171),V(216,156),V(180,174));

        void Leg(string id,int layer,Vector2 joint,Rect2 box,Vector2 atlas)
        {
            r.Joint(id,joint);
            var (lo,hi)=(box.Position,box.End);
            r.Piece(id,gait,layer,id+"Ink",atlas-lo,lo,V(hi.X,lo.Y),hi,V(lo.X,hi.Y));
        }
        Leg("ThighA",-1,GateStep.HipA,new Rect2(54,342,171,119),V(4,4));
        Leg("GreaveA",-1,GateStep.KneeA,new Rect2(74,417,85,117),V(183,4));
        Leg("BootA",0,GateStep.HomeA,new Rect2(15,501,119,67),V(674,4));
        Leg("ThighB",-2,GateStep.HipB,new Rect2(296,376,162,125),V(332,4));
        Leg("GreaveB",-2,GateStep.KneeB,new Rect2(390,437,125,112),V(502,4));
        Leg("BootB",0,GateStep.HomeB,new Rect2(447,524,114,61),V(798,4));

        Order(r,"sweep",0);Order(r,"hook",1);Order(r,"seal",2);
        Order(r,"sweep_urgent",0,true);Order(r,"hook_urgent",1,true);Order(r,"seal_urgent",2,true);
        Other(r);
        return r;
    }

    static readonly double[] Act=[0,.17,.35,.57,.77,.90,1,1.056,1.137,1.25,1.4];
    static void Order(NightFolio r,string action,int move,bool second=false)
    {
        var a=r.Add(action,1.4f);
        void Rotate(string joint,params float[] degrees)
            =>PoseLattice.Turns(a,r.Path(joint),Act,degrees);
        void Slide(string j,params Vector2[] offsets)
        {
            var o=r.Joints[j].Position;
            PoseLattice.Points(a,r.Path(j),Act,offsets.Select(d=>o+d).ToArray());
        }
        var guard=Vector2.Zero;
        if(move==0) // broad load across the ribs, let the axe drag behind the turn
        {
            Slide("Hips",guard,V(4,3),V(7,16),V(11,13),V(14,10),V(7,10),V(-20,19),V(-21,19),V(-14,13),V(-8,8),guard);
            Rotate("Chest",0,2,11,16,22,10,-16,-21,-13,-4,0);
            Rotate("WeaponUpper",0,5,-14,-24,-12,16,39,43,36,18,0);
            Rotate("WeaponFore",0,-5,-17,-14,-8,6,18,22,18,9,0);
            Rotate("Axe",0,-12,-24,-17,32,76,112,112,96,43,0);
            Rotate("FreeFore",0,8,15,20,21,10,-13,-17,-10,-5,0);
        }
        else if(move==1) // tight backhand chamber against the half-turned pauldron
        {
            Slide("Hips",guard,V(1,5),V(-7,11),V(-13,18),V(-15,18),V(-9,22),V(11,16),V(15,18),V(6,7),V(2,4),guard);
            Rotate("Chest",0,-5,-12,-18,-21,-13,12,19,15,6,0);
            Rotate("WeaponUpper",0,12,22,29,34,27,1,0,8,4,0);
            Rotate("WeaponFore",0,2,19,29,26,21,21,19,15,7,0);
            Rotate("Axe",0,17,29,44,54,85,138,137,103,41,0);
            Rotate("FreeFore",0,0,-14,-28,-32,-26,-15,10,8,3,0);
        }
        else // upright lift then a two-knee compression at the original landing
        {
            Slide("Hips",guard,V(-6,11),V(-8,19),V(-1,8),V(4,-10),V(9,-18),V(-12,41),V(-14,45),V(-10,33),V(-5,12),guard);
            Rotate("Chest",0,7,10,5,-7,-14,14,21,13,5,0);
            Rotate("WeaponUpper",0,-6,-28,-55,-64,-56,-19,-17,-19,-10,0);
            Rotate("WeaponFore",0,-13,-32,-48,-49,-40,-2,-6,-4,-4,0);
            Rotate("Axe",0,-8,-12,-22,-39,-25,78,81,52,20,0);
            Rotate("FreeFore",0,4,10,19,31,38,-13,-22,-20,-11,0);
        }
        float motion=(move==0?1:move==1?-.79f:.46f)*(second?1.2f:1);
        Rotate("Head",0,-3,-7,-9,-8,-3,-5,-8,-6,-3,0);
        Rotate("Crest",0,2*motion,7*motion,9*motion,8*motion,6*motion,-7*motion,-17*motion,-11*motion,4*motion,0);
        Rotate("Mantle",0,-4*motion,-8*motion,-11*motion,-13*motion,-12*motion,6*motion,16*motion,18*motion,8*motion,0);
        Rotate("Sash",0,1*motion,3*motion,4*motion,6*motion,4*motion,-4*motion,-10*motion,-11*motion,-5*motion,0);
        Rotate("GuardFront",0,-1,-4,-6,-6,-2,4,9,6,2,0);
    }

    static void Other(NightFolio r)
    {
        r.Add("atEase",1);
        void Compose(string clip,double[] t,Vector2[] pelvis,float[] chest,float[] upper,float[] blade)
        {
            var a=r.Add(clip,(float)t[^1]);
            var hip=r.Joints["Hips"].Position;
            PoseLattice.Points(a,"Hips",t,pelvis.Select(x=>hip+x).ToArray());
            PoseLattice.Turns(a,r.Path("Chest"),t,chest);
            PoseLattice.Turns(a,r.Path("WeaponUpper"),t,upper);
            PoseLattice.Turns(a,r.Path("Axe"),t,blade);
        }
        var o=Vector2.Zero;
        var phase=new double[]{0,.079,.147,.222,.31,.55};
        Compose("phase",phase,[o,V(-5,20),V(-9,30),V(-3,14),V(5,4),o],
            [0,14,19,7,3,0],[0,7,14,11,4,0],[0,9,14,10,3,0]);
        Compose("break",[0,.10,.24,.48],[o,V(-14,34),V(-12,25),o],[0,-17,-11,0],[0,16,9,0],[0,33,23,0]);
        Compose("brace",[0,.055,.15,.245],[o,V(9,12),V(4,8),o],[0,-9,-6,0],[0,7,12,0],[0,14,9,0]);
        Compose("knee",[0,.108,.238,.361,.55],[o,V(-8,13),V(-28,52),V(-39,67),V(-48,79)],
            [0,4,-18,-33,-48],[0,7,11,15,17],[0,9,16,28,39]);
    }

    public static void Boots(NightFolio r,GateStep step)
    {
        var delta=r.Joints["Hips"].Position-r.Rest("Hips");
        void Fold(string suffix,Vector2 hip,Vector2 knee,Vector2 foot,Vector2 home,Vector2 ankle,bool a)
        {
            var cuff=foot+ankle-home;
            // Knees take a small part of the torso's load. Both heels keep
            // the exact positions supplied by the existing ground runner.
            var joint=knee+delta*.28f;
            r.Link("Thigh"+suffix,hip+delta,joint,a?GateStep.KneeA:GateStep.KneeB);
            r.Link("Greave"+suffix,joint,cuff,ankle);
            r.Pin("Boot"+suffix,foot);
            int depth=foot.Y>=(a?step.DrawB.Y:step.DrawA.Y)?1:0;
            r.Joints["Thigh"+suffix].ZIndex=depth;
            r.Joints["Greave"+suffix].ZIndex=depth;
            r.Joints["Boot"+suffix].ZIndex=depth;
        }
        Vector2 a=step.DrawA,b=step.DrawB;
        Fold("A",GateStep.HipA,GateStep.Knee(a,true),a,GateStep.HomeA,V(93,511),true);
        Fold("B",GateStep.HipB,GateStep.Knee(b,false),b,GateStep.HomeB,V(475,531),false);
    }
}
