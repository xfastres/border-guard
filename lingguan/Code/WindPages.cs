using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Native frames are projected for a 14-unit orthographic height, not
    // stretched from the south drawing. Row-major: E, SE, S, SW, W, NW, N, NE.
    const float WindPixel=14f/720f;
    readonly Texture2D[] windPages=new Texture2D[9];
    static readonly Vector2 WindRoot=new(128,160);
    int windPage,windCell,plantFrom,plantBeat;
    bool windRunning;
    static V WindRay(int sector)
    {
        float angle=sector*(MathF.PI/4);
        return new V(MathF.Cos(angle),0,MathF.Sin(angle));
    }
    static int WindDir(V v)=>(int)MathF.Floor(MathF.Atan2(v.Z,v.X)*(4f/MathF.PI)+8.5f)&7;

    void LoadWind()
    {
        ulong begin=Time.GetTicksUsec();
        for(int d=0;d<windPages.Length;d++)
        {
            var page=GD.Load<Texture2D>($"res://art/Wind8/assets/wind{d}.png")
                ?? throw new InvalidOperationException("Missing directional sheet "+d);
            windPages[d]=page;
            int expected=d==8?98:d==2?24:40;
            if(page.GetWidth()!=2048 || page.GetHeight()!=((expected+7)/8)*256 ||
               WindGlyphs.ByPage[d].Length!=expected)
                throw new InvalidOperationException("Wind sheet/sole mismatch "+d);
        }
        if(swordTape || swordVerifying)
            GD.Print($"WIND load_us={Time.GetTicksUsec()-begin} sheets=9 run=192 cut=112+16 land=98");
    }

    void ResetWind()
    {
        windPage=2;windCell=plantBeat=-1;
        plantFrom=0;windRunning=false;
    }

    // Test for a south-facing braking step *before* replacing the running
    // picture. Pick the physical support in the last presented step. Its
    // landing, including the other heel, is hand-keyed all the way to the
    // original boots. Nothing here delays SwordClock, movement or a release.
    void WindAdvance(V request,bool sliding)
    {
        bool prepare=sword.Active && sword.Frame==1 && WindDir(facing)==2;
        if(sliding || (sword.Active && !prepare) || (!prepare && request!=V.Zero))
        {
            plantBeat=-1;
            return;
        }
        if(plantBeat>=0)
        {
            if(++plantBeat>=6)plantBeat=-1;
            return;
        }
        if(windRunning && windPage==2 && windCell is >=0 and <24)
        {
            plantFrom=windCell;
            plantBeat=0;
        }
    }

    bool WindPose(int pose)
    {
        int page,cell;
        windRunning=false;
        bool sliding=dash>.0001f;
        bool striding=lastDrive>.045f && stepAxis.LengthSquared()>.01f;
        bool lockStroke=sword.Active && (pose<13 || !striding);
        bool recovering=pose>1 && !striding && !sliding;
        if(plantBeat>=0 && !sliding && knee<=.001f && pose==1)
        {
            page=8;
            cell=plantBeat<4?plantFrom*4+plantBeat:96+plantBeat-4;
        }
        else if(sliding)
        {
            page=WindDir(dashDir);
            cell=travel%StrideLength<StrideLength*.5f?10:22;
        }
        else if(lockStroke || recovering || knee>.001f)
        {
            page=WindDir(knee>.001f?look:facing);
            cell=23+pose;
        }
        else if(striding)
        {
            // Phase is a function of actual ground covered, including slow
            // starts and short steps. Being pushed or hitting a wall cannot
            // advance it. A direction change never flips the weapon hand.
            page=WindDir(stepAxis);
            cell=(int)MathF.Floor(travel*24/StrideLength+.5f)%24;
            windRunning=true;
        }
        else
        {
            // The last drawing is a quiet guard. The first is now a
            // separate planted preload, so J reads on the very first tick.
            // South continues to display the untouched 512 px original.
            page=WindDir(look);cell=39;
        }

        windPage=page;windCell=cell;
        if(page==2 && cell>=24)
        {
            windCell=-1;
            return false; // South uses the unmodified delivered artwork.
        }
        var glyph=WindGlyphs.ByPage[page][cell];
        var atlas=windPages[page];
        var tile=new Rect2((cell%8)*256,(cell/8)*256,256,256);
        body.FlipH=false;
        body.Texture=atlas;
        body.RegionEnabled=true;
        body.RegionRect=tile;
        body.Offset=new Vector2(0,32);
        body.PixelSize=WindPixel;
        float pain=Mathf.SmoothStep(.006f,.173f,bruise);
        float dip=.125f*evadeLoad+.049f*pain+.29f*knee;
        // The hips, lean and loaded knee belong to the painting itself. Only
        // interrupts have a small weight response around the floor anchor.
        body.Scale=new V(1+.14f*dip,1-dip,1);
        body.Rotation=camera.Rotation+new V(0,0,-.082f*hitSide*pain-.104f*knee);
        body.Position=V.Zero;
        body.Transparency=.18f*knee;
        body.Modulate=invulnerable>0 && protection!=Protection.Wound
            ?new Color(.87f,1.025f,1.035f):Colors.White;
        var region=new Vector4(tile.Position.X/atlas.GetWidth(),tile.Position.Y/atlas.GetHeight(),
            256f/atlas.GetWidth(),256f/atlas.GetHeight());
        ((Footing)hero).WindStep(region,WindRoot+glyph.SoleR,WindRoot+glyph.SoleL,glyph.Air,
            simple?0:Mathf.SmoothStep(.121f,.197f,bruise),hitSide);
        return true;
    }

    V EdgePoint(Vector2 projection)=>body.ToGlobal(new V(projection.X,-projection.Y,0)*WindPixel);

    (V tail,V bow,V tip) WindEdge()
    {
        // Only the outer blade leaves a glint. Follow the two actual hand and
        // tip samples, not an oversized arc detached from the sprite.
        var older=WindGlyphs.ByPage[windPage][windCell-1];
        var now=WindGlyphs.ByPage[windPage][windCell];
        var u=older.Tip-older.Grip;
        var v=now.Tip-now.Grip;
        var tangent=(u.Normalized()+v.Normalized()).Normalized();
        var mid=older.Grip.Lerp(now.Grip,.56f)+tangent*(.48f*(u.Length()+v.Length()));
        if(tangent.LengthSquared()<.1f)mid=older.Tip.Lerp(now.Tip,.5f);
        return (EdgePoint(older.Tip),EdgePoint(mid),EdgePoint(now.Tip));
    }
}
