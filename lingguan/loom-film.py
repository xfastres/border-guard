"""Validate a complete 60 Hz C# Road capture, then cut a 900-frame reel.

Use gait-film.py for separate native 60 fps foot close-ups.
No resampling, time-warp, optical flow, overlays, generated in-betweens,
slow motion, or loss of input evidence. A reel is not a continuous playthrough.
"""
import argparse, hashlib, json, math, re, shutil, subprocess
from fractions import Fraction
from pathlib import Path

def need(value, message):
    if not value:
        raise ValueError(message)

def sha(file):
    h=hashlib.sha256()
    with Path(file).open('rb') as f:
        for chunk in iter(lambda:f.read(1<<20),b''):
            h.update(chunk)
    return h.hexdigest()

def rows(lines, tag):
    for line in lines:
        if line.startswith(tag+' '):
            yield dict(re.findall(r'([a-zA-Z_]+)=([^\s]+)',line))

def pursuit_proof(lines):
    # Additional full-route take only. Walk away on the actual road,
    # then let the General close the gap. Never prescribe an enemy pose.
    tracks=list(rows(lines,'MARCH'))
    start=next((i for i,q in enumerate(tracks) if q['wind']=='1'),-1)
    need(start>=45 and len(tracks)>start+24,'No full approach and settle before the first release')
    support=[]
    changes=0
    for i in range(1,start):
        a,b=tracks[i-1:i+1]
        need(int(b['t'])-int(a['t'])==1 and b['load'] in ('0','1'),'Gap or invalid boot')
        key='a' if b['load']=='0' else 'b'
        drift=math.hypot(*(float(b[key+x])-float(a[key+x]) for x in ('x','y')))
        need(math.isfinite(drift) and drift<.045,'Supporting heel slid before the first windup')
        support.append(drift)
        changes+=int(a['load']!=b['load'])
    need(changes>=3 and max(float(q['air']) for q in tracks[:start])>.55,'No boot transfer')
    need(all(q['wind']=='1' and float(q['air'])==0 for q in tracks[start+15:start+25]),
         'Boots did not settle during the committed tell')
    return {'steps':changes,'planted_ticks':len(support),'max_drift_720':max(support),
            'approach_tick':int(tracks[0]['t']),'first_windup':int(tracks[start]['t'])}

def wake_proof(lines,quiet):
    # Brush snapshots belong to a specific committed contact. A cancellation
    # can leave a release with no strike; it must leave no trail either.
    entries=list(rows(lines,'WAKE'))
    if quiet:
        need(not entries,'Extra blade trail in reduced effects mode')
        return {'mode':'off','strokes':0}
    releases={}
    strikes=[]
    for row in rows(lines,'CUT'):
        index,t=int(row['id']),int(row['t'])
        if row['state']=='release':
            need(index not in releases,'Duplicated trail release')
            releases[index]=t
        elif row['state']=='strike':
            need(index in releases and releases[index]<t,'Strike without a released blade')
            strikes.append((index,t,int(row['rank']),int(row['hits']),t-releases.pop(index)+1))
    need(strikes and len(entries)==len(strikes),'Missing, stale or phantom trail')
    reduced=misses=pins=0
    for entry,(index,t,rank,hits,n) in zip(entries,strikes):
        need(tuple(int(entry[k]) for k in ('id','t','rank','live','pins'))==(index,t,rank,hits,n)
             and 2<=n<=7,'Wrong trail time, stroke, contacts or pin count')
        near=int(entry['thin'])
        length=float(entry['reach'])
        need(near in (0,1) and 1<=rank<=4 and math.isfinite(length) and length>.024
             and abs(float(entry['ms'])-(78,90,67,109)[rank-1])<.05,
             'Invalid blade trail width tier, span or trace length')
        layers=int(entry['bands'])
        need(layers in (1,2) and (layers==1 if near or not hits else
             layers==2 if length>.191 else layers==1 if length<.189 else True),
             'Extra impact strand, or missing paid strike stroke')
        pins+=n
        reduced+=near
        misses+=int(not hits)
    return {'mode':'measured','strokes':len(strikes),'danger':reduced,'misses':misses,'pins':pins}

def sword_audio(lines):
    # One voice event per real release, one dry impact per paid stroke,
    # even when multiple bodies are in reach. Cancelled windups are silent.
    air=('Cross','Rise','Fold','Drop')
    hit=('Hide','Turn','Thrum','Finish')
    act=set(air+hit+('Press','Heavy','Scale'))
    notes=[]
    seals=[]
    for q in rows(lines,'SCORE'):
        if q['cue'] not in act:continue
        if q.get('origin')=='RoadStrike':
            seals.append((int(q['t']),q['cue']))
            continue
        source='PlayAir' if q['cue'] in air+('Press',) else 'PlayContact'
        need(q.get('origin')==source,'Unattributed or misassigned sword voice')
        notes.append(q)
    # Echo and Riposte deliberately reuse a close flick and a rising gust.
    # Never let one of these pay for a missed blade cue at the same tick.
    texture={'Echo':'Turn','Riposte':'Rise'}
    need(seals==[(int(r['t']),texture.get(r['gem'])) for r in rows(lines,'JADE')],
         'Jade sound without its own paid hit or wrong colour')
    active={}
    paid=set()
    impacts=0
    for obs in rows(lines,'STEEL'):
        key=int(obs['t'])
        need(key not in active and obs['heavy'] in ('True','False'),'Invalid physical stroke')
        active[key]=obs
    expected=[]
    releases={}
    closed=set()
    ranks=[0]*4
    for row in rows(lines,'CUT'):
        index,t,rank=int(row['id']),int(row['t']),int(row['rank'])
        need(1<=rank<=4,'Voice with no stroke')
        if row['state']=='wind':continue
        if row['state']=='release':
            need(index not in releases,'Doubled gust')
            releases[index]=(len(expected),rank,t)
            expected.append((t,{air[rank-1],'Press'} if rank==4 else {air[rank-1]}))
            ranks[rank-1]+=1
            continue
        need(row['state']=='strike' and index in releases and index not in closed,'Stray contact cue')
        closed.add(index)
        i,j,draw=releases[index]
        obs=active.pop(t,None)
        need(obs and draw<t and j==rank==int(obs['rank']) and
             int(row['hits'])==int(obs['count'])>=0,'Trigger and blade disagree')
        heavy=obs['heavy']=='True'
        need(not heavy or rank==4,'Power stroke on a light pose')
        expected[i]=(draw,{'Press' if heavy else air[rank-1]})
        if int(row['hits'])>0:
            expected.append((t,{'Heavy' if heavy else hit[rank-1]}))
            paid.add(t)
            impacts+=1
    scales=[]
    actual=[]
    for note in notes:
        tick,voice=int(note['t']),note['cue']
        if voice=='Scale':
            need(tick in paid and tick not in scales,'Armour without a paid strike or repeated')
            scales.append(tick)
        else:
            actual.append((tick,voice))
    need(not active and min(ranks)>0 and impacts>0,'Missing sword voice coverage')
    need(len(expected)==len(actual),'Extra or missing sword cue')
    for (t,legal),(at,voice) in zip(expected,actual):
        need(t==at and voice in legal,'Wrong sword cue or tick: '+str((t,sorted(legal),at,voice)))
    return {'casts_per_rank':ranks,'impacts':impacts,'armour':len(scales),'jade':len(seals),
            'cancel_after_release':len(releases)-len(closed),'source':'simulation note events, not measured playback latency'}

