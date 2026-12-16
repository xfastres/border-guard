using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // The frozen footprint is passed to BOTH shader and resolution, never rebuilt
    // from a recoiling enemy or the player's current position.
    readonly record struct Danger(V Center, V Forward, float Radius, float HalfArc, int Bank=0, float RiftHalf=0)
    {
        public bool Round=>HalfArc>=Mathf.Pi-.00001f;
        public bool Contains(V point)
        {
            if(Bank!=0 && point.Z*Bank>=CanalBankZ)return false;
            var d=point-Center;d.Y=0;
            float r2=d.LengthSquared();
            if(r2>Radius*Radius)return false;
            if(RiftHalf>0)
            {
                float along=Math.Clamp(d.Dot(Forward),RiftHalf,Radius-RiftHalf);
                return (d-Forward*along).LengthSquared()<=RiftHalf*RiftHalf;
            }
            // At the vertex a fan has no polar angle. Normalizing zero gives dot=0
            // and misses even the exact center for all forward-facing boss attacks.
            return Round || r2<.00000001f || d.Dot(Forward)>=MathF.Sqrt(r2)*MathF.Cos(HalfArc)-.000001f;
        }
    }
    enum Protection { None, Dodge, Skill, Wound }
    Protection protection;
    void Protect(Protection source,float time)
    {
        if(source==Protection.Skill && protection==Protection.Dodge && invulnerable>time)return;
        protection=source;invulnerable=time;
    }
    void BeginThreat(Foe f,V goal,float duration)
    {
        var direction=f.Position.DirectionTo(goal);
        if(direction.LengthSquared()<.001f) direction=V.Back;
        bool round=f.Plan.Active?f.Intent.Round:Circle(f);
        if(f.Plan.Active)MarkEncounter(f,goal,direction);
        else f.Mark=new Danger(round?goal:f.Position,direction,Range(f),round?Mathf.Pi:MathF.Acos(FanCos(f)));
        f.Target=round?f.Mark.Center:f.Plan.Bank!=0?goal:f.Position+direction;
        f.Wind=f.WindLength=duration;
        f.Warning=Warn(f);
        if(f.Plan.Active && f.Warning?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial ink)
        {
            // A hook, a closing fang and a predicted pool have different
            // signatures even without floating text or secondary effects.
            float glyph=round ? (f.Intent.Lead>0 ? 5 : 3) :
                f.Plan.Role==EnemyRole.Hook ? 4 : f.Mark.HalfArc<1f ? 2 : 1;
            ink.SetShaderParameter("tactic",glyph);
            if(f.Mark.RiftHalf>0)ink.SetShaderParameter("rift_half",f.Mark.RiftHalf);
            if(f.Mark.Bank!=0)
            {
                ink.SetShaderParameter("bank",(float)f.Mark.Bank);
                ink.SetShaderParameter("dry_line",CanalBankZ);
            }
        }
        if(f.Mark.RiftHalf>0)
        {
            Note(Cue.Arc);
            if(swordTape)GD.Print($"RIFT t={clockTick} start ord={f.Ordinal} caster={f.Position} goal={goal} wind={duration} visible={f.Body.IsVisibleInTree()}");
        }
        if(SwordReview && f.Boss)Note(round?Cue.Disc:Cue.Arc);
        if(SnowSlice && f.Boss && f.Plan.Battle==10)SnowWind(f);
        if(swordTape && f.Boss)
            GD.Print($"OMEN t={clockTick} shape={(round?"disc":"fan")} origin={f.Mark.Center} radius={f.Mark.Radius} half={f.Mark.HalfArc}");
    }
    void ReleaseThreat(Foe f,V goal)
    {
        var m=f.Mark;
        f.Warning?.QueueFree();f.Warning=null;
        bool inside=m.Contains(goal);
        float before=hp;
        var source=protection;
        // A minor hit earlier in this frame must not silently cancel the telegraphed
        // General. Only an intentional evade/skill can protect that overlap.
        bool ward=!f.Siege && invulnerable>0 && (!f.Boss || protection!=Protection.Wound);
        if(inside && !ward)
        {
            float harm=f.Boss?67:f.Kind==Enemy.Mage?23:16;
            if(f.Siege)gate-=harm;
            else
            {
                hp-=harm;
                Protect(Protection.Wound,.32f);
                if(SwordReview) Receive(harm,protection,f);
            }
            if(!SwordReview||!simple)shake= f.Boss ? .085f:.044f;
            if(!SwordReview)Play(2);
        }
        else if(inside && ward && SwordReview)
        {
            Receive(0,protection,f);
            if(FrostRoad && source==Protection.Dodge)OnRoadDodge(f);
        }
        if(swordTape && f.Boss)
            GD.Print($"DANGER t={clockTick} shape={(m.Round?"disc":"fan")} foot={goal} center={m.Center} inside={inside} guard={(ward?source:Protection.None)} life={before}->{hp}");
        if(swordTape && m.RiftHalf>0)
            GD.Print($"RIFT t={clockTick} crack ord={f.Ordinal} foot={goal} inside={inside} guard={(ward?source:Protection.None)} life={before}->{hp}");
        if(SwordReview) ThreatAftermath(m,f);
        else if(m.Round) Pulse(m.Center,m.Radius,Red);
        else Slash(m.Center,m.Forward,m.Radius,f.Boss,true);
        f.Pattern++;
        if(f.Plan.Active)
        {
            bool through=inside && ward && source==Protection.Dodge;
            FinishEncounterStrike(f,!inside || through);
            if(SnowMove(f)!=NightMove.None)SnowRelease(f,through);
            if(m.Bank!=0 && through && f.Hp>0)
            {
                // Holding the dry bank gives the normal one-hit reward;
                // meeting the crest with Dodge breaks armour for a string.
                f.Breached=true;
                f.Delay=1.47f;
                OpenCounter(f,1.35f);
            }
            if(m.Bank!=0 && swordTape)GD.Print($"TIDE t={clockTick} bank={m.Bank} lock={m.Center.X:F2} z={goal.Z:F2} inside={inside} breach={f.Breached}");
        }
        else
        {
            f.Delay=f.Boss?1.05f:f.Kind==Enemy.Mage?2.4f:.9f;
            if(f.Boss && f.Pattern%3==1)f.Delay=.54f;
        }
        f.ReleaseTime=.24f;
    }
}
