"""The turf seen from above, drawn blade by blade: fairway, green and rough. Made from scratch. Run: python tools/make_turf.py"""
import numpy as np, math, os, sys
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
G=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'Assets/Art/Ground'); N=4096; OUT=2048

def soft(cells,seed):
    r=np.random.default_rng(seed); o=np.zeros((512,512)); g=np.meshgrid(np.arange(512)/512,np.arange(512)/512,indexing='ij')
    for c,w in cells: o+=w*ndi.map_coordinates(r.random((c,c)),[g[0]*c,g[1]*c],order=3,mode='grid-wrap')
    o-=o.min(); return o/o.max()

def turf(name,tile,length,width,blades,kinds,shares,soil,lay,spread,clump,nstr,seed):
    """tile, length, width in metres; kinds = colours of the plants; lay = the way the mower left it (None = every way)"""
    r=np.random.default_rng(seed); s=N/tile; im=Image.new('RGB',(N,N),soil); hi=Image.new('L',(N,N),0); d=ImageDraw.Draw(im); dh=ImageDraw.Draw(hi)
    kinds=np.array(kinds,float); thick=soft([(7,1),(17,.7),(41,.4)],seed+1); tone=soft([(5,1),(13,.8),(37,.6)],seed+2); way=soft([(9,1),(23,.8)],seed+3)
    p=r.random((blades,2))*N; pick=r.choice(len(kinds),blades,p=np.array(shares)/sum(shares)); L=length*s*(.55+.9*r.random(blades)); W=np.maximum(2,width*s*(.7+.6*r.random(blades)))
    for i in range(blades):
        x,y=p[i]; u,v=int(y/8),int(x/8); depth=i/blades
        if r.random()<clump*(1-thick[u,v])*depth: continue
        a=(way[u,v]*4*math.pi+r.normal(0,1.1)) if lay is None else r.normal(lay+(way[u,v]-.5)*.8,spread); l=L[i]; bend=r.normal(0,.35); c=kinds[pick[i]]*(.50+.55*depth)*(.84+.32*r.random())*(.90+.2*tone[u,v]); w=W[i]
        x1,y1=x+math.cos(a)*l*.5,y+math.sin(a)*l*.5; x2,y2=x1+math.cos(a+bend)*l*.5,y1+math.sin(a+bend)*l*.5
        for ox in ((0,) if l<x<N-l else (0,N,-N)):
            for oy in ((0,) if l<y<N-l else (0,N,-N)):
                d.line((x+ox,y+oy,x1+ox,y1+oy),fill=tuple(int(q) for q in np.minimum(c*.80,255)),width=int(w+.5)); d.line((x1+ox,y1+oy,x2+ox,y2+oy),fill=tuple(int(q) for q in np.minimum(c*1.12,255)),width=max(1,int(w*.7+.5)))
                h=40+190*depth; dh.line((x+ox,y+oy,x1+ox,y1+oy),fill=int(h*.8),width=int(w+.5)); dh.line((x1+ox,y1+oy,x2+ox,y2+oy),fill=int(min(255,h*1.1)),width=max(1,int(w*.7+.5)))
    im=im.resize((OUT,OUT),Image.BOX); h=ndi.gaussian_filter(np.asarray(hi.resize((OUT,OUT),Image.BOX),float)/255,.8,mode='wrap')
    gx=(np.roll(h,-1,1)-np.roll(h,1,1))*nstr; gy=(np.roll(h,-1,0)-np.roll(h,1,0))*nstr; q=np.dstack([-gx,gy,np.ones_like(h)]); q/=np.linalg.norm(q,axis=2,keepdims=True)
    im.save(f'{G}/{name}_albedo.png'); Image.fromarray(((q*.5+.5)*255).astype(np.uint8)).save(f'{G}/{name}_normal.png'); a=np.asarray(im,float); print(name,a.mean((0,1)).round(),a.std((0,1)).round(),flush=True)

cool,mid,warm,straw,deep=(74,112,58),(92,128,54),(122,146,66),(170,156,104),(58,92,46)
jobs={
 # cool grasses: bentgrass, bluegrass, ryegrass
 'fairway':lambda:turf('turf_fairway',1.6,.017,.0019,420000,[cool,mid,warm,straw,deep],[25,45,18,4,8],(44,50,26),math.pi/2,.75,.25,1.7,11),
 'rough':lambda:turf('turf_rough',2.4,.075,.0036,230000,[cool,mid,warm,straw,deep],[28,38,14,7,13],(36,38,20),None,1,.55,2.2,31),
 'green':lambda:turf('turf_green',.9,.0055,.0010,760000,[(96,134,72),(108,146,72),(128,158,82),(150,152,98)],[25,48,24,3],(66,86,44),math.pi/2,1.0,.15,1.0,21),
 # annual bluegrass on the green: pale seed heads in small patches
 'poa':lambda:turf('turf_green_poa',.9,.0060,.0011,700000,[(92,128,66),(112,148,70),(140,166,92),(196,194,150)],[24,44,23,9],(66,84,44),math.pi/2,1.2,.30,1.1,41),
 # warm grasses: bermuda and zoysia, short stiff leaves on creeping stems
 'warm':lambda:turf('turf_fairway_warm',1.6,.0105,.0025,520000,[(84,116,50),(104,136,54),(134,154,68),(176,158,106),(66,96,44)],[22,42,22,7,7],(70,66,38),None,1,.18,1.8,51),
 'warmrough':lambda:turf('turf_rough_warm',2.4,.042,.0040,330000,[(84,114,48),(104,134,54),(132,150,68),(178,158,108),(64,92,42)],[24,38,18,12,8],(62,56,32),None,1,.35,2.1,61),
 # fescue: fine as hair, with a good deal of straw
 'fescue':lambda:turf('turf_fairway_fescue',1.6,.024,.0012,560000,[(92,114,62),(112,130,66),(140,146,84),(188,172,118),(74,96,52)],[24,34,20,14,8],(70,66,40),math.pi/2,.9,.35,1.7,71),
 'fescuerough':lambda:turf('turf_rough_fescue',2.4,.12,.0019,360000,[(96,112,60),(118,128,68),(150,146,88),(196,176,122),(78,92,50)],[20,26,20,26,8],(66,58,36),None,1,.6,2.2,81)}
if __name__=='__main__':
    for j in sys.argv[1:] or jobs: jobs[j]()
