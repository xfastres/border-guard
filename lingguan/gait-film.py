"""Native footstep evidence from one real recorded Frost Road game.

Keep the source; the close-ups are spatial crops at native 60fps. No
time-stretch, frame interpolation, altered positions, or demo-only scene.
"""
import argparse,json,math,re,runpy,subprocess
from collections import defaultdict
from pathlib import Path
helpers=runpy.run_path(str(Path(__file__).with_name('loom-film.py')))
need,probe,rows,sha,close_track=(helpers[x] for x in ('need','probe','rows','sha','close_track'))
def on_same_heading(a,b):
    ax,az=float(a['dx']),float(a['dz'])
    bx,bz=float(b['dx']),float(b['dz'])
    denom=math.hypot(ax,az)*math.hypot(bx,bz)
    return denom>.00001 and (ax*bx+az*bz)/denom>=.84

def episodes(lines):
    by=defaultdict(list)
    for x in rows(lines,'GAIT'):
        role=x['role']; k=(role,x['id'],x['stage'],x['face'] if role=='Hero' else '')
        crop = .08<float(x['x'])<.92 and .07<float(x['y'])<.87
        healthy=x['clip']==('hover' if role=='Mage' else 'run') and .35<float(x['pace'])<27
        if crop and healthy:by[k].append(x)
    candidates={}
    failures={}
    for key,samples in by.items():
        role,_,_,face=key
        label=f'Hero-{face}' if face else role
        requests=defaultdict(list)
        seq=[]
        start=0
        for row in samples:
            if seq and (int(row['t'])!=int(seq[-1]['t'])+1 or
                        not on_same_heading(row,seq[0]) or not on_same_heading(row,seq[-1])):
                requests[start]=seq;seq=[]
            if not seq:start=int(row['t'])
            seq.append(row)
        if seq:requests[start]=seq
        for run in requests.values():
            # Limit each clip to 2.8 s; consider more than its first torque.
            count=min(len(run),168)
            if count<50:continue
            for jump in range(0,len(run)-count+1,max(1,count//5)):
                sample=run[jump:jump+count]
                last=0;potential=0;dwell=0;opposites=0;air_a=air_b=False;loaded=0
                for row in sample:
                    lead=float(row['lead'])
                    now=int(lead>2.65)-int(lead< -2.65)
                    # Hysteresis around the pass point; only confirm
                    # a new lead after it persists two actual source frames.
                    if now and now==potential:dwell+=1
                    else:potential=now;dwell=1
                    if now and dwell>=2 and now!=last:
                        if last:opposites+=1
                        last=now
                    mask=int(row['load'])
                    if role=='Wolf':left,right=bool(mask&9),bool(mask&6)
                    else:left,right=bool(mask&1),bool(mask&2)
                    air_a|=left and not right;air_b|=right and not left
                    loaded+=mask!=0
                if role=='Mage':
                    score=(1,0,count)
                    accepted=count>=56 and all(not int(r['load']) and not r.get('feet') and float(r['air'])>11 for r in sample)
                else:
                    score=(opposites,int(air_a)+int(air_b),count)
                    # >=4 full changes at normal speed. Natural flight phases
                    # are short and only relevant to Hero, not to all units.
                    accepted=opposites>=4 and air_a and air_b and loaded>=count*.71
                failures[label]=max(failures.get(label,(0,0,0)),score)
                if accepted and (label not in candidates or score>candidates[label]['score']):
                    candidates[label]={'score':score,'samples':sample,'actor':key}
    return candidates,failures

def even_clip(lo,hi,dimension,pad,least):
    a=math.floor(lo*dimension)-pad;b=math.ceil(hi*dimension)+pad
    width=min(dimension,max(least,b-a))&~1
    left=max(0,min(dimension-width,((a+b-width)//2)&~1))
    return left,width

def sample_context(segments,length):
    """Fit accepted full-speed windows into 900 unique native source frames."""
    need(length>=900 and segments,'Not enough original frames for the context edit')
    def union():
        merged=[]
        for s,t in sorted(segments):
            if merged and s<=merged[-1][1]:
                merged[-1][1]=max(t,merged[-1][1])
            else:merged.append([s,t])
        return merged
    accepted=[x[:] for x in segments];accepted=sorted(accepted)
    n=0
    while True:
        merged=union()
        total=sum(t-s for s,t in merged)
        need(total<=900,'Five gait intervals do not fit this 15 s context edit')
        if total==900:break
        index=n//2%len(segments)
        if n%2:
            segments[index][1]=min(length,segments[index][1]+1)
        else:
            segments[index][0]=max(0,segments[index][0]-1)
        n+=1
        need(n<=2*length*len(segments),'No additional source frames')
    need(all(any(s<=x and y<=t for s,t in merged) for x,y in accepted),
         'The context edit removed part of a measured stride')
    return merged

def make(folder,allow_partial=False):
    raw=folder/'gait.avi';txt=folder/'gait.log'
    text=txt.read_text(encoding='utf-8',errors='replace').splitlines()
    need(any('LOOM AF31-warden ' in r for r in text),'wrong source build for foot review')
    need(any('ROAD CAPTURE PASS' in r for r in text),'formal run did not finish')
    src=probe(raw)
    data,missing=episodes(text)
    required={'Hero-Up','Hero-Down','Hero-Left','Hero-Right','Soldier','Wolf','Mage','General'}
    gaps=sorted(required-data.keys())
    timeline=list(rows(text,'RIG'))
    need(abs(src['frames']-len(timeline))<=1,'movie does not match the live tick trace')
    lookup={int(x['t']):j for j,x in enumerate(timeline)}
    need(len(lookup)==len(timeline),'duplicate render tick')
    rec={'source':src,'mode':'native 60fps gameplay, scripted ordinary input, temporal trim and spatial crop only',
         'missing':gaps,'best_without_approval':missing,'segments':{},'sha256':{'raw':sha(raw),'log':sha(txt)}}
    (folder/'gait-proof.json').write_text(json.dumps(rec,indent=2)+'\n')
    ff=['ffmpeg','-v','error','-nostdin','-xerror','-n','-i',str(raw)]
    enc=['-c:v','libx264','-threads','3','-preset','veryfast','-crf','15',
         '-pix_fmt','yuv420p','-fps_mode','passthrough','-video_track_timescale','60000',
         '-c:a','aac','-b:a','192k','-movflags','+faststart']
    def finish(result,first,last,extra=None,dimensions=(1280,720)):
        start=round(first*src['audio_rate']/60)
        end=round(last*src['audio_rate']/60)
        args=ff+['-vf',f'trim=start_frame={first}:end_frame={last},setpts=PTS-STARTPTS'+(','+extra if extra else ''),
                 '-af',f'atrim=start_sample={start}:end_sample={end},asetpts=PTS-STARTPTS']+enc+[str(result)]
        subprocess.run(args,check=True)
        p=probe(result,dimensions)
        need(p['frames']==last-first,'output inserted, dropped or retimed frames')
        return p
    finish(folder/'gait-full.mp4',0,src['frames'])
    width,height=src['width'],src['height']
    for label,item in sorted(data.items()):
        sample=item['samples']
        first,last=lookup[int(sample[0]['t'])],lookup[int(sample[-1]['t'])]+1
        need(0<=first<last<=src['frames'] and last-first==len(sample),'missing continuous proof frames')
        centers=[(float(r['x']),float(r['y'])) for r in sample]
        feet=[tuple(map(float,p.split('/'))) for r in sample if r.get('feet') for p in r['feet'].split(':')]
        xs,ys=zip(*(centers+feet))
        x,w=even_clip(min(xs),max(xs),width,62,416)
        # Include toes and floor with some outfit above; keep most of the
        # frame for the actual visible pin swaps rather than the top HUD.
        y,h=even_clip(min(ys)-.10,max(ys),height,29,288)
        target=folder/f'gait-{label}.mp4'
        rec['segments'][label]={'crop':[x,y,w,h],'frames':[first,last],
            'lead_swaps':None if label=='Mage' else item['score'][0],'actor':item['actor'],
            'pace_mps':[min(float(r['pace']) for r in sample),max(float(r['pace']) for r in sample)],
            'measure':('hover elevation only; no feet' if label=='Mage' else
                'source sole pairs; stable heading; 2-frame confirmation outside the equal-lead band'),
            'hover_source_pixels':[min(float(r['air']) for r in sample),max(float(r['air']) for r in sample)] if label=='Mage' else None,
            'info':finish(target,first,last,f'crop={w}:{h}:{x}:{y}',(w,h)),'sha256':sha(target)}
    labels=['Soldier','Wolf','Mage','General']
    hero=[name for name in rec['segments'] if name.startswith('Hero-')]
    if hero and all(k in rec['segments'] for k in labels):
        # Retain every accepted enemy window, plus the strongest hero run.
        # The remaining three hero directions keep their own close-ups.
        one=max(hero,key=lambda key:data[key]['score'])
        labels.append(one)
        windows=sample_context([rec['segments'][k]['frames'][:] for k in labels],src['frames'])
        take='+'.join(f'between(n,{s},{t-1})' for s,t in windows)
        filters=[f"[0:v]select='{take}',settb=expr=1/60,setpts=N[v]"]
        audio=[]
        for i,(s,t) in enumerate(windows):
            a,b=[round(x*src['audio_rate']/60) for x in (s,t)]
            filters.append(f'[0:a]atrim=start_sample={a}:end_sample={b},asetpts=PTS-STARTPTS[a{i}]')
            audio.append(f'[a{i}]')
        expr=';'.join(filters)+';'+''.join(audio)+f'concat=n={len(windows)}:v=0:a=1[a]'
        joined=folder/'gait-context-join.mp4'
        context=folder/'gait-context-15s.mp4'
        subprocess.run(ff+['-filter_complex_threads','1','-filter_complex',expr,
                           '-map','[v]','-map','[a]']+enc+[str(joined)],check=True)
        mux=close_track(joined,context)
        final=probe(context)
        need(final['frames']==900,'15 s context edit is not 900 native frames')
        rec['context']={'frames_zero_based_half_open':windows,'roles':labels,'edit':'chronological full-frame excerpts; no time-warp',
                        'proof':final,'sha256':sha(context),'mux':mux}
    (folder/'gait-proof.json').write_text(json.dumps(rec,indent=2)+'\n')
    need(not gaps or allow_partial,'Unverified gait close-ups: '+', '.join(gaps))
    print('Gait capture at native 60 fps; additional independent visual review required. Missing:',gaps)
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path)
    parser.add_argument('--allow-partial',action='store_true')
    args=parser.parse_args()
    make(args.folder,args.allow_partial)