def sound_level(file):
    # Inspect decoded audio too. An AVI with a silent stream is not proof.
    from array import array
    import sys
    pcm=array('h')
    pcm.frombytes(subprocess.check_output(['ffmpeg','-nostdin','-v','error','-i',str(file),
         '-map','0:a:0','-vn','-ac','1','-ar','24000','-f','s16le','-']))
    if sys.byteorder!='little':pcm.byteswap()
    need(len(pcm)>24000,'No usable audio')
    peak=max(abs(min(pcm)),max(pcm))
    power=math.sqrt(sum(x*x for x in pcm)/len(pcm))
    need(power>32 and peak>240,'Decoded audio is silent or nearly silent')
    return {'peak_dBFS':round(20*math.log10(peak/32768),3),
            'rms_dBFS':round(20*math.log10(power/32768),3),
            'clipped_s16':sum(abs(x)>=32767 for x in pcm),
            'note':'24 kHz mono fold-down; check masked effects and device latency by ear.'}

def general_cues(lines):
    # Only the General emits DANGER on the full Road. Pair the original
    # footprint resolution with the committed (not predicted) cast pose.
    hits=list(rows(lines,'DANGER'))
    poses=list(rows(lines,'CAST'))
    need(hits and len(hits)==len(poses),'Missing or repeated boss cast')
    last=-1
    for hit,pose in zip(hits,poses):
        tick=int(hit['t'])
        need(tick>last and tick==int(pose['t']),'Cast and danger disagree on release tick')
        last=tick
        kind={'fan':'cross','disc':'ground'}.get(hit['shape'])
        need(kind and kind==pose['type'],'Cast and warning have different gestures')
        x=float(pose['local'])
        need(abs(x)<=1,'Invalid local heading')
        angles=(1.387-.465*x,) if kind=='ground' else ((.142,) if x>.115 else (2.57,))
        if kind=='cross' and abs(x-.115)<=.000001:
            angles=(.142,2.57) # log rounds the branch boundary
        need(any(abs(float(pose['arc'])-v)<.0006 for v in angles),
             'Cast was not in the contact pose at damage evaluation')
    return poses

def trade_proof(lines,expected=None):
    # One real purchase (or skip). The extra input tracks deliberately differ
    # after the stall, so compare money and actual release events, not final HP.
    route=[v for v in rows(lines,'ROAD') if 'event' in v]
    def one(names):
        group=[v for v in route if v['event'] in names]
        need(len(group)==1,'Missing or duplicate '+str(names))
        return group[0]
    camp=one(('camp',))
    choice=one(('bought','skip'))
    escort=one(('escort',))
    victory=one(('victory',))
    gem=choice['build']
    rules={'Echo':(16,54,1,'echo'),'Riposte':(14,84,2,'counter'),'None':(0,0,0,None)}
    need(gem in rules and (expected is None or gem==expected),'Wrong jade was actually worn')
    cost,amount,kind,trigger=rules[gem]
    def money(row):return int(row['silver']),int(row['spent'])
    need(int(camp['t'])<int(choice['t'])<int(escort['t'])<int(victory['t']),
         'Not an in-order merchant choice')
    need(money(camp)==(20,0) and money(choice)==money(escort)==(20-cost,cost)
         and money(victory)==(52-cost,cost),'Merchant price or silver conservation failed')
    need((choice['event']=='skip')==(gem=='None') and camp['build']=='None' and
         escort['build']==victory['build']==gem, 'Purchase, binding and settlement disagree')
    bills=list(rows(lines,'JADE'))
    claims=[r for r in route if r['event'] in ('echo','counter')]
    marks=list(rows(lines,'PROMISE'))
    saves=list(rows(lines,'ANSWER'))
    primed=[int(r['t']) for r in route if r['event']=='echo-primed']
    need([int(k['t']) for k in marks]==primed,'Counterfeit (or missing) echo preparation')
    need((gem=='Echo' or not marks) and (gem=='Riposte' or not saves),'Trigger from the wrong item')
    need(len(bills)==len(claims)==int(victory['proc']) and bool(bills)==bool(cost),
         'Missing or extra paid response')
    if gem=='Riposte':need(len(saves)==len(bills),'Dodge and reaction counts differ')
    low,high=int(escort['t']),int(victory['t'])
    last=-1
    for i,(hit,claim) in enumerate(zip(bills,claims)):
        tick=int(hit['t'])
        need(low<=tick<=high and last<tick and int(claim['t'])==tick
             and trigger==claim['event'] and gem==hit['gem']==claim['build']
             and int(hit['count'])==i+1==int(claim['proc'])
             and int(hit['kind'])==kind and int(hit['dealt'])==amount,
             'Jade impact, injury and route record disagree')
        if gem=='Echo':
            # A mark can expire harmlessly when another stroke kills its target.
            ready=[r for r in marks if int(r['t'])<tick]
            need(ready and ready[-1]['ord']==hit['ord'] and tick-int(ready[-1]['t'])==14,
                 'Late, early or transferred echo')
        else:
            guard=saves[i]
            need(int(guard['t'])==tick and guard['ord']==hit['ord'] and
                 guard['source']=='Dodge' and guard['inside']=='True','False dodge credit')
        last=tick
    return {'jade':gem,'cost':cost,'silver_after':money(choice)[0],
            'first_payoff':int(bills[0]['t']) if bills else None,'impacts':bills}

