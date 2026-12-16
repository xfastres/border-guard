using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // No substitute encounter: use both real packs plus the original General
    // through the same posts, input, Advance and Hurt paths that run during play.
    void CheckEntries()
    {
        const float dt=1/60f;
        int seen=0;
        int[] beats=[27,34,41,49,56];
        foreach(var scene in new[]{Road.Watch,Road.Escort,Road.General})
        {
            ResetSword();
            Demand(sentries.Count==6 && foes.Count==5 && sentries.Concat(foes).All(
                q=>q.Node.IsVisibleInTree() && q.Body.IsVisibleInTree() && q.Body.Transparency==0),
                "the road should open with all eleven bodies present");
            if(scene!=Road.Watch)
            {
                // Retire the first pack only for this isolated check.
                // CheckFrostRoad walks the full path without this shortcut.
                Disband(foes);
                road=scene==Road.Escort?Road.Approach:Road.Arch;
                var group=sentries.Where(f=>f.Post==scene).ToArray();
                var homes=group.Select(f=>f.Position).ToArray();
                var clocks=group.Select(f=>f.Arrival).ToArray();
                Demand(group.Length==(scene==Road.General?1:5),"missing sentry");
                hero.Position=Waypoint;
                for(int t=0;t<48;t++)Step(dt,V.Zero,V.Right,false,true,0);
                Demand(Travelling && Nearest(hero.Position)==null && !sword.Active,"passive aggro or assist");
                hero.Position=homes[0]-V.Right*1.25f;
                for(int t=0;t<120;t++)Step(dt,V.Zero,V.Right,true,false,t==1?Skill:0);
                Refresh();
                Demand(foes.Count==0 && kills==0 && hp==PlayerHealth && gold==0 &&
                       !Ui<Control>("Boss").Visible && skillUses==1 && stroke.Count==0,
                       "an idle guard participated in battle");
                for(int j=0;j<group.Length;j++)
                {
                    var q=group[j];
                    // Even an accidental timer reset cannot arm a reserve.
                    Demand(q.Arrival==clocks[j],"readiness expired while on post");
                    q.Arrival=0;
                    Hurt(q,1,V.Right);
                    Advance(q,dt);
                    Demand(q.Arrival==0 && q.Hp==q.Max && q.Life==0,"unregistered guard engaged");
                    q.Arrival=clocks[j];
                    Demand(q.Hp==q.Max && q.Wind==0 && q.Life==0 && q.Arrival==clocks[j] &&
                           q.Sigil==null && q.Warning==null && q.Position==homes[j] &&
                           q.Body.IsVisibleInTree(),"sentry lost safety, position or readiness");
                }
                hero.Position=Waypoint-V.Right*1.421f;
                Demand(!VisitRoad() && foes.Count==0,"outside the line woke the company");
                hero.Position=Waypoint-V.Right*1.419f;
                paused=true;
                Demand(!VisitRoad(),"pause armed the company");
                paused=false;
                Demand(FrostInput(scene==Road.Escort?Key.F:Key.Enter) && road==scene &&
                       !VisitRoad() && foes.SequenceEqual(group) &&
                       !sentries.Any(f=>f.Post==scene),"confirmation replaced or duplicated actors");
                for(int j=0;j<group.Length;j++)
                    Demand(foes[j].Position==homes[j] && foes[j].Post==null && foes[j].Arrival==clocks[j],
                        "formation was recentered on the player");
            }
            foreach(var f in foes)
            {
                int beat=f.Boss?50:beats[f.Ordinal];
                var ink=f.Sigil??throw new InvalidOperationException("entry never drawn");
                Demand(ink.Visible && ink.Position==f.Home+V.Up*.018f &&
                    ink.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial paint &&
                    paint.Shader==companyInk && paint.RenderPriority==-2,"missing floor ink");
                for(int t=1;t<beat;t++)
                {
                    Advance(f,dt);
                    Demand(f.Arrival>0 && f.Sigil==ink && ink.Visible &&
                        f.Wind==0 && f.Body.IsVisibleInTree() && f.Body.Transparency==0 && f.Position==f.Home,"early activation");
                }
                Hurt(f,1,V.Back);
                Demand(f.Hp==f.Max && f.Wind==0,"damage during the ready cue");
                Advance(f,dt);
                Demand(f.Arrival==0 && f.Node.Visible && f.Body.Visible &&
                    f.Body.Transparency==0 && f.Position.DistanceTo(f.Home)<.08f,"activation and image out of sync");
                if(simple)Demand(f.Sigil==null,"residue in low effects");
                else Demand(f.Sigil==ink && ink.Mesh is PlaneMesh wake &&
                    wake.Material is ShaderMaterial soil &&
                    (float)soil.GetShaderParameter("remaining")<0,"a live marker outlasted activation");
                Hurt(f,1,V.Back);
                Demand(f.Hp==f.Max-1,"visible target ignored a hit");
                for(int j=0;j<7;j++)Advance(f,dt);
                Demand(f.Sigil==null && !ink.Visible && ink.IsQueuedForDeletion(),"lingering floor ink");
                seen++;
            }
        }
        Demand(seen==11,"missing road entry");
        ResetSword();
        var marks=foes.Select(f=>f.Sigil).ToArray();
        var old=foes.Concat(sentries).Select(f=>f.Node).ToArray();
        ResetSword();
        Demand(marks.All(p=>p!=null && !p.Visible && p.IsQueuedForDeletion()),"restart retained ink");
        Demand(old.Length==11 && old.All(p=>!p.Visible && p.IsQueuedForDeletion()) &&
               sentries.All(q=>q.Post.HasValue && q.Sigil==null),"restart retained a guard");
        GD.Print("ENTRY PASS 11 posted=6 gates=2 prehit=0 duplicate=0 alert=11 restart=11");
    }
}
