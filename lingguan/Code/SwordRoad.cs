using Godot;
using V = Godot.Vector3;

public partial class Game
{
    // This is an inherited Main scene, not a benchmark-only player. The old
    // tower scene and its --verify launcher retain their original entry.
    readonly Texture2D[] swordFrames = new Texture2D[16];
    bool standCase, walkCase, motionTape;
    bool swordTape, swordVerifying, simple, figures=true, duel;
    int clockTick, nextEnemy, noticeTicks;
    string noticeLine="";
    float roundPause;
    V cameraFocus;
    static readonly Vector2 CourtHalf=new(20f,5.75f);
    V Limits(V p)=>FrostRoad
        ?new V(CourtX(p.X),0,Math.Clamp(p.Z,-CourtHalf.Y,CourtHalf.Y))
        :new V(Math.Clamp(p.X,-15.5f,15.5f),0,Math.Clamp(p.Z,-9f,9f));
    static readonly V Eye=new(0,15.893056f,8.450488f);
    void ReadySword()
    {
        PlayerHealth=400; BossHealth=880;
        var args=OS.GetCmdlineUserArgs();
        swordTape=args.Contains("--sword-tape") || FrostRoad && args.Contains("--road-tape");
        swordVerifying=args.Contains("--sword-verify") || FrostRoad && args.Contains("--road-check");
        ConfigureCampaign(args);
        roadSkip=args.Contains("--road-skip");defeatTape=args.Contains("--road-defeat");
        roadCounter=args.Contains("--road-counter");
        roadTurns=FrostRoad && swordTape && args.Contains("--road-turns");
        roadTaps=roadTurns && args.Contains("--road-taps");
        bankTake=FrostRoad && swordTape && roadSkip && args.Contains("--road-bank");
        bankAdvance=bankTake && args.Contains("--road-advance");
        roadWarden=FrostRoad && swordTape && args.Contains("--road-warden");
        roadGait=FrostRoad && swordTape && args.Contains("--road-gait");
        roadPursuit=FrostRoad && swordTape && args.Contains("--road-pursuit");
        motionTape=args.Contains("--sword-motion");
        if(swordTape || swordVerifying)
            GD.Print(FrostRoad?"LOOM AF31-warden Skeleton2D / 62deg / C#":"SWORD SOURCE regression 16 drawings 62deg C#");
        standCase=args.Contains("--sword-stand");
        walkCase=args.Contains("--sword-walk");
        crossing=args.Contains("--sword-cross");
        fullDepth=args.Contains("--sword-full-depth");
        duel=standCase || walkCase || crossing || args.Contains("--sword-duel");
        if(swordTape || swordVerifying)GD.Print($"INK relief={!fullDepth} crossing={crossing}");
        simple=args.Contains("--low-fx");
        figures=!args.Contains("--no-numbers");
        if(!FrostRoad)for(int i=0;i<swordFrames.Length;i++)
            swordFrames[i]=GD.Load<Texture2D>($"res://art/Sword16/assets/frame{i+1:00}.png")
                ?? throw new Exception("Missing sword animation frame "+(i+1));
        if(FrostRoad){HoundReady();LoadGuard();OpenRetinue();}
        camera.RotationDegrees=new(-62,0,0);
        foreach(var item in GetNode("Pass").GetChildren())
            if(item is Node3D layer && layer!=camera)layer.Hide();
        seal.Hide(); GetNode<Node3D>("Sockets").Hide();
        // Auto used to occupy the first two logical columns of normal attack.
        // Keep the same three-pixel gutter as the other fight buttons.
        Btn("Act4").OffsetRight=94;
        var floor=new ShaderMaterial {Shader=GD.Load<Shader>("res://art/Sword16/Slate.gdshader")};
        var paving=GD.Load<Texture2D>("res://art/flagstone.png");
        var pine=GD.Load<Texture2D>("res://art/pine.png");
        // CompressedTexture2D.HasAlpha() can report false with a headless
        // rendering driver even when all decoded alpha samples are intact.
        if(paving==null || pine==null || pine.GetWidth()!=496 || pine.GetHeight()!=482)
            throw new InvalidOperationException("Court texture missing; check export filters");
        int treatment=args.Contains("--sword-plain")?0:1;
        floor.SetShaderParameter("flagstone",paving);
        floor.SetShaderParameter("pine",pine);
        floor.SetShaderParameter("treatment",treatment);
        if(swordTape || swordVerifying)
            GD.Print($"COURT floor={treatment} paving={paving.GetSize()} pine={pine.GetSize()}");
        AddChild(new MeshInstance3D {Mesh=new PlaneMesh {Size=new Vector2(160,94),Material=floor}});
        var foot=(Footing)hero;
        foot.UseSword();
        if(FrostRoad){OpenLoom();OpenJade();OpenRain();InstallPortrait();InstallTrade();DressRoad(floor);BeginLoomMeasure(args);}else SetDressing();
        PrepareScore();
        if(!swordTape && !swordVerifying)LoadProfile();
        ResetSword();
    }
    void ResetSword()
    {
        wakeOnRestart=FrostRoad && phase==Phase.End && !won;
        gaitRouteIndex=0;
        lastHeroGait=V.Zero;
        ClearField();arts.Clear();
        ClearScore();
        rng=new Random(6121);
        kills=wave=clockTick=noticeTicks=nextEnemy=0;
        elapsed=roundPause=0;
        hp=PlayerHealth;gate=GateHealth;
        paused=won=false;phase=Phase.Battle;
        hero.Position=FrostRoad?Outpost:V.Zero;
        cameraFocus=RoadView(hero.Position);camera.Position=cameraFocus+Eye;
        ResetMotion();
        if(FrostRoad)StartRoad();else StartPack(duel?1:0);
        ReviewUI();
        if(!swordVerifying && !CampaignActive)ReviewMessage("WASD    /    J 连斩    K 重击    Space 闪避    E 万剑",215);
    }