def rain_proof(lines,low):
    # One skill input, one guard witness; only damage emitted by this E can
    # choose the digest window. An empty cast must never acquire a victim.
    use=[r for r in rows(lines,'ROAD') if r.get('event')=='skill']
    paid=list(rows(lines,'RAIN-HIT'))
    shown=list(rows(lines,'RAIN-CAST'))
    need(use and len(shown)==len(use),'Missing or extra ward receipt')
    count=0
    first=None
    witnesses=[]
    previous=-1
    for n,(event,seal) in enumerate(zip(use,shown),1):
        tick=int(event['t'])
        need(tick>previous and tick==int(seal['t']) and int(event['casts'])==int(seal['cast'])==n,
             'Unpaired cast or stale ward')
        previous=tick
        need(seal['guard']=='True' and seal['low']==str(low),'Missing guard or wrong FX path')
        hit=[r for r in paid if int(r['cast'])==n]
        ids=[int(r['ord']) for r in hit]
        need(len(ids)==len(set(ids))==int(seal['hits']) and all(i>=0 for i in ids),
             'Missing or repeated E hit')
        credits=0
        for tap in hit:
            value=int(tap['paid'])
            need(int(tap['t'])==tick and int(tap['dealt'])==128 and 0<value<=128,
                 'Delayed or invented E recipient')
            need(tap['fatal'] in ('True','False') and (value==128 or tap['fatal']=='True'),
                 'Rejected overkill receipt')
            credits+=value
        need(int(seal['paid'])==credits,'E credit disagrees with actual damage')
        count+=len(ids)
        if ids and first is None:first=tick
        witnesses.append(dict(tick=tick,ids=ids,life_lost=credits))
    need(count==len(paid) and first is not None,'Unbound E trigger or no paid E hit to inspect')
    return dict(first=first,casts=witnesses)

def route_nudge(lines,advance):
    # Route evidence, not a check-only stage. Data is emitted AFTER Step.
    route=list(rows(lines,'ROAD'))
    marks=[r for r in route if r.get('event')=='escort']
    branch=[r for r in route if r.get('event') in ('bought','skip')]
    need(len(marks)==len(branch)==1 and branch[0]['event']=='skip'
         and int(marks[0]['kills'])==5 and int(marks[0]['casts'])==0,
         'Outflank A/B must save E and decline the same offer')
    start=int(marks[0]['t'])
    seq=list(rows(lines,'BANK'))
    need(len(seq)==63,'Missing outflank ticks')
    prev=None
    for n,step in enumerate(seq,1):
        need(int(step['n'])==n and int(step['t'])==start+n and
             int(step['walk'])==int(advance and 40<=n<=55) and
             int(step['key'])==(4 if n==63 else 0),'Incorrect approach input or tick')
        point=(float(step['x']),float(step['z']))
        need(all(math.isfinite(v) for v in point) and
             (prev is None or math.dist(prev,point)<.110),'Unreachable squad entry')
        need(int(step['left'])==(int(not advance) if n==63 else 5),'Unexpected casualties')
        prev=point
    dx=float(seq[-1]['x'])-float(seq[38]['x'])
    need(1.28<dx<2.0 if advance else abs(dx)<.012,'Walk was not reflected in the hero pose')
    hits=[r for r in rows(lines,'RAIN-HIT') if int(r['cast'])==1]
    expected={0,2,3,4}|({1} if advance else set())
    need(len(hits)==len(expected) and {int(r['ord']) for r in hits}==expected and
         all(int(r['t'])==start+63 and r['fatal']=='True' for r in hits),
         'Wrong targets or timing while crossing')
    return dict(begin=start,cast=start+63,delta_x=round(dx,4),paid=len(hits),
                mage_lived=not advance,trace=seq)

def compare_banks(out):
    a,b=[(out/(label+'.log')).read_text(encoding='utf-8',errors='replace').splitlines()
         for label in ('bank-stay','bank-step')]
    old,new=route_nudge(a,False),route_nudge(b,True)
    need(old['begin']==new['begin'] and old['trace'][:39]==new['trace'][:39],
         'The counterfactuals did not share their entry')
    def public(data):return {key:v for key,v in data.items() if key!='trace'}
    (out/'outflank.json').write_text(json.dumps({'stand':public(old),'move':public(new)},indent=2)+'\n')

