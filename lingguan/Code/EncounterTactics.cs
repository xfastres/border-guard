using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // A plan belongs to the *posted* actor. No RNG pulls from movement or render
    // frames, no replacement sprite when a sentry wakes, no global wave timers.
    enum EnemyRole { None, Guard, Hook, Rime, Hunter, Lantern, Seer, Warden }
    readonly record struct EnemyPlan(EnemyRole Role,int Battle,int Region,int Side,int Bank=0,bool RearCall=false)
    {
        public bool Active=>Role!=EnemyRole.None;
    }

    // Reach is the decision to start, never the radius of a later hidden hit.
    // A signed angle is NOT recomputed on release; the immutable Danger owns it.
    readonly record struct EnemyIntent(float Reach,float Radius,float HalfArc,
        float Wind,float Rest,float Lead=0,float RiftHalf=0)
    {
        public bool Round=>HalfArc>=Mathf.Pi-.00001f;
    }

    // These are physical posts on the map. They never gain health, armour
    // or invulnerability by being stationed on a wing.
    static bool OnWing(Enemy kind,int slot)=>slot>=2 && (kind is Enemy.Soldier or Enemy.Wolf);
    static float WingDistance(int slot)=>8.40f+Math.Clamp((slot-2)/2,0,2)*.47f;

    static float EncounterHealth(Enemy kind,int battle,int region,int slot)
    {
        // White damage per unmodified string: 36 + 52 + 45 + 94.
        // Two cuts clear an early hound. An early guard survives Rain, not a
        // full sequence. A late guard expects a build or a punish, not a sponge.
        int step=Math.Clamp(battle-1,0,29);
        return kind switch {
            Enemy.General=>region switch {0=>2000,1=>3600,_=>5600},
            Enemy.Wolf=>74+step*2,
            Enemy.Mage=>134+(step*13+2)/5,
            _=>142+(step*7+1)/2
        };
    }

    static void ArmEncounter(Foe f,int battle,int region,int seed)
    {
        bool specialist=battle>=4 && ((seed^battle^f.Ordinal)&1)==0;
        var role=f.Kind switch {
            Enemy.General=>EnemyRole.Warden,
            Enemy.Mage=>specialist?EnemyRole.Seer:EnemyRole.Lantern,
            Enemy.Wolf=>specialist?EnemyRole.Hunter:EnemyRole.Rime,
            _=>specialist?EnemyRole.Hook:EnemyRole.Guard
        };
        int side=(((seed>>2)^f.Ordinal)&1)==0?1:-1;
        f.Plan=new EnemyPlan(role,battle,region,side);
        if(f.Body.MaterialOverride is ShaderMaterial ink)
        {
            // Tint only existing cloak/coat/robe pigment, never screen-space alpha.
            float trim=f.Boss?region:specialist?1:0;
            ink.SetShaderParameter("company_trim",trim);
        }
    }

    static EnemyIntent NextIntent(Foe f)
    {
        var plan=f.Plan;
        bool opener=(f.Pattern&1)==0;
        float level=plan.Region;
        switch(plan.Role)
        {
            case EnemyRole.Guard:
                return new(1.31f,1.47f,1.51f,.62f-.035f*level,1.03f);
            case EnemyRole.Hook:
                // The hooked guard plants for the second, broad return; stepping
                // behind him beats both cuts. Even the return gets its own tell.
                return opener ? new(1.33f,1.47f,.82f,.48f,.32f)
                              : new(1.29f,1.47f,1.62f,.57f,1.19f);
            case EnemyRole.Rime:
                if(plan.RearCall && f.Pattern==0)
                    return new(5.84f,6.10f,0,.65f,1.14f,RiftHalf:.94f);
                return new(1.40f,1.65f,1.13f,.54f-.03f*level,.92f);
            case EnemyRole.Hunter:
                return new(1.47f,1.65f,.72f,.46f,.85f);
            case EnemyRole.Lantern:
                return new(7.5f,1.95f,Mathf.Pi,1.08f-.05f*level,2.20f);
            case EnemyRole.Seer:
                // Lead the line of travel, then alternate with a stationary
                // pool. Braking or turning away beats the predicted one.
                return opener ? new(7.8f,1.71f,Mathf.Pi,.98f,1.73f,5.37f)
                              : new(7.8f,1.83f,Mathf.Pi,.88f,1.99f);
            default:
                return WardenIntent(f);
        }
    }

    static EnemyIntent WardenIntent(Foe f,int? snowBeat=null)
    {
        // Three encounter rhythms: teach the fan, interrupt with a placed
        // seal, then punish a habitual backdash. Crossing half life can only
        // change the NEXT sequence; it cannot move or accelerate a live mark.
        if(f.Plan.Bank!=0)return TwinIntent(f);
        int region=f.Plan.Region;
        bool pressed=f.Hp<=f.Max*.5f;
        var sweep=new EnemyIntent(3.65f,4.60f,1.33f,pressed?.76f:.87f,1.09f);
        var narrow=new EnemyIntent(3.43f,4.10f,.72f,pressed?.62f:.71f,.44f);
        var seal=new EnemyIntent(pressed?5.26f:4.6f,region==0?3.45f:3.25f,
            Mathf.Pi,pressed?.96f:1.08f,1.25f,region==2 && pressed?.88f:0);
        int beat=snowBeat??(f.Pattern%4);
        return region switch
        {
            0=>beat switch {1=>narrow,3=>seal,_=>sweep},
            1=>beat switch {0=>seal,1=>sweep,2=>narrow,_=>pressed?seal:sweep},
            _=>beat switch {0=>narrow,1=>seal,2=>pressed?narrow:sweep,_=>sweep}
        };
    }

    bool CanCommit(Foe f,float duration)
    {
        int available=f.Plan.Battle<4?1:2;
        foreach(var other in foes)
        {
            if(other==f || other.Hp<=0 || other.Post.HasValue || other.Arrival>0)continue;
            if(ReturningTide(other))return false; // don't steal the second beat
            if(other.Wind<=0)continue;
            // Distinct starts do not guarantee distinct releases. Suppress
            // simultaneous deadlines, even for a distant lantern + a hound.
            if(--available==0 || f.Boss || other.Boss ||
               other.Wind>other.WindLength-.18f ||
               Math.Abs(other.Wind-duration)<.365f ||
               other.Position.DistanceTo(f.Position)<Pad(other)+Pad(f)+.09f)return false;
        }
        return true;
    }

    bool Outrider(Foe f,float distance)
    {
        if(!OnWing(f.Kind,f.Ordinal) || distance<5.65f || distance>11.5f ||
            f.Life>1.12f+.21f*(f.Ordinal/4) || f.Pattern!=0)return false;
        // Circle the active front instead of converging on the same point.
        // A dash to the wing, a broken front or an early kill pulls it in.
        foreach(var v in foes)
            if(v.Ordinal<2 && v.Hp>0 && !v.Post.HasValue && v.Kind!=Enemy.Mage &&
                v.Wind<=0 && v.Pattern==0)return true;
        return false;
    }

    V EncounterStep(Foe f,V goal,float turn,float dt)
    {
        if(MissedRiftStep(f,dt,out var follow))return follow;
        if(f.Boss && f.Plan.Battle==20 && f.Plan.Bank==0 && FloodGate)
            f.Plan=f.Plan with {Bank=TideSign>0?1:-1};
        var next=SnowSlice && f.Boss && f.Plan.Battle==10?SnowIntent(f):NextIntent(f);
        var plan=f.Plan;
        if(ReturningTide(f))
        {
            if(f.Delay<=0 && CanCommit(f,next.Wind))
            {
                f.Intent=next;
                BeginThreat(f,goal,next.Wind);
            }
            return V.Zero;
        }
        float distance=f.Position.DistanceTo(goal);
        bool mage=f.Kind==Enemy.Mage;
        bool ready=distance>=Pad(f)+.29f && distance<next.Reach &&
            f.Delay<=0 && Math.Abs(turn)<.42f;
        // Particularly important on narrow windows: a caster outside the
        // visible court closes in first rather than dropping an unseen pool.
        bool hidden=(mage || next.RiftHalf>0) && !GetViewport().GetVisibleRect().HasPoint(camera.UnprojectPosition(f.Position));
        bool open=!hidden && CanCommit(f,next.Wind);
        if(ready && open)
        {
            f.Intent=next;
            BeginThreat(f,goal,next.Wind);
            return V.Zero;
        }

        var forward=Flat(f.Angle);
        var side=new V(-forward.Z,0,forward.X)*plan.Side;
        float pace=plan.Region*.12f;
        float close=Math.Clamp((distance-(mage?7.10f:next.Reach*.77f))*2,-1,1);
        float around=0,speed;
        switch(plan.Role)
        {
            case EnemyRole.Guard:
                speed=2.43f+pace;
                around=!open?.55f:.08f;
                break;
            case EnemyRole.Hook:
                speed=2.92f+pace;
                if((f.Pattern&1)!=0)side=-side;
                around=distance>2.3f?.61f:open?.16f:.71f;
                if(f.Delay>.56f && distance<1.9f)close=-.42f;
                break;
            case EnemyRole.Hunter:
                // Circle while a lane is in use. Commit to a short sprint
                // only when the player can still see and evade the bite.
                speed=open && distance<3.5f?5.17f:3.98f;
                around=distance>2.4f?.71f:open?.12f:.90f;
                if(!open && distance<1.86f)close=-.35f;
                if(f.Delay>.46f && distance<2.46f)close=-.82f;
                break;
            case EnemyRole.Rime:
                speed=4.28f+pace;
                around=open?.20f:.78f;
                if(f.Delay>.49f && distance<2.06f)close=-.78f;
                if(hidden){close=1;around=0;}
                break;
            case EnemyRole.Lantern:
            case EnemyRole.Seer:
                speed=1.92f+pace;
                around=plan.Role==EnemyRole.Seer?.68f:.37f;
                if((f.Pattern&1)!=0)side=-side;
                if(hidden){close=1;around=0;}
                break;
            default:
                speed=2.43f+pace;
                around=f.Delay>.25f?.28f:.08f;
                if(distance<2f && f.Delay>.32f)close=-.24f;
                break;
        }
        if(Outrider(f,distance))
        {
            close=Math.Clamp((distance-WingDistance(f.Ordinal))*.62f,.08f,.58f);
            around=.83f;
            speed*=.82f;
        }
        else if(plan.Role==EnemyRole.Hunter && distance>2.6f && dash<=0)
        {
            // Lead before the pounce. After commitment, neither the jaws
            // nor their footprint may steer, even if the player doubles back.
            var line=Limits(goal+(gait*.49f).LimitLength(2.9f));
            var cut=f.Position.DirectionTo(line);
            float run=Mathf.SmoothStep(1.4f,5.7f,gait.Length());
            around=Mathf.Lerp(around,cut.Dot(side),run);
            close=Mathf.Lerp(close,Math.Max(.55f,cut.Dot(forward)),run);
            speed=Mathf.Lerp(speed,5.31f,run);
        }
        // A missed commitment leaves a real opening, not a retreat that
        // makes the counter impossible. Do not pin feet while in motion.
        if(f.OpenTime>0)speed*=.24f;
        var from=f.Position;
        var motion=(forward*close+side*around).LimitLength(1);
        var to=Limits(from+motion*speed*dt);
        if(around>.1f && to.DistanceSquaredTo(from)<.18f*motion.LengthSquared()*speed*speed*dt*dt)
            to=Limits(from+(forward*close-side*around).LimitLength(1)*speed*dt);
        f.Position=to;
        return to-from;
    }

    void MarkEncounter(Foe f,V goal,V direction)
    {
        var hit=f.Intent;
        if(ReturningTide(f))
        {
            // Target.X was committed on the FIRST stroke, not at release.
            f.Mark=new Danger(new V(f.Target.X,0,0),V.Forward*f.Plan.Bank,
                hit.Radius,hit.HalfArc,f.Plan.Bank);
            return;
        }
        var centre=f.Position;
        if(hit.Round)
        {
            float lead=f.Plan.Role==EnemyRole.Seer?hit.Wind*.85f:.18f;
            var ahead=dash>0?V.Zero:(gait*lead).LimitLength(hit.Lead);
            centre=Limits(goal+ahead);
        }
        f.Mark=new Danger(centre,direction,hit.Radius,hit.HalfArc,RiftHalf:hit.RiftHalf);
    }

    static void OpenCounter(Foe f,float seconds)
    {
        f.OpenTime=seconds;
        if(seconds<=0)f.Breached=false;
        if(f.Body.MaterialOverride is ShaderMaterial ink)
            ink.SetShaderParameter("counter_gap",seconds>0?1f:0f);
    }

    static void FinishEncounterStrike(Foe f,bool cleanMiss)
    {
        f.Delay=f.Intent.Rest;
        // Short first strokes link into their own separately telegraphed
        // return. Only a *finishing* miss, not passive wound immunity, opens.
        if(cleanMiss && f.Intent.Rest>=.9f && f.Hp>0)
            OpenCounter(f,f.Boss?.86f:.59f);
    }
}