    void StartPack(int group)
    {
        wave=group;
        if(group==0)
        {
            Spawn(Enemy.Soldier);
            Spawn(Enemy.Wolf);
            Spawn(Enemy.Soldier);
            Spawn(Enemy.Mage);
            Spawn(Enemy.Wolf);
        }
        else Spawn(Enemy.General);
    }
    void ClearRound(float dt)
    {
        if(FrostRoad){RoadClear(dt);return;}
        if(hp<=0 || foes.Count==0 && wave==1 && roundPause<=0)
        {
            won=hp>0;phase=Phase.End;
            RestAfterFight();
            ReviewUI();
            return;
        }
        if(foes.Count>0) return;
        if(roundPause<=0)roundPause=.55f;
        roundPause-=dt;
        if(roundPause<=0)StartPack(1);
    }
    void ReviewInput(float dt)
    {
        if(campaignCheck && SnowSlice && OS.GetCmdlineUserArgs().Contains("--snow-combat-check"))
        {
            CheckSnowCombat();return;
        }
        if(campaignCheck){CheckCampaign();return;}
        if(swordVerifying){if(FrostRoad)CheckFrostRoad();else CheckSword();return;}
        if(paused)return;
        if(FrostRoad){RefreshScoreRoom();TickJade(dt);}
        StepFX(dt);
        if(campaignTape){FilmCampaign(dt);return;}
        if(FrostRoad && swordTape){FilmFrost(dt);return;}
        if(phase!=Phase.Battle)
        {
            if(phase==Phase.End)AdvanceAftermath(dt);
            if(swordTape){if(++clockTick>=906)GetTree().Quit();}
            return;
        }
        V move=WalkAxis();
        V aim=V.Back;
        bool held,assist=auto;
        V? gesture=null,heavyGesture=null;
        int requested=queued;
        queued=0;
        if(swordTape)
        {
            ReadTape(out move,out aim,out held,out requested);
        }
        else
        {
            var viewport=GetViewport();
            var p=ReadViewportBattleAim(Input.IsKeyPressed(Key.J),Input.IsMouseButtonPressed(MouseButton.Left),
                viewport.GuiGetHoveredControl() is BaseButton,viewport.GetMousePosition(),requested,FrostRoad?move:V.Zero);
            aim=p.Aim;held=p.Held;assist=p.Assist;requested=p.Commands;gesture=p.Gesture;heavyGesture=p.HeavyGesture;
        }
        Step(dt,move,aim,held,assist,requested,gesture,heavyGesture);
        Refresh();
        if(swordTape)
        {
            TraceDepth();
            if(motionTape && (clockTick%6==0 || sword.Contact))
                GD.Print($"LOCO t={clockTick} point={hero.Position} facing={look} input={move} intent={requested} held={held} pace={travel:F4} brake={brake:F3} dash={dash:F3} hurt={bruise:F3} art={sword.Frame}");
            if(sword.Contact||clockTick%60==0)
                GD.Print($"TAPE {clockTick} hp={hp} room={wave} foes={foes.Count} frame={sword.Frame} rank={sword.Rank} contact={sword.Contact} fx={!simple} numbers={figures}");
            if(++clockTick>=906)GetTree().Quit();
        }
    }

