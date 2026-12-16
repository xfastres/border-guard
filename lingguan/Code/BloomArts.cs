using Godot;
using V=Godot.Vector3;
using Card=Bloom.Card;

public partial class Game
{
    static bool RainReaches(Foe foe,V center,float radius)=>foe.Hp>0 && !foe.Post.HasValue &&
        foe.Arrival<=0 && foe.Position.DistanceSquaredTo(center)<radius*radius;

    float BuildBladeDamage(Foe enemy,float raw,bool heavy)
    {
        // The returning school spends part of K on a real second
        // contact. Front-loading it would kill every W2 guard before
        // the first learned follow-up can cause any additional wound.
        if(SnowSlice && bloom.School==0 && heavy)raw=Math.Max(1,raw-NightJadeWithhold);
        float bonus=enemy.Hp*3<enemy.Max ? .12f*bloom[Card.Cull] : 0;
        if(hp*2<PlayerHealth)bonus+=.30f*bloom[Card.Ember];
        return (raw+bloom.BladeBonus(heavy))*(1+bonus);
    }

    // The primary target may have died to this very sword. A dead anchor can
    // spark a short hop but never consumes damage, nor can an unborn sentry.
    static bool BloomTarget(Foe f)=>f.Hp>0 && !f.Post.HasValue && f.Arrival<=0;
    Foe? BloomNeighbour(Foe origin,Foe? except=null)
    {
        const float range=4.6f;
        float shortest=range*range;
        Foe? selected=null;
        foreach(var target in foes)
        {
            if(target==origin || target==except || !BloomTarget(target))continue;
            float d=origin.Position.DistanceSquaredTo(target.Position);
            if(d>shortest)continue;
            shortest=d;
            selected=target;
        }
        return selected;
    }

    void BloomChain(Foe anchor,int damage,int style,bool split,bool relay=false)
    {
        var other=BloomNeighbour(anchor);
        var first=split && BloomTarget(anchor) ? anchor : other ?? anchor;
        if(!BloomTarget(first))return;
        var second=split && first==anchor ? other : null;
        // A dead sword target still launches from the old nearby fallback.
        // A paid strong release adds only one hop; it never loops to the
        // first target, changes normal jumps, or charges another swing.
        var third=relay ? BloomNeighbour(second??first,first) : null;
        var from=hero.Position;
        void HitOnce(Foe f,bool extended=false)
        {
            var foot=f.Position;
            bool contested=extended && RelayCrossesWarning(from,foot);
            Hurt(f,damage,from.DirectionTo(foot));
            if(!contested)BloomTrace(from,foot,style,relay:extended);
            from=foot;
        }
        HitOnce(first);
        if(second!=null)HitOnce(second);
        if(third!=null)HitOnce(third,true);
        PlayBuildAccent(style,third!=null);
        if(CampaignTesting)GD.Print($"BLOOM-CHAIN style={style} damage={damage} fork={second!=null} relay={third!=null} targets={1+(second!=null?1:0)+(third!=null?1:0)}");
    }

    void HealBloom(int amount)
    {
        if(amount==0 || hp<=0 || hp>=PlayerHealth)return;
        float before=hp;
        hp=Math.Min(PlayerHealth,hp+amount);
        if(!figures || swordVerifying || simple || ThreatNear(hero.Position))return;
        Floating(hero.Position+camera.GlobalBasis.Y*1.95f,$"+{hp-before:0}",new Color("8de6b7"),21,-1,.46f);
    }

