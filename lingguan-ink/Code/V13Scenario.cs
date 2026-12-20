using Godot;

namespace LingguanInk;

// Paired B/C rehearsal. The formation number, kind, flank and offset are independent
// of attack rolls, school, rendering and kills. The entrance follows the player's
// local arena, so a running player encounters the same relative pressure. No save.
internal static class V13Scenario
{
    internal const int Length = 90*60;
    internal static int Phase(int tick) => tick < 1800 ? 1 : tick < 3600 ? 2 : 3;
    internal static void BeforeTick(V13Arena arena)
    {
        int tick=arena.TickIndex;
        if(tick < 0 || tick >= Length || arena.World.GameOver) return;
        int phase=Phase(tick), local=tick%1800;
        int interval=phase==1 ? 270 : phase==2 ? 320 : 245;
        if(local%interval!=0) return;
        int group=local/interval;
        Vector2 axis=phase switch {
            1=>Vector2.Right,
            2=>group%2==0 ? Vector2.Down : Vector2.Left,
            _=>group%2==0 ? Vector2.Left : Vector2.Up
        };
        Vector2 hero=arena.Hero.Pos, lateral=axis.Orthogonal();
        for(int i=0;i<(phase==2 ? 4 : 3);i++)
            arena.Spawn(phase==2 && i==0 ? EnemyKind.Charger : EnemyKind.Wisp,
                hero + axis*(phase==1 ? 348+34*i : 325+18*i)+lateral*((i-1)*24));
        // One opposing real charge pair contests both sides of a stationary
        // sword stream. No body starts inside melee contact or armed windup.
        if(phase==2){
            for(int sign=-1;sign<=1;sign+=2){
                Vector2 flank=lateral*sign;
                arena.Spawn(EnemyKind.Charger,hero+flank*268);
                for(int rank=0;rank<2;rank++)arena.Spawn(EnemyKind.Wisp,hero+flank*(282+35*rank)+axis*24);
            }
        }
        arena.Spawn(phase==3 && group%2==0 ? EnemyKind.Brute : EnemyKind.Wisp,
            hero + lateral*((group%2==0 ? 1 : -1)*315)+axis*55);
    }
}
