using Godot;
using System;

namespace LingguanInk;

internal abstract partial class V12HomeBrush : Node2D
{
    protected static Color C(string h)=>new(h);
    protected void Line(float x,float y,float x2,float y2, Color c,float w=1.5f)=>DrawLine(new(x,y),new(x2,y2),c,w,true);
    protected void Shape(Color c,params Vector2[] pts)=>DrawColoredPolygon(pts,c);
    protected void Ring(float x,float y,float rx,float ry,Color c,float width=1.5f)
    {
        Vector2 prev=new(x+rx,y);
        for(int i=1;i<=32;i++){float t=i*Mathf.Tau/32; Vector2 p=new(x+rx*Mathf.Cos(t),y+ry*Mathf.Sin(t));DrawLine(prev,p,c,width,true);prev=p;}
    }
    protected void Ellipse(float x,float y,float rx,float ry,Color c)
    {
        DrawSetTransform(new(x,y),0,new(rx,ry));DrawCircle(Vector2.Zero,1,c);DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }
    protected void Text(float x,float y,string word,int size,Color c,bool title=false)
        =>DrawString(title?InkUiTheme.TitleFont():InkUiTheme.BodyFont(),new(x,y),word,HorizontalAlignment.Left,-1,size,c);
}
internal sealed partial class V12HomeGround : V12HomeBrush
{
    public override void _Draw()
    {
        DrawRect(new(-32,-30,1084,704),C("10191f"));
        Shape(C("1d2b32"),new(15,75),new(954,52),new(1010,559),new(981,631),new(41,630),new(0,496));
        Shape(C("29383c"),new(54,101),new(935,84),new(964,583),new(925,613),new(55,605));
        // Courtyard masonry courses with a fixed, quiet value range. Geometry never changes frame to frame.
        Color[] stone={C("303f43"),C("2d3b40"),C("334246"),C("2d3e43"),C("354549")};
        var rng=new Random(24019);
        for(int r=0;r<17;r++)
        {
            float y=100+r*30; float x=55;
            while(x<946)
            {
                float w=Math.Min(946-x,34+rng.Next(48));
                if(w>6)Shape(stone[rng.Next(stone.Length)],new(x+1,y+2),new(x+w-1,y),new(x+w-2,y+27),new(x,y+28));
                x+=w;
            }
        }
        // Three processional ribbons mark walkable lanes; restrained inlay leaves hero and landmarks dominant.
        foreach(int y in new[]{282,481})
        {
            DrawRect(new(61,y-10,885,22),C("38484a"));
            Line(60,y-10,946,y-10,C("526060"),1);Line(63,y+12,945,y+12,C("263637"),2);
            for(int x=68;x<930;x+=49) Line(x,y-8,x+3,y+10,C("2c3b3e"),1.1f);
        }
        for(int i=0;i<14;i++)
        {
            float x=73+i*64;
            Shape(C("1c282d"),new(x-12,92),new(x+15,82),new(x+27,91),new(x,102));
            Line(x-13,89,x+14,80,C("577074"),1.5f);
        }
        Line(62,95,944,86,C("89938a"),1.5f);
        for(int k=0;k<42;k++)
        {
            float x=rng.Next(35,982),y=rng.Next(115,607);
            if(x>76&&x<937 && rng.Next(5)!=0)continue;
            Line(x,y,x-4,y-9,C("53665f"),1.2f);Line(x,y,x+5,y-8,C("455a54"),1.4f);
        }
        DrawPine(19,210,1.1f);DrawPine(981,190,.92f);DrawPine(14,578,.72f);
        for(int i=0;i<20;i++){float x=rng.Next(84,918),y=rng.Next(156,585); Line(x,y,x+7,y-2,C("64534b"),1.2f);}
    }
    private void DrawPine(float x,float y,float s)
    {
        Line(x,y,x+5*s,y-72*s,C("242a29"),11*s);
        for(int i=0;i<3;i++)
        {
            float yy=y-33*s-i*23*s, r=(43-i*7)*s;
            Shape(C("192a2b"),new(x-r,yy+3),new(x-8*s,yy-18*s),new(x+7*s,yy-27*s),new(x+r,yy-2*s),new(x+2*s,yy+6*s));
            Line(x-r,yy+2,x-8*s,yy-14*s,C("40544f"),2*s);
        }
    }
}

