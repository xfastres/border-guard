using Godot;
using V=Godot.Vector3;

public partial class Game
{
    string GuideLabel()
    {
        Refresh();
        var notice=Text("Notice");
        float width=notice.GetThemeFont("font").GetStringSize(notice.Text,
            fontSize:notice.GetThemeFontSize("font_size")).X;
        Demand(width<=666,"onboarding line wider than its lane");
        return notice.Text;
    }

    void CheckGuideControls()
    {
        const float dt=1/60f;
        string saved=CampaignSnapshot();
        string hello=GuideLabel();
        Demand(hello.Contains("WASD") && hello.Contains("J") && !hello.Contains("Space") &&
            !Ui<Control>("Draft").Visible && !Ui<Control>("Options").Visible,"fresh game needs one non-modal action");

        V start=hero.Position;
        for(int n=0;n<15;n++)Step(dt,V.Back,V.Left,false,false,0);
        Demand(hero.Position.DistanceTo(start)>.65f && !GuideLabel().Contains("WASD") &&
            GuideLabel().Contains("J"),"walk learning must follow feet");
        Step(dt,V.Zero,V.Left,false,false,Cut);
        Demand(!GuideLabel().Contains("J") && sword.Started,"accepted sword input not reflected");

        bool warned=false;
        for(int i=0;i<210 && !warned;i++)
        {
            var foe=Nearest(hero.Position);
            V dir=foe==null?V.Zero:hero.Position.DirectionTo(foe.Position);
            var move=foe==null || foe.Position.DistanceTo(hero.Position)<1.3f?V.Zero:dir;
            Step(dt,move,dir,false,false,0);
            warned=GuideLabel().Contains("Space");
        }
        Demand(warned && foes.Any(f=>f.Wind>0 && !f.Fired && f.Mark.Contains(hero.Position)),
            "missing contextual dodge while red zone is live");
        Step(dt,V.Left,V.Left,false,false,Evade);
        Demand(dashCd>1 && protection==Protection.Dodge && !GuideLabel().Contains("Space"),"first dodge still nagging or blocked");

        CampaignJournal.Write(campaignTestPath!,saved);
        campaignLoaded=false;ResetSword();
        CheckGuideResume();
    }

    void CheckGuideResume()
    {
        string station=Pilgrimage[CampaignBattle-1].Title;
        Demand(Text("Chapter").Text.Contains("续行") && Text("WaveText").Text.Contains(station),"lost last station");
        if(phase==Phase.Draft)
        {
            Demand(Ui<Control>("Draft").Visible && Text("DraftTitle").Text.Contains(station),
                "reopened draft without naming the saved station");
        }
        if(road==Road.Crossing)
            Demand(GuideLabel().Contains("过门"),"resume displaced crossing directions");
    }

    void CheckGuideRift()
    {
        Demand(!GuideLabel().Contains("裂霜"),"guide explained an attack that hasn't started");
        bool sign=false;
        for(int i=0;i<160;i++)
        {
            var f=Nearest(hero.Position);
            var toward=f==null?V.Zero:hero.Position.DirectionTo(f.Position);
            var walk=f==null || f.Position.DistanceTo(hero.Position)<1.65f?V.Zero:toward;
            Step(1/60f,walk,toward,false,false,0);
            if(!GuideLabel().Contains("裂霜"))continue;
            sign=foes.Any(q=>q.Wind>0 && !q.Fired && q.Mark.RiftHalf>0);
            break;
        }
        Demand(sign,"side lesson did not match the first real rift");
        campaignLoaded=false;ResetSword();
        CheckDeparture(2); // restore safe pre-room position for the long route fixture
    }

    void CheckGuideBounty()
    {
        string label=GuideLabel();
        Demand(contractOpen && courier!=null && label.Contains("可选") && label.Contains("灯使") &&
            label.Contains("8"),"missing optional lamp branch");
        ReviewMessage("F2  剑影 关");
        Demand(GuideLabel().Contains("F2"),"setting toast lost to the bounty");
        CheckSecondDodge();
    }

    void CheckSecondDodge()
    {
        const float dt=1/60f;
        // Deliver Space to the real game callback, then consume its queue
        // through battle aim and the normal physical step. No forced ward.
        using var key=new InputEventKey{Keycode=Key.Space,Pressed=true};
        bool verifying=swordVerifying;
        try {swordVerifying=false;_Input(key);}
        finally {swordVerifying=verifying;}
        Demand((queued&Evade)!=0,"second battle ignored Space");
        var input=ReadViewportBattleAim(false,false,false,Vector2.Zero,queued,V.Left);
        queued=0;
        Step(dt,V.Left,input.Aim,input.Held,input.Assist,input.Commands,input.Gesture,input.HeavyGesture);
        Demand(dashCd>1 && protection==Protection.Dodge,"second battle did not accept the dodge");
        bool watched=false;
        for(int i=0;i<280 && !watched;i++)
        {
            var enemy=Nearest(hero.Position);
            V toward=enemy==null?V.Zero:hero.Position.DirectionTo(enemy.Position);
            V move=enemy==null || enemy.Position.DistanceTo(hero.Position)<1.3f?V.Zero:toward;
            Step(dt,move,toward,false,false,0);
            if(!foes.Any(f=>f.Wind>0 && !f.Fired && f.Mark.Contains(hero.Position)))continue;
            Demand(!GuideLabel().Contains("红区将落"),"second battle forgot the completed dodge lesson");
            watched=true;
        }
        Demand(watched,"second dodge test never entered a real danger zone");
        GD.Print("GUIDE DODGE PASS W2 Space accepted; live danger reached without repeating lesson");
        campaignLoaded=false;ResetSword();
        CheckDeparture(1);
    }
}