def inspect_tape(path):
    lines=path.read_text(encoding='utf-8',errors='replace').splitlines()
    need('ROAD CAPTURE PASS' in lines,'No full route receipt')
    events={}
    for row in rows(lines,'ROAD'):
        if 'event' in row: events.setdefault(row['event'],int(row['t']))
    trade='skip' if 'skip' in events else 'bought'
    for k in ('departure','camp',trade,'escort','general','skill','victory'):
        need(k in events,'Missing event '+k)
    need(events['camp']<events[trade]<events['escort']<events['general']<events['victory'],
         'Not one complete ordered route')
    timeline=list(rows(lines,'DRAW'))
    need(all(int(v['f'])==j for j,v in enumerate(timeline)), 'Unreliable render ordinal')
    need(len(timeline)>=900, 'No honest 15 s window')
    need({v['face'] for v in timeline if v['clip']=='run'}>=set(['Up','Left','Right','Down']),
         'One of the four directional runs is missing')
    need(any(v['clip']=='dash' for v in timeline), 'No driven dash')
    need([int(t['rank']) for t in rows(lines,'TURN')][:4]==[1,2,3,4],
         'No natural four-cut sequence; do not certify this tape')
    slices={}
    for row in rows(lines,'CUT'):
        seq=slices.setdefault(row['id'],{})
        need(row['state'] not in seq,'Duplicate clock event')
        seq[row['state']]=row
    valid=[]
    for seq in slices.values():
        if 'strike' not in seq: continue  # e.g. a legal pre-release dodge
        need(set(seq)=={'wind','release','strike'},'Missing initial cue')
        a,b,c=[seq[k] for k in ['wind','release','strike']]
        need(a['face']==b['face']==c['face'] and a['rank']==b['rank']==c['rank'],
             'A committed cut turned during the attack')
        need(all(abs(float(z['armAge'])-float(z['pose']))<=.000001 for z in (a,b,c)),
             'Pressure changed the committed wind, release or hit pose')
        expect=[float(z['expected']) for z in (a,b,c)]
        actual=[float(z['observed']) for z in (a,b,c)]
        interval=expect[2]-expect[1]
        need(expect[0]<expect[1] and .032999<=interval<=.100001,'Bad authored cue')
        need(.032999<=actual[2]-actual[1]<=.100001,'Bad observed cue')
        need(all(-.00001<=m-n<=1/60+.00001 for m,n in zip(actual,expect)),
             'A fixed update is missing the real motion event')
        valid.append(dict(id=int(a['id']),rank=int(c['rank']),facing=c['face'],
            scheduled=expect,observed=actual,from_release_ms=1000*interval,
            ticks=[int(s['t']) for s in (a,b,c)],targets=int(c['hits'])))
    need(len(valid)>=4,'Not enough recorded attack markers')
    return timeline,events,valid,trade

def verify_visible_clock(track, cuts):
    # A struck target checks the sword's lower body for 2-3 physics ticks,
    # never its animation. A moving camera cannot excuse a held sword pose.
    hits={int(c['ticks'][2]):c for c in cuts if c['targets']>0}
    covered={}
    counts={}
    live_brakes=0
    rebound=0
    max_lag=0.
    previous=None
    for f,row in enumerate(track):
        t=int(row['t'])
        stage,clip=row['stage'],row['clip']
        brake=int(row.get('brakeNext','-1'))
        need(0<=brake<=3,'Missing or invalid root brake count')
        # The scripted take is never paused. Only the actual shop stops time.
        # A killing stroke remains visible while the result panel comes up.
        reason=('choice' if stage=='Bargain' else 'boot' if t<0 else
            'idle' if clip=='idle' else 'settled' if stage=='Done' and
            clip=='fall' and float(row['age'])>=.63 else 'live')
        live=reason=='live'
        need(row.get('reason')==reason and row['motion']==('1' if live else '0')
             and row['stop']==('1' if reason=='choice' else '0'),
             f'Incorrect movie hold exemption at render {f}, tick {t} ({clip})')
        age,arm,push=map(float,(row['age'],row['armAge'],row['push']))
        need(all(math.isfinite(x) for x in (age,arm,push)) and 0<=arm<=age+.000001
             and age-arm<=.027 and 0<=push<=8.1, 'Invalid wrist timing')
        if live and clip.startswith('attack'):
            if previous is not None and clip==previous[0] and age>previous[1]:
                need(arm>previous[2],'Continuously moving attack reported a frozen wrist clock')
            previous=(clip,age,arm)
            if push>0:rebound+=1
            max_lag=max(max_lag,age-arm)
        else:
            previous=None
        counts[reason]=counts.get(reason,0)+1
        if brake and live:live_brakes+=1
        if t not in hits:continue
        cut=hits[t]
        need(live and row['face']==cut['facing'] and clip=='attack'+str(cut['rank']),
             f'An actual hit lacks a live aligned stroke on render {f}, tick {t}')
        covered[t]=f
    need(hits and covered.keys()==hits.keys(),
         'Actual hit not covered by any active render: '+str(sorted(hits.keys()-covered.keys())))
    need(rebound>0 and live_brakes>0,'No rendered follow-through on actual hits')
    return {'live_samples':counts.get('live',0),'braking_live_frames':live_brakes,
            'rebound_frames':rebound,'max_arm_lag_ms':round(max_lag*1000,4),
            'samples_by_reason':counts,'confirmed_hit_frames':sorted(covered.values()),
            'note':'brakeNext: outstanding root checks; never an animation or cadence exemption'}

def arms(track):
    """Viewport-space arm travel, distinct from action cadence or wall time."""
    names=('shoulder','elbow','free_shoulder','free_elbow','open_hand','grip','point')
    peaks={key:[0.,-1] for key in names}
    swaps=[]
    close=[]
    previous=None
    for index,row in enumerate(track):
        pts=row.get('arms','').split(':')
        need(len(pts)==5,'Missing elbow or open palm sample; wrong build?')
        links=pts+row['joints'].split(':')[2:4]
        pose=[tuple(.5*float(v) for v in point.split('/')) for point in links]
        need(all(len(p)==2 and all(map(math.isfinite,p)) for p in pose),'Invalid hand sample')
        if row['clip'].startswith('attack'):
            need(abs(math.dist(*pose[-2:])-55.)<.04,'Measured blade no longer rigid at '+str(index))
        if index and row['carry']=='1' and previous is not None and row['stop']=='0':
            changes=[math.dist(a,b) for a,b in zip(previous,pose)]
            if row['face']!=track[index-1]['face']:
                swaps.append([index,track[index-1]['face'],row['face']])
            if math.dist(pose[4],pose[5])<10:close.append(index)
            for name,delta in zip(names,changes):
                if delta>peaks[name][0]:peaks[name]=[round(delta,3),index]
        previous=pose
    return {'unit':'viewport pixels at 720p; arm carry only',
            'turns':swaps,'peak_step_and_frame':peaks,'inspect_close_palms':close}

