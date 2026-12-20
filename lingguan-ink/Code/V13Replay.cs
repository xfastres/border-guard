using System;
using Godot;

namespace LingguanInk;

internal static class V13Replay
{
    internal static void Check(bool ok,string what){if(!ok)throw new InvalidOperationException("V1.3: "+what);}
    internal static void Run()
    {
        V13InputChecks.Run();
        int d=V13DuanyueChecks.Run(b=>new(9231,V13School.Duanyue,modeB:b));
        int h=V13HuifengChecks.Run();
        int m=0;V13MingleiChecks.Run((ok,msg)=>{Check(ok,msg);m++;});
        int r=V13RandengChecks.Run(b=>new(9231,V13School.Randeng,modeB:b));
        GD.Print($"V13 isolated school mechanics: guard {d}, return {h}, wire {m}, fire {r}; ordered aliases tested");
        V13TestSwap.Run();
        V13ProbePressure.Run();
        GD.Print("V13 REPLAY PASS: simulated fixed steps. Not a native FPS or human recognition result.");
    }
}
