using Godot;
using V=Godot.Vector3;

public partial class Game
{
    bool inspectReadout;
    // Only used by --road-check. Keep actual Step, Hit event, font, Label3D
    // and lifetime; don't synthesize a hit by directly invoking PaintHit.
    void CheckReadout()
    {
        const float dt=1f/60;
        bool wasSimple=simple,wasFigures=figures;
        int volleys=0,crossings=0,guarded=0;
        Label3D[] Captions()=>effects.Select(e=>e.Node).OfType<Label3D>().ToArray();
        try
        {
            inspectReadout=true;
            foreach(var axis in new[]{V.Forward,V.Right,V.Back,V.Left})
            {
                ResetSword();ClearField();
                simple=true;figures=true;
                Spawn(Enemy.General);
                var f=foes.Single();
                RemoveSeal(f);f.Arrival=0;f.Stun=100;f.Node.Show();f.Body.Show();
                f.Position=hero.Position+axis*2.48f;
                var up=camera.GlobalBasis.Y;
                var font=Text("LifeText").GetThemeDefaultFont();
                for(int t=0;t<32;t++)
                {
                    StepFX(dt);
                    Step(dt,V.Zero,axis,t<19,false,t==18?Skill:0);
                    var tags=Captions();
                    if(t==18)
                    {
                        Demand(sword.Contact && sword.Rank==2 && tags.Length==3 &&
                            tags.Any(a=>a.Text=="36") && tags.Any(a=>a.Text=="128") &&
                            tags.Any(a=>a.Text=="52") && f.Hp==f.Max-216,"missing simultaneous sword/rain labels");
                        volleys++;
                    }
                    if(t<18)continue;
                    for(int i=0;i<tags.Length;i++)
                    {
                        var a=tags[i];
                        if(a.Modulate.A<.31f)continue;
                        float w=font.GetStringSize(a.Text,HorizontalAlignment.Left,-1,a.FontSize).X;
                        float half=.00455f*a.FontSize;
                        Demand((a.Position-cameraFocus).Dot(up)+half<5.48f,"damage entered the wave title");
                        for(int j=0;j<i;j++)
                        {
                            var b=tags[j];
                            if(b.Modulate.A<.31f)continue;
                            var d=a.Position-b.Position;
                            float w2=font.GetStringSize(b.Text,HorizontalAlignment.Left,-1,b.FontSize).X;
                            Demand(Math.Abs(d.X)>.00455f*(w+w2) ||
                                   Math.Abs(d.Dot(up))>.00455f*(a.FontSize+b.FontSize),"damage labels merged");
                            crossings++;
                        }
                    }
                }
                // F3 must remove numbers already in flight without dropping
                // the separate no-damage gesture or replaying retained tags.
                Protect(Protection.Dodge,.12f);
                BeginThreat(f,hero.Position,.01f);
                StepFX(dt);Step(dt,V.Zero,axis,false,false,0);
                Demand(f.Fired && hp==400 && Captions().Any(tag=>tag.Text=="闪避") &&
                    Captions().Any(tag=>tag.Text=="128"),"missing dodge acknowledgement");
                using var key=new InputEventKey { Keycode=Key.F3,Pressed=true };
                bool prior=swordVerifying;
                try { swordVerifying=false;_Input(key); }
                finally { swordVerifying=prior; }
                var kept=Captions();
                Demand(!figures && kept.Length==1 && kept[0].Text=="闪避",
                    "toggle left damage or suppressed protection");
                invulnerable=0;protection=Protection.None;
                BeginThreat(f,hero.Position,.01f);
                StepFX(dt);Step(dt,V.Zero,axis,false,false,0);
                Demand(f.Fired && hp==333 && Captions().Length==1,"digits-off changed damage or leaked a number");
                guarded++;
            }
            Demand(volleys==4 && crossings>0 && guarded==4,"no measured overlap window");
            GD.Print($"LOOM READ volleys={volleys} preserved={guarded} checked={crossings}");
        }
        finally
        {
            inspectReadout=false;figures=wasFigures;simple=wasSimple;
            ResetSword();
        }
    }
}
