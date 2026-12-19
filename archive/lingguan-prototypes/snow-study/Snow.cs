using Godot;
using System.Collections.Generic;
using static System.MathF;

public partial class Snow : Node2D
{
    Fighter hero=null!, bell=null!;
    Camera2D camera=null!;
    readonly Dictionary<string,AudioStream> sounds=new();
    readonly AudioStreamPlayer[] voices=new AudioStreamPlayer[6];
    int voice, combo;
    float clock, freeze, shake, chain, dash, buffered;
    Act pending;
    Vector2 mouseAim;
    bool mouse, awake;
    readonly FrameLog log=new();
    public override void _Ready()
    {
        for(int y=-1;y<=1;y++)
        for(int x=-1;x<=1;x++)
            AddChild(new Sprite2D{
                Texture=GD.Load<Texture2D>("res://Art/Court.png"),
                Position=new Vector2(800+1600*x,450+1066*y),Scale=new Vector2(1600f/1536,1066f/1024),
                FlipH=x!=0,FlipV=y!=0,ZIndex=-10});
        Fighter Spawn(string name,bool enemy)
        {
            var node=GD.Load<PackedScene>("res://"+name+".tscn").Instantiate<Node2D>();
            AddChild(node);
            return new Fighter(node,enemy);
        }
        hero=Spawn("Jian",false);
        bell=Spawn("Bell",true);
        camera=new Camera2D();
        AddChild(camera);
        foreach(string s in new[]{"slice","break","hit","bell","fall","step"})
            sounds.Add(s,GD.Load<AudioStream>("res://Art/"+s+".wav"));
        for(int i=0;i<voices.Length;i++) AddChild(voices[i]=new AudioStreamPlayer());
        AddChild(new Ink(this){ZIndex=38});
        AddChild(new Ground(this){ZIndex=-3});
        Reset();
    }
    void Reset()
    {
        hero.Reset(new Vector2(636,531));
        bell.Reset(new Vector2(964,486));
        camera.Position=new Vector2(800,450);
        camera.Offset=Vector2.Zero;
        combo=0;
        clock=freeze=shake=chain=dash=buffered=0;
        awake=false;
        sparks.Clear();
    }
    void Play(string id,float pitch=1)
    {
        var v=voices[voice++%voices.Length];
        v.Stream=sounds[id]; v.PitchScale=pitch; v.VolumeDb=-6; v.Play();
    }
    public override void _Input(InputEvent e)
    {
        if(e is InputEventKey k && k.Pressed && !k.Echo)
        {
            switch(k.PhysicalKeycode)
            {
                case Key.R: Reset(); break;
                case Key.J: Buffer(Act.Cut,false); break;
                case Key.K: Buffer(Act.Heavy,false); break;
                case Key.Space: Buffer(Act.Dash,false); break;
            }
        }
        if(e is InputEventMouseButton b && b.Pressed && b.ButtonIndex is MouseButton.Left or MouseButton.Right)
            Buffer(b.ButtonIndex==MouseButton.Left?Act.Cut:Act.Heavy,true);
    }
    void Buffer(Act a,bool fromMouse)
    {
        pending=a; buffered=.19f; mouse=fromMouse;
        mouseAim=GetGlobalMousePosition()-hero.Pos;
    }
    static float KeyDown(Key k)=>Input.IsPhysicalKeyPressed(k)?1:0;
    static Vector2 Bound(Vector2 p)=>p.Clamp(new Vector2(-1110,-680),new Vector2(2710,1580));
    void Advance(Fighter f,float dt)
    {
        f.Age+=dt; f.Cool-=dt; f.Safe-=dt;
        f.Pos=Bound(f.Pos+f.Push*dt);
        f.Push*=Exp(-13*dt);
        if(f.State==Act.Down)return;
        if(f.State!=Act.Rest && f.Age>=f.Length) f.Start(Act.Rest,f.Aim);
        if(f.State==Act.Dash)f.Pos=Bound(f.Pos+f.Aim*(940*dt));
        if(f.Striking && f.Age>=f.Wind-.05f && f.Age<f.Wind+.05f)
            f.Pos=Bound(f.Pos+f.Aim*(f.Enemy?100:320)*dt);
    }
    void Move(Fighter f,Vector2 direction,float speed,float dt)
    {
        var old=f.Pos;
        f.Pos=Bound(old+direction*speed*dt);
        float distance=f.Pos.DistanceTo(old);
        f.Walk+=distance*.058f;
        f.Blend=Mathf.MoveToward(f.Blend,distance>.01f?1:0,dt*12);
        if(distance>.01f && f.State==Act.Rest)
        {
            f.Aim=direction;
            if(Abs(direction.X)>.05f) f.Side=direction.X<0?-1:1;
        }
    }
    void Step(float dt)
    {
        clock+=dt;
        Advance(hero,dt); Advance(bell,dt);
        chain-=dt; dash-=dt;
        var move=new Vector2(KeyDown(Key.D)-KeyDown(Key.A),KeyDown(Key.S)-KeyDown(Key.W)).Normalized();
        if(buffered<=0 && (Input.IsMouseButtonPressed(MouseButton.Left)||KeyDown(Key.J)>0))
            Buffer(Act.Cut,Input.IsMouseButtonPressed(MouseButton.Left));
        awake|=move!=Vector2.Zero || buffered>0;
        var to=bell.Pos-hero.Pos;
        bool canDash=hero.State==Act.Rest || (hero.Striking && hero.Age>hero.Wind+.06f);
        if(buffered>0 && pending==Act.Dash && dash<=0 && canDash)
        {
            hero.Start(Act.Dash,move==Vector2.Zero?hero.Aim:move);
            hero.Safe=.17f; dash=.54f; buffered=0; Play("step");
        }
        else if(buffered>0 && pending!=Act.Dash && hero.State==Act.Rest)
        {
            var dir=mouse?mouseAim:move!=Vector2.Zero?move:to;
            if(chain<=0 || pending==Act.Heavy) combo=0;
            var a=pending==Act.Heavy?pending:combo switch{1=>Act.Reverse,2=>Act.Finish,_=>Act.Cut};
            hero.Start(a,dir);
            combo=pending==Act.Heavy?0:(combo+1)%3;
            chain=hero.Length+.33f; buffered=0;
        }
        buffered-=dt;
        Move(hero,hero.State==Act.Rest?move:Vector2.Zero,314,dt);
        var chase=hero.Pos-bell.Pos;
        var go=Vector2.Zero;
        if(awake && bell.State==Act.Rest && hero.Hp>0)
        {
            if(chase.Length()>119) go=chase.Normalized();
            else if(bell.Cool<=0){bell.Start(Act.Chop,chase); bell.Cool=1.62f; Play("bell");}
        }
        Move(bell,go,139,dt);
        var gap=hero.Pos-bell.Pos;
        if(gap.Length()<66 && hero.State!=Act.Dash && hero.Hp>0 && bell.Hp>0)
        {
            var offset=(gap==Vector2.Zero?Vector2.Right:gap.Normalized())*((66-gap.Length())*.5f);
            bell.Pos=Bound(bell.Pos-offset); hero.Pos=Bound(hero.Pos+offset);
        }
        Strike(hero,bell); Strike(bell,hero);
        if(hero.State==Act.Down && hero.Age>hero.Length) Reset();
        else if(bell.State==Act.Down && bell.Age>bell.Length && hero.Hp>0)
            bell.Reset(Bound(hero.Pos+new Vector2(hero.Pos.X>800?-380:380,-40)));
        for(int i=sparks.Count-1;i>=0;i--)
        {
            var p=sparks[i];
            p.Life-=dt; p.Pos+=p.Vel*dt; p.Vel*=Exp(-7*dt);
            if(p.Life<=0)sparks.RemoveAt(i); else sparks[i]=p;
        }
    }
    void Strike(Fighter f,Fighter target)
    {
        if(!f.Striking || f.Spent || f.Age<f.Wind)return;
        f.Spent=true;
        bool hard=f.State is Act.Heavy or Act.Finish or Act.Chop;
        Play(hard?"break":"slice",f.State==Act.Reverse?1.2f:1);
        var delta=target.Pos-f.Pos;
        if(target.Safe>0 || target.Hp<=0 || delta.Length()>f.Reach || Abs(f.Aim.AngleTo(delta))>f.Half)return;
        target.Hp=System.Math.Max(0,target.Hp-(f.State==Act.Heavy?3:hard?2:1));
        target.Start(target.Hp==0?Act.Down:Act.Hurt,-delta);
        target.Push=delta.Normalized()*(hard?720:230);
        target.Safe=target.Enemy ? .12f : .56f;
        freeze=hard ? .092f : .055f; shake=hard?7:3;
        Play(target.Hp==0?"fall":"hit",hard ? .83f : 1.08f);
        for(int j=0;j<(hard?22:11);j++)
            sparks.Add((target.Pos+Vector2.Up*52,Vector2.Right.Rotated(j*2.4f)*(140+37*(j%11)),.13f+j%6*.034f));
    }

