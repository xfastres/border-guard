using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // Exercise the same event callbacks and fixed-step dispatch a real client
    // uses. GUI delivery itself is verified separately in a graphical window.
    void CheckBattleInput()
    {
        const float dt=1/60f;
        bool previous=auto;
        auto=false;
        duel=true;
        void Stage()
        {
            ResetSword();
            var f=foes.Single();
            f.Arrival=0;
            f.Delay=f.Stun=100;
            f.Position=V.Left*2.2f;
        }
        void Mouse(MouseButton button,V toward,bool onField,bool down)
        {
            using var e=new InputEventMouseButton
            {
                ButtonIndex=button,Pressed=down,
                Position=camera.UnprojectPosition(hero.Position+toward*3)
            };
            bool saveVerify=swordVerifying,saveTape=swordTape;
            try
            {
                swordVerifying=swordTape=false;
                _Input(e);
                if(onField)_UnhandledInput(e);
            }
            finally {swordVerifying=saveVerify;swordTape=saveTape;}
        }
        void Click(MouseButton which,V toward)
        {
            Mouse(which,toward,true,true);
            Mouse(which,toward,false,false);
        }
        void Tick(V cursor,bool left=false,bool overUi=false,bool key=false)
        {
            var p=ReadBattleAim(key,left,overUi,cursor,queued);
            queued=0;
            Step(dt,V.Zero,p.Aim,p.Held,p.Assist,p.Commands,p.Gesture);
        }

        Stage();
        Demand(!Btn("Act4").GetGlobalRect().Intersects(Btn("Act0").GetGlobalRect()),
            "auto overlaps melee");
        Demand(Text("LifeText").Text.Contains("400 / 400") && Text("Key1").Text.Contains('K'),
            "health or heavy key missing from the fight HUD");
        Mouse(MouseButton.Left,V.Right,false,true); // GUI consumed the press.
        Tick(V.Right,true,true);
        Tick(V.Right,true); // Dragging away from a button cannot start a cut.
        Mouse(MouseButton.Left,V.Zero,false,false);
        Tick(V.Right);
        Demand(!sword.Active,"button press started melee");
        Click(MouseButton.Left,V.Right); // release before the next physics tick
        Tick(V.Left);
        Demand(sword.Started && facing.Dot(V.Right)>.995f,"short click redirected to nearest");
        for(int i=1;i<=36;i++)Tick(V.Left);
        Demand(!sword.Active && foes.Single().Hp==BossHealth,
            "one rapid click chained or damaged the opposite side");

        Stage();
        Click(MouseButton.Right,V.Right);
        Tick(V.Left);
        Demand(sword.Started && sword.Heavy && facing.Dot(V.Right)>.995f,
            "short secondary press lost its aim");
        Stage();
        Tick(V.Right,key:true);
        Demand(sword.Started && facing.Dot(V.Left)>.995f,"J near-target assist lost");

        Stage();
        Click(MouseButton.Left,V.Right);
        Tick(V.Left);
        for(int i=1;i<=34;i++)
        {
            if(i==20)Click(MouseButton.Left,V.Forward);
            if(i==23)Click(MouseButton.Left,V.Back); // One buffered gesture, first wins.
            Tick(V.Left);
        }
        Demand(sword.Started && sword.Rank==2 && facing.Dot(V.Forward)>.995f,
            "buffered stroke changed with cursor motion");

        Stage();
        Mouse(MouseButton.Left,V.Right,true,true);
        Tick(V.Right,true);
        for(int i=1;i<=34;i++)Tick(V.Forward,true);
        Demand(sword.Started && sword.Rank==2 && facing.Dot(V.Forward)>.995f,
            "held field gesture stopped reading fresh aim");
        Mouse(MouseButton.Left,V.Zero,false,false); // Release over GUI
        for(int i=35;i<=75;i++)Tick(V.Right);
        Demand(!sword.Active,"field drag remained held after release over UI");

        Stage();
        Click(MouseButton.Left,V.Right);
        Tick(V.Left);
        for(int i=1;i<=34;i++)
        {
            if(i==20)Click(MouseButton.Left,V.Forward);
            if(i==21){Pause();Pause();}
            Tick(V.Left);
        }
        Demand(!sword.Active,"paused gesture fired on resume");

        Stage();
        auto=true;
        Click(MouseButton.Left,V.Right);
        Tick(V.Left);
        Demand(facing.Dot(V.Right)>.995f,"auto stole explicit mouse aim");
        auto=false;
        Stage();
        queued=Evade;
        Tick(V.Back);
        for(int i=1;i<=11;i++)
        {
            if(i==9)Click(MouseButton.Left,V.Right);
            Tick(V.Left);
        }
        Demand(sword.Started && facing.Dot(V.Right)>.995f,"dash buffer lost mouse aim");
        GD.Print("SWORD input hud=ignored tap=once mouse=direct J=near queue=first hold=live pause=clear dash=direct");
        auto=previous;duel=false;
        ResetSword();
    }
}
