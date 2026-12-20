using System;
using System.Collections.Generic;
using Godot;
namespace LingguanInk;

// An archer remains the same destructible and exp-bearing ordinary soldier. The attack's
// origin and direction lock once per windup; no retarget or silent damage at release.
internal sealed class V12TideArcher(EnemyState body,bool escort)
{
    internal readonly EnemyState Body=body;
    internal readonly bool Escort=escort;
    internal int Wind, Next;
    internal Vector2 Origin, Direction;
    internal const int Preparation=50;
    internal const float Speed=340, Life=1.44f, Radius=12, HeroRadius=16, Offset=28;
}
public sealed partial class CombatSimulation
{
    private readonly List<V12TideArcher> _v12Bow=new(2);
    internal IReadOnlyList<V12TideArcher> V12TideArchers=>_v12Bow;
    internal static float V12TideChargeReach(EnemyState e)=>680f*.28f+e.Radius+22f;
    private Vector2 V12TideApproach(EnemyState e,Vector2 dir,float distance,Vector2 separation)
    {
        if(e.Kind==EnemyKind.Charger && (distance<111f || (e.AttackCooldown>0 && distance<153f)))
        {
            // Rather than chase into its own dead zone, step back on an oblique for a new run-up.
            // The existing charge checks, costs, 0.52s warning and swept collision stay authoritative.
            float side=(e.Id&1)==0?.24f:-.24f;
            return -dir.Rotated(side)*e.Speed*.78f+separation;
        }
        if(e.Kind==EnemyKind.Wisp)
            for(int i=0;i<_v12Bow.Count;i++){
                var archer=_v12Bow[i];if(archer.Body!=e)continue;
                if(archer.Wind>0)return Vector2.Zero;
                return distance<180f?-dir*e.Speed*.56f+separation:
                    distance>390f?dir*e.Speed*.72f+separation:separation;
            }
        return dir*e.Speed+separation;
    }
    private void V12TideBowStep(bool closing)
    {
        for(int i=_v12Bow.Count-1;i>=0;i--)
        {
            var a=_v12Bow[i];var e=a.Body;
            if(e.Dead || World.GameOver || World.Victory || closing){
                if(e.Dead && a.Escort && _v12Armor>0){
                    _v12Armor=Math.Max(0,_v12Armor-70); // paid once; a heavy opener can still bypass all guards.
                    AddCallout(e.Pos+Vector2.Up*25,"弩卫破 · 阵衣松动",new Color(.92f,.69f,.45f));
                }
                _v12Bow.RemoveAt(i);continue;
            }
            if(a.Wind>0){
                // Contact can interrupt during the announced draw. Knockback never moves
                // a committed firing origin into a player who read the original lane.
                if(e.StaggerTimer>0 || e.Pos.DistanceSquaredTo(a.Origin)>12*12){
                    a.Wind=0;a.Next=V12TideWaveTicks+75;continue;
                }
                if(--a.Wind==0){
                    World.EnemyShots.Add(new EnemyWaveShot{Pos=a.Origin+a.Direction*V12TideArcher.Offset,
                        Dir=a.Direction,Speed=V12TideArcher.Speed,Radius=V12TideArcher.Radius,
                        Duration=V12TideArcher.Life,Damage=9,Hazard=V12Hazard.Archer});
                    a.Next=V12TideWaveTicks+165;
                }
                continue;
            }
            var delta=World.Hero.Pos-e.Pos;float d=delta.LengthSquared();
            const float reach=V12TideArcher.Speed*V12TideArcher.Life+V12TideArcher.Offset;
            if(V12TideWaveTicks<a.Next || e.StaggerTimer>0 || d<128*128 || d>reach*reach)continue;
            a.Wind=V12TideArcher.Preparation;a.Origin=e.Pos;a.Direction=delta.Normalized();
        }
    }
}
