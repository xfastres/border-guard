using System;
using Godot;

namespace LingguanInk;

// One support, one earned response per actual tide. Never fires an attack, changes a
// damage multiplier, consumes combat RNG, or installs a card. No new disk state: the
// only playable save points are outside combat; entering a new tide renews its charge.
internal sealed class V12MetaSupportPulse
{
    internal const float PullSpeed=180f,SteerIntent=12f,DistantContact=140f,DistantHeal=4f;
    private int lastPaidTide;
    public static string Description(SwordSchool school)=>school switch {
        SwordSchool.ReturnEdge=>"过两潮后，每潮一次：回剑拉近一名未起招的小妖。",
        SwordSchool.Thunder=>"过两潮后，每潮一次：改向命中补至多 12 剑势。",
        SwordSchool.Lantern=>"过两潮后，每潮一次：受伤时发剑命中远敌，回至多 4 气血。",
        _=>"此辅剑没有已知偏好。"
    };

    // Called only after the blade geometry reduced this enemy's HP. Run.Paid is not
    // called by burns, chained explosions, contacts with zero damage, or a missed sword.
    internal bool TryApply(SwordSchool? support,int completed,int tide,ActionSlot slot,
        HeroState hero,EnemyState enemy,Vector2 contact)
    {
        if(support is null || completed<2 || tide<=completed || tide<=lastPaidTide ||
            tide>CombatSimulation.V12TideWaves || hero.Hp<=0 || !contact.IsFinite())return false;
        switch(support)
        {
            case SwordSchool.ReturnEdge when slot==ActionSlot.Heavy && !enemy.Dead && enemy.Hp>0 &&
                enemy.Kind is EnemyKind.Wisp or EnemyKind.Charger && enemy.TelegraphTimer<=0 && enemy.ChargeTimer<=0:
                var toward=hero.Pos-enemy.Pos;
                if(toward.LengthSquared()<36 || !toward.IsFinite())return false;
                enemy.KnockbackVel+=toward.Normalized()*PullSpeed;
                break;
            case SwordSchool.Thunder when slot==ActionSlot.Flying && hero.Intent<hero.MaxIntent:
                hero.Intent=Math.Min(hero.MaxIntent,hero.Intent+SteerIntent);
                break;
            case SwordSchool.Lantern when slot==ActionSlot.Light && hero.Hp<hero.MaxHp &&
                hero.Pos.DistanceSquaredTo(contact)>=DistantContact*DistantContact:
                hero.Hp=Math.Min(hero.MaxHp,hero.Hp+DistantHeal);
                break;
            default:return false;
        }
        lastPaidTide=tide;
        return true;
    }
}

public sealed partial class CombatSimulation
{
    internal void V12SupportCue(SwordSchool school,Vector2 contact)
    {
        var (text,sound)=school switch {
            SwordSchool.ReturnEdge=>("辅剑·引回","slash_edge"),
            SwordSchool.Thunder=>("辅剑·聚势","thunder"),
            SwordSchool.Lantern=>("辅剑·回春","chime"),
            _=>("","")
        };
        if(text.Length==0)return;
        AddCallout((school==SwordSchool.ReturnEdge?contact:World.Hero.Pos)+Vector2.Up*32,
            text,SwordManual.SchoolCore(school),.85f);
        World.EmitAudio(sound);
    }
}
