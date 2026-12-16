"""Verify the playable FrostRoad campaign locally with Godot 4.7.2 .NET.

python3 verify-campaign.py check
python3 verify-campaign.py film --school storm --compare

check (default) runs the old regression, 30-battle progression fixture and
three live openings under the headless driver, never the player's save.
film also requires a graphics surface + ffmpeg/ffprobe. It records one
continuous 15 s opening; --compare adds reduced-FX and hidden-number takes.
MovieWriter timestamps are not performance evidence. Inspect the independent
wall-clock run and the actual video before passing either gate.
"""
import argparse, hashlib, importlib.util, json, math, os, re, runpy, shutil, subprocess, time
from pathlib import Path
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
SCHOOLS = ('jade','storm','lantern')
VARIANTS = {'normal': [], 'low-fx': ['--low-fx'], 'no-numbers': ['--no-numbers']}
SEED, TICKS = 6121, 900
movie = runpy.run_path(str(HERE/'loom-film.py'))
need, rows, sha = (movie[key] for key in ('need','rows','sha'))


def clean(log):
    bad = re.search(r'(?mi)^\s*(?:(?:SCRIPT |SHADER )?ERROR:|FATAL:|Unhandled exception|WARNING:.*(?:leak|still in use)).*$',log)
    if bad:
        raise ValueError(bad[0].strip())


def identity():
    project = ElementTree.parse(HERE/'Lingguan.csproj').getroot()
    need(project.get('Sdk') == 'Godot.NET.Sdk/4.7.2' and
         project.findtext('.//TargetFramework') == 'net8.0', 'Wrong Godot SDK / framework')
    need('run/main_scene="res://FrostRoad.tscn"' in (HERE/'project.godot').read_text(encoding='utf8').splitlines()
         and 'FrostRoad = true' in (HERE/'FrostRoad.tscn').read_text(encoding='utf8').splitlines(),
         'Project does not start the FrostRoad campaign')


def read_opening(log,school):
    """A fixture, legacy --road-tape or selected-but-unused school must fail."""
    clean(log)
    lines = log.splitlines()
    trail = list(rows(lines,'CAMPAIGN'))
    need(trail and all(x.get('seed') == str(SEED) for x in trail), 'Wrong campaign or seed')
    stages = [(x['event'],x['stage']) for x in trail if x['event'] in ('fight','offer','chosen')]
    need(stages[:3] == [('fight','Watch'),('offer','Bargain'),('chosen','Approach')]
         and ('fight','Escort') in stages and any(x['event']=='contact' for x in trail),
         'Missing real fights, encounter contact, or first reward')
    ticks = [int(x['t']) for x in trail]
    need(ticks[0] == 0 and ticks[-1] == TICKS and ticks == sorted(ticks)
         and trail[-1]['event']=='recording-end'
         and sum(x['event']=='recording-end' for x in trail)==1,'Wrong route termination')
    choices = list(rows(lines,'BLOOM'))
    pick = str(SCHOOLS.index(school))
    need(choices and choices[0].get('battle')=='1' and choices[0].get('choice')==school.title()
         and any(x.get('school')==pick for x in rows(lines,'BLOOM-CONTACT')),
         'Opening build was not used')
    summaries = list(rows(lines,'PILGRIM'))
    need(len(summaries)==1,'Missing or repeated pilot receipt')
    summary = summaries[0]
    phases = [int(summary[k]) for k in ('fight','walk','menus')]
    need(summary['school']==pick and summary['style']=='Precise' and summary['seed']==str(SEED)
         and summary['battle']==trail[-1]['battle'] and int(summary['battle'])>=2
         and min(phases)>0 and sum(phases)==TICKS, 'Pilot or timing changed')
    draws = list(rows(lines,'DRAW'))
    need(len(draws)==TICKS and all(int(r['t'])==int(r['f'])==i for i,r in enumerate(draws)),
         'Dropped, duplicated, shifted or extra draw')
    events = '\n'.join(s for s in lines if s.startswith(('CAMPAIGN ','PILGRIM ','BLOOM ','BLOOM-CONTACT ','BLOOM-CHAIN ','BLOOM-SKILL ')))
    return {'opening':school.title(), 'ticks':TICKS, 'pilot':summary,
            'events_sha256':hashlib.sha256(events.encode()).hexdigest()},draws


