import wave,numpy as np
rng=np.random.default_rng(17)
for name,dur,f in [('slice',.24,630),('break',.42,210),('hit',.33,125),('bell',1.15,354),('step',.19,1050),('fall',.86,95)]:
 t=np.arange(int(dur*44100))/44100
 u=t/dur
 n=rng.normal(size=len(t))
 def blur(k):return np.convolve(n,np.ones(k)/k,'same')
 w=np.sin(np.pi*u)**1.6*(blur(10)-blur(52))*1.8
 if name=='bell': w=sum(np.sin(6.283*f*r*t)*np.exp(-t*r*3)/r for r in [1,2.06,2.78,4.12,5.41])
 elif name in ['hit','fall','break']:w+=np.exp(-u*9)*(np.sin(6.283*f*(.46*t+.017*(1-np.exp(-t*100))))+.46*n)+.34*np.sin(6.283*f*5.13*t)*np.exp(-u*6)
 else:w+=.12*np.sin(6.283*f*t*(1-.42*u))*np.sin(np.pi*u)**3
 w*=np.minimum(1,t*1300)*np.minimum(1,(dur-t)*13)
 with wave.open('Art/'+name+'.wav','w') as a:
  a.setparams((1,2,44100,0,'NONE',''))
  a.writeframes((w/max(abs(w))*28500).astype('<i2').tobytes())