    public override void _Process(double delta)
    {
        ulong start=Time.GetTicksUsec();
        float dt=Min((float)delta,.08f);
        float pause=Min(dt,freeze);
        freeze-=pause;
        float left=dt-pause;
        while(left>.000001f){float h=Min(left,1f/120); Step(h); left-=h;}
        hero.Pose(clock); bell.Pose(clock);
        hero.Depth(hero.Pos.Y>=bell.Pos.Y?1:0); bell.Depth(hero.Pos.Y>=bell.Pos.Y?0:1);
        if(awake)
        {
            var half=GetViewportRect().Size*.5f;
            var goal=(hero.Pos+Vector2.Up*52).Clamp(new Vector2(-1590,-1139)+half,new Vector2(3190,2039)-half);
            camera.Position=camera.Position.Lerp(goal,1-Exp(-dt*7));
        }
        camera.Offset=new Vector2(Sin(clock*180+freeze*164),Cos(clock*192+freeze*141))*shake;
        shake*=Exp(-dt*24);
        log.Sample(start,delta,hero.State,bell.State);
    }
    public override void _ExitTree()=>log.Flush();
    readonly List<(Vector2 Pos,Vector2 Vel,float Life)> sparks=new();
    internal partial class Ground : Node2D
    {
        Snow game=null!;
        public Ground(){}
        public Ground(Snow owner)=>game=owner;
        public override void _Process(double delta)=>QueueRedraw();
        public override void _Draw()
        {
            Shade(game.hero);
            Shade(game.bell);
        }
        void Shade(Fighter f)
        {
            DrawSetTransform(f.Pos,0,new Vector2(1,.28f));
            for(int i=0;i<10;i++)
                DrawCircle(Vector2.Zero,56-i*4,new Color(0,0,.035f,.15f*f.View.Modulate.A));
            DrawSetTransform(Vector2.Zero);
        }
    }
    internal partial class Ink : Node2D
    {
        Snow game=null!;
        public Ink(){}
        public Ink(Snow owner)=>game=owner;
        public override void _Process(double delta)=>QueueRedraw();
        public override void _Draw()
        {
            foreach(var f in new[]{game.hero,game.bell})
            {
                if(!f.Striking)continue;
                float age=f.Age-f.Wind;
                if(age<-.04f || age>.18f)continue;
                float t=(age+.04f)/.22f;
                float a=f.Aim.Angle();
                var c=f.Enemy?new Color(1,.34f,.1f,1-t):new Color(.62f,.96f,1,1-t);
                var origin=f.Pos+Vector2.Up*44;
                float radius=f.Reach*(.83f+.17f*t);
                DrawArc(origin,radius,a-f.Half,a+f.Half,36,new Color(c.R,c.G,c.B,c.A*.26f),16,true);
                DrawArc(origin,radius,a-f.Half,a+f.Half,36,c,4,true);
                DrawArc(origin,radius-9,a-f.Half*.86f,a+f.Half*.86f,30,c,1,true);
            }
            foreach(var p in game.sparks)
                DrawLine(p.Pos,p.Pos-p.Vel*.033f,new Color(1,.78f,.39f,Min(1,p.Life*6)),2,true);
            var b=game.bell;
            if(b.State!=Act.Chop || b.Age>=b.Wind)return;
            float angle=b.Aim.Angle();
            var color=new Color(1,.36f,.12f,.94f);
            DrawArc(b.Pos,b.Reach,angle-b.Half,angle+b.Half,36,color,3,true);
            DrawArc(b.Pos,b.Reach*b.Age/b.Wind,angle-b.Half,angle+b.Half,36,color,2,true);
            foreach(float sign in new[]{-1f,1f})
                DrawLine(b.Pos,b.Pos+b.Aim.Rotated(sign*b.Half)*b.Reach,color,2,true);
        }
    }
}
