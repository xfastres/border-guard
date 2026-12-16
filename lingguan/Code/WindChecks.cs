using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Real Mono scene. The offline silhouette sheet cannot satisfy this.
    void CheckWind()
    {
        const float dt=1/60f;
        bool previous=auto;
        auto=false;
        void EmptyReach()
        {
            ResetSword();
            int n=0;
            foreach(var f in foes)
            {
                f.Stun=f.Delay=100;
                f.Arrival=0;
                f.Position=new V(4+n*2,0,1);
                n++;
            }
        }
        try
        {
            for(int d=0;d<8;d++)
            {
                V ray=WindRay(d);
                Demand(WindDir(ray)==d,"octant "+d);
                for(int q=0;q<24;q++)
                {
                    var a=WindGlyphs.ByPage[d][q];
                    var b=WindGlyphs.ByPage[d][(q+1)%24];
                    if(q>=9 && q<12 || q>=21)continue;
                    var slide=q<9?b.SoleR-a.SoleR:b.SoleL-a.SoleL;
                    var predicted=new Vector2(ray.X,ray.Z*.8829476f)*(StrideLength/24/WindPixel);
                    Demand((slide+predicted).Length()<.06f,"support drift "+d+" : "+q);
                }
                EmptyReach();
                for(int t=0;t<36;t++)Step(dt,ray,ray,false,false,0);
                Demand(windPage==d && windCell>=0 && windCell<24 && !body.FlipH,"gait never drawn "+d);
                for(int t=0;t<14;t++)Step(dt,V.Zero,ray,false,false,0);
                Demand(gait.Length()<.01f && windPage==d && windCell==(d==2?-1:39),"stop didn't settle "+d);
                // Contact is still frame 03. Only the previously neutral
                // opening drawing changes when a held or tapped attack starts.
                Step(dt,V.Zero,ray,false,false,Cut,ray);
                Demand(sword.Started && sword.Frame==1 && !sword.Contact,
                    "attack did not acknowledge on press");
                if(d==2)Demand(windCell<0 && body.Texture==swordFrames[0],"original opening replaced");
                else
                {
                    var guard=WindGlyphs.ByPage[d][39];
                    var load=WindGlyphs.ByPage[d][24];
                    Demand(windCell==24 && guard.Grip.DistanceTo(load.Grip)>=8,
                        "new draw has no visible load "+d);
                    Demand(guard.SoleL.DistanceTo(load.SoleL)<.5f &&
                        guard.SoleR.DistanceTo(load.SoleR)<.5f,"press slid planted feet");
                }
            }
            var last=WindGlyphs.ByPage[8][97];
            var r=new Vector2(186-256,412-452)*(SpritePixel/WindPixel);
            var l=new Vector2(316-256,451-452)*(SpritePixel/WindPixel);
            Demand(last.SoleR.DistanceTo(r)<.5f && last.SoleL.DistanceTo(l)<.5f,"south support mismatch");
            foreach(bool hold in new[]{false,true})
            {
                // Change the live aim immediately after each take and after
                // queuing. Taps keep their aim; a hold resamples on each start.
                for(int first=0;first<8;first++)
                {
                    EmptyReach();
                    int releases=0;
                    for(int t=0;t<148;t++)
                    {
                        int rank=t<34?1:t<71?2:3;
                        int expected=(first+(rank-1)*3)&7;
                        int request=t==0?first:t==18?(first+3)&7:(first+6)&7;
                        bool pressed=!hold && (t==0 || t==18 || t==52);
                        bool starts=t==0 || t==34 || t==71;
                        var target=WindRay(expected);
                        Step(dt,V.Zero,starts?target:-target,hold,false,pressed?Cut:0,
                            pressed?WindRay(request):null);
                        Demand(sword.Rank==rank && facing.Dot(target)>.999f,"blade retargeted in motion");
                        if(!sword.Contact)continue;
                        Demand(sword.Frame==rank*4-1 && t==(rank==1?16:rank==2?50:88),"release clock drift");
                        Demand(windPage==expected && !body.FlipH,"direction drift "+expected);
                        if(expected==2)Demand(body.Texture==swordFrames[sword.Frame-1] && windCell<0,"down source lost");
                        else Demand(body.Texture==windPages[expected] && windCell==23+sword.Frame,"wrong strike cell");
                        releases++;
                    }
                    Demand(releases==3,"tap/hold missed a release");
                }
            }
            EmptyReach();
            var w=foes[0];w.Position=hero.Position+V.Right*2;
            var manual=ReadBattleAim(true,false,false,V.Right,Cut,V.Forward);
            Demand(manual.Gesture==V.Forward && !manual.Assist,"held direction stolen by nearby enemy");
            var neutral=ReadBattleAim(true,false,false,V.Forward,Cut);
            Demand(neutral.Aim.Dot(V.Right)>.98f,"neutral assist lost");
            GD.Print("WIND PASS 8 gait 8*3 held 8*3 tapped release=16,50,88 right-hand south-source");
        }
        finally {auto=previous;}
    }
}