internal sealed partial class V12HomeLandmark : V12HomeBrush
{
    internal V12HomeSite Site=null!;
    internal int Rank;
    internal bool Near;
    public override void _Draw()
    {
        var key=Site.Key;var ink=Site.Ink;
        Ellipse(3,4,78,19,new Color(.02f,.03f,.045f,.42f));
        if(key!="gate"){
            Shape(C("1f2d31"),new(-72,-9),new(-34,-23),new(38,-23),new(71,-8),new(65,7),new(29,18),new(-39,16),new(-68,6));
            Line(-66,6,-38,16,C("53645f"),2);Line(-38,16,28,18,C("667570"),2);
        }
        if(key=="gate") Gate();
        else if(Rank==0) Ruin(key,ink);
        else switch(key){
            case "pool":Pool(ink);break;case "forge":Forge(ink);break;
            case "arena":Arena(ink);break;case "dao":Daotai(ink);break;
            case "retreat":Hut(true,ink);break;default:Hut(false,ink);break;
        }
        if(Rank>=2){Annex(key,ink);}
        if(Near)Ring(0,key=="gate"?-10:33,24,7,new Color(ink.R,ink.G,ink.B,.90f),1.8f);
        string label=Site.Title+(Rank==0&&key!="gate"?" · 遗址":"");
        int w=(int)InkUiTheme.BodyFont().GetStringSize(label,HorizontalAlignment.Left,-1,16).X;
        DrawRect(new(-w*.5f-8,19,w+16,21),new Color(.05f,.09f,.10f,.91f));
        Text(-w*.5f,35,label,16,Near?C("fff3c4"):C("e1dfc9"));
    }
    // Upgrades reveal a functional silhouette (not the same lantern pair in six places).
    void Annex(string key,Color c)
    {
        var dark=C("293f40");var brass=C("bda277");
        switch(key){
            case "library":
                Shape(dark,new(43,-13),new(61,-19),new(75,-12),new(58,-4));
                for(int i=0;i<3;i++){Line(49+i*5,-13-i,52+i*5,-26-i,c,3);Line(51+i*5,-14-i,54+i*5,-22-i,brass,1);}
                break;
            case "retreat":
                for(int i=0;i<3;i++)Ring(54,-6-i*5,15-i*3,4-i*.5f,c.Darkened(.15f+i*.12f),1.4f);
                Line(54,-12,54,-27,brass,2);break;
            case "forge":
                Shape(dark,new(40,-10),new(64,-15),new(76,-9),new(61,-4),new(59,2),new(48,1));
                Line(49,-9,66,-12,brass,2);Line(56,-9,68,-25,c,3);Line(64,-27,73,-22,brass,4);break;
            case "arena":
                Line(47,0,50,-40,brass,3);Shape(c.Darkened(.2f),new(50,-38),new(72,-30),new(51,-22));
                Ring(51,1,15,4,c,1);break;
            case "pool":
                Ring(54,-4,15,5,c,2);Line(49,-4,47,-28,brass,2);Line(51,-4,62,-29,c,2);break;
            case "dao":
                Ring(55,-6,14,4,c,2);Shape(brass,new(51,-12),new(54,-29),new(60,-18),new(58,-10));break;
        }
    }
    void Ruin(string key,Color ink)
    {
        // Distinct silhouettes survive as ruins; rebuilding changes height, not just hue or label.
        for(int i=0;i<3;i++){float x=-43+i*29, y=-9+(i%2)*7;
            Shape(C("4a5757"),new(x,y),new(x+16,y-5),new(x+25,y+1),new(x+12,y+7));}
        if(key is "library" or "retreat"){
            Line(-43,-4,-43,-37,C("4b4a41"),5); Line(-42,-34,-4,-13,C("58594d"),5);
            Shape(C("384747"),new(0,-14),new(37,-24),new(53,-11),new(22,-5));
        } else if(key=="forge"){Ring(0,-11,31,12,C("62594d"),5);Line(-28,-18,-38,-39,C("585954"),6);}
        else if(key=="pool"){Ring(0,-9,44,13,C("48605e"),3);Line(-9,0,-19,-36,C("818b83"),2);}
        else if(key=="dao"){Ring(0,-10,37,10,C("5b6262"),3);Line(0,-12,-7,-41,C("6b7373"),7);}
        else{Line(-22,-9,-19,-39,C("5c5546"),4);Line(-31,-25,-8,-27,C("555449"),3);}
        Line(49,0,49,-24,C("705b40"),2);
        Shape(ink.Darkened(.31f),new(49,-24),new(61,-20),new(49,-14));
    }
    void Gate()
    {
        foreach(int x in new[]{-49,49}){Line(x,3,x,-43,C("231f20"),10);Line(x-2,1,x-2,-39,C("925a44"),4);}
        Shape(C("1a2b30"),new(-77,-44),new(-57,-49),new(-33,-62),new(33,-62),new(58,-49),new(77,-44),new(60,-37),new(-60,-37));
        Line(-71,-44,-33,-62,C("8c998f"),2);Line(-33,-62,34,-62,C("8c998f"),2);Line(34,-62,72,-44,C("6f857c"),2);
        DrawRect(new(-20,-46,40,11),C("826844"));Lantern(-42,-17,C("dca66a"));Lantern(42,-17,C("dca66a"));
    }
    void Lantern(float x,float y,Color c){Line(x,y+6,x,y-16,C("474842"),2);Ellipse(x,y-14,7,5,c.Darkened(.2f));Line(x-5,y-17,x+5,y-17,C("e0ca9f"),1.2f);}
    void Pool(Color c)
    {
        Ellipse(0,-14,59,18,C("85948b"));Ellipse(0,-15,53,14,C("234449"));Ring(1,-14,47,11,c.Darkened(.29f),1);
        for(int i=0;i<(Rank==2?7:4);i++){float x=-34+i*(Rank==2?11:21); float y=-15+3*(i%2);
            Line(x,y,x+7,y-30-i%3*5,C("cedacb"),2.4f);Line(x+1,y-21,x+10,y-19,C("aa8d65"),2.3f);}
    }
    void Forge(Color c)
    {
        Line(-33,0,-39,-54,C("534e46"),12);Line(-36,-52,-44,-57,C("535e58"),8);
        Shape(C("18262b"),new(-35,-22),new(-22,-42),new(22,-40),new(39,-22),new(28,0),new(-19,3));
        Ellipse(0,-28,35,12,C("807565"));Ellipse(0,-29,28,8,C("773c2c"));
        for(int i=0;i<3;i++){float x=-13+i*13; Shape(i==1?C("f6d794"):c,new(x-8,-26),new(x-2,-40-i*4),new(x,-45+i*4),new(x+7,-28));}
        Line(-24,-5,24,-6,C("9a8a6a"),3);Line(37,0,51,-31,C("7c7763"),3);
    }
    void Daotai(Color c)
    {
        for(int i=0;i<3;i++){Ellipse(0,-7-i*4,54-i*6,14-i,C(i%2==0?"6b7875":"35484d"));}
        Ring(0,-17,37,9,c,1.6f);
        Shape(C("a1b0a9"),new(-6,-24),new(-9,-50),new(1,-66),new(9,-48),new(5,-24),new(0,-20));
        Line(1,-63,1,-27,C("e0e5d7"),2);
    }
    void Arena(Color c)
    {
        Ring(0,-13,52,18,C("8d866d"),2);
        for(int i=0;i<2;i++){float x=-18+i*36,y=-7-i*4;
            Line(x,y,x,y-47,C("877457"),7);Line(x-15,y-29,x+16,y-30,C("ad9571"),4);
            for(int j=0;j<4;j++)Line(x-6,y-22-j*4,x+6,y-20-j*4,C("b29b6f"),2);
            Ellipse(x,y-44,7,6,C("665f4e"));}
    }
    void Hut(bool retreat,Color c)
    {
        Shape(C("344346"),new(-47,-36),new(43,-36),new(45,0),new(-41,3));
        DrawRect(new(-13,-29,23,29),C("192c30"));Line(-11,-28,-11,-1,c.Darkened(.28f),2);
        if(!retreat){for(int i=0;i<4;i++){DrawRect(new(-36+i*5,-21,3,10),c.Darkened(i*.08f));}}
        else{Ellipse(24,-18,9,8,c.Darkened(.25f));Line(24,-27,24,-9,C("333f44"),2);}
        Shape(C("192b31"),new(-72,-39),new(-53,-44),new(-34,-66),new(34,-66),new(53,-45),new(71,-41),new(54,-33),new(-54,-30));
        Line(-67,-39,-34,-64,C("8c9b91"),2);Line(-33,-65,33,-65,C("a0aaa1"),2);Line(32,-64,64,-41,C("72847d"),2);
        for(int i=0;i<7;i++){float x=-38+i*12;Line(x*.7f,-61,x,-40,C("42585b"),1.5f);}
        Lantern(-35,-14,c);
    }
}
internal sealed partial class V12HomeAvatar : Node2D
{
    private InkActorArt? _ink;
    private readonly HeroState _hero=new();
    public override void _Ready() { _ink=new(this); }
    internal void UpdatePose(V12HomeWalk w,float dt)
    {
        Position=w.Feet;ZIndex=(int)Position.Y+2;
        _hero.Pos=Vector2.Zero;_hero.Vel=w.Velocity;_hero.FacingAngle=w.Facing;_hero.WalkPhase=w.WalkPhase;
        _hero.BreathPhase=(_hero.BreathPhase+dt*1.7f)%Mathf.Tau;
        var p=ActorPoses.Hero(_hero,SwordSchool.ReturnEdge);
        var wind=new Vector2(-44+Mathf.Sin(_hero.BreathPhase)*12,18)-w.Velocity*.72f;
        _hero.Ponytail.Update(p.Head,wind*.59f,dt);_hero.RibbonA.Update(p.Head,wind,dt);
        _hero.RibbonB.Update(p.Head,wind*.76f+new Vector2(-4,5),dt);
        QueueRedraw();
    }
    public override void _Draw()
    { if(_ink!=null)_ink.DrawHero(ActorPoses.Hero(_hero,SwordSchool.ReturnEdge),_hero.Ponytail.Points,_hero.RibbonA.Points,_hero.RibbonB.Points); }
}
