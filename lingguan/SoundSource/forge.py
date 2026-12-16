"""Author the C# sword review's original effects, without network or samples.
Run with Python 3.11+, NumPy and SciPy. Default output is deliberately a new
folder, not the live game. Verify the WAVs before copying into InkSound/assets.
"""
from pathlib import Path
from hashlib import sha256
import argparse,json,wave
import numpy as np
from scipy.signal import butter,sosfilt

RATE=24000
TAU=np.pi*2

def grid(seconds):
    return np.arange(round(seconds*RATE))/RATE

def wash(rng,t,low,high):
    sos=butter(3,[low,high],btype="bandpass",fs=RATE,output="sos")
    x=sosfilt(sos,rng.normal(size=len(t)+1024))[1024:]
    return x/np.std(x)

def swell(t,start,rise,tail):
    q=t-start
    return np.exp(-.5*(q/np.where(q<0,rise,tail))**2)

def attack(t,delay,decay,onset=.0015):
    t=np.maximum(t-delay,0.)
    return (1-np.exp(-t/onset))*np.exp(-t/decay)

def drop(t,top,base,decay):
    return np.sin(TAU*(base*t+(top-base)*decay*(1.-np.exp(-t/decay))))

def sweep(name,rng):
    t=grid(.245)
    h=wash(rng,t,1650,5900)
    mid=wash(rng,t,590,2070)
    body=wash(rng,t,160,690)
    if name=="fold":
        # The other two light airs sweep upwards. The return starts with
        # a narrow edge, folds into a quieter smooth felt band at the hip,
        # then leaves space for the much broader descending finishing cut.
        edge=.32*h*swell(t,.014,.007,.010)
        hem=.44*mid*swell(t,.026,.011,.014)
        sweep=.39*body*swell(t,.042,.015,.018)
        return edge+hem+sweep+.14*drop(t,1120,265,.021)*swell(t,.027,.011,.015)
    if name=="cross":
        return (.33*body+.45*mid)*swell(t,.044,.020,.022)+.19*h*swell(t,.063,.012,.017)
    if name=="rise":
        passing=.37*body*swell(t,.035,.021,.024)+.41*mid*swell(t,.057,.022,.018)+.26*h*swell(t,.070,.017,.019)
        return passing+.19*drop(t,450,1600,.074)*swell(t,.067,.013,.013)
    if name=="dodge":
        return (.31*body+.32*mid+.11*h)*swell(t,.045,.022,.047)+.18*mid*swell(t,.158,.012,.013)
    pressure=1.45 if name=="press" else 1.
    x=.33*h*swell(t,.046,.015,.024)+.59*mid*swell(t,.062,.024,.029)
    return x+pressure*(.88*body+.40*drop(t,215,70,.061))*swell(t,.083,.023,.040)

def body(name,rng):
    t=grid(.39)
    if name=="thrum":
        # A short, dry fret of cloth against a close damped body. No
        # resonant high partials; the armour cue owns the metallic edge.
        felt=wash(rng,t,245,715)*attack(t,.001,.016,.0005)
        cut=wash(rng,t,1000,3240)*attack(t,0,.0044,.00032)
        nick=wash(rng,t,515,1580)*attack(t,.008,.007,.0006)
        return .66*drop(t,232,111,.013)*attack(t,0,.023,.0006)+.35*felt+.31*cut+.20*nick
    top,f0,dry,weight={
        "hide":(265,103,.032,.49),
        "turn":(291,121,.037,.58),
        "finish":(218,73,.062,.74),
        "heavy":(191,63,.072,.86),
        "hurt":(245,90,.058,.65)
    }[name]
    knock=drop(t,top,f0,.026)*attack(t,0,dry,.001)
    skin=wash(rng,t,250,1120)*attack(t,.001,.021)
    cut=wash(rng,t,950,3350)*attack(t,.0007,.010,.0005)
    # Leading edge is dry and brief. Follow it with the seat of the hit,
    # staggered just enough to keep the wind from hiding contact on a phone.
    point=wash(rng,t,1850,5200)*attack(t,.00045,.0044,.00028)
    grain=wash(rng,t,850,2420)*attack(t,.012,.009,.0005)
    x=weight*knock+.33*skin+.19*cut
    if name!="hurt":
        x+=(.40 if name=="turn" else .31)*point+.25*grain
    if name=="turn":
        x+=.23*wash(rng,t,720,1920)*attack(t,.032,.009,.0007)
    if name=="hurt":
        x+=.30*wash(rng,t,390,710)*swell(t,.057,.018,.038)
    if name in ("heavy","finish"):
        # Earth and broken grit, rather than a bright metallic ring.
        x+=.40*wash(rng,t,90,480)*attack(t,.012,.045,.004)
        sand=wash(rng,t,1040,4690)
        for _ in range(13):
            p=rng.uniform(.012,.119)
            x+=sand*rng.uniform(.027,.079)*attack(t,p,.004,.0004)
    return x

