# normalize.py DIR TARGET_DB [--dry]: trim all leading and trailing silence (below -60 dBFS), match K-weighted loudness (loudest 100 ms), limit peaks to -1 dBFS.
import sys,wave,glob,os,math,numpy as np
def load(p):
    w=wave.open(p); assert w.getnchannels()==1 and w.getsampwidth()==2
    return np.frombuffer(w.readframes(w.getnframes()),dtype='<i2').astype(np.float64)/32768, w.getframerate()
def save(p,x,sr):
    w=wave.open(p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
    w.writeframes(np.clip(np.round(x*32767),-32768,32767).astype('<i2').tobytes()); w.close()
def biquad(x,b,a):
    b=[v/a[0] for v in b]; a=[v/a[0] for v in a]; y=np.zeros_like(x); x1=x2=y1=y2=0.0
    for i,v in enumerate(x):
        o=b[0]*v+b[1]*x1+b[2]*x2-a[1]*y1-a[2]*y2; x2,x1,y2,y1=x1,v,y1,o; y[i]=o
    return y
def kweight(x,fs):
    A=10**(4/40); w=2*math.pi*1500/fs; al=math.sin(w)/(2*(1/math.sqrt(2))); c=math.cos(w); sa=2*math.sqrt(A)*al
    x=biquad(x,[A*((A+1)+(A-1)*c+sa),-2*A*((A-1)+(A+1)*c),A*((A+1)+(A-1)*c-sa)],[(A+1)-(A-1)*c+sa,2*((A-1)-(A+1)*c),(A+1)-(A-1)*c-sa])
    w=2*math.pi*38/fs; al=math.sin(w)/(2*0.5); c=math.cos(w)
    return biquad(x,[(1+c)/2,-(1+c),(1+c)/2],[1+al,-2*c,1-al])
def loud(x,fs):
    k=kweight(x,fs); n=int(fs*0.1)
    ms=np.convolve(k*k,np.ones(n)/n,mode='valid').max() if len(k)>n else (k*k).mean()
    return 10*math.log10(max(ms,1e-12))
def env(x,fs): n=max(1,int(fs*0.005)); return np.sqrt(np.convolve(x*x,np.ones(n)/n,mode='same'))
def trim(x,fs,thr_db=-60):
    # From the first sample above the threshold to the last: no silence left at either end. A 2 ms
    # fade-out so the cut does not click.
    on=np.where(np.abs(x)>10**(thr_db/20))[0]
    if not len(on): return x
    y=x[on[0]:on[-1]+1].copy()
    f=min(int(fs*0.002),len(y)); y[-f:]*=np.linspace(1,0,f)
    return y
def limit(x,fs,ceil_db=-1.0):
    c=10**(ceil_db/20); need=np.minimum(1.0,c/np.maximum(np.abs(x),1e-12))
    la=int(fs*0.002); rel=math.exp(-1/(fs*0.05))
    # lookahead: each sample takes the smallest gain needed within the next 2 ms
    pad=np.concatenate([need,np.ones(la)]); g=np.array([pad[i:i+la+1].min() for i in range(len(x))])
    out=np.empty_like(g); cur=1.0
    for i,v in enumerate(g):
        cur=v if v<cur else v+(cur-v)*rel; out[i]=cur
    return np.clip(x*out,-c,c), 20*math.log10(out.min())
d,target=sys.argv[1],float(sys.argv[2]); dry='--dry' in sys.argv
for p in sorted(glob.glob(d+'/*.wav')):
    x,fs=load(p); n0=len(x); x=trim(x,fs); gain=target-loud(x,fs)
    # A limited sound loses loudness: raise it until it meets the target, but never limit a sound
    # by more than 10 dB (a sharp click would be crushed).
    y,gr=limit(x*10**(gain/20),fs)
    for _ in range(8):
        miss=target-loud(y,fs)
        if miss<0.1: break
        g2=gain+miss; y2,gr2=limit(x*10**(g2/20),fs)
        if gr2<-10:
            lo,hi=gain,g2
            for _ in range(12):
                mid=(lo+hi)/2; ym,grm=limit(x*10**(mid/20),fs)
                if grm<-10: hi=mid
                else: lo,y,gr,gain=mid,ym,grm,mid
            break
        gain,y,gr=g2,y2,gr2
    print(f"{os.path.basename(p):24s} {n0/fs*1000:4.0f}->{len(y)/fs*1000:4.0f}ms gain {gain:+5.1f} limit {gr:5.1f} after {loud(y,fs):6.1f} peak {20*math.log10(np.abs(y).max()):5.1f}")
    if not dry: save(p,y,fs)
