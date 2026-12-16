"""Local Godot .NET preflight, regression, native-rate film and timing run.
Use a new extract. Normal local build/import caches only; no application installation or publishing.
"""
import argparse, hashlib, json, os, re, runpy, shutil, subprocess, sys, time
from pathlib import Path
from xml.sax.saxutils import quoteattr

HERE=Path(__file__).resolve().parent
BIN='.exe' if os.name=='nt' else ''
def die(text,code=1):
    print(text,file=sys.stderr,flush=True)
    raise SystemExit(code)

def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        for chunk in iter(lambda:f.read(1<<20),b''):h.update(chunk)
    return h.hexdigest()

def verify_files():
    manifest=HERE.parent/'CHECKSUMS.sha256'
    if not manifest.exists():
        print('Source checkout (archive checksum file not present).')
        return None
    count=0
    for line in manifest.read_text(encoding='utf8').splitlines():
        digest,name=line.split('  ',1)
        file=(HERE.parent/name).resolve()
        if not file.is_relative_to(HERE.parent) or not file.is_file() or digest!=sha(file):
            die('ARCHIVE_MISMATCH: '+name)
        count+=1
    print('Verified archive entries:',count,flush=True)
    return sha(manifest)

def exe(name):
    if not name:return None
    p=Path(name).expanduser()
    if p.is_file():return p.resolve()
    alt=shutil.which(str(name))
    return Path(alt).resolve() if alt else None

def invoke(name,argv,timeout=240,markers=(),check_godot=False):
    cmd=[str(v) for v in argv]
    print('>',name,*cmd,flush=True)
    log=out/(name+'.log')
    with log.open('wb') as stream:
        try:
            proc=subprocess.run(cmd,cwd=HERE,stdout=stream,stderr=subprocess.STDOUT,timeout=timeout)
        except subprocess.TimeoutExpired:
            die(f'{name} exceeded {timeout}s; raw output: {log}')
    msg=log.read_text(encoding='utf-8',errors='replace')
    if proc.returncode:
        print(msg[-2800:],file=sys.stderr)
        die(f'{name}: EXIT {proc.returncode}; retain {log}',proc.returncode if proc.returncode>0 else 1)
    missing=[k for k in markers if k not in msg]
    if missing:die(f'{log}: missing receipt {missing}')
    if check_godot:
        found=re.search(r'(?mi)^(?:SCRIPT ERROR:|SHADER ERROR:|ERROR:|Unhandled exception|FATAL:).*$',msg)
        if found:die(f'{log}: {found[0]}')
    return msg