def moving_bones(track, cuts):
    # Movie-only physical landmarks. Frame MD5 also changes when only the
    # camera or enemies move. Never infer animation cadence from it alone.
    samples=[]
    peaks={k:[0.,-1] for k in ('body','wrist','point','feet','tail','ponytail','ribbon')}
    groups={'body':(0,1),'wrist':(2,),'point':(3,),'feet':(4,5),'tail':(6,7),'ponytail':(6,),'ribbon':(7,)}
    repeat=[]
    paired=0
    by_tick={}
    for index,row in enumerate(track):
        bits=row.get('joints','').split(':')
        need(len(bits)==8 and row.get('carry') in ('0','1'),'No AF27 landmark witness')
        pose=[[float(v)*.5 for v in piece.split('/')] for piece in bits]
        need(all(len(pair)==2 and all(math.isfinite(x) for x in pair) for pair in pose),
            'Malformed subviewport pose')
        by_tick.setdefault(int(row['t']),[]).append(row)
        samples.append(pose)
        if not index:continue
        before=track[index-1]
        if not all(r['motion']=='1' and r['stop']=='0' for r in (before,row)):continue
        paired+=1
        if before['joints']==row['joints']:repeat.append(index)
        for name,pins in groups.items():
            displacement=max(math.dist(samples[-2][j],pose[j]) for j in pins)
            if displacement>peaks[name][0]:peaks[name]=[round(displacement,4),index]
    paired_hits=0
    terminal=[]
    late=[]
    for cut in cuts:
        tick=cut['ticks'][2]
        rows_at=[r for r in by_tick.get(tick,[]) if r['clip']=='attack'+str(cut['rank']) and r['face']==cut['facing']]
        if not rows_at:terminal.append(tick);continue
        paired_hits+=1
        if any(r['carry']=='1' for r in rows_at):late.append(tick)
    return {'unit':'reference pixel at 720p, root-relative; no camera travel',
        'moving_pairs':paired,'unchanged_skeleton_frames':repeat,
        'peak_step_and_frame':peaks,'contact_poses_matched':paired_hits,
        'contact_ticks_without_same_clip':terminal,'contact_steering_ticks':late,
        'review_required':bool(terminal or late or repeat)}

