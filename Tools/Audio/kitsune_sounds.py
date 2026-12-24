import numpy as np, os, sys
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, fftconvolve, spectrogram
SR=44100; rng=np.random.default_rng(9)
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'out')
T=lambda d: np.arange(int(d*SR))/SR
def noise(d): return rng.standard_normal(int(d*SR))
def band(x,lo,hi,o=2): return sosfilt(butter(o,[lo,min(hi,SR*.49)],'band',fs=SR,output='sos'),x)
def low(x,f,o=2): return sosfilt(butter(o,f,'low',fs=SR,output='sos'),x)
def high(x,f,o=2): return sosfilt(butter(o,f,'high',fs=SR,output='sos'),x)
def curve(d,pts): t=T(d); p=np.array(pts,float); return np.interp(t,p[:,0],p[:,1])
def sweep(x,fc,q=1.2):
    """state variable band pass with a moving centre"""
    f=2*np.sin(np.pi*np.minimum(fc,SR/6.5)/SR); lo=bp=0.; out=np.empty(len(x)); k=1/q
    for i,(s,g) in enumerate(zip(x.tolist(),f.tolist())):
        lo+=g*bp; hi=s-lo-k*bp; bp+=g*hi; out[i]=bp
    return out
def mix(d,*parts):
    y=np.zeros(int(d*SR))
    for at,g,x in parts:
        a=int(at*SR); n=min(len(x),len(y)-a)
        if n>0: y[a:a+n]+=g*x[:n]
    return y
def room(x,sec=.5,wet=.2):
    n=int(sec*SR); ir=high(low(rng.standard_normal(n),5200),300)*np.exp(-np.arange(n)/SR*6.9/sec); ir/=np.sqrt((ir**2).sum())
    w=fftconvolve(x,ir)[:len(x)]; return x+wet*w
def nrm(x): return x/max(1e-9,np.abs(x).max())
def crackle(d,rate,env=None):
    y=np.zeros(int(d*SR)); n=rng.poisson(rate*d)
    for _ in range(n):
        a=rng.integers(0,len(y)); k=int(SR*rng.uniform(.002,.009)); g=rng.uniform(.2,1)**2*(1 if env is None else env[a])
        s=rng.standard_normal(k)*np.exp(-np.arange(k)/k*5)*g; m=min(k,len(y)-a); y[a:a+m]+=s[:m]
    return nrm(low(band(y,700,4200),5000)) if n else y
def fire(d,env):
    b=nrm(low(noise(d),420)); m=nrm(band(noise(d),350,1500)); fl=1+.45*nrm(low(noise(d),14))
    return (.75*b+.45*m)*fl*env+.35*crackle(d,38,env)
def whoosh(d,fpts,epts,q=1.1): c=curve(d,fpts); return nrm(low(sweep(sweep(noise(d),c,q),c,q),6500))*curve(d,epts)
def pluck(f,d,bright=.5):
    """koto string: Karplus-Strong"""
    n=max(4,round(SR/f-.5)); b=low(rng.uniform(-1,1,n),1800+9000*bright); L=int(d*SR); y=np.zeros(L); y[:n]=b; damp=.996 if f<900 else .993
    for i in range(n+1,L): y[i]=damp*.5*(y[i-n]+y[i-n-1])
    y=np.interp(np.arange(L)*(f*(n+.5)/SR),np.arange(L),y)      # exact pitch
    return nrm(y)*np.exp(-T(d)[:L]*2.2)
def bell(f,d,decay=5):
    t=T(d); y=0
    for r,a,k in ((1,1,1),(2.01,.45,1.5),(2.76,.32,2.0),(4.07,.18,3),(5.4,.12,4)): 
        if f*r<16000: y=y+a*np.sin(2*np.pi*f*r*t)*np.exp(-t*decay*k)
    return nrm(y)*np.clip(t*900,0,1)
