// Original score for the Snow Gate. No recordings or generator dependencies.
// Each take is printed to PCM only at scene load. The four articulations vary
// pressure, grain, delivery and relative layer timing, not just playback rate.
internal static class NightTimbre
{
    public enum Voice { Air, Cloth, Crowd, Bone, Plate, Jade, Storm, Ember, Link, Crown, Breach, Last, Flight }
    public const int Takes=4;
    public const int Rate=24000;
    public static byte[] Print(Voice voice,int stroke,int variant)
    {
        bool wind=voice==Voice.Air, weight=stroke>=4;
        int ms=voice switch
        {
            Voice.Air=>weight?204:stroke==3?101:137,
            Voice.Flight=>301,Voice.Crown=>558,Voice.Last=>490,
            Voice.Jade or Voice.Ember or Voice.Link=>303,
            Voice.Storm or Voice.Breach=>243,
            _=>weight?282:stroke==3?123:171
        };
        int count=Rate*ms/1000;
        var take=new float[count];
        uint seed=unchecked((uint)(0xb3ce1a95+137*(int)voice+383*variant+8353*stroke));
        float turn=variant switch {0=>.953f,1=>1.032f,2=>.991f,_=>1.064f};
        float lag=.0012f+variant*.00133f;
        float push=stroke switch {1=>1,2=>1.15f,3=>1.25f,4=>.91f,_=>.82f};
        float low=0,mid=0,top=0,bass=0,energy=0,peak=0;
        static float Env(float t,float fall,float rise=1060)=>
            t<=0?0:(1-MathF.Exp(-t*rise))*MathF.Exp(-t*fall);
        static float S(float t,float freq,float drift=0)=>
            MathF.Sin(MathF.Tau*t*(freq+t*drift*.5f));
        for(int j=0;j<count;j++)
        {
            float t=(float)j/Rate;
            seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
            float n=(seed>>8)*(1f/8388608)-1;
            bass+=.019f*(n-bass);
            low+=.071f*turn*(n-low);
            mid+=.278f*(n-mid);
            top+=.592f*turn*(n-top);
            float breath=low-bass, crack=top-mid, grain=mid-low;
            float x=t-lag, y=t-.021f-lag, z=t-.054f-lag*2;
            float a=t*turn;
            float v;
            if(wind)
            {
                // A cutting gust, no impact transient. Reach the brightest
                // point just *before* the frame of contact. K has two folds.
                float b=a*push;
                float sweep=Math.Clamp(1-MathF.Abs(b-.031f)*21,0,1);
                float tail=b-.061f-lag;
                v=(1.8f*breath*Env(b,22,89)+grain*Env(x*push,36,148))
                    +(.7f*crack+.17f*(n-top))*sweep*Env(b,19,52)
                    +.092f*S(b,stroke==2?360:633,stroke==2?2821:-2096)*Env(b,33,119)
                    +(stroke==5?(grain+.7f*breath)*Env(tail,38,148):0);
            }
            else if(voice<=Voice.Plate)
            {
                // Cloth opens in one soft tear. A shell splits in two dry
                // fractures; armour is dull laminated wood, not a ringing bell.
                float b=t*turn*push;
                float cut=(.62f*crack+grain)*Env(b,87,1810)
                    +.97f*grain*Env(x,52,930);
                float cushion=(1.56f*low+.52f*mid)*Env(b,30,356)
                    +.33f*S(b,146,-406)*Env(x,43,720);
                float material=voice switch
                {
                    Voice.Cloth=>.93f*breath*Env(y,30,181)+.37f*grain*Env(x,38),
                    Voice.Crowd=>1.20f*low*Env(y,23,286)+.64f*grain*Env(y,51)
                        +.61f*mid*Env(z,59),
                    Voice.Bone=>.79f*(crack+mid)*Env(x-.005f,131,1730)
                        +.97f*grain*Env(y,91)+.42f*S(a,714)*Env(y,72),
                    _=>1.07f*mid*Env(x,101)+.76f*low*Env(y,37)
                        +.39f*S(a,317)*Env(x,53)+.22f*S(a,582)*Env(y,56)
                };
                // Fourth stroke stamps down; K drags through on its heel.
                float heel=weight?2.24f*breath*Env(y,18,190)
                    +.77f*grain*Env(z,23,102)
                    +(stroke==5?1.12f*low*Env(t-.093f-lag,24,166):0):0;
                v=cut+cushion+material+heel;
            }
            else v=voice switch
            {
                // Jade answers in reverse, lightning breaks sideways, a
                // lantern breathes up. Keep the schools identifiable by rhythm.
                Voice.Jade=>.88f*grain*Env(x,68)+.51f*S(a,758,-457)*Env(t,24,468)
                    +.42f*S(a,1137,-803)*Env(z,20,186)+.71f*breath*Env(z,22,73),
                Voice.Storm=>1.45f*crack*Env(t,117,2205)+1.38f*grain*Env(y,91)
                    +1.04f*mid*Env(z,61)+2.24f*low*Env(x,17,143),
                Voice.Ember=>1.70f*low*Env(x,16,23)+.81f*grain*Env(y,23,53)
                    +.31f*S(a,174,718)*Env(x,14,36)
                    +.23f*S(a,310,538)*Env(z,19,79),
                Voice.Link=>1.05f*grain*Env(t,90)+.37f*S(a,676)*Env(x,30,477)
                    +.31f*S(a,1014)*Env(y,22,348)+.18f*S(a,1352)*Env(z,19,233),
                Voice.Crown=>2.05f*breath*Env(x,13,78)+.74f*grain*Env(t,38,171)
                    +.38f*S(a,190,68)*Env(y,9,79)+.30f*S(a,285,101)*Env(z,8,41)
                    +.51f*mid*Env(t-.13f-lag,19,66),
                Voice.Breach=>1.31f*grain*Env(x,70)+1.22f*crack*Env(y,92)
                    +2.51f*low*Env(z,25,127)+.31f*S(a,244)*Env(y,31),
                Voice.Last=>2.72f*breath*Env(t,9,82)+.46f*grain*Env(t,30)
                    +.81f*low*Env(z,16,76)+.22f*S(a,112,-23)*Env(z,9,57),
                Voice.Flight=>1.88f*breath*Env(x,16,109)+1.09f*grain*Env(y,38,239)
                    +.94f*grain*Env(z-.023f,33,196)+.78f*mid*Env(z-.059f,39,222)
                    +.18f*S(a,824,-1881)*Env(y,22,130),
                _=>throw new ArgumentOutOfRangeException(nameof(voice))
            };
            float edge=Math.Min(1,(count-j-1)/224f);
            v*=edge*edge;
            take[j]=v;
            energy+=v*v;
            peak=Math.Max(peak,MathF.Abs(v));
        }
        float rms=wind?(weight?.038f:.027f):voice>=Voice.Jade?.037f:weight?.069f:.046f;
        float gain=Math.Min((wind?.19f:voice>=Voice.Jade?.22f:.34f)/peak,rms/MathF.Sqrt(energy/count));
        var bytes=new byte[count*2];
        for(int i=0;i<count;i++)
        {
            int sample=(int)MathF.Round(take[i]*gain*32767);
            bytes[2*i]=unchecked((byte)sample);
            bytes[2*i+1]=unchecked((byte)(sample>>8));
        }
        return bytes;
    }
}