def require_motion(w):
    need(w['moving_pairs']>=120,'No active pose window')
    need(not w['contact_steering_ticks'],'Wrist correction extended into a contact')
    need(w['contact_poses_matched']>=4,'Missing synchronized contact pose evidence')
    stopped=w['unchanged_skeleton_frames']
    need(not any(j==i+1 for i,j in zip(stopped,stopped[1:])) and
         len(stopped)<=max(1,w['moving_pairs']//100),
         'Sustained repeated hero poses despite a changing background or camera')
    if w['review_required']:
        print('Inspect exact pose holds or missing terminal poses in the audit before accepting.')

def sword_plants(track,cuts):
    # Reconstruct ground contacts independently from subviewport joints.
    # The anatomy labels orient each rig; a turn can exchange the lead.
    by_tick={}
    for j,row in enumerate(track):
        by_tick.setdefault(int(row['t']),[]).append((j,row))
    def spot(row,leg):
        x,z=map(float,row['floor'].split('/'))
        tx,ty=map(float,row['joints'].split(':')[4+leg].split('/'))
        p=(x*720/14+tx*.5,z*.8829476*720/14+ty*.5)
        need(all(map(math.isfinite,p)),'Bad ground witness')
        return p
    holds=[];missing=[];dislodged=[];peak=[0.,-1];matched=0
    for cut in cuts:
        start=cut['ticks'][2]
        clip='attack'+str(cut['rank'])
        access=[(j,r) for j,r in by_tick.get(start,[]) if r['clip']==clip and r['face']==cut['facing']]
        if not access:continue
        j,row=access[0]
        marker=row.get('plant')
        need(marker in ('0','1','2'),'No loaded-foot witness from AF7')
        if marker=='0':
            # An unaided stationary strike keeps the original authored feet.
            # A displaced actor with no brace still deserves a manual check.
            prev=by_tick.get(start-1,[])
            if prev and prev[-1][1].get('floor')!=row.get('floor'):missing.append(j)
            continue
        leg=int(marker)-1;matched+=1
        fixed=spot(row,leg)
        count=0
        for tick in range(start,start+3):
            same=[(idx,r) for idx,r in by_tick.get(tick,[]) if r['clip']==clip and r['face']==cut['facing']]
            if not same:break # a dodge or game-state change can interrupt a strike
            if any(r.get('plant')!=marker for _,r in same):
                dislodged.append([same[0][0],start]);break
            count+=1
            for index,r in same:
                need(0<=float(r['load'].split('/')[leg])<.00001,'The bearing shoe lifts during contact')
                delta=math.dist(fixed,spot(r,leg))
                if delta>peak[0]:peak=[round(delta,5),index]
        if count==3:holds.append([start,cut['rank'],'LR'[leg]])
    return {'unit':'projected world-space px at 720p','contacts_with_load':matched,
        'verified_three_pose_holds':holds,'peak_drift_and_frame':peak,
        'moving_without_brace':missing,'pressure_interrupted':dislodged,
        'review_required':bool(missing or dislodged or not holds or peak[0]>.12)}

def require_plants(record):
    need(record['peak_drift_and_frame'][0]<=.12,'Moving strike slid on its loaded foot')
    if record['review_required']:
        print('Check moving strike anchors, interruptions and missing motion in the film audit.')

def paving(track):
    # Rebuild the two visible heel positions from the physical actor and
    # rendered pin positions, not from the correction algorithm itself.
    # Fixed orthographic camera: 62 degrees above the ground, 14 m at 720p.
    count,air,exits,starts,passes=0,0,0,0,0
    load_peak=[0.,-1,'']
    swing_peak=[0.,-1,'']
    prev=None
    for j,row in enumerate(track):
        if row['clip']!='run' or row['motion']!='1' or row['stop']!='0':
            prev=None
            continue
        def pair(key, text):
            xy=[float(v) for v in text.split('/')]
            need(len(xy)==2 and all(math.isfinite(x) for x in xy),'Missing or invalid '+key)
            return xy
        root=pair('floor',row.get('floor',''))
        lift=pair('load',row.get('load',''))
        need(all(0.<=v<=1. for v in lift),'Invalid heel lift')
        foot=row['joints'].split(':')[4:6]
        pose=[pair('sole',v) for v in foot]
        phase=float(row['age'])
        need(len(pose)==2 and 0<=phase<=.530001,'Missing two run pins or phase')
        now=[]
        for leg,(x,y) in enumerate(pose):
            t=(phase-leg*.265)%.53
            point=(root[0]*720/14+(x-256)/2,root[1]*.8829476*720/14+(y-324)/2)
            loaded=lift[leg]<.00001 and t<=.120001
            now.append((point,t,loaded))
            if prev is None:continue
            prior,was,held=prev[leg]
            delta=math.dist(prior,point)
            if held and loaded and t>=was:
                count+=1
                if delta>load_peak[0]:load_peak=[round(delta,5),j,'LR'[leg]]
            else:
                air+=1
                if held and not loaded:exits+=1
                if not held and loaded:starts+=1
                if delta>swing_peak[0]:swing_peak=[round(delta,5),j,'LR'[leg]]
        if prev is not None and row['face']!=track[j-1]['face']:passes+=1
        prev=now
    return {'unit':'projected ground px at 720p, before camera movement',
        'paired_stance':count,'other_steps':air,'released':exits,'arrived':starts,
        'changed_view':passes,'peak_support_dx_frame_leg':load_peak,'peak_free_dx_frame_leg':swing_peak,
        'review_required':bool(count<8 or load_peak[0]>.12 or swing_peak[0]>14.)}

def require_paving(record):
    need(record['paired_stance']>=8,'Not enough observed support intervals')
    need(record['peak_support_dx_frame_leg'][0]<=.12,'Loaded heel slipped against the paving')
    if record['review_required']: print('Review the marked swing step in the full-size movie before acceptance.')

def watch_proof(lines,events):
    # Node IDs and world-space roots, not just the number of living enemies.
    # An off-screen root can be correctly loaded; also require an on-camera
    # preview before each confirmation. Occlusion still needs a human review.
    samples=list(rows(lines,'SENTRY'))
    proof=[]
    identities=set()
    for site,event,size in (('Watch','departure',5),('Escort','escort',5),('General','general',1)):
        gate=events[event]
        longest=0
        for slot in range(size):
            group=[r for r in samples if r['stage']==site and int(r['ord'])==slot]
            wait=[r for r in group if r['state']=='posted']
            need([r['state'] for r in group]==['posted']*len(wait)+['wake','live'],
                 f'{site} {slot}: duplicate or missing entry')
            wake,live=group[-2:]
            delay=50 if site=='General' else (27,34,41,49,56)[slot]
            # The very first company already ticks on the departure frame.
            need(int(wake['t'])==gate and int(live['t'])-gate==delay-(site=='Watch'),
                 f'{site} {slot}: alert and gameplay disagree')
            need(int(wake['node'])>0 and wake['node'] not in identities,'Reused actor')
            identities.add(wake['node'])
            need(all(r['visible']=='1' and (r['node'],r['x'],r['z'])==
                     (wake['node'],wake['x'],wake['z']) for r in group),
                 f'{site} {slot}: hidden, replaced or teleported actor')
            need([int(r['t']) for r in wait]==list(range(gate-len(wait),gate)),
                 'Missing observation before interaction')
            if site!='Watch':need(len(wait)>=24,'No approach interval')
            onscreen=0
            for r in reversed(wait):
                if not (.02<float(r['sx'])<.98 and .06<float(r['sy'])<.97):break
                onscreen+=1
            longest=max(longest,onscreen)
            proof.append(dict(stage=site,slot=slot,node=wake['node'],at=[wake['x'],wake['z']],
                              wake=gate,live=int(live['t']),observations=len(wait),in_view_ticks=onscreen))
        if site!='Watch':need(longest>=12,site+': no visible sentry before the gate')
    need(sum(v['observations']+2 for v in proof)==len(samples),'Unknown extra guard')
    return proof

def watch_window(track,events,trade,length):
    def frame(event):
        return min(range(min(length,len(track))),key=lambda i:abs(int(track[i]['t'])-events[event]))
    start=min(max(0,frame(trade)-24),length-900)
    end=start+900
    need(0<=start<=frame(trade)<frame('escort')<end-60 and end<=length,
         'No uninterrupted shop-to-contact window; retain the full film')
    return start,end

def encode_walk(out,label,base,enc,src,start,end):
    # A single interval of the game writer's original feed, including its audio.
    # No pan, overlays, resampling or transition at the activation frame.
    temp=out/(label+'-approach-trim.mp4')
    film=out/(label+'-approach-15s.mp4')
    a,b=[round(v*src['audio_rate']/60) for v in (start,end)]
    subprocess.run(base+['-map','0:v:0','-map','0:a:0',
        '-vf',f'trim=start_frame={start}:end_frame={end},setpts=PTS-STARTPTS',
        '-af',f'atrim=start_sample={a}:end_sample={b},asetpts=PTS-STARTPTS']+enc+[str(temp)],check=True)
    return film,close_track(temp,film)

def sample_positions(track, events, trade, length):
    def at(name):
        key=events[name]
        return min(range(len(track)),key=lambda i:abs(int(track[i]['t'])-key))
    # Anchor at actual input-driven outcomes, then expand the same continuous
    # blocks. Merging overlaps is mandatory: never reuse a source frame.
    a,b,c,d,e=map(at,['skill',trade,'escort','general','victory'])
    blocks=[[0,193],[a-16,a+40],[b-66,b+34],[c-1,c+106],
            [d-5,d+171],[e-70,e+84]]
    if 'outflank' in events:
        # Preserve the common approach, footwork and follow-through in full.
        blocks.append([c-8,c+144])
    if 'jade-visible' in events:
        # Keep the shoulder promise and its actual cut together; a later
        # damage number is not evidence of the purchased skill.
        strike=at('jade-visible')
        blocks.append([strike-18,strike+14])
    def merge():
        result=[]
        for start,end in sorted(blocks):
            start=max(start,0)
            end=min(end,length)
            if start>=end: continue
            if result and start<=result[-1][1]:
                result[-1][1]=max(result[-1][1],end)
            else:
                result.append([start,end])
        return result
    def total(): return sum(j-i for i,j in merge())
    order=[(2,0),(4,1),(5,0),(3,1),(0,1),(2,0),(1,1),(4,1),(5,1),(3,0)]
    for n in range(length*30):
        if total()==900: break
        i,j=order[n%len(order)]
        blocks[i][j]+=1 if j else -1
    need(total()==900,'Not enough distinct frames')
    windows=merge()
    chosen=[f for s,t in windows for f in range(s,t)]
    need(set([a,b,c,d,e])<=set(chosen) and chosen==sorted(set(chosen)), 'Missing a real event')
    return windows,chosen

def probe(file,dimensions=(1280,720)):
    stream=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-of','json',str(file)]))['streams']
    v=next(s for s in stream if s['codec_type']=='video')
    a=next(s for s in stream if s['codec_type']=='audio')
    need((v['width'],v['height'])==dimensions,f'Capture size is not {dimensions}')
    need(Fraction(v['r_frame_rate'])==60 and Fraction(v['avg_frame_rate'])==60,'Not 60 Hz')
    need(int(a['channels'])>=1,'No audio')
    pts=json.loads(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0',
        '-show_frames','-show_entries','frame=best_effort_timestamp_time','-of','json',str(file)]))['frames']
    times=[float(f['best_effort_timestamp_time']) for f in pts]
    worst=max(abs(t-s-1/60.) for s,t in zip(times,times[1:]))
    need(worst<.00001,'Nonuniform video timestamps')
    return {'frames':len(times),'duration_s':len(times)/60,'fps':60,'width':v['width'],'height':v['height'],
        'pts_max_error_ms':worst*1000,'audio_rate':int(a['sample_rate']),'codec':v['codec_name']}

