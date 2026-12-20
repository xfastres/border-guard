using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk;

// Opt-in scene: no store, V12Run, reward/achievement service, or save IO.
public partial class V13Playtest : Node2D
{
    private readonly V13Inputs _input=new();
    private readonly List<V13InputCommand> _commands=new(16);
    private readonly V13School[] _anonymous=new V13School[4];
    private V13Arena _arena=null!;
    private V13Swap? _swap;
    private Camera2D _camera=null!;
    private InkGroundRenderer _ground=null!;
    private InkActorRenderer _actors=null!;
    private InkVfxRenderer _effects=null!;
    private InkDangerLayer _danger=null!;
    private InkAudio? _audio;
    private V13PlaytestLayer _marks=null!;
    private ColorRect _monoScreen=null!;
    private CanvasLayer _hud=null!;
    private PanelContainer _panel=null!;
    private Label _headline=null!,_status=null!,_keys=null!,_notice=null!,_reportHeader=null!;
    private readonly Button[] _schoolButtons=new Button[4];
    private HBoxContainer _schools=null!,_tools=null!;
    private VBoxContainer _rewards=null!;
    private VBoxContainer _layout=null!;
    private static readonly V13School[] Standard=[V13School.Duanyue,V13School.Huifeng,V13School.Minglei,V13School.Randeng];
    private static readonly string[] Title=["断岳","回锋","鸣雷","燃灯"];
    private static readonly string[,] Names={
        {"蓄势重斩","架剑弹反","穿敌斩痕","震岳突进","一剑开天"},
        {"方向剑流","提前收束","剑龙尾迹","万剑扇扫","万剑归宗"},
        {"中距插桩","爆网雷殛","落雷留桩","三角雷阵","天劫共鸣"},
        {"泼油点火","吞焰续命","踏焰火痕","提灯聚怪","万灯长明"}
    };
    private bool _paused,_unfocused,_manualAim,_anonymousMode,_answers,_basic=true,_mature,_low,_perf,_finished;
    private bool _rewardOpen,_dMode;
    private string _noticeText="";
    private int _noticeUntil,_index,_seed=97;
    private readonly double[] _frameMs=new double[600];
    private int _frames;
    private const int Limit=90*60;

    public override void _Ready()
    {
        _camera=new Camera2D{Name="ArenaCamera"};AddChild(_camera);
        _ground=new InkGroundRenderer{ZIndex=-10};AddChild(_ground);
        _marks=new V13PlaytestLayer{ZIndex=-2};AddChild(_marks);
        _actors=new InkActorRenderer();AddChild(_actors);
        _effects=new InkVfxRenderer{ZIndex=10};AddChild(_effects);
        _danger=new InkDangerLayer{ZIndex=15};AddChild(_danger);
        if(DisplayServer.GetName()!="headless"){_audio=new InkAudio();AddChild(_audio);}
        BuildUi();
        Restart();
        var args=OS.GetCmdlineUserArgs();
        if(args.Contains("--ink-v13-b-checks")||args.Contains("--ink-v13-checks"))Callable.From(()=>RunChecks(args.Contains("--ink-v13-b-checks"))).CallDeferred();
        if(args.Contains("--ink-v13-entry-check"))Callable.From(RunEntryCheck).CallDeferred();
    }

