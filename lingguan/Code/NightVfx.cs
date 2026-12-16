using Godot;
using V=Godot.Vector3;
using Tone=NightTimbre.Voice;

public partial class Game
{
    Texture2D nightPortrait=null!;
    float nightWeightAt=float.NegativeInfinity;
    void OpenNightPicture()
    {
        OnNightArt+=PaintNightArt;
        nightPortrait=GD.Load<Texture2D>("res://art/Loom/NightYunlan.svg")
            ??throw new InvalidOperationException("Snow Gate cut-in missing");
    }
    void NightTrace(string kind,int school=-1)
    {
        if(swordTape)GD.Print($"NIGHT-VFX kind={kind} school={school} low={simple} t={clockTick}");
    }

    // All feeds are read-only receipts from commitments in the actual duel.
    // A dead company with relief en route is not the end of the encounter.
    partial void NightFx(NightCue cue,Foe f,NightMove move)
    {
        if(!SnowSlice || swordVerifying)return;
        switch(cue)
        {
            case NightCue.Light:
            case NightCue.Heavy:
                NightTrace("cut");
                bool stamp=cue==NightCue.Heavy;
                NightSplash(f,stamp);
                if(stamp && nightWeightAt!=elapsed && !ThreatNear(f.Position))
                {
                    nightWeightAt=elapsed;
                    NightTrace("crest");
                    if(!simple)
                    {
                        NightEdge(f.Position,false);
                        NightCrest(f);
                    }
                }
                break;
            case NightCue.Kill:
                if(CampaignActive && (band<LastBand || reliefEnRoute))return;
                if(foes.Any(q=>q.Hp>0))return;
                NightTrace("clear");
                RingNightSeal(Tone.Last);
                if(simple)return;
                HangInk(.278f);
                NightSplash(f,true,true);
                NightEdge(f.Position,true);
                break;
            case NightCue.Wind:
                NightTrace("wind"); // the original mark is the only warning
                break;
            case NightCue.Impact:
                NightTrace("impact");
                NightCrack(f.Mark,move);
                break;
            case NightCue.Phase:
            case NightCue.Break:
                bool opening=cue==NightCue.Break;
                NightTrace(opening?"break":"phase");
                RingNightSeal(opening?Tone.Breach:Tone.Last);
                if(simple)return;
                var ink=new NightBrush();
                var view=camera.GlobalBasis;
                for(int i=0;i<7;i++)
                {
                    var ray=view.X.Rotated(view.Z,(i-3)*.48f+Mathf.Pi*.50f);
                    var root=ray*(opening?.55f:1.36f);
                    var to=ray*(opening?1.55f:.45f);
                    ink.Fleck(root,to,ray.Cross(view.Z)*(i%2==0?.038f:.061f),
                        opening?SnowGilt:new Color("b3ccec"));
                }
                Spill(ink,f.Position+view.Y*1.55f,view.Y*.31f,.31f,
                    opening?.75f:1.24f,opening?.53f:-.51f);
                break;
        }
    }

    // A school signature belongs to the paid target, not every enemy in the
    // camera. Flight and Ultimate may share a tick; only Ultimate buys a cut-in.
    void PaintNightArt(NightArtEvent art)
    {
        if(!SnowSlice || swordVerifying || art.Paid<=0)return;
        bool crown=art.Slot==NightSlot.Ultimate;
        bool rain=art.Slot==NightSlot.Flight;
        NightTrace(crown?"ultimate":rain?"flight":"link",art.School);
        PlayBuildAccent(art.School,art.TargetCount>1);
        if(!rain)RingNightSeal(crown?Tone.Crown:Tone.Link);
        if(simple)return;
        if(crown)
        {
            HangInk(.22f);
            EnterPortrait(art);
        }
        if(art.School<0 || effects.Count>=105)return;
        var basis=camera.GlobalBasis;
        bool danger=ThreatNear(art.Target);
        var x=basis.X;var y=basis.Y;
        var root=art.Target+y*.71f;
        var ink=new NightBrush();
        Color hue=BloomColor(art.School);
        void Stroke(V a,V b,V c,float width)
        {
            if(!rain)ink.Sweep(a,b,c,basis.Z,width*1.65f,SnowGilt);
            ink.Sweep(a,b,c,basis.Z,width,hue);
            ink.Sweep(a,b,c,basis.Z,width*.35f,SnowLight);
        }
        if(art.School==0)
        {
            // The two returning hooks leave a narrow dark eye at the imprint.
            foreach(int sign in new[]{1,-1})
                Stroke((-x*.72f+y*.56f)*sign,(x*.32f+y*1.01f)*sign,
                    (x*.68f-y*.39f)*sign,.115f);
        }
        else if(art.School==1)
        {
            // Hard, broken zigzag; not the same curl tinted blue.
            V a=y*1.36f+x*.27f,b=y*.08f-x*.34f,c=y*.20f+x*.23f,d=-y*.56f-x*.10f;
            Stroke(a,a.Lerp(b,.61f),b,.147f);
            Stroke(b,b.Lerp(c,.33f),c,.094f);
            Stroke(c,c.Lerp(d,.58f),d,.130f);
            ink.Fleck(b,b-x*.58f-y*.49f,x*.055f,hue);
        }
        else
        {
            // A warm upward flame and two off-beat sparks.
            Stroke(-x*.08f-y*.50f,-x*.83f+y*.17f,x*.28f+y*1.12f,.23f);
            Stroke(x*.07f-y*.47f,x*.61f-y*.09f,x*.26f+y*.54f,.175f);
            ink.Fleck(-x*.43f+y*.21f,-x*.64f+y*.64f,x*.041f,SnowGilt);
            ink.Fleck(x*.46f+y*.55f,x*.38f+y*.91f,x*.036f,hue);
        }
        float scale=danger?.52f:crown?1.22f:.82f;
        Spill(ink,root,y*(art.School==2?.48f:.15f),crown?.35f:.242f,scale,scale*.26f);
    }

    // Place an opaque painted face on the free flank. It lives in the
    // transparent world pass UNDER the bodies and warnings, not over the HUD.
    void EnterPortrait(NightArtEvent art)
    {
        var ink=Ink(Colors.White,false);
        ink.AlbedoTexture=nightPortrait;
        ink.NoDepthTest=true;
        ink.RenderPriority=1;
        var page=new MeshInstance3D
        {
            Mesh=new QuadMesh { Size=new Vector2(7.2f,4.8f),Material=ink },
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
        var basis=camera.GlobalBasis;
        float side=(art.Target-camera.GlobalPosition).Dot(basis.X)>=0?-1:1;
        ink.Uv1Scale=new Vector3(side,1,1);
        ink.Uv1Offset=new Vector3(side>0?0:1,0,0);
        void Draw(float t)
        {
            if(simple){page.Hide();return;}
            var view=camera.GlobalBasis;
            var pixels=GetViewport().GetVisibleRect().Size;
            float hw=.5f*CourtHeight*pixels.X/Math.Max(1,pixels.Y);
            float k=Mathf.SmoothStep(0,.16f,t);
            float leave=Mathf.SmoothStep(.69f,1,t);
            float w=Math.Min(1,hw*.081f);
            float x=side*(hw+w*(3.2f-k*6.00f-t*.48f+leave*1.85f));
            var at=camera.GlobalPosition-view.Z*4f+view.X*x+view.Y*(1.10f+t*.45f);
            page.Transform=new Transform3D(view.Scaled(V.One*w),at);
            ink.AlbedoColor=new Color(1,1,1,k*(1-leave)*.97f);
        }
        Draw(0);
        Animate(page,.58f,Draw);
    }
}
