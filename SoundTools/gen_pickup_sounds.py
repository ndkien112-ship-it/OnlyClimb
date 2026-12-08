import numpy as np, scipy.io.wavfile as w
SR=44100
rng=np.random.default_rng(7)
def t(d): return np.arange(int(SR*d))/SR
def env(n,a,r):
    x=np.arange(n)/SR; return np.minimum(1,x/max(a,1e-4))*np.exp(-x/r)
def bell(f,d,a=0.002,r=0.12):
    x=t(d); e=env(len(x),a,r)
    return e*(np.sin(2*np.pi*f*x)+0.35*np.sin(2*np.pi*2*f*x)*np.exp(-x/0.05)+0.15*np.sin(2*np.pi*3.01*f*x)*np.exp(-x/0.03))
def place(buf,s,at):
    i=int(at*SR); buf[i:i+len(s)]+=s[:len(buf)-i]
def save(name,y):
    y=y/np.max(np.abs(y))*0.89
    fade=int(0.01*SR); y[-fade:]*=np.linspace(1,0,fade)
    w.write(name+'.wav',SR,(y*32767).astype(np.int16))

b=np.zeros(int(SR*0.55))
place(b,bell(987.8,0.5,r=0.06),0)
place(b,bell(1318.5,0.5,r=0.16),0.075)
sh=rng.standard_normal(len(b)); x=t(0.55)
from scipy.signal import butter,lfilter
bb,aa=butter(2,6000/(SR/2),'high'); sh=lfilter(bb,aa,sh)*np.exp(-np.maximum(x-0.07,0)/0.08)*(x>0.07)*0.08
save('coin_pickup',b+sh)

d=0.6; x=t(d)
f=180+520*(1-np.exp(-x/0.09))+40*np.sin(2*np.pi*9*x)*np.exp(-x/0.25)
ph=2*np.pi*np.cumsum(f)/SR
boing=(np.sin(ph)+0.3*np.sin(2*ph)+0.12*np.sin(3*ph))*env(len(x),0.004,0.22)
pop=np.zeros(len(x)); n=int(0.03*SR); pop[:n]=np.sin(2*np.pi*90*t(0.03))*np.linspace(1,0,n)*0.9
sp=np.zeros(len(x))
for k,(fr,at) in enumerate([(1046.5,0.16),(1318.5,0.22),(1568,0.28),(2093,0.34)]):
    place(sp,bell(fr,0.25,r=0.07)*0.28,at)
save('mushroom_pickup',boing*0.8+pop+sp)

d=0.95; x=t(d); y=np.zeros(len(x))
n=int(0.05*SR); cr=rng.standard_normal(n)*np.exp(-t(0.05)/0.008)
bb,aa=butter(2,[1500/(SR/2),7000/(SR/2)],'band'); place(y,lfilter(bb,aa,cr)*1.2,0)
fz=rng.standard_normal(int(0.5*SR)); bb,aa=butter(2,4000/(SR/2),'high'); fz=lfilter(bb,aa,fz)
xf=t(0.5); fz*=np.exp(-xf/0.2)*(0.6+0.4*rng.random(len(xf))**4)*0.35; place(y,fz,0.03)
for at in (0.2,0.33):
    g=t(0.09); gf=260-140*g/0.09; gs=np.sin(2*np.pi*np.cumsum(gf)/SR)*np.sin(np.pi*g/0.09)**2*0.6
    place(y,gs,at)
xr=t(0.5); fr=220*2**(xr/0.5*2)
ph=2*np.pi*np.cumsum(fr)/SR
rise=(np.sign(np.sin(ph))*0.25+np.sin(ph)*0.6+np.sin(2.005*ph)*0.3)
bb,aa=butter(2,3500/(SR/2)); rise=lfilter(bb,aa,rise)*np.minimum(1,xr/0.35)*np.exp(-np.maximum(xr-0.42,0)/0.04)*0.55
place(y,rise,0.42)
place(y,bell(1760,0.3,r=0.09)*0.35,0.88-0.0)
save('energy_pickup',y)

import subprocess
for name in ('coin_pickup', 'mushroom_pickup', 'energy_pickup'):
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', name + '.wav', '-codec:a', 'libmp3lame', '-q:a', '2', name + '.mp3'])
