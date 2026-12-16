using Godot;
using V=Godot.Vector3;

public partial class Game
{
    bool roadPursuit;

    // Camera translation is intentionally excluded: a sole that follows a
    // particular cobble remains in one place as the view pans across it.
    (Vector2 A,Vector2 B) IronPrints(Foe f,GateStep stamp)
    {
        var screen=camera.GlobalBasis;
        float sign=f.Body.FlipH?-1:1;
        var origin=new Vector2(screen.X.Dot(f.Position),-screen.Y.Dot(f.Position));
        Vector2 Point(Vector2 sole)
        {
            var offset=new Vector2(sign*sole.X,sole.Y)*f.Body.PixelSize;
            return (origin+offset)*(720f/14);
        }
        return (Point(new Vector2(-217,-3)+stamp.A),Point(new Vector2(228,17)+stamp.B));
    }

    float Lead(Foe f,(Vector2 A,Vector2 B) prints)
    {
        var view=camera.GlobalBasis;
        var direction=new Vector2(view.X.Dot(f.Walking),-view.Y.Dot(f.Walking)).Normalized();
        return (prints.A-prints.B).Dot(direction);
    }
    void RecordPursuit(Foe f)
    {
        var mark=((Footing)f.Node).LoadSample;
        var (a,b)=IronPrints(f,mark);
        GD.Print(FormattableString.Invariant(
            $"MARCH t={clockTick} load={(mark.SupportA?0:1)} ax={a.X:F4} ay={a.Y:F4} bx={b.X:F4} by={b.Y:F4} air={Math.Max(mark.Air.X,mark.Air.Y):F3} wind={(f.Wind>0?1:0)} lead={Lead(f,(a,b)):F4} act={(mark.IndependentLeg?1:0)} steps={mark.Transfers}"));
    }

    // --road-check only. Let the normal approach choose the next step,
    // arm the attack by distance, then require its original release tick.
    void CheckMarch()
    {
        const float dt=1f/60;
        ResetSword();
        int approaches=0,plants=0,stops=0,casts=0,passes=0;
        float worst=0;
        foreach(var axis in new[]{V.Left,V.Right,V.Forward,V.Back})
        foreach(bool flip in new[]{false,true})
        {
            ClearField();
            Spawn(Enemy.General);
            var f=foes.Single();
            RemoveSeal(f);
            f.Arrival=0;f.Node.Show();f.Body.Show();
            f.Position=-axis*4.14f;hero.Position=axis*4.15f;
            hp=400;invulnerable=0;protection=Protection.None;
            f.Body.FlipH=flip;
            f.Angle=MathF.Atan2(axis.Z,axis.X);
            bool disc=flip;
            f.Pattern=disc ? 2 : 0;
            var owner=(Footing)f.Node;
            var ink=(ShaderMaterial)f.Body.MaterialOverride!;
            int changes=0,walked=0,sign=0,crosses=0;
            bool leadPositive=false,leadNegative=false;
            for(int n=0;n<154;n++)
            {
                var start=owner.LoadSample;
                var (a,b)=IronPrints(f,start);
                Approach(f,dt);
                if(f.Wind>0)break;
                var pose=owner.LoadSample;
                var (c,d)=IronPrints(f,pose);
                float slip=pose.SupportA ? c.DistanceTo(a) : d.DistanceTo(b);
                worst=Math.Max(worst,slip);
                Demand(slip<.04f && (pose.SupportA?pose.Air.X:pose.Air.Y)==0,
                    "the heavy supporting boot drifted or lost pressure");
                var delta=(Vector4)ink.GetShaderParameter("offsets");
                Demand(delta==new Vector4(pose.A.X,pose.A.Y,pose.B.X,pose.B.Y),
                    "the illustrated feet have different pins from the shadow");
                if(n>0 && start.SupportA!=pose.SupportA)changes++;
                // Inspect the pixel endpoints actually sent to the independent
                // painted boots, not an alternating support label or the shadow.
                var sourceLeft=(Vector4)ink.GetShaderParameter("boot_a");
                var sourceRight=(Vector4)ink.GetShaderParameter("boot_b");
                Demand(pose.IndependentLeg && (float)ink.GetShaderParameter("boot_active")==1f &&
                    new Vector2(sourceLeft.Z,sourceLeft.W)==pose.DrawA &&
                    new Vector2(sourceRight.Z,sourceRight.W)==pose.DrawB,
                    "General drawing did not use articulated feet");
                float lead=Lead(f,(c,d));
                if(pose.Transfers>=2 && Math.Abs(lead)>4.5f)
                {
                    int next=Math.Sign(lead);
                    leadPositive|=next>0;
                    leadNegative|=next<0;
                    if(sign!=0 && next!=sign)crosses++;
                    sign=next;
                }
                walked++;plants++;
            }
            Demand(leadPositive && leadNegative && crosses>=4,
                "General shoes never switched lead through two complete strides");
            passes+=crosses;
            Demand(walked>=92 && changes>=6 && f.Wind>0 && f.Mark.Round==disc &&
                f.Mark.Contains(hero.Position),"no planted approach into a real threat");
            approaches++;
            var locked=f.Mark;
            var origin=f.Position;
            var planted=owner.LoadSample;
            int release=disc?63:53;
            for(int n=1;n<=release;n++)
            {
                Approach(f,dt);
                Demand(f.Mark==locked && f.Position==origin && f.Fired==(n==release) &&
                    hp==(n==release?333:400),"footwork changed the warning or its resolution");
                if(n==24)
                {
                    var pose=owner.LoadSample;
                    Demand(pose.A==planted.A && pose.B==planted.B && pose.Air==Vector2.Zero &&
                        pose.Chest==Vector2.Zero && pose.Cloth==Vector2.Zero &&
                        pose.Transfers==planted.Transfers,
                        "a warning dragged a boot or played a walking loop");
                    stops++;
                }
            }
            casts++;
        }
        Demand(approaches==8 && casts==8 && stops==8,"missing General movement test");
        GD.Print(FormattableString.Invariant(
            $"LOOM MARCH routes={approaches} settled={stops} attacks={casts} planted={plants} worst={worst:F5} signed_passes={passes}"));
        ResetSword();
    }
}