def read_profile(log):
    clean(log)
    lines = log.splitlines()
    display = next((s for s in lines if s.startswith('LOOM WALL renderer=')), '')
    need(re.search(r'\bdisplay=\S+',display) and re.search(r'\brenderer=\S',display)
         and 'headless' not in display.lower() and 'dummy' not in display.lower(),
         'No display: never report headless clock data as rendered frame times')
    meta = next((s for s in lines if s.startswith('LOOM WALL samples=')), '')
    metrics = dict(re.findall(r'(\w+)=([\d.]+)',meta))
    samples = []
    for s in lines:
        if not s.startswith('LOOM MS '):continue
        start,data = s.split(' ',3)[2:]
        need(int(start)==len(samples),'Dropped sample batch')
        samples.extend(map(float,data.split(',')))
    need(len(samples)==int(metrics.get('samples',0))>0 and all(math.isfinite(x) and x>0 for x in samples),
         'Invalid or incomplete wall clock')
    return {'measurement':'Independent capped _Process wall time, not GPU time or MovieWriter',
            'display':display,'metrics':metrics,'intervals_ms':samples,
            'software_device':bool(re.search(r'llvmpipe|swiftshader|software|lavapipe',display,re.I))}


def bootstrap(opts,out):
    # Keep the same checksum, C# escape preflight, restore, import, reference
    # route and optional native export gates as verify-loom.py. No shell parsing.
    spec = importlib.util.spec_from_file_location('lingguan_verify',HERE/'verify-loom.py')
    loom = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(loom)
    loom.out,loom.opt = out,opts
    manifest = loom.verify_files()
    identity()
    runpy.run_path(str(HERE/'csharp_preflight.py'))['verify'](HERE)
    sdk,engine = loom.locate()
    client = loom.build(sdk,engine)
    # Keep installed export templates discoverable, then isolate all playable
    # launches. C# test switches independently suppress lineage/save access.
    native = loom.release(engine,verify=False) if opts.export else None
    (out/'appdata').mkdir()
    os.environ['APPDATA' if os.name=='nt' else 'XDG_DATA_HOME'] = str(out/'appdata')
    loom.check(client,'reference-road')
    if native:
        client=native
        loom.check(client,'release-check')
    return loom,client,manifest


def encode(out,tag,draws):
    raw,joined,final = (out/(tag+s) for s in ('.avi','.joined.mp4','.mp4'))
    src = movie['probe'](raw)
    need(src['frames']==TICKS,'MovieWriter did not produce 900 frames; keep the original')
    subprocess.run(['ffmpeg','-nostdin','-v','error','-xerror','-n','-i',str(raw),
        '-map','0:v:0','-map','0:a:0','-c:v','libx264','-threads','3','-preset','veryfast',
        '-crf','15','-pix_fmt','yuv420p','-fps_mode','passthrough','-video_track_timescale','60000',
        '-c:a','aac','-b:a','192k','-movflags','+faststart',str(joined)],check=True)
    mux = movie['close_track'](joined,final,TICKS)
    dst = movie['probe'](final)
    need(dst['frames']==TICKS and src['audio_rate']==dst['audio_rate'],'Encoded track changed')
    joined.unlink()
    return {'source':src, 'encoded':dst, 'mux':mux,
            'sha256':{f.name:sha(f) for f in (raw,final)},
            'raw_repeats':movie['repeats'](raw,draws,range(TICKS)),
            'mp4_repeats':movie['repeats'](final,draws,range(TICKS))}