def taiko(f,d,decay=9):
    t=T(d); ph=2*np.pi*(f*t+f*.035*(1-np.exp(-t*38))*1.0)
    return nrm(np.sin(ph)*np.exp(-t*decay)+.35*np.sin(2.3*ph)*np.exp(-t*decay*2.2)+.5*band(noise(d),300,2600)*np.exp(-t*70))
def wood(f,d=.12):
    t=T(d); return nrm(sum(a*np.sin(2*np.pi*f*r*t)*np.exp(-t*k) for r,a,k in ((1,1,45),(2.7,.6,70),(4.6,.35,100)))+.4*noise(d)*np.exp(-t*260))
def yip(d,p,lvl=1):
    """short spirit fox cry: buzzing source, two moving formants and breath"""
    f0=curve(d,p)*(1+.012*np.sin(2*np.pi*31*T(d))); ph=np.cumsum(f0)/SR
    src=sum(np.sin(2*np.pi*k*ph)/k**.8 for k in range(1,12) if k*max(q[1] for q in p)<15000)+.25*noise(d)
    src=low(src,6000); y=nrm(sweep(src,f0*1.9,3))+.6*nrm(sweep(src,np.full(len(src),3100.),4))+.25*nrm(src)
    t=T(d); return nrm(y)*np.clip(t*110,0,1)*np.clip((d-t)*22,0,1)
def save(name,x,peak=.82,loop=False,drive=1.):
    x=np.tanh(x*drive) if drive!=1 else x
    if not loop:
        x=low(high(x,35),9000,1); n=int(.02*SR); x[-n:]*=np.linspace(1,0,n); x[:44]*=np.linspace(0,1,44)
    x=nrm(x)*peak; wavfile.write(f'{OUT}/{name}.wav',SR,(x*32767).astype(np.int16))
    f=np.abs(np.fft.rfft(x)); fr=np.fft.rfftfreq(len(x),1/SR); print(f'{name:10s} {len(x)/SR:.2f}s rms {np.sqrt((x**2).mean()):.3f} centre {(f*fr).sum()/f.sum():.0f} peak at {np.abs(x).argmax()/SR:.2f}s'); return x
C5=523.25; st=lambda n: C5*2**(n/12)
# ---- swinging
d=.42; save('Cast',mix(d,(0,.9,whoosh(d,[(0,500),(.13,2600),(.42,900)],[(0,0),(.03,.5),(.12,1),(.42,0)])),(0,.55,fire(d,curve(d,[(0,0),(.05,1),(.42,0)])))))
d=.34; save('Latch',mix(d,(0,.8,wood(620)),(0,.55,taiko(120,.3,18)),(.005,.6,fire(.33,curve(.33,[(0,1),(.33,0)]))),(.01,.25,bell(st(12),.3,14))))
d=.95; save('Tail',room(mix(d,(0,.85,pluck(st(0),.9)),(.055,.6,pluck(st(7),.85)),(0,.5,fire(.5,curve(.5,[(0,0),(.06,1),(.5,0)]))),(0,.45,whoosh(.4,[(0,600),(.15,2400),(.4,3400)],[(0,0),(.1,1),(.4,0)]))),.6,.25))
d=.75; save('Miss',room(mix(d,(0,.7,whoosh(.7,[(0,2600),(.7,260)],[(0,0),(.04,1),(.7,0)])),(.0,.45,pluck(st(-5),.6,.2)),(.11,.45,pluck(st(-9),.6,.15)),(0,.4,crackle(.7,30,curve(.7,[(0,1),(.7,0)])))),.4,.15))
# ---- turning into the fox
d=1.75; save('FoxForm',room(mix(d,(0,.8,whoosh(.2,[(0,300),(.2,3200)],[(0,0),(.18,1),(.2,.3)])),(.15,1.,taiko(62,1.1,4.5)),(.15,.95,fire(1.4,curve(1.4,[(0,1),(.15,.8),(1.4,0)]))),
    (.15,.6,whoosh(1.0,[(0,3600),(.25,1500),(1,500)],[(0,1),(.3,.6),(1,0)])),(.17,.4,bell(st(0),1.4,3)),(.17,.35,bell(st(7),1.4,3)),(.24,.30,bell(st(12),1.3,3.5)),
    (.40,.55,yip(.17,[(0,620),(.06,1080),(.17,700)])),(.62,.42,yip(.22,[(0,700),(.07,1240),(.22,760)]))),1.0,.3),drive=1.5)
