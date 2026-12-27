"""Stand-in ground, foliage and sky textures, made from scratch. Run: python tools/make_textures.py"""
import numpy as np, math, os
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
G=os.path.join(ROOT,'Assets/Art/Ground'); T=os.path.join(ROOT,'Assets/Art/Trees'); S=os.path.join(ROOT,'Assets/Art/Sky')
rng=np.random.default_rng(7)

def tile_noise(n,octs,seed):
    """Tileable fractal noise 0..1. octs = list of (cells, weight)."""
    r=np.random.default_rng(seed); out=np.zeros((n,n))
    for cells,w in octs:
        g=r.random((cells,cells)); g=np.pad(g,2,mode='wrap')
        z=ndi.map_coordinates(g,np.meshgrid(np.arange(n)/n*cells+2,np.arange(n)/n*cells+2,indexing='ij'),order=3,mode='wrap')
        out+=w*z
    out-=out.min(); return out/out.max()

def normal_from_height(h,strength):
    gx=(np.roll(h,-1,1)-np.roll(h,1,1))*strength; gy=(np.roll(h,-1,0)-np.roll(h,1,0))*strength
    n=np.dstack([-gx,gy,np.ones_like(h)]); n/=np.linalg.norm(n,axis=2,keepdims=True)
    return Image.fromarray(((n*0.5+0.5)*255).astype(np.uint8))

def grass(name,n,blades,length,width,dark,light,straw=0.0,lay=None,contrast=1.0,nstr=2.5):
    img=Image.new('RGB',(n,n),tuple(int(c*0.45) for c in dark)); hgt=Image.new('L',(n,n),0)
    d=ImageDraw.Draw(img); dh=ImageDraw.Draw(hgt)
    macro=tile_noise(n,[(4,1),(9,.6),(23,.3)],hash(name)%999)
    dark=np.array(dark,float); light=np.array(light,float); st=np.array((176,160,98),float)
    xs=rng.random(blades)*n; ys=rng.random(blades)*n
    for i in range(blades):
        depth=i/blades; x,y=xs[i],ys[i]
        a=rng.random()*2*math.pi if lay is None else rng.normal(lay,0.55)
        L=length*(0.5+rng.random()); dx,dy=math.cos(a)*L,math.sin(a)*L; bend=(rng.random()-.5)*L*.5
        m=macro[int(y),int(x)]
        t=np.clip(0.15+0.75*depth*(0.6+0.4*rng.random())+(m-.5)*.45*contrast,0,1)
        c=dark+(light-dark)*t
        if rng.random()<straw: c=c*.35+st*.65*(0.6+0.4*depth)
        c=tuple(int(v) for v in np.clip(c*(0.92+0.16*rng.random()),0,255)); hv=int(40+215*depth)
        p=[(x,y),(x+dx*.5-dy/L*bend,y+dy*.5+dx/L*bend),(x+dx,y+dy)]
        for ox in (0,n,-n):
            for oy in (0,n,-n):
                if (ox or oy) and not(-L*2<x+ox<n+L*2 and -L*2<y+oy<n+L*2): continue
                q=[(px+ox,py+oy) for px,py in p]
                d.line(q,fill=c,width=width); dh.line(q,fill=hv,width=width)
    img=img.filter(ImageFilter.GaussianBlur(.6)); h=ndi.gaussian_filter(np.asarray(hgt,float)/255,1.0,mode='wrap')
    img.save(f'{G}/{name}_albedo.png'); normal_from_height(h,nstr).save(f'{G}/{name}_normal.png'); print(name)

grass('fairway_light',2048,150000,17,2,(52,76,26),(124,150,66),.02,lay=math.pi/2,contrast=.5,nstr=1.6)
grass('fairway_dark',2048,150000,17,2,(42,66,24),(98,126,54),.02,lay=-math.pi/2,contrast=.5,nstr=1.6)
grass('green',1024,110000,6,1,(70,98,40),(128,158,78),.0,contrast=.35,nstr=.9)
grass('rough_a',2048,70000,46,3,(38,54,20),(116,134,58),.10,contrast=1.2)
grass('rough_b',2048,70000,52,3,(44,56,22),(134,140,66),.20,contrast=1.3)

n=1024 # sand
h=tile_noise(n,[(6,1),(17,.5),(60,.25)],3)*.6+ndi.gaussian_filter(rng.random((n,n)),.8,mode='wrap')*.6
g=rng.random((n,n)); v=(0.80+0.13*tile_noise(n,[(5,1),(14,.6)],5)+(g-.5)*.12)[...,None]
Image.fromarray(np.clip(v*np.array([232,216,184]),0,255).astype(np.uint8)).save(f'{G}/sand_albedo.png'); normal_from_height(h,3).save(f'{G}/sand_normal.png')