    private static Button ButtonTo(Node parent,string label,Action action)
    {
        var b=new Button{Text=label,FocusMode=Control.FocusModeEnum.None};
        parent.AddChild(b);b.Pressed+=action;return b;
    }
    private void BuildUi()
    {
        var filter=new CanvasLayer{Layer=16};AddChild(filter);
        _monoScreen=new ColorRect{MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        filter.AddChild(_monoScreen);_monoScreen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shader=new Shader{Code="shader_type canvas_item; uniform sampler2D image : hint_screen_texture, repeat_disable, filter_nearest; void fragment(){vec3 src=texture(image,SCREEN_UV).rgb;float l=dot(src,vec3(0.299,0.587,0.114)); COLOR=vec4(vec3(l),1.0);}"};
        _monoScreen.Material=new ShaderMaterial{Shader=shader};
        _hud=new CanvasLayer{Layer=20};AddChild(_hud);
        _panel=new PanelContainer{MouseFilter=Control.MouseFilterEnum.Ignore};
        _hud.AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _panel.OffsetLeft=20;_panel.OffsetRight=-20;_panel.OffsetTop=17;
        _panel.AddThemeStyleboxOverride("panel",InkUiTheme.MakeFlatBox(new Color(.032f,.046f,.067f,.91f),new Color(.44f,.52f,.50f,.82f),1,6,10,8));
        _layout=new VBoxContainer{MouseFilter=Control.MouseFilterEnum.Ignore};_panel.AddChild(_layout);
        _headline=LabelTo(_layout,24);_status=LabelTo(_layout,16);_keys=LabelTo(_layout,16);_notice=LabelTo(_layout,16);
        _schools=new HBoxContainer{MouseFilter=Control.MouseFilterEnum.Ignore};_layout.AddChild(_schools);
        for(int i=0;i<4;i++){int pick=i;_schoolButtons[i]=ButtonTo(_schools,Title[i],()=>Select(pick));}
        _tools=new HBoxContainer{MouseFilter=Control.MouseFilterEnum.Ignore};_layout.AddChild(_tools);
        ButtonTo(_tools,"F1 基础 / 全招",ToggleBasic);
        ButtonTo(_tools,"F2 黑白",ToggleMono);
        ButtonTo(_tools,"F4 剑群预设",ToggleMature);
        ButtonTo(_tools,"F5 三潮换形",ToggleSwap);
        ButtonTo(_tools,"R 重开",Restart);
        _reportHeader=LabelTo(_layout,16);
        _rewards=new VBoxContainer{MouseFilter=Control.MouseFilterEnum.Ignore};_layout.AddChild(_rewards);
    }
    private static Label LabelTo(Control parent,int font)
    {
        var l=new Label{AutowrapMode=TextServer.AutowrapMode.WordSmart,MouseFilter=Control.MouseFilterEnum.Ignore};
        l.AddThemeFontOverride("font",InkUiTheme.BodyFont());l.AddThemeFontSizeOverride("font_size",font);parent.AddChild(l);return l;
    }
    private void Restart()
    {
        V13School school=_anonymousMode?_anonymous[_index]:Standard[_index];
        bool d=_dMode;
        _swap=null;
        _arena=new V13Arena(_seed,school,d?false:_basic,_mature);
        _arena.Mono=_monoScreen.Visible||_anonymousMode;_arena.World.LowVfx=_low;
        _arena.World.ShowNumbers=!_arena.Mono;
        if(d)_swap=new V13Swap(_arena,_seed,school);
        _ground.Bind(_arena.World);_ground.BindJourney(_arena.Sim);
        _actors.Bind(_arena.World);_effects.Bind(_arena.World);
        _danger.World=_arena.World;_danger.JourneySim=_arena.Sim;
        _marks.Arena=_arena;
        _camera.Position=_arena.Hero.Pos;
        _finished=_paused=_answers=_rewardOpen=false;
        _noticeUntil=_frames=0;_noticeText="";
        Boundary();
        Refresh();
    }
    private void Select(int index)
    {
        if(_anonymousMode||index<0||index>3)return;
        _index=index;Restart();
    }
    private void ToggleBasic(){if(_anonymousMode)return;_basic=!_basic;_dMode=false;Restart();}
    private void ToggleMature(){if(_anonymousMode)return;_mature=!_mature;Restart();}
    private void ToggleSwap()
    {
        if(_anonymousMode||_arena.Mono)return;
        _dMode=!_dMode;Restart();
    }
    private void ToggleMono()
    {
        if(_anonymousMode||_swap!=null)return;
        _arena.Mono=!_arena.Mono;_monoScreen.Visible=_arena.Mono;
        _arena.World.ShowNumbers=!_arena.Mono;
        if(_arena.Mono)_arena.World.Callouts.Clear();
        Boundary();Refresh();
    }
    private void Anonymous()
    {
        _swap=null;_dMode=false;_anonymousMode=!_anonymousMode;_index=0;
        if(_anonymousMode)
        {
            Array.Copy(Standard,_anonymous,4);Random.Shared.Shuffle(_anonymous);
            _basic=true;_mature=false;
        }
        _monoScreen.Visible=_anonymousMode;Restart();
    }
    private void TogglePause()
    {
        _paused=!_paused;Boundary();Refresh();
    }
    private void Boundary()
    {
        _input.Boundary();_commands.Clear();_arena?.CancelInput();
        foreach(var (slot,key) in BindKeys)_input.SyncAtBoundary(slot,(int)key,Input.IsPhysicalKeyPressed(key)||Input.IsKeyPressed(key));
        _input.SyncAtBoundary(ActionSlot.Light,-1,Input.IsMouseButtonPressed(MouseButton.Left));
        _input.SyncAtBoundary(ActionSlot.Heavy,-2,Input.IsMouseButtonPressed(MouseButton.Right));
    }
    private static readonly (ActionSlot,Key)[] BindKeys=[(ActionSlot.Light,Key.J),(ActionSlot.Heavy,Key.K),(ActionSlot.Dash,Key.Space),(ActionSlot.Flying,Key.E),(ActionSlot.Ultimate,Key.Q)];
    private static Vector2 Move() => new((Input.IsPhysicalKeyPressed(Key.D)||Input.IsKeyPressed(Key.Right)?1:0)-(Input.IsPhysicalKeyPressed(Key.A)||Input.IsKeyPressed(Key.Left)?1:0),
        (Input.IsPhysicalKeyPressed(Key.S)||Input.IsKeyPressed(Key.Down)?1:0)-(Input.IsPhysicalKeyPressed(Key.W)||Input.IsKeyPressed(Key.Up)?1:0));
    private Vector2 Aim(Vector2 fallback) => _manualAim&&!fallback.IsZeroApprox()?fallback.Normalized():_arena.Hero.Pos.DirectionTo(GetGlobalMousePosition());
    private bool PlayInput => !_paused&&!_unfocused&&!_arena.Safe&&!_arena.World.GameOver&&!_finished;
    public override void _Notification(int what)
    {
        if(_arena==null)return;
        if(what==NotificationApplicationFocusOut){_unfocused=true;Boundary();Refresh();}
        else if(what==NotificationApplicationFocusIn){_unfocused=false;Boundary();Refresh();}
    }
    public override void _Input(InputEvent e)
    {
        if(_arena==null)return;
        if(e is InputEventMouseMotion){_manualAim=false;return;}
        if(e is InputEventKey k)
        {
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(k.Pressed&&(k.Echo||k.CtrlPressed||k.AltPressed||k.MetaPressed))return;
            if(k.Pressed&&ControlKey(key)){GetViewport().SetInputAsHandled();return;}
            foreach(var (slot,bind) in BindKeys)if(key==bind)
            {
                if(key is Key.J or Key.K)_manualAim=true;
                Send(slot,(int)bind,k.Pressed,Aim(Move()));
                GetViewport().SetInputAsHandled();return;
            }
        }
        else if(e is InputEventMouseButton b && b.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            // A visible GUI control owns its whole press. No casting on menu/reset/reward clicks.
            bool blocked=b.Pressed&&(ControlsOwnMouse(_schools,b.Position)||
                ControlsOwnMouse(_tools,b.Position)||ControlsOwnMouse(_rewards,b.Position));
            _manualAim=false;
            var slot=b.ButtonIndex==MouseButton.Left?ActionSlot.Light:ActionSlot.Heavy;
            int id=b.ButtonIndex==MouseButton.Left?-1:-2;
            if(blocked)_input.SyncAtBoundary(slot,id,true);
            else Send(slot,id,b.Pressed,Aim(Vector2.Zero));
        }
    }
    private static bool ControlsOwnMouse(Control root,Vector2 at)
    {
        if(!root.IsVisibleInTree())return false;
        if(root is Button button)return !button.Disabled&&button.GetGlobalRect().HasPoint(at);
        foreach(Node node in root.GetChildren())
            if(node is Control c&&ControlsOwnMouse(c,at))return true;
        return false;
    }
    private void Send(ActionSlot slot,int id,bool pressed,Vector2 dir)
    {
        if(PlayInput)_input.Edge(slot,id,pressed,dir);
        else _input.SyncAtBoundary(slot,id,pressed);
    }
    private bool ControlKey(Key key)
    {
        switch(key)
        {
            case Key.R: Restart();return true;
            case Key.Escape:
                if(_swap?.Safe==true&&_rewardOpen){_swap.Cancel();_rewardOpen=false;Refresh();}
                else TogglePause();
                return true;
            case Key.F1:ToggleBasic();return true;
            case Key.F2:ToggleMono();return true;
            case Key.F3:_perf=!_perf;Refresh();return true;
            case Key.F4:ToggleMature();return true;
            case Key.F5:ToggleSwap();return true;
            case Key.F6:_low=!_low;_arena.World.LowVfx=_low;Refresh();return true;
            case Key.F8:Anonymous();return true;
            case Key.F9:
                if(_anonymousMode&&(_finished||_arena.World.GameOver)){
                    if(_index<3){_index++;Restart();}else{_answers=true;Refresh();}
                }
                return true;
            case Key.F10:GetTree().Quit();return true;
            case Key.Enter:
                if(_swap?.Safe==true)
                {
                    if(_rewardOpen||_swap.HasPreview)
                    {
                        if(_rewardOpen&&_swap.HasPreview&&_swap.Confirm())_rewardOpen=false;
                    }
                    else _swap.Advance();
                    Boundary();Refresh();return true;
                }
                if(_finished||_arena.World.GameOver){Restart();return true;} return false;
        }
        int number=key switch {Key.Key1=>0,Key.Key2=>1,Key.Key3=>2,Key.Key4=>3,_=>-1};
        if(number<0)return false;
        if(_swap?.Safe==true&&number<3){if(!_rewardOpen&&!_swap.HasPreview)Preview(number);return true;}
        if(!_arena.Mono)Select(number);
        return true;
    }
    private void Preview(int i)
    {
        if(_swap?.Preview(i)!=true)return;
        _rewardOpen=true;Boundary();Refresh();
    }

    public override void _PhysicsProcess(double delta)
    {
        if(_arena==null||!PlayInput)return;
        var move=Move();var aim=Aim(move);
        _arena.SetAim(aim);
        _commands.Clear();
        if(_arena.CanAccept)_input.Drain(_arena.Aim,_commands);
        var view=GetViewportRect().Size;
        if(view.X>8&&view.Y>8)_arena.Sim.VisibleHalf=view*.5f;
        if(_swap is {} d){if(d.Fighting)d.BeforeTick();}
        else V13Scenario.BeforeTick(_arena);
        var heavy = _arena.Form(ActionSlot.Heavy);
        int empty=_arena.EmptyPresses;
        _arena.Tick(move,_commands);
        if(_arena.EmptyPresses!=empty && _commands.Any(c=>c.Slot==ActionSlot.Heavy&&c.Gesture==V13Gesture.Press))
        {
            if(heavy==V13School.Minglei && ((V13Minglei)_arena.Form(heavy)).StakeCount==0)
            {
                var sources = new[]{(ActionSlot.Light,"左键"),(ActionSlot.Dash,"Space"),(ActionSlot.Flying,"E")}
                    .Where(p=>_arena.Form(p.Item1)==heavy&&(!_arena.ModeB||p.Item1==ActionSlot.Light)).Select(p=>p.Item2);
                _noticeText="无雷桩 · "+string.Join(" / ",sources)+"布桩，本次未扣费。";
                _noticeUntil=_arena.TickIndex+135;
            }
            else if(heavy==V13School.Randeng)
            {
                _noticeText="吞焰需要附近燃烧中的火场，满血不吸火。本次未扣费。";
                _noticeUntil=_arena.TickIndex+135;
            }
        }
        if(!_arena.ModeB&&_arena.Form(ActionSlot.Ultimate)==V13School.Huifeng&&
           _commands.Any(c=>c.Slot==ActionSlot.Ultimate&&c.Gesture==V13Gesture.Press)&&
           ((V13Huifeng)_arena.Form(V13School.Huifeng)).Stored<2&&_arena.Ready(ActionSlot.Ultimate))
        {
            var sources=new[]{(ActionSlot.Light,"左键剑流"),(ActionSlot.Flying,"E 扇扫")}.Where(k=>_arena.Form(k.Item1)==V13School.Huifeng);
            _noticeText="储剑不足 · 用 "+string.Join(" / ",sources.Select(k=>k.Item2))+" 命中并让剑束折返回手。";
            _noticeUntil=_arena.TickIndex+135;
        }
        if(_swap is {} swap){swap.AfterTick();if(swap.Safe){_rewardOpen=false;Boundary();}}
        if(_arena.World.GameOver || (_swap?.Complete ?? _arena.TickIndex>=Limit)){_finished=true;Boundary();}
        if(_finished||_arena.Safe||_arena.TickIndex%7==0)Refresh();
    }
    public override void _Process(double delta)
    {
        if(_arena==null)return;
        _camera.Position=_arena.World.CameraPos+_arena.World.ShakeOffset;
        _ground.Visible=_actors.Visible=_effects.Visible=!_arena.Mono;
        _ground.QueueRedraw();_actors.QueueRedraw();_effects.QueueRedraw();_marks.QueueRedraw();_danger.QueueRedraw();
        while(_arena.World.AudioEvents.TryDequeue(out var cue))
            if(!_arena.Mono)_audio?.Play(cue);
        if(_arena.Mono){_arena.World.Callouts.Clear();_arena.World.DamageNumbers.Clear();}
        if(_perf&&!_arena.Mono&&PlayInput){_frameMs[_frames%_frameMs.Length]=delta*1000;_frames++;}
    }

    private void Refresh()
    {
        bool mono=_arena.Mono;
        _monoScreen.Visible=mono;
        _panel.Visible=!mono||_paused||_finished||_unfocused;
        _schools.Visible=!mono&&_swap?.Safe!=true;
        _tools.Visible=!mono;
        _reportHeader.Visible=_perf&&!mono;
        _rewards.Visible=!mono&&_swap?.Safe==true&&!_arena.World.GameOver;
        if(mono)
        {
            _headline.Text=_answers?"答案（与试玩画面分开）":_finished?"本段结束":_unfocused?"窗口已失焦":"已暂停";
            _status.Text=_answers?string.Join("   ",_anonymous.Select((s,i)=>$"{(char)('A'+i)}：{Title[(int)s]}")):
                _anonymousMode?($"片段 {(char)('A'+_index)} · F9 下一段 / 完成后揭晓"):"F2 返回彩色 · Esc 继续 · R 重开";
            _keys.Text=_notice.Text="";
            return;
        }
        _headline.Text=$"失落灵关 · V1.3 / {Title[_index]} · "+(_swap!=null?"三潮换形":_basic?"八动作对照":"完整招式");
        _status.Text=_unfocused?"已失焦，按回游戏继续":_paused?"暂停 · Esc 继续":
            _arena.World.GameOver?"剑断 · R 重开":_finished?"短测结束 · R 重开":
            $"气血 {Mathf.CeilToInt(_arena.Hero.Hp)}/{_arena.Hero.MaxHp:0}　剑势 {_arena.Hero.Intent:0}　击败 {_arena.World.KillCount}　"+
            (_swap is {} d?$"第 {d.Wave} 潮":$"{_arena.TickIndex/60:00} / 90 秒");
        string FormName(ActionSlot a)
        {
            int p=(int)_arena.Form(a);return p<4?Names[p,(int)a]:"通用斩";
        }
        _keys.Text="移动 WASD　·　左键/J "+FormName(ActionSlot.Light)+"　·　右键/K "+FormName(ActionSlot.Heavy)+"　·　Space "+
            (_arena.ModeB?"基础身法":FormName(ActionSlot.Dash))+
            (_arena.ModeB?"　·　F1 开全招":"　·　E "+FormName(ActionSlot.Flying)+"　·　Q "+FormName(ActionSlot.Ultimate));
        _notice.Text=_arena.TickIndex<_noticeUntil?_noticeText:"Esc 暂停　·　F8 匿名顺序　·　F10 退出　·　F6 "+(_low?"低特效已开启":"标准特效");
        if(_perf&&_frames>10)
        {
            var sorted=_frameMs.Take(Math.Min(_frames,_frameMs.Length)).Order().ToArray();
            _reportHeader.Text=$"帧时间（本机） P95 {sorted[(int)((sorted.Length-1)*.95)]:F1}ms / P99 {sorted[(int)((sorted.Length-1)*.99)]:F1}ms　实体峰值 {_arena.PeakEnemies} / 轨迹与场地 {_arena.PeakObjects}";
        }
        if(_rewards.Visible)
        {
            foreach(Node child in _rewards.GetChildren()){_rewards.RemoveChild(child);child.QueueFree();}
            if(_rewardOpen)
            {
                LabelTo(_rewards,18).Text=_swap!.PreviewText;
                ButtonTo(_rewards,"确认换形",()=>{if(_swap.Confirm())_rewardOpen=false;Boundary();Refresh();});
                ButtonTo(_rewards,"撤销预览",()=>{_swap.Cancel();_rewardOpen=false;Refresh();});
            }
            else
            {
                for(int i=0;i<_swap!.Cards.Count;i++){int card=i;ButtonTo(_rewards,$"{i+1} · {_swap.Cards[i]}",()=>Preview(card));}
                var equipment=new HFlowContainer();_rewards.AddChild(equipment);
                foreach(var slot in Enum.GetValues<ActionSlot>())
                {
                    var selector=new OptionButton{FitToLongestItem=false,CustomMinimumSize=new Vector2(155,0),FocusMode=Control.FocusModeEnum.None};
                    equipment.AddChild(selector);
                    var seen=_swap.Known(slot).ToArray();
                    for(int i=0;i<seen.Length;i++)
                        selector.AddItem($"{V13SwapBook.Key(slot)} · {V13SwapBook.Name(seen[i])}");
                    selector.Select(Array.IndexOf(seen,_swap.Form(slot)));
                    selector.ItemSelected+=index=>{
                        if(_swap.PreviewForm(slot,seen[(int)index])){_rewardOpen=true;Boundary();Refresh();}
                    };
                }
                if(_arena.Starter==V13School.Minglei)
                {
                    ButtonTo(_rewards,"预演 · 撤下最后产桩来源",()=>StageSources(false));
                    ButtonTo(_rewards,"预演 · 装回左键产桩与爆网",()=>StageSources(true));
                }
                ButtonTo(_rewards,"Enter 下潮（可放弃）",()=>{_swap.Advance();Boundary();Refresh();});
            }
        }
    }
    private void StageSources(bool restore)
    {
        if(_swap?.Safe!=true)return;
        var form=restore?V13School.Minglei:V13School.Common;
        bool ok=restore
            ? _swap.PreviewForms((ActionSlot.Light,form),(ActionSlot.Heavy,form))
            : _swap.PreviewForms(new[]{ActionSlot.Light,ActionSlot.Dash,ActionSlot.Flying}
                .Where(slot=>_swap.Form(slot)==V13School.Minglei).Select(slot=>(slot,form)).ToArray());
        if(ok){_rewardOpen=true;Boundary();Refresh();}
    }
    private void RunChecks(bool basic)
    {
        SetPhysicsProcess(false);SetProcessInput(false);
        try{V13InputChecks.Run(); V13RootChecks.Run(basic);GetTree().Quit(0);}
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}

internal partial class V13PlaytestLayer:Node2D
{
    internal V13Arena? Arena;
    private static readonly V13School[] DrawForms=Enum.GetValues<V13School>();
    public override void _Draw()
    {
        if(Arena is not {} a) return;
        if(a.Mono)
        {
            DrawRect(new Rect2(a.Hero.Pos-new Vector2(3000,2000),new Vector2(6000,4000)),new(.075f,.075f,.075f));
            foreach(var e in a.World.Enemies)
            {
                if(e.Dead)continue;
                DrawCircle(e.Pos,e.Radius,new(.53f,.53f,.53f));
                DrawArc(e.Pos,e.Radius,0,Mathf.Tau,24,new(.76f,.76f,.76f),2,true);
            }
            DrawCircle(a.Hero.Pos,15,new(.98f,.98f,.98f));
            DrawLine(a.Hero.Pos,a.Hero.Pos+a.Hero.AimDir*28,new(.94f,.94f,.94f),3,true);
            var counter=a.World.Counter;
            if(counter.Age>=0&&counter.Age<CounterTrace.Tail)
                for(int i=0;i<(counter.Echo?4:3);i++)
                    if(CounterTrace.Progress(i,counter.Age)>0)
                        DrawLine(counter.From(i),counter.Tip(i,counter.Age),new(.93f,.93f,.93f,.85f),3,true);
            foreach(var hit in a.World.HitFlashes)
                DrawArc(hit.Pos,12,0,Mathf.Tau,12,new(.96f,.96f,.96f,.55f),2,true);
        }
        var mono=a.Mono;
        foreach(var m in a.Marks)
        {
            var color=V13Arena.Ink(m.School,mono);
            color.A=Mathf.Clamp(m.Remaining*5,.25f,.95f);
            if(m.Ring)DrawArc(m.From,m.Width,0,Mathf.Tau,32,color,2.4f,true);
            else DrawLine(m.From,m.To,color,Math.Clamp(m.Width*2,2,32),true);
        }
        foreach(var style in DrawForms)a.Form(style).Draw(this,mono);
    }
}