def repeats(file, track, indexes):
    # Use full-frame decoded pixels, not compressed packet sizes. Also check
    # the animation time carried by the same rendered pose (camera motion
    # alone could otherwise disguise a held character).
    output=subprocess.check_output(['ffmpeg','-nostdin','-v','error','-i',str(file),'-an','-map','0:v:0',
        '-fps_mode','passthrough','-threads','1','-f','framemd5','-']).decode()
    digests=[s.rsplit(',',1)[-1].strip() for s in output.splitlines() if s and not s.startswith('#')]
    need(len(digests)==len(indexes),'Decode count mismatch')
    active=0
    frozen=[]
    same_pose=[]
    ignored=[]
    for k in range(1,len(digests)):
        i,j=indexes[k-1],indexes[k]
        if i+1!=j or j>=len(track):continue
        a,b=track[i],track[j]
        same=digests[k-1]==digests[k]
        if a['motion']!='1' or b['motion']!='1' or a['stop']!='0' or b['stop']!='0':
            if same:ignored.append(k)
            continue
        active+=1
        if same:frozen.append(k)
        if a['clip']==b['clip'] and a['age']==b['age'] and a['face']==b['face']:same_pose.append(k)
    return {'moving_pairs':active,'same_pixel_frames':frozen,'held_pose_samples':same_pose,
            'repeats_outside_motion':ignored}

def close_track(joined,final,expected=900):
    """A trimmed H264 track on older FFmpeg may have the correct packet
    count and 1/60 cadence but no terminal sample duration. Do not recreate
    any images: validate timestamps, copy, and compare every payload.
    """
    def sequence(file):
        tree=json.loads(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0',
            '-show_streams','-show_packets','-show_data_hash','sha256',
            '-show_entries','stream=time_base,duration,avg_frame_rate:packet=pts,dts,data_hash',
            '-of','json',str(file)]))
        row=tree['streams'][0]
        need(row['time_base']=='1/60000','Unexpected time base, no repair attempted')
        packets=[(int(s['pts']),int(s['dts']),s['data_hash']) for s in tree['packets']]
        need(sorted(p[0] for p in packets)==list(range(0,expected*1000,1000)),
             f'Capture does not already have exactly {expected} uniform frames')
        return row,packets
    old,original=sequence(joined)
    if old['avg_frame_rate']=='60/1' and abs(float(old['duration'])-expected/60.)<.00001:
        need(not final.exists(),'Output already exists')
        shutil.copyfile(joined,final)
        note='packet sample durations present'
    else:
        need(abs(float(old['duration'])-(expected-1)/60.)<.00001,'Unknown duration error; keep the raw evidence')
        subprocess.run(['ffmpeg','-nostdin','-v','error','-xerror','-n','-i',str(joined),'-map','0',
            '-c','copy','-bsf:v','setts=pts=PTS:dts=DTS:duration=1000',
            '-video_track_timescale','60000','-movflags','+faststart',str(final)],check=True)
        note='terminal duration restored; verified identical compressed packet hashes and PTS/DTS'
    _,copied=sequence(final)
    need(original==copied,'Mux changed compressed frames or their PTS/DTS')
    return note

