using Godot;
using V=Godot.Vector3;
using Tone=NightTimbre.Voice;

public partial class Game
{
    // A glancing gold edge on the *paid* counter, not on a dodge that
    // merely opened a window. No dependence on damage-number visibility.
    partial void NightCritical(Foe f)
    {
        if(swordVerifying)return;
        NightTrace("critical");
        RingNightSeal(Tone.Link);
        if(simple || effects.Count>=96)return;
        var view=camera.GlobalBasis;
        var x=view.X;var y=view.Y;
        var point=f.Position+y*(f.Boss?1.26f:f.Kind==Enemy.Wolf?.58f:.76f);
        var ink=new NightBrush();
        foreach(int side in new[]{-1,1})
        {
            var start=(x*.52f-y*.62f)*side;
            var end=(x*.28f+y*.82f)*side;
            var apex=x*(side*1.02f)+y*.15f;
            ink.Sweep(start,apex,end,view.Z,.103f,SnowGilt);
            ink.Sweep(start,apex,end,view.Z,.042f,SnowLight);
        }
        ink.Fleck(-x*.74f-y*.27f,x*.87f+y*.41f,y*.039f,SnowLight);
        float scale=ThreatNear(f.Position)?.58f:f.Boss?1.14f:.88f;
        Spill(ink,point,y*.105f,.166f,scale,.22f*scale);
    }

    // K falls nearly vertically; the fourth cut sweeps low across the slate.
    // Extend across only the *near* side of the accepted contact, so this
    // secondary stroke never promises a second strike or wider collision.
    void NightCrest(Foe f)
    {
        if(effects.Count>=96)return;
        var view=camera.GlobalBasis;
        var ray=(f.Position-hero.Position).Slide(view.Z);
        float reach=Math.Min(2.60f,ray.Length());
        if(reach<.16f)return;
        ray=ray.Normalized();
        var side=ray.Cross(view.Z);
        var foot=hero.Position+view.Y*.57f;
        var ink=new NightBrush();
        bool crush=sword.Heavy;
        float sweep=crush?.45f:.76f;
        var a=(ray*.34f-side*sweep)*reach+view.Y*(crush?1.03f:.23f);
        var b=(ray*1.30f-side*.038f)*reach+view.Y*(crush?.48f:.04f);
        var c=(ray*.68f+side*sweep*.81f)*reach-view.Y*(crush?.40f:.17f);
        var hue=new Color(crush?"efac68":"9ad7d4");
        ink.Sweep(a,b,c,view.Z,.247f,new Color(SnowBlack,.77f));
        ink.Sweep(a,b,c,view.Z,.173f,new Color(hue,.89f));
        ink.Sweep(a,b,c,view.Z,.074f,SnowLight);
        var echo=-ray*.13f;
        ink.Sweep(a+echo,b+echo,c,view.Z,.039f,new Color(hue,.71f));
        Spill(ink,foot,ray*.048f,.117f,.93f,.045f);
    }
}
