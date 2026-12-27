"""Writes the driving range as a course folder. Real courses use the same three files:
course.json (tee, pins, signs, trees), height.r16 (RAW 16-bit, little-endian, row 0 = nearest edge) and surface.png."""
import numpy as np, json, os, math
from PIL import Image
from scipy import ndimage as ndi
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT=os.path.join(ROOT,'Assets/StreamingAssets/Courses/home-range')
YD=.9144; SIZE=1024.0; HR=1025; SR=4096; HMAX=80.0; TX,TZ=512.0,150.0
rng=np.random.default_rng(21)
def noise(n,cells,seed): return ndi.zoom(np.random.default_rng(seed).random((cells,cells)),n/cells,order=3,mode='nearest',grid_mode=True)[:n,:n]
def grid(n): c=np.linspace(0,SIZE,n); return np.meshgrid(c-TX,c-TZ)
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
targets=[(50,-12),(75,14),(100,-6),(125,18),(150,0),(175,-20),(200,10),(230,-14),(260,8),(290,-4)]
greens=[(z*YD,x*YD,(6+z/40)*YD) for x,z in targets]  # x right, z downrange
def blob(X,Z,cx,cz,r,seed):
    a=np.arctan2(Z-cz,X-cx); q=np.random.default_rng(seed).random(4)*6.28
    return np.hypot(X-cx,Z-cz)/(r*(1+.12*np.sin(2*a+q[0])+.07*np.sin(3*a+q[1])+.04*np.sin(5*a+q[2])))
bunkers=[]
for i,(cx,cz,r) in enumerate(greens):
    if i%2==1 or i>6: s=1 if cx<0 else -1; bunkers.append((cx+s*(r+4.2),cz-r*.35,3.0+r*.12)); 
    if i in(4,8): bunkers.append((cx-7,cz-r-4,3.2))
X,Z=grid(HR)
out=np.maximum(np.maximum(np.abs(X)-84,0),np.maximum(np.maximum(Z-345,0),np.maximum(-22-Z,0))); d=np.hypot(np.maximum(np.abs(X)-84,0),np.maximum(Z-345,0)+np.maximum(-22-Z,0))
hill=noise(HR,7,1)*.6+noise(HR,17,2)*.3+noise(HR,45,3)*.1
base=12.0; flat=(noise(HR,24,4)-.5)*.9*sm(18,60,np.hypot(X,Z))
H=base+flat*(1-sm(0,40,d))+sm(0,300,d)*(14+44*hill)+sm(4,60,d)*(hill-.3)*9
for i,(cx,cz,r) in enumerate(greens):
    q=blob(X,Z,cx,cz,r,i); H+=(.55+.02*(Z-cz))*(1-sm(.9,1.9,q))
for i,(cx,cz,r) in enumerate(bunkers):
    q=blob(X,Z,cx,cz,r,50+i); H+=-.75*(1-sm(.35,1.0,q))+.22*np.exp(-((q-1.15)/.16)**2)
H=np.where(np.hypot(X/7,Z/5)<1,base,H)
os.makedirs(OUT,exist_ok=True); (np.clip(H/HMAX,0,1)*65535).round().astype('<u2').tofile(f'{OUT}/height.r16')
X,Z=grid(SR); wob=(noise(SR,30,8)-.5)*10
d=np.hypot(np.maximum(np.abs(X)-80,0),np.maximum(Z-335,0)+np.maximum(-14-Z,0))+wob*.6
S=np.zeros((SR,SR),np.uint8)              # 0 rough
S[(np.abs(X)+wob*.7<62)&(Z>-11)&(Z+wob<318)]=1   # 1 fairway
S[d>16]=4                                 # 4 woodland floor
for i,(cx,cz,r) in enumerate(greens): S[blob(X,Z,cx,cz,r+1.6,i)<1]=5; S[blob(X,Z,cx,cz,r,i)<1]=2   # 5 fringe, 2 green
for i,(cx,cz,r) in enumerate(bunkers): S[blob(X,Z,cx,cz,r,50+i)<.97]=3  # 3 sand
S[(np.abs(X)<9)&(Z>-6)&(Z<4)]=5
Image.fromarray(S).save(f'{OUT}/surface.png')
trees=[]; cells={}
def place(k,x,z,s,gap):
    c=(int(x//8),int(z//8))
    for a in range(-1,2):
        for b in range(-1,2):
            for (px,pz) in cells.get((c[0]+a,c[1]+b),[]):
                if math.hypot(px-x,pz-z)<gap: return
    cells.setdefault(c,[]).append((x,z)); trees.append([k,round(x,2),round(z,2),round(s,3),round(float(rng.random()*360),1)])
for _ in range(26000):
    x,z=(rng.random()-.5)*980,rng.random()*980-TZ+20
    dd=math.hypot(max(abs(x)-84,0),max(z-345,0)+max(-24-z,0))
    if dd<13: continue
    edge=dd<34; con=noise_v=(math.sin(x*.021+1)+math.sin(z*.017+x*.009))*.5+rng.normal(0,.45)>.35
    k=2 if con else int(rng.random()<.45)
    if edge and rng.random()<.25: k=3
    place(k,x,z,(.55+.35*rng.random()) if k==3 else .75+.55*rng.random(),4.2 if edge else 7)
for x,z in((-46,128),(-52,214),(49,166),(54,262),(-49,296)): place(0,x,z,.95,3)  # specimen trees near the edges
objs=[dict(type='pin',x=round(c[0]+c[2]*.15,2),z=round(c[1],2),yards=t[0]) for c,t in zip(greens,targets)]
objs+=[dict(type='sign',x=-66*YD,z=round(y*YD,2),yards=y) for y in range(50,351,50)]
json.dump(dict(format=1,name='Home Range',kind='range',size=SIZE,heightRange=HMAX,heightResolution=HR,tee=[TX,TZ],stripes=dict(width=7.5,angle=0),
  surfaces=['rough','fairway','green','sand','woodland','fringe'],treeKinds=['broadleaf_a','broadleaf_b','conifer','shrub'],objects=objs,trees=trees),open(f'{OUT}/course.json','w'))
print(len(trees),'trees',len(bunkers),'bunkers',H.min(),H.max())