n=2048 # forest floor: fallen leaves over soil
img=Image.new('RGB',(n,n),(48,38,26)); hh=Image.new('L',(n,n),0); d=ImageDraw.Draw(img); dh=ImageDraw.Draw(hh)
pal=np.array([(112,82,48),(92,66,38),(134,104,62),(74,54,34),(98,90,48),(70,78,36)],float)
for i in range(26000):
    x,y=rng.random(2)*n; a=rng.random()*6.283; L=14+rng.random()*20; w=L*(.3+.2*rng.random())
    c=tuple(int(v) for v in pal[rng.integers(len(pal))]*(0.45+.6*i/26000)*(0.85+.3*rng.random()))
    pts=[(math.cos(a)*u*L-math.sin(a)*v*w,math.sin(a)*u*L+math.cos(a)*v*w) for u,v in((-1,0),(-.4,.8),(.3,.7),(1,0),(.3,-.7),(-.4,-.8))]
    for ox in(0,n,-n):
        for oy in(0,n,-n):
            if -40<x+ox<n+40 and -40<y+oy<n+40:
                q=[(x+ox+px,y+oy+py) for px,py in pts]; d.polygon(q,fill=c); dh.polygon(q,fill=int(30+225*i/26000))
img.filter(ImageFilter.GaussianBlur(.6)).save(f'{G}/forest_albedo.png'); normal_from_height(ndi.gaussian_filter(np.asarray(hh,float)/255,1,mode='wrap'),2).save(f'{G}/forest_normal.png')

# Digits 0-9 for yardage signs
from PIL import ImageFont
d10=Image.new('RGB',(2560,384),(9,34,20)); dd=ImageDraw.Draw(d10); f=ImageFont.truetype('arialbd.ttf',330)
for i in range(10): dd.text((i*256+128,192),str(i),font=f,fill=(244,242,230),anchor='mm')
d10.save(f'{G}/digits.png')

# Hitting mat turf and bark
grass('mat',1024,120000,8,2,(24,62,34),(60,120,66),0,contrast=.2,nstr=1.2)
n=1024; yy,xx=np.mgrid[0:n,0:n]/n
w=tile_noise(n,[(5,1),(11,.5)],11); ridges=np.abs(np.sin((xx*14+w*1.6)*math.pi)); cracks=tile_noise(n,[(20,1),(48,.7)],12)
b=np.clip(.2+.6*ridges**.6+.35*(cracks-.5),0,1)
Image.fromarray(np.clip(b[...,None]*np.array([128,112,92])+12,0,255).astype(np.uint8)).save(f'{T}/bark_albedo.png'); normal_from_height(ndi.gaussian_filter(b,1.2,mode='wrap'),9).save(f'{T}/bark_normal.png')

def save_cutout(layer,fill,path,size):
    """Bleed colour into transparent pixels so mipmaps don't show halos."""
    a=np.asarray(layer).astype(float); al=a[...,3:]/255; rgb=a[...,:3]*al
    for s in (3,12,40):
        k=np.dstack([ndi.gaussian_filter(rgb[...,c],s) for c in range(3)]); kw=ndi.gaussian_filter(al[...,0],s)[...,None]
        rgb=np.where(al>.02,a[...,:3],k/np.maximum(kw,1e-4)) if s==3 else np.where((al<=.02)&(rgb.sum(2,keepdims=True)<15),np.array(fill,float),rgb)
        break
    rgb=np.where(rgb.sum(2,keepdims=True)<20,np.array(fill,float),rgb)
    Image.fromarray(np.dstack([rgb,a[...,3]]).clip(0,255).astype(np.uint8),'RGBA').resize((size,size),Image.LANCZOS).save(path); print(path)

def leaf(d,x,y,a,L,W,c):
    pts=[]
    for u in np.linspace(0,1,9): pts.append((u,math.sin(u**.8*math.pi)*.5))
    poly=pts+[(u,-v) for u,v in reversed(pts)]
    tr=lambda u,v:(x+math.cos(a)*u*L-math.sin(a)*v*W,y+math.sin(a)*u*L+math.cos(a)*v*W)
    d.polygon([tr(u,v) for u,v in poly],fill=c+(255,)); half=[tr(u,v) for u,v in pts]+[tr(1,0),tr(0,0)]
    d.polygon(half,fill=tuple(int(v*.88) for v in c)+(255,)); d.line([tr(0,0),tr(1,0)],fill=tuple(min(255,int(v*1.18)) for v in c)+(255,),width=3)

