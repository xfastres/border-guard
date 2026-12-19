from pathlib import Path
import hashlib,re,sys
p=Path(sys.argv[1])/'Code'
reference=Path(sys.argv[2]).read_bytes()
assert hashlib.sha256(reference).hexdigest()=='6cee4f18e319a5eae7a715a63c15770def9f4c921514256f4de06f12344327fe'
assert (p/'InkHeavyHoldTrial.cs').is_file()
start=reference.decode().index('public sealed partial class CombatSimulation')
end=reference.decode().index('internal static class R11Probe')
s=reference.decode()[start:end]
s=re.sub(r'^    internal Action<R11Hit>.*\n|^    internal Action<R11Launch>.*\n|^    internal R11Light .*\n','',s,flags=re.M)
start=s.index('    private void R11RecordLight(')
end=s.index('    private void R11Outgoing(',start)
s=s[:start]+s[end:]
s=s[:s.index('    private void R11Cast(')]+'}\n'
assert 'R11RecordLight' not in s and 'R11TwoPaid' not in s
s=s.replace("internal bool R11Wind;", "internal bool R11Wind = false;")
s=s.replace("internal Action<int,Vector2,Vector2>? R11FatalFoot;", "internal Action<int,Vector2,Vector2>? R11FatalFoot = null;")
new=p/'InkOutgoingWindTrial.cs'
assert not new.exists()
new.write_text('using System;\nusing System.Collections.Generic;\nusing Godot;\n\nnamespace LingguanInk;\n\n'
    '// Source-only composition: original R11 wave/foot routines, no independent qualification.\n'+s)
q=p/'CombatSimulation.cs';s=q.read_text()
def repl(a,b):
    global s
    assert s.count(a)==1, a
    s=s.replace(a,b)
repl('        _castUltSchools = null;\n        ClearJourney();', '''        _castUltSchools = null;
        _r11Deaths.Clear();
        _r11Winds.Clear();
        _r11Foot.Clear();
        ClearJourney();''')
start=s.index('    private void ExecuteHeavySlash(')
end=s.index('    private void SpawnCrescentWave(',start)
a=s[start:end];old=a
tag='        var h = World.Hero;'
assert a.count(tag)==1
a=a.replace(tag,tag+'''
        // Sample the one paid-pair lease before the ordinary cast spends it.
        // We intentionally do not reset or infer another combo index here.
        bool outgoingWind = R11Wind && !automatic && R12Held;''')
tag='            if (!independent) { h.LungeTimer = 0.11f; h.LungeVel = h.AimDir * 360f; }'
assert tag in a
a=a.replace(tag,'            if (!independent) { h.LungeTimer = outgoingWind ? 0f : 0.11f; h.LungeVel = h.AimDir * 360f; }')
beforeTag='        InkR8HeavyAudit.Launch(this,volley,automatic);' if 'InkR8HeavyAudit.Launch' in a else '        AddDirectionalShake(h.AimDir, 0.36f);'
assert a.count(beforeTag)==1
a=a.replace(beforeTag,'        if (outgoingWind) R11Outgoing(volley);\n'+beforeTag)
repl(old,a)
repl('        bool triggerChain, HitSource source = HitSource.Chain, bool automatic = false)', 
     '        bool triggerChain, HitSource source = HitSource.Chain, bool automatic = false, WaveProjectile? windCause = null)')
repl('        Meter.Hit(source, e.Hp, finalDmg, automatic);\n        e.Hp -= finalDmg;',
'''        Meter.Hit(source, e.Hp, finalDmg, automatic);
        bool fellFromWind = source == HitSource.Heavy && windCause != null && R11IsWind(windCause)
            && finalDmg >= e.Hp && e.Kind == EnemyKind.Wisp && e.TelegraphTimer <= 0f && e.ChargeTimer <= 0f;
        e.Hp -= finalDmg;''')
repl('            KillEnemy(e, primary, tick ? Vector2.Zero : dir, tick);',
     '            KillEnemy(e, primary, tick ? Vector2.Zero : dir, tick, fellFromWind);')
repl('    private void KillEnemy(EnemyState e, SwordSchool killerSchool, Vector2 knockDir, bool burned)',
     '    private void KillEnemy(EnemyState e, SwordSchool killerSchool, Vector2 knockDir, bool burned, bool fellFromWind = false)')
repl('        e.Dead = true;\n        World.KillCount++;',
     '        e.Dead = true;\n        _r11Foot.Remove(e.Id);\n        World.KillCount++;')
repl('        if (World.Corpses.Count > 55) World.Corpses.RemoveAt(0);',
'''        if (World.Corpses.Count > 55)
        {
            _r11Deaths.Remove(World.Corpses[0]);
            World.Corpses.RemoveAt(0);
        }''')
repl('        if (e.Kind == EnemyKind.Brute) _presentationHeavyKill = true;',
     '        if (fellFromWind) R11TagDeath(World.Corpses[^1], e.Id, knockDir);\n        if (e.Kind == EnemyKind.Brute) _presentationHeavyKill = true;')
a='            w.Pos += w.Dir * w.Speed * dt;'
assert s.count(a)==1
repl(a,a+'\n            R11GrowWind(w);')
a='                    DamageEnemy(e, w.Damage, w.Dir * 390f, w.Dir.Angle(), _waveSchools, grantIntent: true, triggerChain: true, source: HitSource.Heavy, automatic: w.Automatic);'
repl(a,'''                    if (R11IsWind(w))
                    {
                        float before = e.Hp;
                        Vector2 push = R11WindPush(w, e);
                        DamageEnemy(e, w.Damage, push * 390f, push.Angle(), _waveSchools, grantIntent: true, triggerChain: true, source: HitSource.Heavy, automatic: w.Automatic, windCause: w);
                        R11WindHit(w, e, before, push);
                    }
                    else
    '''+a)
repl('                w.Volley.Finish(w.HitIds.Count > 0, Meter, HitSource.Heavy);',
     '                w.Volley.Finish(w.HitIds.Count > 0, Meter, HitSource.Heavy);\n                _r11Winds.Remove(w);')
repl('            e.Pos += (e.Vel + e.KnockbackVel) * dt;',
     '            var from = e.Pos;\n            e.Pos += (e.Vel + e.KnockbackVel) * dt;\n            R11Moved(e, from);')
repl('''            World.Corpses[i].Age += dt;
            World.Corpses[i].Pos += World.Corpses[i].KnockDir * (65f * dt * (1f - World.Corpses[i].Age / World.Corpses[i].Duration));
            if (World.Corpses[i].Age >= World.Corpses[i].Duration) World.Corpses.RemoveAt(i);''',
'''            var corpse = World.Corpses[i];
            var from = corpse.Pos;
            corpse.Age += dt;
            corpse.Pos += corpse.KnockDir * (65f * dt * (1f - corpse.Age / corpse.Duration));
            R11DeathStep(corpse, from, dt);
            if (corpse.Age >= corpse.Duration)
            {
                _r11Deaths.Remove(corpse);
                World.Corpses.RemoveAt(i);
            }''')
q.write_text(s)
