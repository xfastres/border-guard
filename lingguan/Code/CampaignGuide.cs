using Godot;
using V=Godot.Vector3;

public partial class Game
{
    float walkedOpening;
    bool cutOpening,dodgedOpening;
    int riftHintUntil;
    int resumedBattle;
    Road resumedStage;
    bool ResumingRoad=>resumedBattle==CampaignBattle && resumedStage==road && roadAge<156;

    void ClearGuide()
    {
        walkedOpening=0;
        cutOpening=dodgedOpening=false;
        riftHintUntil=resumedBattle=0;
        learnedSchool=false;receiptBattle=0;receiptEnd=0;receipt="";
    }

    // Accepted actions, not key presses. Forced recoil is never credited
    // as walking, and a dodge still cooling down does not clear its lesson.
    void LearnOpening(V stride,bool swung,bool dodged)
    {
        if(phase!=Phase.Battle)return;
        dodgedOpening|=dodged;
        if(road!=Road.Watch)return;
        if(walkedOpening<.65f)walkedOpening+=stride.Length();
        cutOpening|=swung;
    }

    bool ThreatAtFeet()=>foes.Any(f=>f.Wind>0 && !f.Fired && f.Mark.Contains(hero.Position));

    string OpeningDanger()
    {
        if(CampaignBattle==3)
        {
            if(riftHintUntil==0 && foes.Any(f=>f.Wind>0 && !f.Fired && f.Mark.RiftHalf>0))
                riftHintUntil=roadAge+105;
            if(roadAge<riftHintUntil)return "裂霜亮起时，向侧面走或 Space 闪避";
        }
        if(CampaignBattle<=2 && !dodgedOpening && ThreatAtFeet())
            return dashCd<=0?"红区将落    ·    Space 向侧面闪避":"红区将落    ·    走出红区";
        return "";
    }

    string OpeningAction()
    {
        if(CampaignBattle!=1)return "";
        if(walkedOpening<.65f)return cutOpening?"WASD 移动，拉开距离":"WASD 移动    ·    左键 / J 连斩";
        if(!cutOpening)return "按住左键或 J 接连斩";
        return "";
    }
}