    void BuildSwordContact(Foe nearest,bool heavy,bool final)
    {
        if(SnowSlice){NightResolveCut(nearest,heavy,final);return;}
        bool canArc=bloom.School!=1 || bloom.Sparks<2 || BloomTarget(nearest) || BloomNeighbour(nearest)!=null;
        var pulse=bloom.Contact(heavy,final,canArc);
        if(heavy || final)dashCd=Math.Max(0,dashCd-.15f*bloom[Card.Ferry]);
        if(!heavy && final && bloom[Card.Twin]>0)heavyCd=0;
        HealBloom(pulse.Recovery);
        if(pulse.Lightning)BloomChain(nearest,bloom.BoltDamage,1,true,bloom.StormRelay(heavy,final));
        else if(bloom.School==1)BloomCharge(nearest.Position,bloom.Sparks);
        if(pulse.Shard)BloomChain(nearest,26*bloom[Card.Flare],0,false);
        if(pulse.Crane)BloomChain(nearest,28,0,true);
        if(CampaignTesting)GD.Print($"BLOOM-CONTACT school={bloom.School} sparks={bloom.Sparks} charge={bloom.Charge} primed={bloom.Primed} lightning={pulse.Lightning}");
    }

    void BuildJadeContact(Foe target,bool counter)
    {
        if(counter)HealBloom(10);
        else skillCd=Math.Max(0,skillCd-.35f*bloom[Card.Resonance]);
        BloomTrace(hero.Position,target.Position,counter ? 2 : 0);
        PlayBuildAccent(counter ? 2 : 0);
    }

    void BeginBuildSkill()
    {
        skillCd=bloom.RainCooldown;
        if(SnowSlice)NightBeginFlight();
        // A fan from the hand shows the cast even when no enemy was struck.
        // Never fake a falling blade at an untouched target.
        if(simple || swordVerifying || effects.Count>85 || ThreatNear(hero.Position))return;
        VowBrushRim(hero.Position);
        var right=camera.GlobalBasis.X;
        var up=camera.GlobalBasis.Y;
        var root=hero.Position+up*.85f;
        var tint=BloomColor(bloom.School);
        float strength=.75f+.085f*bloom.Charge;
        float span=bloom.Opening switch {Bloom.Vow.Focus=>.70f,Bloom.Vow.Spread=>1.22f,_=>1f};
        for(int i=-3;i<=3;i++)
        {
            float u=i/3f;
            var tip=root+right*u*2.10f*span+up*(2.30f-1.03f*u*u);
            var arc=RibbonMesh(root+right*.38f*u,root+right*u*.76f*span+up*1.46f,tip,
                .115f+strength*.052f,new Color(tint,.92f*strength));
            var drift=(tip-root)*.25f;
            var fade=FadeTransient(arc);
            Animate(arc,.245f,t=>{fade.Set(t*t);arc.Position=drift*(t*(2-t));});
        }
    }

    void BuildSkillHit(Foe enemy)
    {
        if(paidDrops>6)return; // Existing low-cost rain still marks every paid target.
        BloomTrace(hero.Position,enemy.Position,bloom.School,true);
    }

    void EndBuildSkill(int hits)
    {
        if(SnowSlice){NightEndFlight();return;}
        int rain=bloom.Charge;
        if(hits>0)
        {
            if(hits>=2)skillCd=Math.Max(0,skillCd-bloom.RainRecovery);
            if(bloom.School==2)HealBloom(4*rain);
            if(bloom.School>=0)PlayBuildAccent(bloom.School);
        }
        if(CampaignTesting)GD.Print($"BLOOM-SKILL school={bloom.School} hits={hits} lamps={rain} damage={bloom.RainDamage} cd={skillCd:F2} vow={bloom.Opening} radius={bloom.RainRadius:F1}");
        bloom.ReleaseRain(hits);
    }

    static Color BloomColor(int style)=>new(style switch
    {
        0=>"87edd8",1=>"91c9ff",2=>"ffb064",_=>"e0ecff"
    });

