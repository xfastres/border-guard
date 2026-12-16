using Godot;

public partial class Game
{
    sealed class WardenInk(NightFolio sheet)
    {
        public readonly NightFolio Sheet=sheet;
        public string Pose="atEase";
        public double At;
        public bool Fallen, Broken, Mirror, ChoseBearing;
        public float LastPhase=-1;
        public readonly Node2D[] Seam=new[]{
            sheet.Joints["Hips"],sheet.Joints["Chest"],sheet.Joints["WeaponUpper"],
            sheet.Joints["Axe"],sheet.Joints["FreeUpper"],sheet.Joints["GuardFront"]};
        public readonly Transform2D[] Fold=new Transform2D[6];
    }

    sealed partial class Foe
    {
        public WardenInk? WardenPaint;
    }
    bool? nightSheets;
    bool AuthoredNight=>SnowSlice && (nightSheets??=!OS.GetCmdlineUserArgs().Contains("--stock-actors"));

    partial void NightEvent(NightCue cue,Foe f,NightMove move)
    {
        if(f.WardenPaint==null)return;
        var coat=f.WardenPaint;
        switch(cue)
        {
            case NightCue.Wind:
                coat.Broken=false;
                coat.ChoseBearing=false;
                break;
            case NightCue.Phase:
                coat.LastPhase=f.Life;
                break;
            case NightCue.Break:
                coat.Broken=true;
                break;
        }
    }

    bool PaintNightWarden(Foe f,double ahead)
    {
        if(!FrostRoad || !AuthoredNight || f.Plan.Battle!=10 || !f.Boss || f.Post.HasValue ||
            f.Arrival>0 || f.Hp<=0)return false;
        var feet=(Footing)f.Node;
        if(f.WardenPaint==null)
        {
            if(wardenFolio==null || wardenWalk==null)
                throw new InvalidOperationException("Snow W10 expects verified original art");
            f.WardenPaint=new WardenInk(WardenBook.Rig(f.Node,wardenFolio,wardenWalk));
            feet.PaperMargin=new Vector2(151,162);
            f.WardenPaint.Sheet.ApplyTo(f.Body);
        }
        var paint=f.WardenPaint;
        if(paint.Fallen)return true;
        var move=SnowMove(f);
        (string clip,double at)=(move,f.Wind,f.GeneralFollow) switch {
            (not NightMove.None,>0,_)=> (MoveName(move,SnowSecond(f)),SnowProgress(f,(float)ahead)),
            (not NightMove.None,_,>0)=> (MoveName(move,SnowSecond(f)),1+Math.Clamp(FollowThrough-f.GeneralFollow+ahead,0,FollowThrough)),
            _ when f.OpenTime>0 && paint.Broken=>("break",Math.Clamp(.48-f.OpenTime+ahead,0,.48)),
            _ when paint.LastPhase>=0 && f.Life-paint.LastPhase<.55f=>("phase",Math.Clamp(f.Life-paint.LastPhase+ahead,0,.55)),
            _ when SnowBrace(f)>0=>("brace",Math.Clamp(.14-SnowBrace(f)/60.0+ahead,0,.245)),
            _=>("atEase",0)
        };
        if(ahead<=0 && !paint.ChoseBearing && f.Wind>0 && move!=NightMove.None)
        {
            float side=f.Mark.Forward.X*(f.Body.FlipH?-1:1);
            if(Math.Abs(side)>.26f)paint.Mirror=side>0;
            paint.ChoseBearing=true;
        }
        float phaseAge=paint.LastPhase<0?1:f.Life-paint.LastPhase+(float)ahead;
        // Phase and Wind arrive together. Borrow the first .27s from the
        // authored shoulder-drop clip, then dissolve the local joint turns
        // into the live Seal. A standalone pose would be occluded for the
        // whole wind. No late mark and no duplicated body or planted boot.
        float phaseFold=f.Wind>0 && phaseAge is >=0 and <.27f?
            1-Mathf.SmoothStep(.13f,.27f,phaseAge):0f;
        if(phaseFold>0)
        {
            paint.Sheet.Sample("phase",phaseAge);
            for(int i=0;i<paint.Seam.Length;i++)paint.Fold[i]=paint.Seam[i].Transform;
        }
        paint.Sheet.Sample(clip,at);
        if(phaseFold>0)
            for(int i=0;i<paint.Seam.Length;i++)
                paint.Seam[i].Transform=paint.Seam[i].Transform.InterpolateWith(paint.Fold[i],phaseFold);
        PlaceWardenHip(paint);
        WardenBook.Boots(paint.Sheet,feet.LoadSample);
        var wash=(ShaderMaterial)f.Body.MaterialOverride!;
        wash.SetShaderParameter("folio_alive",1f);
        wash.SetShaderParameter("folio_phase",SnowSecond(f)?1f:0f);
        paint.Pose=phaseFold>.08f?"phase_"+clip:clip;paint.At=at;
        return true;
    }

    static void PlaceWardenHip(WardenInk paint)
    {
        var hips=paint.Sheet.Joints["Hips"];
        hips.Scale=new Vector2(paint.Mirror?-1:1,1);
        var rest=paint.Sheet.Rest("Hips");
        if(paint.Mirror)hips.Position=new Vector2(2*rest.X-hips.Position.X,hips.Position.Y);
    }

    static string MoveName(NightMove stroke,bool late)=>stroke switch
    {
        NightMove.Hook=>late?"hook_urgent":"hook",
        NightMove.Seal=>late?"seal_urgent":"seal",
        _=>late?"sweep_urgent":"sweep"
    };

    bool PlayNightFall(Foe f)
    {
        if(f.WardenPaint is not { } paint)return false;
        paint.Fallen=true;
        var feet=((Footing)f.Node).LoadSample;
        var joints=paint.Sheet.Joints.Values.ToArray();
        var prior=joints.Select(n=>n.Transform).ToArray();
        var wash=(ShaderMaterial)f.Body.MaterialOverride!;
        wash.SetShaderParameter("reaction",0f);
        Animate(f.Node,.55f,t=>
        {
            // A lethal hit during the wind does not magically finish a
            // swing. Fold from whatever the previous display committed.
            paint.Sheet.Sample("knee",.55*t);
            PlaceWardenHip(paint);
            var blend=Mathf.SmoothStep(0f,.33f,t);
            for(int i=0;i<joints.Length;i++)
                joints[i].Transform=prior[i].InterpolateWith(joints[i].Transform,blend);
            WardenBook.Boots(paint.Sheet,feet);
            paint.Pose="knee";paint.At=t*.55;
            if(t>.59f)f.Body.RenderPriority=1;
            CoverEnemy(f,t<=.59f && f.Body.RenderPriority>body.RenderPriority);
            f.Body.Transparency=Mathf.SmoothStep(.51f,.98f,t);
        });
        return true;
    }
}