    // A 900-tick scripted client: only supplies direction/aim/commands. No
    // spawning, damage, collision override, camera change or hand-picked timescale.
    void ReadTape(out V move,out V aim,out bool held,out int commands)
    {
        if(crossing){CrossingTape(out move,out aim,out held,out commands);return;}
        var f=Nearest(hero.Position);
        move=V.Zero;aim=f==null?V.Back:hero.Position.DirectionTo(f.Position);held=false;commands=0;
        if(standCase || walkCase)
        {
            // Both routes start with zero input. The only difference is walking
            // during the first locked disc; no guard, relocation or HP edit.
            if(walkCase && f is {Boss:true,Pattern:2,Wind:>0})move=V.Left;
            return;
        }
        if(motionTape && clockTick<470)
        {
            // One continuous recording: launch, two turns, a stop, then an
            // identical aim helper for the three taps and the held cycle.
            if(clockTick<100)
            {
                move=clockTick switch {
                    <24=>V.Right, <47=>V.Forward, <65=>V.Zero,
                    <84=>V.Left, <94=>V.Back, _=>V.Zero };
                if(move!=V.Zero)aim=move;
                return;
            }
            if(f!=null && hero.Position.DistanceTo(f.Position)>1.48f)move=aim;
            if(clockTick is 100 or 120 or 156)commands=Cut;
            if(clockTick>=248 && clockTick<354)held=true;
            if(clockTick==396)commands=Crush;
            if(clockTick==432){commands=Evade;move=V.Right;}
            if(clockTick==455)commands=Skill;
            return;
        }
        if(!duel && clockTick<50)
        {
            move=clockTick<20?V.Right:clockTick<37?V.Back:V.Zero;
            return;
        }
        if(f==null)return;
        float d=f.Position.DistanceTo(hero.Position);
        if(d>1.45f)move=aim;
        held=d<2.9f;
        if(!f.Boss && clockTick>215 && foes.Count>1 && skillCd<=0)commands|=Skill;
        // Intentionally take the first boss hit. Dodge the second / later ones
        // only if inside the actual locked area. Never pre-evade all damage.
        if(f.Boss && f.Pattern>0 && f.Wind is >0 and <.079f &&
            f.Mark.Contains(hero.Position) && dashCd<=0)
        {
            commands|=Evade;
            move=aim;
        }
    }

    void Glide(float dt)
    {
        var off=hero.Position-cameraFocus;
        off.X-=Math.Clamp(off.X,-1.42f,1.42f);
        off.Z-=Math.Clamp(off.Z,-.88f,.88f);
        cameraFocus=RoadView(cameraFocus+off*(1-MathF.Exp(-7.25f*dt)));
        camera.Position=cameraFocus+Eye;
    }

    void ReviewMessage(string message,int ticks=76)
    {
        noticeTicks=ticks;
        noticeLine=message;
        Text("Notice").Text=message;
    }
    void ReviewUI()
    {
        SyncScore();
        Ui<Control>("Options").Visible=paused;
        Ui<Control>("Draft").Visible=false;
        Ui<Control>("Build").Visible=false;Ui<Control>("Right").Visible=false;
        Ui<Control>("Fight").Visible=!paused && phase==Phase.Battle;
        Ui<Control>("Gate").Visible=false;
        Text("Money").Text="";
        hud.GetNode<Control>("Screen/Wealth/Cash").Hide();
        if(paused)DisplayText(DisplayServer.WindowGetMode());
        Btn("Sound").Text=muted?"声音    关":"声音    开";
        Text("OptionsSub").Text="F2 剑影    F3 数字    B 鬼将    R 重开    F11 全屏";
        Text("Chapter").Text="霜关残照";
        Text("Key0").Text="左键 / J";
        if(!FrostRoad && Ui<TextureRect>("Portrait").Texture is AtlasTexture face)
        {
            face.Atlas=swordFrames[0];face.Region=new Rect2(169,77,161,161);
            if(Ui<TextureRect>("Portrait").Material is ShaderMaterial material)
            {
                material.SetShaderParameter("origin",face.Region.Position/512f);
                material.SetShaderParameter("extent",face.Region.Size/512f);
            }
        }
        if(FrostRoad)FrostPanel();
        else if(phase==Phase.End)
        {
            Text("Chapter").Text=won?"鬼将已破":"剑修力竭";
            ReviewMessage("Enter   重新开战    /    B   鬼将    /    Esc   设置",int.MaxValue);
        }
        Refresh();
    }
    void ReviewReadout()
    {
        Text("GateText").Text=$"击破   {kills}";
        if(FrostRoad){FrostReadout();return;}
        Text("WaveText").Text=phase==Phase.End?$"斩妖   {kills}":wave==0?$"暮鼓初鸣   ·   余敌  {foes.Count}":"血狱鬼将";
        Text("Buffs").Text=invulnerable>0 && protection!=Protection.Wound
            ?(protection==Protection.Dodge?"◇  闪避":"◇  万剑"):"";
        if(noticeTicks<=0)Text("Notice").Text="";
    }
}