    // On the first two contacts, one then two brief sparks move toward the
    // player. The HUD keeps the charge after these have faded.
    void BloomCharge(V at,int count)
    {
        if(simple || swordVerifying || effects.Count>72 || ThreatNear(at))return;
        var side=camera.GlobalBasis.X;
        var roof=camera.GlobalBasis.Y;
        var start=at+roof*.9f;
        var end=hero.Position+roof*.82f;
        for(int i=0;i<count;i++)
        {
            var flank=side*(i==0 ? .42f : -.42f);
            var stroke=RibbonMesh(start,start+flank+roof*.6f,end+flank,.105f,new Color("a4d8ff"));
            var fade=FadeTransient(stroke);
            Animate(stroke,.174f,t=>{fade.Set(t*t);stroke.Position=(end-start)*(.18f*t);});
        }
    }

    bool RelayCrossesWarning(V from,V foot)
    {
        V line=foot-from;line.Y=0;
        float span=Math.Max(.0001f,line.LengthSquared());
        foreach(var foe in foes)
        {
            if(foe.Wind<=0 || foe.Warning==null)continue;
            var delta=foe.Mark.Center-from;delta.Y=0;
            var near=delta-line*Math.Clamp(delta.Dot(line)/span,0,1);
            float margin=foe.Mark.Radius+.30f;
            if(near.LengthSquared()<=margin*margin)return true;
        }
        return false;
    }

    void BloomTrace(V from,V foot,int style,bool rain=false,bool relay=false)
    {
        if(simple || swordVerifying || effects.Count>108 ||
           ThreatNear(foot) || ThreatNear(from.Lerp(foot,.5f)) ||
           relay && RelayCrossesWarning(from,foot))return;
        var side=camera.GlobalBasis.X;
        var up=camera.GlobalBasis.Y;
        var target=foot+up*.78f;
        var start=from+up*.92f;
        float dir=foot.X>=from.X ? 1 : -1;
        var hue=BloomColor(style);
        void Thread(V a,V handle,V b,float width,Color tint,float duration,V drift)
        {
            var line=RibbonMesh(a,handle,b,width,tint);
            if(relay && line.Mesh.SurfaceGetMaterial(0) is BaseMaterial3D material)
                material.RenderPriority=-2;
            var fade=FadeTransient(line);
            Animate(line,duration,t=>
            {
                if(relay && line.Visible && RelayCrossesWarning(from,foot))line.Hide();
                fade.Set(t*t);line.Position=drift*t;
            });
        }
        if(style==1)
        {
            // Angular, bright core; geometry is locked to the real endpoints.
            if(rain)start=target+up*2.6f-side*(dir*.84f);
            var across=(target-start).Cross(camera.GlobalBasis.Z).Normalized()*.29f;
            var p=start.Lerp(target,.38f)+across;
            var q=start.Lerp(target,.6f)-across;
            Thread(start,start.Lerp(p,.64f),p,.135f,hue,.14f,V.Zero);
            Thread(p,(p+q)*.5f,q,.13f,Colors.White,.16f,V.Zero);
            Thread(q,q.Lerp(target,.64f),target,.16f,hue,.155f,V.Zero);
            Thread(p,p+up*.32f,target-side*dir*.68f,.054f,new Color(hue,.64f),.12f,-up*.14f);
        }
        else if(style==2)
        {
            // Two cinders separate at the cut and flow back toward the palm.
            for(int sign=-1;sign<=1;sign+=2)
            {
                var bow=up*(.70f*sign)+side*(dir*sign*.59f);
                Thread(target,target.Lerp(start,.5f)+bow,start,.16f,hue,.28f,(start-target)*.12f);
            }
        }
        else
        {
            // Curved jade feather with a narrow glint. The tip arrives on
            // the damage frame, the follow-through only carries flecks away.
            if(rain)start=target+up*2.85f-side*(dir*.88f);
            var handle=start.Lerp(target,.55f)+up*.74f+side*dir*.48f;
            Thread(start,handle,target,.22f,hue,.206f,-up*.16f);
            Thread(start+up*.10f,handle+up*.20f,target,.063f,Colors.White,.14f,side*dir*.09f);
        }
    }
}