def main(opts):
    out = opts.out.expanduser().resolve()
    need(not out.is_relative_to(HERE) and (not out.exists() or out.is_dir() and not any(out.iterdir())),
         'Use a fresh output directory outside the project')
    out.mkdir(parents=True,exist_ok=True)
    loom,client,manifest = bootstrap(opts,out)
    binary = out/'release-sha256.json' if opts.export else HERE/'.godot/mono/temp/bin/Debug/Lingguan.dll'
    info = {'manifest_sha256':manifest,'scene':'FrostRoad.tscn','seed':SEED,
            'source':'export' if opts.export else 'editor','code_sha256':sha(binary),
            'fingerprint':binary.name,'headless':{},'movies':{},'wall':{},
            'fixture':'30-battle progression using scripted clears. Not a played run.',
            'visual_verdict':'unreviewed','status':'incomplete'}
    def save():
        (out/'campaign.json').write_text(json.dumps(info,indent=2)+'\n',encoding='utf8')
    save()
    clean(loom.invoke('campaign-check',[*client,'--headless','--quit-after','180','--','--campaign-check'],
          timeout=360,markers=['CAMPAIGN PASS route-fixture 30 battles / 29 rewards / 2 safe crossings']))
    def tape(school,variant):
        return ['--','--campaign-tape',f'--campaign-frames={TICKS}',f'--campaign-seed={SEED}',
                '--campaign-school='+school,*VARIANTS[variant]]
    def take(school,variant,film):
        tag = ('film-' if film else 'logic-')+school+'-'+variant
        args = [*loom.command(client),'--write-movie',out/(tag+'.avi')] if film else [*client,'--headless']
        log = loom.invoke(tag,[*args,'--fixed-fps','60','--quit-after','5600',*tape(school,variant)],timeout=1800)
        proof,draws = read_opening(log,school)
        ref = info['headless'].get('logic-'+school+'-normal')
        need(not ref or ref['events_sha256']==proof['events_sha256'],tag+': event trace changed')
        proof['log_sha256']=sha(out/(tag+'.log'))
        proof['switches']=VARIANTS[variant]
        if film:
            proof.update(encode(out,tag,draws))
            info['movies'][tag]=proof
        else:info['headless'][tag]=proof
        save()
        if film:
            for key in ('raw_repeats','mp4_repeats'):
                result=proof[key]
                need(result['moving_pairs']>0 and not result['same_pixel_frames'] and not result['held_pose_samples'],
                     tag+': frozen active frames; inspect campaign.json')
    for school in SCHOOLS:take(school,'normal',False)
    for variant in ('low-fx','no-numbers'):take(opts.school,variant,False)
    info['status']='headless checks passed; no rendering claim'
    save()
    if opts.mode=='film':
        need(shutil.which('ffmpeg') and shutil.which('ffprobe'),'Film requires ffmpeg and ffprobe')
        for variant in VARIANTS if opts.compare else ('normal',):
            take(opts.school,variant,True)
            tag='wall-'+opts.school+'-'+variant
            log=loom.invoke(tag,[*loom.command(client),'--max-fps','60','--quit-after','5600',
                *tape(opts.school,variant),'--road-profile'],timeout=600,markers=['event=recording-end','PILGRIM '])
            events=list(rows(log.splitlines(),'CAMPAIGN'))
            need(events and events[-1].get('event')=='recording-end'
                 and events[-1]['t']==str(TICKS) and events[-1]['seed']==str(SEED)
                 and list(rows(log.splitlines(),'PILGRIM'))==[info['movies']['film-'+opts.school+'-'+variant]['pilot']],
                 tag+': different run or early exit')
            info['wall'][tag]=read_profile(log)
            save()
        info['status']='movie and wall samples recorded; frame-time and visual verdict still required'
        save()
    print(info['status'],out/'campaign.json',flush=True)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('mode',nargs='?',choices=('check','film'),default='check')
    parser.add_argument('--engine',default=os.getenv('GODOT_MONO'))
    parser.add_argument('--sdk',default=os.getenv('DOTNET_EXE'))
    parser.add_argument('--out',type=Path,default=HERE.parent/('campaign-'+time.strftime('%Y%m%d-%H%M%S')))
    parser.add_argument('--school',choices=SCHOOLS,default='storm')
    parser.add_argument('--export',action='store_true',help='also test a native export; requires installed templates')
    parser.add_argument('--compare',action='store_true',help='film reduced-FX and hidden-number runs too')
    options=parser.parse_args()
    if options.compare and options.mode!='film':parser.error('--compare requires film')
    try:main(options)
    except (ValueError,KeyError,OSError,StopIteration,ElementTree.ParseError,subprocess.CalledProcessError) as exc:
        raise SystemExit('Campaign evidence incomplete: '+str(exc))