d=1.9; p=[(.0,.0),(.08,2),(.16,4),(.24,7),(.32,9),(.40,12),(.48,14),(.56,16),(.64,19)]
save('PinkForm',room(mix(d,*[(a,.38+.02*i,pluck(st(n),1.2,.7)) for i,(a,n) in enumerate(p)],(0,.5,whoosh(.66,[(0,500),(.66,5200)],[(0,0),(.6,1),(.66,.2)])),
    (.67,.8,taiko(74,1.0,5)),(.67,.6,fire(1.1,curve(1.1,[(0,1),(1.1,0)]))),*[(.67+.02*i,.34,bell(st(n),1.2,2.6)) for i,n in enumerate((12,16,19,24))],
    (.95,.3,yip(.2,[(0,800),(.07,1380),(.2,900)])),(.8,.10,nrm(high(crackle(1.0,60,curve(1.,[(0,1),(1.,0)])),4000)))),1.2,.38),drive=1.35)
d=.62; save('Dash',mix(d,(0,1,whoosh(d,[(0,700),(.1,3000),(.62,600)],[(0,0),(.035,1),(.2,.6),(.62,0)],.9)),(0,.8,fire(d,curve(d,[(0,0),(.04,1),(.62,0)]))),(0,.45,taiko(88,.35,14))),drive=1.4)
d=.8; save('FoxEnd',room(mix(d,(0,.8,fire(.6,curve(.6,[(0,1),(.6,0)]))),(0,.7,whoosh(.7,[(0,3000),(.7,350)],[(0,1),(.7,0)])),(.02,.3,yip(.15,[(0,900),(.05,1000),(.15,560)])),(.0,.4,taiko(80,.4,11))),.6,.25))
d=.9; save('LandFire',room(mix(d,(0,.8,taiko(70,.5,9)),(0,.8,fire(.8,curve(.8,[(0,1),(.2,.6),(.8,0)]))),(0,.4,whoosh(.5,[(0,2200),(.5,500)],[(0,1),(.5,0)]))),.4,.12))
# ---- shrine gates
d=.42; save('Gate',mix(d,(0,.9,wood(410)),(.012,.55,wood(560,.1)),(0,.75,taiko(105,.35,13)),(0,.5,whoosh(.4,[(0,3800),(.4,700)],[(0,1),(.4,0)])),(0,.35,fire(.4,curve(.4,[(0,1),(.4,0)])))),drive=1.3)
d=.9; save('GateNote',room(mix(d,(0,.8,pluck(784,.85,.8)),(0,.45,bell(784,.85,6))),.5,.2))
d=1.25; save('GateLast',room(mix(d,(0,1,taiko(72,.9,6)),(0,.7,wood(330,.16)),(0,.6,fire(.9,curve(.9,[(0,1),(.9,0)]))),(0,.5,whoosh(.7,[(0,4200),(.7,500)],[(0,1),(.7,0)])),(0,.32,bell(st(0),1.1,3.5)),(.03,.3,bell(st(7),1.1,3.5)),(.06,.28,bell(st(12),1.1,4))),.8,.28),drive=1.4)
d=.3; save('Ready',mix(d,(0,.8,bell(st(12),.25,15)),(.07,.8,bell(st(19),.22,15))))
# ---- burning loop: the end is folded over the start, so the seam cannot be heard
d=2.0; x=1.35; r=fire(d+.4,np.ones(int((d+.4)*SR))); n=int(d*SR); k=len(r)-n; w=np.sqrt(np.linspace(0,1,k)); r=high(r,40); y=r[:n].copy(); y[:k]=r[:k]*w+r[n:]*w[::-1]; y=save('FireLoop',y,.7,True)
print('loop seam step',abs(y[0]-y[-1]),'usual step',np.abs(np.diff(y)).mean())
# ---- menu entrance: he runs round once (0 to 1.27 s), then bursts
d=1.32; steps=[(.10+.095*i,.30,taiko(150+12*(i%2),.09,45)) for i in range(11)]
save('MenuRun',mix(d,(0,.75,whoosh(d,[(0,500),(.35,1300),(.7,700),(1.0,1500),(1.32,3600)],[(0,0),(.2,.5),(.7,.45),(1.2,1),(1.32,0)])),(0,.6,fire(d,curve(d,[(0,0),(.2,.7),(1.25,1),(1.32,0)]))),(.98,.35,yip(.15,[(0,640),(.05,1050),(.15,720)])),*steps))
d=1.3; save('MenuBurst',room(mix(d,(0,1,taiko(60,1.,5)),(0,.95,fire(1.1,curve(1.1,[(0,1),(1.1,0)]))),(0,.6,whoosh(.8,[(0,4000),(.8,500)],[(0,1),(.8,0)])),(.22,.4,taiko(95,.4,12))),.8,.22),drive=1.5)
d=1.3; save('MenuTails',room(mix(d,(0,.55,whoosh(.55,[(0,500),(.35,2600),(.55,1500)],[(0,0),(.3,1),(.55,0)])),(0,.3,fire(.7,curve(.7,[(0,0),(.3,1),(.7,0)]))),*[(.02+.035*i,.40,pluck(st(n),1.0,.6)) for i,n in enumerate((0,2,4,7,9,12,14,16,19))]),.9,.3))
d=.9; save('MenuSnap',room(mix(d,(0,.9,wood(1500,.06)),(0,.4,band(noise(.03),1500,7000)*.4),(.01,.45,bell(st(19),.8,5)),(.05,.35,bell(st(24),.8,5)),(.0,.25,crackle(.3,50,curve(.3,[(0,1),(.3,0)])))),.7,.3))
d=.6; save('Ignite',mix(d,(0,.8,fire(d,curve(d,[(0,0),(.05,1),(.25,.45),(.6,0)]))),(0,.6,whoosh(.35,[(0,400),(.12,1800),(.35,900)],[(0,0),(.05,1),(.35,0)]))))
d=.72; save('Toss',mix(d,(0,.8,whoosh(d,[(0,600),(.36,1700),(.72,600)],[(0,0),(.08,.9),(.36,.35),(.6,.8),(.72,0)])),(0,.4,fire(d,curve(d,[(0,.3),(.4,1),(.72,0)])))))
d=.42; save('Snuff',mix(d,(0,.8,whoosh(.4,[(0,3400),(.4,400)],[(0,1),(.4,0)])),(0,.55,taiko(130,.2,25)),(0,.6,crackle(.4,45,curve(.4,[(0,1),(.4,0)])))))
d=.42; save('Yip',room(mix(d,(0,.8,yip(.14,[(0,660),(.045,1100),(.14,740)]))),.35,.22))
d=.12; save('Tug',mix(d,(0,.8,wood(900,.08)),(0,.4,band(noise(.06),500,3000)*np.exp(-T(.06)*60)*.4)))
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
fs=sorted(os.listdir(OUT)); fig,ax=plt.subplots(4,6,figsize=(20,11)); ax=ax.ravel()
for a in ax: a.axis('off')
for a,f in zip(ax,[f for f in fs if f.endswith('.wav')]):
    r,x=wavfile.read(f'{OUT}/{f}'); F,t,S=spectrogram(x/32767,r,nperseg=512,noverlap=384); a.axis('on'); a.pcolormesh(t,F/1000,10*np.log10(S+1e-10),vmin=-95,vmax=-35); a.set_ylim(0,12); a.set_title(f)
plt.tight_layout(); plt.savefig(os.path.join(os.path.dirname(OUT),'sheet.png'),dpi=60)
