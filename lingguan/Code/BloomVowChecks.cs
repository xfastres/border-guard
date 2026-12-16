using Godot;
using V=Godot.Vector3;
using Vow=Bloom.Vow;

public partial class Game
{
    // Isolate the hit bounds via the actual E command, not RainDamage alone.
    // Targets are high HP so cleanup doesn't hide a spurious extra payment.
    void CheckVowRain()
    {
        foreach(var style in new[]{Vow.Focus,Vow.Spread,Vow.Plain})
        {
            ResetSword();ClearField();hero.Position=V.Zero;
            bloom=new Bloom(1,style);
            float radius=style switch {Vow.Focus=>4.7f,Vow.Spread=>8.2f,_=>6.7f};
            int power=style switch {Vow.Focus=>164,Vow.Spread=>100,_=>128};
            Foe Target(V foot,float arrival=0)
            {
                var foe=MakeFoe(Enemy.Soldier,foot,false,1000);
                Arrive(foe);
                foe.Position=foot;foe.Arrival=arrival;foe.Delay=99;
                if(arrival==0)RemoveSeal(foe);
                foes.Add(foe);
                return foe;
            }
            var edge=Target(V.Right*(radius-.014f));
            var outside=Target(V.Back*(radius+.014f));
            var secondary=Target(V.Left*7.6f);
            var unborn=Target(V.Forward,.48f);
            Step(1/60f,V.Zero,V.Right,false,false,Skill);
            Demand(edge.Hp==edge.Max-power && outside.Hp==outside.Max && unborn.Hp==unborn.Max,
                $"vow damage or real edge mismatch {style}");
            bool hitWide=style==Vow.Spread;
            Demand(secondary.Hp==secondary.Max-(hitWide?power:0) && paidDrops==(hitWide?2:1),
                "vow amount, radius or target count did not move together");
            Demand(Math.Abs(skillCd-7)<.005f && protection==Protection.Skill &&
                Math.Abs(invulnerable-.18f)<.005f && skillUses==1,"vow changed skill cost or guard");
            using var checkpoint=new ConfigFile();
            WriteBuildCheckpoint(checkpoint);
            Demand(ReadBuildCheckpoint(checkpoint) && bloom.Opening==style,"vow lost on restore");
            checkpoint.SetValue("bloom","opening_vow",421);
            Demand(!ReadBuildCheckpoint(checkpoint),"unrecognized vow admitted");

            // Unblock normal graphics only for this scene graph check; don't
            // infer the real frame timing, luminance or visual polish from it.
            bool wasVerifying=swordVerifying, wasSimple=simple;
            swordVerifying=false;simple=false;
            try
            {
                int glowBefore=effects.Count;
                simple=true;
                BeginBuildSkill();
                Demand(effects.Count==glowBefore,"low-FX drew vow effects");
                simple=false;
                VowBrushRim(hero.Position);
                var strokes=effects.Skip(glowBefore).Select(q=>q.Node).ToArray();
                Demand((strokes.Length>0)==(style!=Vow.Plain),"vow boundary strokes missing or extra");
                BeginThreat(edge,hero.Position,1.0f);
                VowBrushRim(hero.Position);
                Demand(effects.Count==glowBefore+strokes.Length,"vow layered over a live danger");
                foreach(var entry in effects.Skip(glowBefore))entry.Update(.02f);
                Demand(strokes.All(node=>!node.Visible),"existing vow strokes did not yield to new danger");
                edge.Wind=0;edge.Warning?.QueueFree();edge.Warning=null;
            }
            finally {swordVerifying=wasVerifying;simple=wasSimple;}
            GD.Print($"VOW EDGE PASS {style} r={radius:F1} dealt={power} hits={paidDrops} cd={skillCd:F2}");
        }
    }
}