N=2048
for name,cols in(('leaves_a',[(70,98,36),(88,116,44),(104,130,54),(56,82,30)]),('leaves_b',[(84,102,38),(108,122,48),(126,134,58),(66,86,32)])):
    im=Image.new('RGBA',(N,N),(0,0,0,0)); d=ImageDraw.Draw(im); tips=[]
    def twig(x,y,a,L,w,lev):
        for i in range(12):
            nx,ny=x+math.cos(a)*L/12,y+math.sin(a)*L/12; d.line([(x,y),(nx,ny)],fill=(84,66,44,255),width=max(2,int(w))); x,y=nx,ny; a+=rng.normal(0,.09); w*=.94
            tips.append((x,y,a,i/12))
            if lev and i%2==1: twig(x,y,a+rng.choice([-1,1])*(.6+.5*rng.random()),L*(.62-.03*i),w*.6,lev-1)
    twig(N*.5,N*.97,-math.pi/2,N*.78,20,2)
    order=rng.permutation(len(tips))
    for k,i in enumerate(order):
        x,y,a,f=tips[i]
        for s in(-1,1):
            c=np.array(cols[rng.integers(len(cols))],float)*(.6+.5*k/len(tips)); leaf(d,x,y,a+s*(.7+.5*rng.random()),N*(.055+.03*rng.random()),N*.04,tuple(int(v) for v in c))
    save_cutout(im,(78,102,40),f'{T}/{name}.png',1024)

im=Image.new('RGBA',(N,N),(0,0,0,0)); d=ImageDraw.Draw(im) # conifer branch
def needles(x,y,a,L,w,lev):
    k=26
    for i in range(k):
        nx,ny=x+math.cos(a)*L/k,y+math.sin(a)*L/k; d.line([(x,y),(nx,ny)],fill=(70,54,38,255),width=max(2,int(w)))
        for s in(-1,1):
            for _ in range(5):
                b=a+s*(.55+.5*rng.random()); q=N*(.032+.016*rng.random()); c=.6+.55*rng.random(); px,py=x+(nx-x)*rng.random(),y+(ny-y)*rng.random()
                d.line([(px,py),(px+math.cos(b)*q,py+math.sin(b)*q)],fill=(int(50*c),int(80*c),int(44*c),255),width=5)
        x,y=nx,ny; a+=rng.normal(0,.02)
        if lev and i>1 and i%2==0:
            for s in(-1,1): needles(x,y,a+s*.85,L*.52*(1-i/k)+N*.05,w*.5,lev-1)
needles(N*.5,N*.98,-math.pi/2,N*.9,16,1)
save_cutout(im,(44,68,38),f'{T}/needles.png',1024)

im=Image.new('RGBA',(N,N),(0,0,0,0)); d=ImageDraw.Draw(im) # rough grass tuft
for i in range(420):
    x=N*(.5+rng.normal(0,.17)); L=N*(.35+.55*rng.random()); lean=(x/N-.5)*.9+rng.normal(0,.22); w=N*(.006+.006*rng.random()); f=i/420
    c=np.array((62,84,32),float)*(1-f)+np.array((132,150,70),float)*f
    if rng.random()<.14: c=np.array((178,164,104),float)
    P=[(x+lean*L*u**1.8,N-L*u*(1-.12*abs(lean)*u),w*(1-u)**.7) for u in np.linspace(0,1,12)]
    d.polygon([(a-q,b) for a,b,q in P]+[(a+q,b) for a,b,q in reversed(P)],fill=tuple(int(v) for v in c*(.85+.3*rng.random()))+(255,))
save_cutout(im,(90,112,48),f'{T}/tuft.png',512)

# Sky panorama: blue gradient, sun glow and soft cumulus
W,H=4096,2048; v,u=np.mgrid[0:H,0:W]; el=(.5-v/H)*math.pi; az=(u/W-.5)*2*math.pi
z=np.clip(np.sin(el),0,1)[...,None]
sky=np.array([176,205,228])*(1-z**.42)+np.array([58,112,186])*z**.42
sd=np.array([math.cos(.72)*math.sin(-2.3),math.sin(.72),math.cos(.72)*math.cos(-2.3)])
dv=np.dstack([np.cos(el)*np.sin(az),np.sin(el),np.cos(el)*np.cos(az)]); cs=np.clip((dv@sd),0,1)
sky=sky+(cs**12*30+cs**300*170)[...,None]
yy=np.maximum(np.sin(el),.02); px=np.cos(el)*np.sin(az)/(yy+.12)*1.5; py=np.cos(el)*np.cos(az)/(yy+.12)*1.5
def fbm(px,py,seed):
    r=np.random.default_rng(seed); o=0
    for k in range(7):
        g=r.random((128,128)); f=1.1*2**k; o=o+ndi.map_coordinates(g,[(px*f+k*17.3)%128,(py*f+k*9.1)%128],order=1,mode='grid-wrap')*.55**k
    return o/sum(.55**k for k in range(7))
c=fbm(px,py,1); c2=fbm(px+.10*sd[0],py+.10*sd[2],1)
den=np.clip((c-.53)/.13,0,1); den=den*den*(3-2*den)*np.clip((np.sin(el)-.015)/.10,0,1)
lit=np.clip(.95+(c-c2)*1.7-(den*.08),.72,1.05)[...,None]
cloud=lit*np.array([255,252,247])*(1-.12*(1-z))
sky=sky*(1-den[...,None]*.93)+cloud*den[...,None]*.93
Image.fromarray(np.clip(sky,0,255).astype(np.uint8)).save(f'{S}/sky.png'); print('sky')
