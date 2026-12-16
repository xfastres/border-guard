"""Extract only the live General's real steps. Requires native Godot movie + witness."""
import json
import math
from pathlib import Path
import runpy
import subprocess

gait = runpy.run_path(str(Path(__file__).with_name('gait-film.py')))
need, probe, rows, sha, close_track, even_clip, episodes = (
    gait[key] for key in ('need','probe','rows','sha','close_track','even_clip','episodes'))

def pair(text):
    xy=tuple(map(float,text.split('/')))
    need(len(xy)==2 and all(math.isfinite(v) for v in xy),'Missing finite foot coordinate')
    return xy

def pins(samples):
    drift=[]
    hold=[]
    intent=0
    for previous,current in zip(samples,samples[1:]):
        a,b=previous['world'].split(':'),current['world'].split(':')
        need(len(a)==len(b)==2,'Need two independent world-space boots')
        left,right=map(pair,a)
        next_left,next_right=map(pair,b)
        valid=int(previous['load']) & int(current['load'])
        if valid&1:drift.append(math.dist(left,next_left))
        if valid&2:drift.append(math.dist(right,next_right))
        if (left,right)==(next_left,next_right):hold.append(int(current['t']))
        intent+=1
    return {'held_support_pairs':len(drift),'max_support_displacement_px_at_720':max(drift,default=None),
            'both_world_foot_samples_held_while_moving':hold,'moving_pairs':intent}

def digests(file,interval=None):
    cmd=['ffmpeg','-nostdin','-v','error','-xerror','-i',str(file),'-an','-map','0:v:0']
    if interval:
        start,end=interval
        cmd+=['-vf',f'trim=start_frame={start}:end_frame={end},setpts=PTS-STARTPTS']
    text=subprocess.check_output(cmd+['-fps_mode','passthrough','-threads','1','-f','framemd5','-']).decode()
    return [s.rsplit(',',1)[-1].strip() for s in text.splitlines() if s and not s.startswith('#')]

def duplicates(file,first,last,raw=False):
    frames=digests(file,(first,last) if raw else None)
    need(len(frames)==last-first,'Missing or extra decoded frames')
    return [first+i for i in range(1,len(frames)) if frames[i]==frames[i-1]]

def assess(text,timeline,src):
    # Existing actor and true voluntary velocity; the ordinary all-role
    # montage and its required cast of enemies are intentionally not used.
    filtered=[line for line in text if line.startswith('GAIT ') and 'role=General ' in line]
    candidates,best=episodes(filtered)
    pick=candidates.get('General')
    if pick is None:return None,{'best_trial_score':best.get('General'),'error':'no two-cycle visible General walk'}
    sampled=pick['samples']
    ticks=[int(r['t']) for r in sampled]
    need(ticks==list(range(ticks[0],ticks[-1]+1)),'A walking window has missing ticks')
    need(len(timeline)==len({int(row['t']) for row in timeline}),'Duplicated render ticks')
    frame={int(row['t']):i for i,row in enumerate(timeline)}
    need(ticks[0] in frame and ticks[-1] in frame,'GAIT witness is not aligned to MovieWriter')
    start,end=frame[ticks[0]],frame[ticks[-1]]+1
    need(0<=start<end<=src['frames'] and end-start==len(sampled),'Foot window contains non-contiguous frames')
    pts=[pair(p) for r in sampled for p in r['feet'].split(':')]
    xs,ys=zip(*pts)
    need(all(0<x<1 and 0<y<1 for x,y in pts),'An actual shoe was off-screen')
    stats=pins(sampled)
    x,w=even_clip(min(xs),max(xs),src['width'],86,448)
    y,h=even_clip(min(ys)-.105,max(ys),src['height'],54,310)
    pace=[float(r['pace']) for r in sampled]
    proof={'frames_zero_based_half_open':[start,end],'actor':pick['actor'],
           'lead_changes':pick['score'][0],'pace_mps':[min(pace),max(pace)],
           'crop_x_y_w_h':[x,y,w,h],'fixed_world_support':stats,
           'measure':'real deployed shoe pins; two consecutive frames beyond lead dead band; no reversal counted'}
    return sampled,proof

