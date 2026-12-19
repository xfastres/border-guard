namespace LingguanInk;

public partial class InkActorRenderer
{
    // A null rack is a legacy/lab view and always retains the original held sword.
    public V12SwordRack? V12BladeView { get; set; }
    internal bool V12BladeInHand => V12BladeView==null || V12BladeView.Ready>0;
}
