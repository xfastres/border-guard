using Godot;
namespace LingguanInk;

// InkFormationLayer is below actors and the topmost danger layer. No camera movement, flash panel,
// cosmetic RNG or extra rendering clock. Low FX removes bloom and ghosts, not the readable ink.
public partial class InkFormationLayer
{
    private void DrawCounterTrace(CounterTrace c)
    {
        if (World.GameOver || World.Victory) return;
        if (c.ReadyUntil >= World.ElapsedTime) {
            var feet = World.Hero.Pos + Vector2.Down * 5;
            float remaining = Unit((c.ReadyUntil - World.ElapsedTime) / CounterTrace.Opportunity);
            DrawArc(feet, 24f, -Mathf.Pi * .5f, -Mathf.Pi * .5f + Mathf.Tau * Mathf.Max(.025f,remaining),
                30, new Color(.63f,.92f,.79f,.83f), 2f, true);
        }
        if (c.Age < 0f) return;
        float fade = Unit((CounterTrace.Tail - c.Age) / .14f);
        var ink = SwordManual.SchoolPrimary(c.Tint);
        var pearl = SwordManual.SchoolCore(c.Tint);
        int count = c.Echo ? 4 : 3;
        for (int i = 0; i < count; i++)
        {
            float t = CounterTrace.Progress(i,c.Age);
            if (t <= 0f) continue;
            var a = c.From(i);
            var p = c.Tip(i,c.Age);
            if (p.DistanceSquaredTo(a) < 1f) continue;
            float strength = fade * (t < 1f ? 1f : .70f);
            if (!World.LowVfx) DrawLine(a,p,Tint(ink,.22f*strength),i == 2 ? 16f : 11f,true);
            DrawLine(a,p,Tint(ink,.94f*strength),i == 2 ? 6f : 4f,true);
            DrawLine(a,p,Tint(pearl,strength),2f,true);
            if (t < 1f) {
                var dir = (c.To(i) - a).Normalized();
                DrawLine(p-dir*18f,p+dir*3f,Tint(pearl,fade),3f,true);
            }
            if (t >= 1f && i < 2) {
                var d=(c.To(i)-a).Normalized(); var n=Side(d); float sz=8f*fade;
                DrawLine(p-d*sz,p+d*sz,Tint(pearl,fade),2f,true);
                DrawLine(p-n*sz,p+n*sz,Tint(pearl,fade),2f,true);
            }
        }
    }
}