def make(folder):
    raw,log=(folder/'warden.avi',folder/'warden.log')
    text=log.read_text(encoding='utf-8',errors='replace').splitlines()
    need(any('LOOM AF31-warden ' in row for row in text),'Use the same dedicated source build and actual footage')
    need(any('ROAD CAPTURE PASS' in row for row in text),'Frost Road did not finish normally; retain its raw files')
    src=probe(raw)
    trace=list(rows(text,'RIG'))
    need(abs(src['frames']-len(trace))<=1,'Movie and game tick counts disagree')
    receipt={'native_movie_capture':src,'outcome':'not accepted',
             'device_frame_time':'measured independently in wall-times.json; native video PTS not a device timing result',
             'sha256':{raw.name:sha(raw),log.name:sha(log)}}
    report=folder/'warden-proof.json'
    def save():
        report.write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf8')
    save()
    base=['ffmpeg','-nostdin','-v','error','-xerror','-n','-i',str(raw)]
    enc=['-c:v','libx264','-threads','3','-preset','veryfast','-crf','15',
         '-pix_fmt','yuv420p','-fps_mode','passthrough','-video_track_timescale','60000','-c:a','aac',
         '-b:a','192k','-movflags','+faststart']
    original=folder/'warden-full.mp4'
    full_temp=folder/'warden-full-tmp.mp4'
    subprocess.run(base+['-map','0:v:0','-map','0:a:0']+enc+[str(full_temp)],check=True)
    receipt['full_mux']=close_track(full_temp,original,src['frames'])
    full_temp.unlink()
    receipt['full_unedited']=probe(original)
    need(receipt['full_unedited']['frames']==src['frames'],'Full game video length changed')
    receipt['sha256'][original.name]=sha(original)
    save()

    try:
        samples,proof=assess(text,trace,src)
        receipt['foot_detail']=proof
        save()
        need(samples is not None,proof.get('error','missing Warden sequence'))
        start,end=proof['frames_zero_based_half_open']
        stats=proof['fixed_world_support']
        need(stats['held_support_pairs']>=24 and stats['max_support_displacement_px_at_720']<=.12,
             'A loaded Warden foot drifted, or too few contact pairs were observed')
        need(not stats['both_world_foot_samples_held_while_moving'],'Both shoe samples froze during travel')

        context_start=max(0,min(start-45,src['frames']-900))
        context_end=context_start+900
        need(context_start<=start<end<=context_end and context_end<=src['frames'],
             'No unbroken 15 s interval covers the original walking frames')
        context,receipt['context_mux']=gait['helpers']['encode_walk'](
            folder,'warden',base,enc,src,context_start,context_end)
        receipt['context_source_frames_zero_based_half_open']=[context_start,context_end]
        receipt['continuous_15s']=probe(context)
        receipt['sha256'][context.name]=sha(context)
        x,y,w,h=proof['crop_x_y_w_h']
        s,t=[round(f*src['audio_rate']/60) for f in (start,end)]
        crop=folder/'warden-feet.mp4'
        feet_temp=folder/'warden-feet-tmp.mp4'
        subprocess.run(base+['-vf',f'trim=start_frame={start}:end_frame={end},setpts=PTS-STARTPTS,crop={w}:{h}:{x}:{y}',
            '-af',f'atrim=start_sample={s}:end_sample={t},asetpts=PTS-STARTPTS']+enc+[str(feet_temp)],check=True)
        receipt['feet_mux']=close_track(feet_temp,crop,end-start)
        feet_temp.unlink()
        receipt['feet_crop']=probe(crop,(w,h))
        receipt['sha256'][crop.name]=sha(crop)
        proof['exact_duplicate_source_frames_while_walking']=duplicates(raw,start,end,raw=True)
        proof['exact_duplicate_crop_frames_while_walking']=duplicates(crop,start,end)
        save()
        need(not proof['exact_duplicate_source_frames_while_walking'] and
             not proof['exact_duplicate_crop_frames_while_walking'],
             'Duplicate decoded frames in the moving source or crop')
    except Exception as e:
        receipt['failure']=str(e)
        save()
        raise
    receipt['outcome']='motion evidence found; independent live visual review still required'
    save()
    print('WARDEN CAPTURE: matched 60 Hz source and shoe crop; check the original at speed')