def locate():
    d=exe(opt.sdk) or exe(Path(os.environ['DOTNET_ROOT'])/('dotnet'+BIN) if os.environ.get('DOTNET_ROOT') else None) or exe('dotnet')
    if not d:die('SDK_MISSING: set DOTNET_EXE to the SDK dotnet executable, or DOTNET_ROOT to its install directory.',127)
    os.environ['DOTNET_ROOT']=str(d.parent)
    os.environ['PATH']=str(d.parent)+os.pathsep+os.environ['PATH']
    os.environ['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
    os.environ['DOTNET_NOLOGO']='1'
    sdks=invoke('sdks',[d,'--list-sdks'],45)
    if not re.search(r'(?m)^8\.',sdks):die('SDK_8_MISSING: '+str(d),127)
    options=[opt.engine] if opt.engine else ['godot-mono','godot-dotnet','godot4-mono','godot']
    for entry in options:
        engine=exe(entry)
        if not engine:continue
        version=invoke('engine',[engine,'--version'],40)
        if not re.search(r'4\.7\.2[^\n]*mono',version,re.I):continue
        (out/'runtime.txt').write_text(f'DOTNET_ROOT={d.parent}\nSDK={d}\nGODOT_MONO={engine}\n{version}',encoding='utf8')
        return d,engine
    die('MONO_MISSING: set GODOT_MONO to the full Godot 4.7.2 Mono program path (Windows: *_console.exe).',2)

def build(d,g):
    nuget=g.parent/'GodotSharp'/'Tools'/'nupkgs'
    flags=[]
    if nuget.is_dir() and list(nuget.glob('Godot.NET.Sdk*.nupkg')):
        config=out/'NuGet.Config'
        config.write_text('<configuration><packageSources><clear/><add key="Bundled" value='+
            quoteattr(str(nuget))+'/></packageSources></configuration>',encoding='utf-8')
        flags=['--configfile',config]
    invoke('restore',[d,'restore','Lingguan.csproj',*flags,'-p:NuGetAudit=false'])
    invoke('build',[d,'build','Lingguan.csproj','--no-restore','-c','Debug','-p:NuGetAudit=false'])
    invoke('import',[g,'--headless','--path',HERE,'--import'],timeout=360,check_godot=True)
    return [g,'--path',HERE]

def check(client,name):
    msg=invoke(name,[*client,'--headless','--quit-after','180','--','--road-check'],timeout=290,
        markers=['LOOM AF31-warden','LOOM MARCH routes=8 settled=8 attacks=8 planted=', 'LOOM INK strokes=64 pins=240','LOOM COURT relief=53 drifts=4','LOOM FRAME aspects=3 edges=12','LOOM READ volleys=4 preserved=4 checked=', 'LOOM DODGE chords=24 neutral=2 first=1 cleared=3 outside=1 inside=1','LOOM POST headings=24 ready=24 cleared=3','LOOM INTENT keys=16 dash=8 mixed=5','LOOM SHADE exact=332 near=332','LOOM VOICE routes=16 edges=112 accents=32','SWORD score loaded=25 PCM16 24k mono','LOOM BANK blank=2 still=2 step=2 late=2 release=4','LOOM RAIN casts=4 empty=2 edges=4 projected=52','LOOM LANTERN casts=8 hits=4 exits=4 projected=48 frame=68','LOOM MARKET all=3 ordered=1','LOOM JADE modes=2 wait=13 release=14 dead=0 real=1 false=0 repeat=0','LOOM AXIS rise+waist=4','LOOM TRANSFER pairs=4','LOOM PORTRAIT page=Front held=','LOOM GENERAL casts=16 hits=8 exits=8 release=16 projected=96','LOOM HEM replay=','LOOM CATCH hits=48 misses=16 projected=288','LOOM VISIBLE damage+ending+fall=3','LOOM BRACE contacts=32 held=96 projected=376','LOOM SOLE interleaved=308','LOOM PASS','LOOM PIVOT interleaved=151','LOOM GUARD mirrored+continuous=6','LOOM PALM pivots=32','LOOM PLUME pivots=32','LOOM chain=hold','LOOM chain=tap','LOOM real-route taps=False','LOOM real-route taps=True','REACH PASS 32',
            'GAIT PASS hero=4 footed=8 hover=1','ENTRY PASS 11 posted=6 gates=2 prehit=0 duplicate=0 alert=11 restart=11','HOUND PASS 16','GUARD PASS 16','FOOTLINE PASS 20',
            'ROAD PASS buy skip counter defeat restart'],check_godot=True)
    print('\n'.join(line for line in msg.splitlines() if ' PASS' in line or line.startswith(('ROAD route=','LOOM chain='))),flush=True)

def release(engine,verify=True):
    where=out/'game'
    where.mkdir()
    preset='Windows Desktop' if os.name=='nt' else 'Linux'
    program=where/('Lingguan.exe' if os.name=='nt' else 'Lingguan.x86_64')
    invoke('export',[engine,'--headless','--path',HERE,'--export-release',preset,program],
           timeout=780,check_godot=True)
    if not program.exists():die('No exported native client')
    if not list(where.glob('*.pck')):die('No exported PCK; retain export log')
    # The selected subset travels with the actual game, not just its source.
    (where/'FrostSong-OFL.txt').write_bytes((HERE/'art/Frost/OFL.txt').read_bytes())
    client=[program]
    if os.name=='nt':
        wrapper=where/'Lingguan.console.exe'
        if wrapper.exists():client=[wrapper]
    files={p.relative_to(where).as_posix():sha(p) for p in sorted(where.rglob('*')) if p.is_file()}
    (out/'release-sha256.json').write_text(json.dumps(files,indent=2)+'\n')
    if verify:check(client,'release-check')
    return client

def command(client):
    head=[]
    if sys.platform=='linux' and not (os.getenv('DISPLAY') or os.getenv('WAYLAND_DISPLAY')):
        x=exe('xvfb-run')
        if not x:die('NO_DISPLAY: a real graphics surface or Xvfb is required for evidence.')
        head=[x,'-a','-s','-screen 0 1280x720x24']
    return [*head,*client,'--windowed','--resolution','1280x720','--rendering-method','gl_compatibility']

def profile(client,warden=False):
    msg=invoke('live',[*command(client),'--max-fps','60','--quit-after','5600','--',
        '--road-tape','--road-turns','--road-profile',*(['--road-warden'] if warden else [])],timeout=780,
        markers=['ROAD CAPTURE PASS','LOOM WALL samples='],check_godot=True)
    lines=[s for s in msg.splitlines() if s.startswith('LOOM WALL ')]
    print(*lines,sep='\n')
    meta=next(s for s in lines if ' samples=' in s)
    samples=[float(n) for s in msg.splitlines() if s.startswith('LOOM MS ') for n in s.split(' ',3)[3].split(',')]
    metrics=dict(re.findall(r'(\w+)=([.\d]+)',meta))
    if len(samples)!=int(metrics['samples']):die('Missing render intervals; keep live.log.')
    (out/'wall-times.json').write_text(json.dumps({'display':lines[0],'metrics':metrics,
        'measurement':'_Process wall intervals; separate capped run, not MovieWriter or GPU timestamps',
        'interval_ms':samples},indent=2)+'\n')

def compare(lines):
    return [l for l in lines.splitlines() if l.startswith(('ROAD t=','CUT ','RIG t=','HEEL ','TURN ','DANGER ','NEAR ','STEEL ','JADE ','PROMISE ','ANSWER '))]

def warden_film(client):
    if not exe('ffmpeg') or not exe('ffprobe'):die('FFmpeg and FFprobe are required for film.')
    invoke('warden',[*command(client),'--write-movie',out/'warden.avi','--fixed-fps','60',
        '--quit-after','5600','--','--road-tape','--road-turns','--road-warden'],
        timeout=1800,markers=['ROAD CAPTURE PASS'],check_godot=True)
    try:
        runpy.run_path(str(HERE/'warden-film.py'))['make'](out)
    except (ValueError,KeyError,OSError,subprocess.CalledProcessError) as e:
        die(f'WARDEN EVIDENCE INCOMPLETE: {e}; keep the same-build original and logs.')

def filming(client):
    if not exe('ffmpeg') or not exe('ffprobe'):die('FFmpeg and FFprobe are required for film.')
    module=runpy.run_path(str(HERE/'loom-film.py'))
    shots=[('default',[])]
    if opt.compare:
        shots.extend([('low-fx',['--low-fx']),('no-numbers',['--no-numbers']),
            ('bare-taps',['--low-fx','--no-numbers','--road-taps'])])
    # Extra full movies are opt-in; users with little disk space can still
    # check the three decisions headlessly without making additional AVIs.
    if opt.pursuit:shots.append(('pursuit',['--road-pursuit']))
    if opt.market:
        shots.extend([('riposte',['--road-counter']),('plain',['--road-skip'])])
    if opt.outflank:
        shots.extend([('bank-stay',['--road-skip','--road-bank']),
                      ('bank-step',['--road-skip','--road-bank','--road-advance'])])
    truth=None
    for label,params in shots:
        msg=invoke(label,[*command(client),'--write-movie',out/(label+'.avi'),'--fixed-fps','60',
            '--quit-after','5600','--','--road-tape','--road-turns',*params],timeout=1800,
            markers=['ROAD CAPTURE PASS'],check_godot=True)
        if truth is None:truth=compare(msg)
        elif label in ('low-fx','no-numbers') and compare(msg)!=truth:
            die(label+' changed the gameplay trace')
        module['make'](out,label)
    if opt.outflank:module['compare_banks'](out)
    if opt.gait:
        invoke('gait',[*command(client),'--write-movie',out/'gait.avi','--fixed-fps','60',
            '--quit-after','5600','--','--road-tape','--road-gait'],
            timeout=1800,markers=['ROAD CAPTURE PASS'],check_godot=True)
        runpy.run_path(str(HERE/'gait-film.py'))['make'](out)

def main():
    manifest=verify_files()
    try:
        runpy.run_path(str(HERE/'csharp_preflight.py'))['verify'](HERE)
    except ValueError as exc:
        die('CSHARP SOURCE ERROR: '+str(exc))
    if opt.mode=='assets':return
    sdk,engine=locate()
    client=build(sdk,engine)
    if not opt.warden:check(client,'check')
    if opt.export:client=release(engine,verify=not opt.warden)
    mode='export' if opt.export else 'editor'
    receipt={'manifest_sha256':manifest,'run':mode,'route':'FrostRoad.tscn','capture':'scripted inputs' if opt.mode=='film' else None}
    (out/'origin.json').write_text(json.dumps(receipt,indent=2)+'\n')
    if opt.mode=='play':
        sys.exit(subprocess.call([str(x) for x in client],cwd=HERE))
    if opt.warden:
        # Motion evidence and real-device timing use independent runs. Don't
        # suppress native footage if the device timing run fails later.
        failures=[]
        for step,run in [('motion',lambda:warden_film(client)),
                         ('device_timing',lambda:profile(client,warden=True)),
                         ('full_regression',lambda:check(client,'release-check' if opt.export else 'check'))]:
            try:
                run()
            except SystemExit as e:
                failures.append([step,e.code])
        (out/'warden-runs.json').write_text(json.dumps({'failed':failures},indent=2)+'\n')
        if failures:die('Incomplete Warden verification: '+str(failures))
    else:
        if opt.mode in ('profile','film'):profile(client)
        if opt.mode=='film':filming(client)
    print('Evidence folder:',out,' | ',mode,' | independent visual review still required')

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('mode',choices=['check','assets','play','profile','film'])
    ap.add_argument('--sdk',default=os.getenv('DOTNET_EXE'))
    ap.add_argument('--engine',default=os.getenv('GODOT_MONO'))
    ap.add_argument('--export',action='store_true',help='require installed native export templates; retest the exported game')
    ap.add_argument('--compare',action='store_true',help='also render FX-off, numbers-off and bare-tap clips')
    ap.add_argument('--outflank',action='store_true',help='also film paired skip routes: stand vs sidestep before E')
    ap.add_argument('--gait',action='store_true',help='record a full Road and extract native-rate foot close-ups')
    ap.add_argument('--warden',action='store_true',help='record a dedicated native Warden take, independent of the all-role gait film')
    ap.add_argument('--pursuit',action='store_true',help='also film a natural player retreat and the General approaching')
    ap.add_argument('--market',action='store_true',help='also film separate dodge-jade and no-purchase runs')
    ap.add_argument('--out',type=Path)
    opt=ap.parse_args()
    if opt.warden and (opt.mode!='film' or any((opt.gait,opt.compare,opt.outflank,opt.pursuit,opt.market))):
        ap.error('--warden requires film, and is separate from other film variants')
    out=(opt.out or HERE.parent/('AF31-warden-check-'+time.strftime('%Y%m%d-%H%M%S'))).resolve()
    if opt.mode!='assets':
        if out==HERE or HERE in out.parents or (out.exists() and any(out.iterdir())):
            die('Use an empty output directory outside the project')
        out.mkdir(parents=True,exist_ok=True)
        if os.name!='nt':
            os.environ['XDG_DATA_HOME']=str(out/'appdata')
            Path(os.environ['XDG_DATA_HOME']).mkdir(exist_ok=True)
    main()