def secondary(name,rng):
    t=grid(.39)
    if name=="scale":
        # Restrict armour to a short dry rasp. No resonator survives 27 ms.
        return (.62*wash(rng,t,1020,3400)+.18*drop(t,1720,1015,.003))*attack(t,0,.0054,.00034)*np.clip((.027-t)/.007,0,1)
    if name=="claw":
        x=wash(rng,t,325,1300)
        return x*swell(t,.023,.011,.017)+.33*x*swell(t,.065,.007,.010)
    if name=="veil":
        return (.26*wash(rng,t,620,2810)+.27*wash(rng,t,310,710))*swell(t,.032,.012,.034)
    if name=="rain":
        t=grid(.57)
        streak=wash(rng,t,800,3780)
        x=.28*wash(rng,t,300,960)*attack(t,0,.078)
        for k,note in enumerate((880,659,587,440,294)):
            lag=.035*k
            x+=streak*attack(t,lag,.016)*.16
            x+=drop(t,note+47,note,.035)*attack(t,lag,.092)*.22
            x+=np.sin(TAU*note*2.004*t)*attack(t,lag,.037)*.061
        return x
    if name in ("arc","disc"):
        # Danger cues point in opposite directions. The shape, not the cue,
        # remains the authoritative source of both distance and timing.
        if name=="arc":
            return (.42*wash(rng,t,275,1290)+.41*drop(t,157,545,.19))*swell(t,.21,.077,.053)
        soft=wash(rng,t,110,265)*.26+wash(rng,t,410,908)*.09
        return (soft+.33*drop(t,148,74,.082))*(swell(t,.079,.025,.051)+1.15*swell(t,.226,.041,.089))
    if name=="sweep":
        return .56*wash(rng,t,255,1040)*attack(t,0,.066,.005)+.21*wash(rng,t,1040,4500)*attack(t,.002,.035)
    return .55*drop(t,142,59,.027)*attack(t,0,.07)+.38*wash(rng,t,80,558)*attack(t,0,.069)+.13*wash(rng,t,733,2210)*attack(t,.006,.040)

def court(rng):
    t=grid(9.6)
    # FFT windows are circular. The low-open interval and three muted taps
    # are deliberately far behind the player, not an orchestral score.
    def wind(center,width):
        f=np.fft.rfftfreq(t.size,1/RATE)
        gain=np.exp(-.5*((f-center)/width)**2)*np.minimum(f/68,1)
        x=np.fft.irfft(np.fft.rfft(rng.normal(size=t.size))*gain)
        return x/np.std(x)
    x=.23*wind(264,113)*(.75+.20*np.sin(TAU*t/9.6))
    x+=.08*wind(1320,405)*(.48+.38*np.sin(TAU*t/4.8))
    x+=.036*np.sin(TAU*96.25*t)+.025*np.sin(TAU*144.375*t)
    for tap,base in [(1.31,147.3),(6.99,110.4)]:
        u=(t-tap)%9.6
        x+=(.28*drop(u,base+8,base,.032)+.088*np.sin(TAU*base*2.006*u))*attack(u,0,.45,.011)
    for pos,w in [(.46,.72),(.95,.31),(3.73,.60),(5.31,.83),(5.83,.35),(8.11,.46)]:
        u=(t-pos)%9.6
        x+=w*(drop(u,128,69,.03)+.11*wind(310,170))*attack(u,0,.123,.004)
    return x

levels={"cross":-18,"rise":-18,"drop":-16,"press":-15,
        "hide":-10,"turn":-10,"finish":-9,"heavy":-9,"scale":-21,
        "dodge":-16,"rain":-16,"hurt":-15,"veil":-20,"arc":-22,
        "disc":-21,"sweep":-16,"slam":-14,"court":-28,"claw":-24,
        # Append only: existing cue seeds must not move.
        "fold":-18,"thrum":-10.5}

def build(destination):
    destination.mkdir(parents=True,exist_ok=False)
    manifest={"schema_version":"melavonmen.assets/1","root":"assets","assets":[]}
    for i,(cue,peak) in enumerate(levels.items()):
        rng=np.random.default_rng(23325+i*479)
        if cue in ("cross","rise","drop","press","dodge","fold"): raw=sweep(cue,rng)
        elif cue in ("hide","turn","finish","heavy","hurt","thrum"): raw=body(cue,rng)
        elif cue=="court":raw=court(rng)
        else:raw=secondary(cue,rng)
        if cue!="court":
            end=np.flatnonzero(abs(raw)>abs(raw).max()*.001)[-1]
            raw=raw[:min(len(raw),end+128)]
            raw[:16]*=np.linspace(0,1,16)
            raw[-100:]*=np.linspace(1,0,100)
        raw=np.tanh(.51*raw)
        raw*=10**(peak/20)/max(abs(raw))
        pcm=(np.rint(raw*32767)).astype("<i2")
        fn=destination/(cue+".wav")
        with wave.open(str(fn),"wb") as wav:
            wav.setparams((1,2,RATE,len(pcm),"NONE","not compressed"))
            wav.writeframes(pcm.tobytes())
        manifest["assets"].append({"id":"ink_"+cue,"kind":"audio","path":fn.name,
            "sprites":1,"samples":len(pcm),"rate":RATE,"sha256":sha256(fn.read_bytes()).hexdigest()})
        print(cue,len(pcm),round(20*np.log10(max(abs(raw))),2))
    (destination/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n",encoding="utf8")

if __name__=="__main__":
    ap=argparse.ArgumentParser()
    ap.add_argument("destination",type=Path,help="new, empty output path")
    build(ap.parse_args().destination)