def make(out, label, check_only=False):
    raw=out/(label+'.avi')
    log=out/(label+'.log')
    track,events,cuts,trade=inspect_tape(log)
    src=probe(raw)
    n=src['frames']
    need(abs(n-len(track))<=1,'Writer vs render count disagreement; align the log before trimming')
    expected={'riposte':'Riposte','plain':'None','bank-stay':'None','bank-step':'None','default':'Echo','pursuit':'Echo','low-fx':'Echo',
              'no-numbers':'Echo','bare-taps':'Echo'}.get(label)
    script=log.read_text(encoding='utf-8',errors='replace').splitlines()
    sale=trade_proof(script,expected)
    rain=rain_proof(script,label in ('low-fx','bare-taps'))
    events['skill']=rain['first']
    if label in ('bank-stay','bank-step'):
        bank=route_nudge(script,label=='bank-step')
        need(bank['cast']==rain['first'],'Invalid first skill benchmark')
        events['outflank']=bank['cast']
    if sale['first_payoff'] is not None:
        events['jade-visible']=sale['first_payoff']
    windows,indices=sample_positions(track,events,trade,n)
    source=list(range(n))
    result={'capture':src,'sale':sale,'rain':rain,'clock_trace':cuts,'events':events,'draw_count':len(track),
        'edit_zero_based_half_open':windows,'sha256':{raw.name:sha(raw),log.name:sha(log)},
        'continuity':'The full recording is continuous. The 15s digest is chronological, unretimed excerpts.'}
    result['sentries']=watch_proof(script,events)
    if label=='default':
        result['approach_zero_based_half_open']=watch_window(track,events,trade,n)
        result['continuity']+=' The separate approach-15s clip is one continuous interval.'
    result['sword_audio']=sword_audio(script)
    if label=='pursuit':result['march']=pursuit_proof(script)
    result['blade_paths']=wake_proof(script,label in ('low-fx','bare-taps'))
    result['raw_audio']=sound_level(raw)
    result['general_release']=general_cues(script)
    result['visible_clock']=verify_visible_clock(track[:n],cuts)
    result['raw_repeats']=repeats(raw,track,source)
    result['skeleton']=moving_bones(track,cuts)
    result['arms']=arms(track)
    result['heels']=paving(track)
    def save():
        (out/(label+'-audit.json')).write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
    save()
    require_motion(result['skeleton'])
    require_paving(result['heels'])
    result['strikes']=sword_plants(track,cuts)
    require_plants(result['strikes'])
    r=result['raw_repeats']
    need(r['moving_pairs']>=120,'No meaningful movement interval')
    need(not r['same_pixel_frames'],'Repeated raw frames outside rest or intended contact. See the audit.')
    need(not r['held_pose_samples'],'Held animated poses during motion. Inspect the source trace.')
    if check_only:return result
    base=['ffmpeg','-nostdin','-v','error','-xerror','-n','-i',str(raw)]
    enc=['-c:v','libx264','-threads','3','-preset','veryfast','-crf','15','-pix_fmt','yuv420p',
         '-fps_mode','passthrough','-video_track_timescale','60000','-c:a','aac','-b:a','192k','-movflags','+faststart']
    full=out/(label+'-full.mp4')
    reel=out/(label+'-15s.mp4')
    joined=out/(label+'-join.mp4')
    subprocess.run(base+['-map','0:v:0','-map','0:a:0']+enc+[str(full)],check=True)
    # Concat's generic video pad can leave the final packet with zero
    # duration. Select entire windows on the single validated 60 Hz source;
    # preserving the track rate supplies the 900th frame's 1/60 s duration.
    take='+'.join(f'between(n,{s},{t-1})' for s,t in windows)
    tracks=[f"[0:v:0]select='{take}',settb=expr=1/60,setpts=N[video]"]
    join=[]
    for i,(s,t) in enumerate(windows):
        x,y=[round(v*src['audio_rate']/60) for v in (s,t)]
        tracks.append(f'[0:a:0]atrim=start_sample={x}:end_sample={y},asetpts=PTS-STARTPTS[a{i}]')
        join.append(f'[a{i}]')
    mux=';'.join(tracks)+';'+''.join(join)+f'concat=n={len(windows)}:v=0:a=1[sound]'
    subprocess.run(base+['-filter_complex_threads','1','-filter_complex',mux,
        '-map','[video]','-map','[sound]']+enc+[str(joined)],check=True)
    result['join_mux']=close_track(joined,reel)
    deliveries=[('full',full,source),('digest',reel,indices)]
    if label=='default':
        a,b=result['approach_zero_based_half_open']
        clip,result['approach_mux']=encode_walk(out,label,base,enc,src,a,b)
        deliveries.append(('approach',clip,list(range(a,b))))
    for role,file,frames in deliveries:
        result[role]=probe(file)
        result[role]['audio']=sound_level(file)
        result[role]['decoded']=repeats(file,track,frames)
        result['sha256'][file.name]=sha(file)
        save()
        need(result[role]['frames']==len(frames),'Frame count changed during export')
        need(not result[role]['decoded']['same_pixel_frames'],'Duplicate moving frames in delivery')
        subprocess.run(['ffmpeg','-nostdin','-v','error','-xerror','-i',str(file),'-map','0:v','-map','0:a','-f','null','-'],check=True)
    # Stills from live inputs, never the composition preview.
    ticks={int(row["t"]):i for i,row in enumerate(track)}
    shots={'chain':ticks[cuts[3]['ticks'][2]],'trade':max(0,ticks[events[trade]]-17),
           'gate':min(n-1,ticks[events['general']]+82),'end':min(n-1,ticks[events['victory']]+47)}
    if label=='default':
        gate=ticks[events['escort']]
        shots.update(preview=gate-18,wake=gate,engage=gate+60)
    if 'jade-visible' in events:
        contact=ticks[events['jade-visible']]
        shots['jade']=contact
        if sale['jade']=='Echo':shots['promise']=contact-6
    for key,frame in shots.items():
        subprocess.run(base+['-vf',f'select=eq(n\\,{frame})','-frames:v','1',
            str(out/f'{label}-{key}-{frame:04d}.png')],check=True)
    print(label,'60Hz movie, raw + final PTS checked; 900 unretimed frames',windows)
    return result

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path)
    parser.add_argument('label')
    parser.add_argument('--audit-only',action='store_true')
    opt=parser.parse_args()
    make(opt.folder,opt.label,opt.audit_only)
