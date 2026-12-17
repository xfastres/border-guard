using Godot;
using static System.MathF;

internal enum Act { Rest, Cut, Reverse, Finish, Heavy, Dash, Chop, Hurt, Down }

internal sealed class Fighter
{
    public readonly Node2D View;
    public readonly bool Enemy;
    public Vector2 Pos { get => View.Position; set => View.Position=value; }
    public Vector2 Aim, Push;
    public Act State;
    public float Age, Safe, Cool, Walk, Blend;
    public int Hp, Side;
    public bool Spent;
    readonly Bone2D spine, arm, hand, blade, near, far, hem, tail, free, head;
    readonly Sprite2D[] paints;
    int depth=-1;
    public Fighter(Node2D scene,bool enemy)
    {
        View=scene;
        Enemy=enemy;
        Bone2D Get(string name)=>View.GetNode<Bone2D>("Rig/"+name);
        spine=Get("Spine");
        arm=Get("Spine/Arm");
        hand=Get("Spine/Arm/Hand");
        blade=Get("Spine/Arm/Hand/Blade");
        near=Get("NearLeg");
        far=Get("FarLeg");
        hem=Get("Spine/Hem");
        tail=Get(enemy?"Spine/Tail":"Spine/Head/Tail");
        free=Get("Spine/FarArm");
        head=Get("Spine/Head");
        var parts=View.FindChildren("Paint","Sprite2D",true,false);
        paints=new Sprite2D[parts.Count];
        for(int i=0;i<parts.Count;i++) paints[i]=(Sprite2D)parts[i];
    }
    public void Depth(int d)
    {
        if(depth==d)return;
        foreach(var p in paints) p.ZIndex=p.ZIndex%16+d*16;
        depth=d;
    }
    public void Reset(Vector2 at)
    {
        Pos=at;
        Hp=Enemy?6:8;
        Side=Enemy?-1:1;
        Walk=Blend=Safe=Cool=0;
        Push=Vector2.Zero;
        Start(Act.Rest,new Vector2(Side,0));
        Pose(0);
    }
    public bool Striking=>State is Act.Cut or Act.Reverse or Act.Finish or Act.Heavy or Act.Chop;
    public float Wind=>State switch{Act.Chop=>.62f,Act.Heavy=>.32f,Act.Finish=>.21f,Act.Reverse=>.13f,_=>.15f};
    public float Length=>State switch{Act.Chop=>1.15f,Act.Heavy=>.72f,Act.Finish=>.56f,Act.Dash=>.19f,Act.Hurt=>.25f,Act.Down=>1.65f,_=>.37f};
    public float Reach=>State switch{Act.Chop=>151,Act.Heavy=>190,Act.Finish=>174,_=>158};
    public float Half=>State switch{Act.Chop=>.70f,Act.Heavy=>1.49f,Act.Finish=>1.63f,_=>1.18f};
    public void Start(Act a,Vector2 dir)
    {
        State=a;
        Age=0;
        Spent=false;
        if(dir.LengthSquared()>.01f) Aim=dir.Normalized();
        if(Abs(Aim.X)>.04f) Side=Aim.X<0?-1:1;
    }
    static float Ease(float t){t=Mathf.Clamp(t,0,1);return t*t*(3-2*t);}
    public void Pose(float clock)
    {
        float run=Sin(Walk)*Blend, breath=Sin(clock*3+(Enemy?2:0));
        float wind=0,swipe=0,turn=State==Act.Reverse?-1:1;
        if(Striking)
        {
            wind=Ease(Age/Wind)*(1-Ease((Age-Wind+.06f)/.09f));
            swipe=Ease((Age-Wind+.055f)/.12f)*(1-Ease((Age-Wind-.09f)/(Length-Wind-.09f)));
        }
        float hurt=State==Act.Hurt?1-Ease(Age/Length):0;
        float dead=State==Act.Down?Ease(Age/.38f):0;
        float slide=State==Act.Dash?Sin(PI*Age/Length):0;
        float lean=Blend*13+slide*30-13*wind+22*swipe-32*hurt-78*dead;
        View.Scale=new Vector2(Side,1);
        View.Modulate=new Color(1+hurt,1+hurt*.6f,1+hurt*.5f,State==Act.Down?1-Ease((Age-.5f)/.64f):1);
        near.RotationDegrees=(Enemy?12:20)*(1-Blend)+run*36+slide*22;
        far.RotationDegrees=(Enemy?-27:-18)*(1-Blend)-run*36-slide*36;
        near.Position=near.Rest.Origin+Vector2.Up*Max(0,Cos(Walk))*Blend*11;
        far.Position=far.Rest.Origin+Vector2.Up*Max(0,-Cos(Walk))*Blend*11;
        spine.Position=spine.Rest.Origin+new Vector2(0,breath*1.4f-Abs(run)*4+slide*15+wind*5+dead*45);
        spine.RotationDegrees=(Enemy?11:8)+lean;
        head.RotationDegrees=-6-lean*.45f+Aim.Y*8;
        hem.RotationDegrees=(Enemy?3:10)+Blend*16+run*7-lean*.6f;
        tail.RotationDegrees=(Enemy?22:15)+breath*5+run*9+slide*26-lean*.6f;
        free.RotationDegrees=(Enemy?-60:-55)+run*35+swipe*80+wind*35;
        arm.RotationDegrees=(Enemy?-25:-21)-run*22-wind*41-swipe*71+hurt*26;
        hand.RotationDegrees=-52-wind*33+swipe*42;
        float strength=wind+swipe;
        float target=Atan2(Aim.Y,Aim.X*Side)*180/PI+turn*(-92*wind+82*swipe);
        float parent=spine.RotationDegrees+arm.RotationDegrees+hand.RotationDegrees;
        blade.RotationDegrees=(Enemy?80:50)*(1-strength)+(target-parent)*strength;
    }
}
