using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // The hand-authored route is the stable geometry of a run. A seed changes
    // the company, stagger and side of an approach, not the combat RNG.
    enum Wing { Pincer, Wall, Hunt, Screen, Crescent, Throne }
    readonly record struct Station(string Title,float X,float Z,string Pack,string Variant,Wing Line,string Hint)
    {
        public V At=>new(X,0,Z);
    }

    // Ordered letters are posts, not spawn times. S=guard W=wolf M=lantern G=general.
    // Each station's first two slots show up first in its physical formation.
    static readonly Station[] Pilgrimage=[
        // Snow pass: draw out a pincer, read one lantern, break a running pack.
        new("雪桥哨", -11.56f, .46f, "WWS", "WSW", Wing.Pincer, "狼扑落空后再回身"),
        new("北烽台", -14.2f, -2.55f, "MSSW", "MSWS", Wing.Screen, "绕开守卫，先近灯使"),
        new("猎雪坡", -9.6f, 2.18f, "WWSW", "WWWS", Wing.Hunt, "错身引开狼群"),
        new("断戟亭", -6.6f, -2.25f, "SSWS", "SSSW", Wing.Wall, "从盾列一头切入"),
        new("松风驿", -2.35f, -2.05f, "SSMWW", "WSMSW", Wing.Crescent, "让灯火落在驿道外"),
        new("砚池", .25f, 2.6f, "SWSW", "SWWS", Wing.Pincer, "退半步拆开两翼"),
        new("青松阶", 4.3f, -2.65f, "MWWSW", "MWWSS", Wing.Screen, "躲过狼扑再追灯使"),
        new("落枫径", 5.45f, 1.5f, "WSWWS", "WSSWW", Wing.Hunt, "横穿追兵后反打"),
        new("拒马营", 9.3f, 2.1f, "SSSWM", "SSWWM", Wing.Wall, "留一次闪避穿阵"),
        new("霜关内门", 12.64f, -.52f, "G", "G", Wing.Throne, "认准扇沿，重斧落地再还手"),

        // Bronze city: reverse at the gate. The first wall is now to the west.
        new("铜雀道", 12.8f, 1.56f, "SWSS", "SWSW", Wing.Wall, "顺西墙截断后排"),
        new("沉钟井", 14.45f, -2.48f, "WSMW", "WMSW", Wing.Crescent, "把落灯引到外侧"),
        new("伏鸦坡", 8.67f, 1.74f, "WWSSW", "WWWSS", Wing.Pincer, "甩开追兵后回斩"),
        new("照壁", 5.15f, -2.55f, "MSSSW", "MSSWS", Wing.Screen, "绕墙迫近灯火"),
        new("铜雀集", .72f, 2.4f, "SSWSWW", "SSWSSW", Wing.Hunt, "压住近身的狼群"),
        new("暮鼓楼", -2.35f, 0f, "WSSM", "WWSM", Wing.Crescent, "北闸断援，南闸多战取赏"),
        new("长明坊", -5.48f, 2.68f, "SSMWSW", "SSMWSS", Wing.Wall, "从侧翼逼开灯使"),
        new("断潮巷", -8.5f, -2.68f, "WSSWW", "WSWWW", Wing.Pincer, "沿南岸甩开包夹"),
        new("噤声殿", -10.4f, 1.31f, "MWWWSS", "MWSSWS", Wing.Screen, "冲过狼群夺灯"),
        new("双阙", -13.05f, 0f, "GS", "GS", Wing.Throne, "回潮退向开闸一岸，踏潮闪可破甲"),

        // Blood hall: chase in deep, then turn out into the grove before the throne.
        new("赤水渡", -13.46f, -1.65f, "WWSWS", "WWSSW", Wing.Hunt, "先追穿过前排的狼"),
        new("炭门", -10.33f, 2.53f, "SSMSS", "SSWSM", Wing.Wall, "绕开长列截断灯火"),
        new("惊弦台", -7.5f, -2.47f, "WSMWSW", "WWMSSS", Wing.Crescent, "保留侧移的余地"),
        new("洗剑池", -4.4f, 1.25f, "SWSWSW", "SWWSSW", Wing.Pincer, "先攻一侧，别留在阵心"),
        new("噬火廊", -1.68f, -2.68f, "MSWSSWW", "MSWSWSW", Wing.Screen, "万剑留给合围的一刻"),
        new("伏骨关", 2.34f, 2.36f, "SSWSS", "SSSWW", Wing.Wall, "从侧后破开守卫"),
        new("刑风台", 5.51f, -1.55f, "WWWSSW", "WSWWWS", Wing.Hunt, "先退再转身出剑"),
        new("血印阶", 7.52f, 2.4f, "SMWWSWS", "SMWSWWS", Wing.Pincer, "绕出夹击再逐个击破"),
        new("残烛院", 10.53f, -2.2f, "MSWWSS", "MWSWWS", Wing.Crescent, "打断合围，追上最后的灯使"),
        new("血狱王座", 13.5f, .66f, "G", "G", Wing.Throne, "看清落点，留闪避接下一招")
    ];

    static readonly string[] CampaignNames=["霜关雪径","铜雀古城","血狱殿"];
    const int ChapterLength=10;
    const float SealedEdge=18.8f;
    static int ChapterOf(int battle)=>(battle-1)/ChapterLength;
    static float MarchSide(int region)=>region==1?-1:1;
    static bool AtThrone(int battle)=>battle%ChapterLength==0;
    static Road EncounterSite(int battle)=>AtThrone(battle)?Road.General:battle==1?Road.Watch:Road.Escort;
    static V ExitStone(int chapter)=>new(17.8f*MarchSide(chapter),0,-.5f);

    // No GetHashCode or shared random draws: checkpoint reload and graphics
    // quality cannot move the guards or reroll their composition.
    static uint MusterKey(int seed,int battle)
    {
        unchecked
        {
            uint x=(uint)seed ^ ((uint)battle*0x9e3779b9u);
            x=(x^(x>>16))*0x7feb352du;
            x=(x^(x>>15))*0x846ca68bu;
            return x^(x>>16);
        }
    }

    static Enemy CompanyKind(char cell)=>cell switch {
        'S'=>Enemy.Soldier, 'M'=>Enemy.Mage, 'W'=>Enemy.Wolf, 'G'=>Enemy.General,
        _=>throw new InvalidOperationException("Unknown campaign post "+cell)
    };

    // Search a short arc for a legal pad instead of clamping several units
    // to the same railing. The caster gets a genuinely different rear line.
    static V[] Muster(Station camp,string pack,uint key,int chapter,V approach,List<Foe>? occupied=null,int entryBattle=0,bool keepSnowDoors=false)
    {
        var pads=new V[pack.Length];
        float side=MarchSide(chapter);
        float mirror=(key&2)==0?1:-1;
        float twist=(((key>>2)&255)/255f-.5f)*.54f;
        for(int i=0;i<pack.Length;i++)
        {
            int wing=i%2==0?1:-1;
            float angle=camp.Line switch {
                Wing.Pincer=>wing*(1.15f+i*.42f),
                Wing.Wall=>wing*(.23f+i*.22f),
                Wing.Hunt=>wing*(.64f+i*.18f)+(i>=3?Mathf.Pi:0),
                Wing.Screen=>wing*(.18f+i*.4f),
                Wing.Crescent=>-1.55f+i*3.7f/(pack.Length-1),
                _=>i==0?.36f:-1.18f
            };
            var kind=CompanyKind(pack[i]);
            if(kind==Enemy.Mage)angle=.11f;
            float radius=OnWing(kind,i)?WingDistance(i):kind switch {
                Enemy.Mage=>7.32f, Enemy.General=>4.28f,
                Enemy.Wolf=>3.94f+.29f*(i%3), _=>3.21f+.31f*(i%3) };
            bool placed=false;
            for(int probe=0;probe<3 && !placed;probe++)
            for(int j=0;j<48;j++)
            {
                // Alternate from the authored line. Move to a second rank only if a
                // previous front or the railing blocked the full preferred arc.
                float a=(angle+twist+(j%2==0?1:-1)*((j+1)/2)*Mathf.Tau/48)*mirror;
                var p=camp.At+new V(side*MathF.Cos(a),0,MathF.Sin(a))*(radius+1.74f*probe);
                if(Math.Abs(p.X)>17.82f || Math.Abs(p.Z)>4.92f || p.DistanceSquaredTo(approach)<2.25f)continue;
                // Both interaction circles must be clear, not only the first
                // one approached. Neither sentry may materialise atop a boot.
                if(entryBattle is 16 or 20 && p.DistanceSquaredTo(CanalDoor(entryBattle,NearestBank(p)))<3.05f*3.05f)
                    continue;
                if(keepSnowDoors && BlocksSnowFork(p))continue;
                bool clear=true;
                for(int k=0;k<i;k++)if(pads[k].DistanceSquaredTo(p)<2.56f){clear=false;break;}
                if(clear && occupied!=null)
                    foreach(var q in occupied)
                        if(q.Position.DistanceSquaredTo(p)<2.56f){clear=false;break;}
                if(!clear)continue;
                pads[i]=p;placed=true;
                break;
            }
            if(!placed)throw new InvalidOperationException($"No clear footing at {camp.Title} #{i}");
        }
        return pads;
    }

    V campaignAnchor,campaignStaging;
    void PostCampaign(int battle,V? stagedAt=null)
    {
        if(foes.Count>0 || sentries.Count>0)throw new InvalidOperationException("Previous company is still present");
        int region=ChapterOf(battle);
        var camp=Pilgrimage[battle-1];
        bool keepSnowDoors=SnowSlice && battle==SnowForkBattle;
        if(keepSnowDoors)camp=camp with {Z=0};
        uint key=MusterKey(CampaignSeed,battle);
        string company=(key&1)==0?camp.Pack:camp.Variant;
        campaignStaging=stagedAt??hero.Position;
        var pads=Muster(camp,company,key,region,campaignStaging,entryBattle:battle,keepSnowDoors:keepSnowDoors);
        CreateCompany(battle,camp,company,pads);
    }

    void CreateCompany(int battle,Station camp,string company,V[] pads)
    {
        campaignAnchor=camp.At;
        int region=ChapterOf(battle);
        for(int i=0;i<company.Length;i++)
        {
            var kind=CompanyKind(company[i]);
            var f=MakeFoe(kind,pads[i],false,EncounterHealth(kind,battle,region,i));
            Arrive(f,EncounterSite(battle),i);
            ArmEncounter(f,battle,region,CampaignSeed);
            sentries.Add(f);
        }
        SortActors();
    }
}
