using System;
using System.Threading.Tasks;
using Godot;

namespace LingguanInk;

public partial class InkGame
{
    // Actual root window, fresh synthetic archive. This is called only by the opt-in
    // integration probe; it must not rely on mouse history or install a focus owner.
    private async Task V12CheckStarterKeyboard(string directory)
    {
        var previous=_v12Store;
        try
        {
            _v12Store=new V12MetaStore(directory);
            V12EnterHome();
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            string? Focus()=>GetViewport().GuiGetFocusOwner()?.Name.ToString();
            Need(_v12Select && Focus()=="ReturnStarter","opening the starter menu does not give the keyboard a starting choice");
            V12PushKey(Key.Tab);
            await V12NextProcessFrame();
            Need(Focus()=="ThunderStarter","Tab cannot browse the next starter");
            void Edge(Key k,bool down,bool shift=false)
            {
                using var e=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=down,ShiftPressed=shift};
                GetViewport().PushInput(e,true);
            }
            async Task Navigate(string expected,bool backward=false)
            {
                Edge(Key.Tab,true,backward);Edge(Key.Tab,false,backward);
                await V12NextProcessFrame();
                Need(Focus()==expected,$"starter focus expected {expected}, found {Focus()??"none"}");
            }
            await Navigate("ReturnStarter",true);
            foreach(string name in new[]{"ThunderStarter","LanternStarter","BackToCourtyard","ReturnStarter"})
                await Navigate(name);
            await Navigate("BackToCourtyard",true);
            await Navigate("LanternStarter",true);
            Edge(Key.Enter,true);
            await Navigate("BackToCourtyard");
            Edge(Key.Enter,false);
            await V12NextProcessFrame();
            Need(_v12Select && _v12Store.Active==null,"changing focus before Enter release selected a starter or closed the menu");
            V12PushKey(Key.Escape);
            Need(_v12Home.Active && !_v12Select && _v12Store.Active==null,
                "canceling starter navigation entered combat or created a ticket");
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            Need(Focus()=="ReturnStarter","reopening starter navigation left focus behind");
            V12PushKey(Key.Tab);
            await V12NextProcessFrame();
            Need(Focus()=="ThunderStarter","reopening lost next-starter navigation");
            V12PushKey(Key.Enter);
            V12PushKey(Key.Enter);
            await V12NextProcessFrame();
            Need(_v12 is { Practice:false,Starter:SwordSchool.Thunder } && !_v12Select &&
                 _v12Store.Active is {Wave:0} && Sim.V12Swords.LastActionId==0,
                 "Enter did not start the focused school, or a second Enter spent an action");
            GD.Print("V12 STARTER KEYBOARD PASS | focus starts at ReturnEdge; locked Volt skipped both ways; changed focus cancels Enter; Esc discards; retry Enter does not fire");
        }
        finally
        {
            _v12Store=previous;
            V12EnterHome();
        }
    }
}
