"""Puts the Poly Haven art into Assets/Art in place of the script-made stand-ins. Run after make_cards.py."""
import numpy as np, os, json, math, shutil
from PIL import Image
from scipy import ndimage as ndi
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); P=os.path.join(os.path.dirname(ROOT),'Poly Haven'); A=os.path.join(ROOT,'Assets','Art'); W=os.path.join(ROOT,'tools','out')
# Photo textures keep their detail; the average colour is steered to a golf-course one (mix = how far)
for src,dst,target,mix in(('sparse_grass','rough_a',(76,92,38),.9),('leafy_grass','rough_b',(80,90,40),.75),('forest_leaves_02','forest',(80,66,44),.8)):
    im=np.asarray(Image.open(f'{P}/{src}/{src}_Diffuse.jpg').convert('RGB')).astype(float); m=im.reshape(-1,3).mean(0); print(src,m.round()); g=1+(np.array(target)/m-1)*mix
    low=np.dstack([ndi.gaussian_filter(im[...,c],90,mode='wrap') for c in range(3)]); im=im*(1-.6*(1-m/np.maximum(low,1)))   # even out large blotches that would repeat
    Image.fromarray((im*g).clip(0,255).astype(np.uint8)).save(f'{A}/Ground/{dst}_albedo.png'); Image.open(f'{P}/{src}/{src}_nor_gl.jpg').convert('RGB').save(f'{A}/Ground/{dst}_normal.png')
def bleed(im,path,size):
    a=np.asarray(im.convert('RGBA')).astype(float); al=a[...,3]; solid=al>140; i=ndi.distance_transform_edt(~solid,return_distances=False,return_indices=True); rgb=a[...,:3][i[0],i[1]]
    Image.fromarray(np.dstack([rgb,al]).astype(np.uint8),'RGBA').resize((size,size),Image.LANCZOS).save(path)
# coast_sand_01 is full of pebbles and plants up close, so bunkers keep the clean script-made sand
for n,s,c in(('leaves_a',1024,(.07,.28,.97,1)),('leaves_b',1024,(.04,.31,.94,1)),('tuft',512,(.12,.44,.88,1))): raw=Image.open(f'{W}/{n}_raw.png'); w,h=raw.size; bleed(raw.crop((int(c[0]*w),int(c[1]*h),int(c[2]*w),int(c[3]*h))),f'{A}/Trees/{n}.png',s)
t=np.asarray(Image.open(f'{A}/Trees/tuft.png')).astype(float); f=np.linspace(0,1,len(t))[:,None]   # tuft: green all over, and dark at the roots
g=t[...,:3].mean(-1)*(1.1-.75*f**2); Image.fromarray(np.dstack([g*.92,g*1.22,g*.42,t[...,3]]).clip(0,255).astype(np.uint8),'RGBA').save(f'{A}/Trees/tuft.png')
for q in('conifer','conifer_2','conifer_3'): bleed(Image.open(f'{A}/Trees/{q}_billboard.png'),f'{A}/Trees/{q}_billboard.png',1024)
F=f'{P}/fir_sapling_medium/textures/fir_sapling_medium_'
d=Image.open(F+'twigs_diff_1k.png').convert('RGB'); d.putalpha(Image.open(F+'twigs_alpha_1k.png').convert('L')); bleed(d,f'{A}/Trees/needles.png',1024)
shutil.copy(F+'branches_diff_1k.png',f'{A}/Trees/firbark_albedo.png'); shutil.copy(F+'branches_nor_gl_1k.png',f'{A}/Trees/firbark_normal.png')
# Sky: read the HDR, find the sun and the horizon colour so the scene's light and haze match
src=f'{P}/farm_field_puresky/farm_field_puresky_4k.hdr'; shutil.copy(src,f'{A}/Sky/sky_hdr.hdr'); b=open(src,'rb').read(); p=b.index(b'\n\n')+2; e=b.index(b'\n',p); _,H,_,Wd=b[p:e].split(); H,Wd=int(H),int(Wd); q=np.frombuffer(b,np.uint8,offset=e+1); o=0; img=np.zeros((H,Wd,4),np.uint8)
for y in range(H):
    assert q[o]==2 and q[o+1]==2; o+=4
    for c in range(4):
        x=0
        while x<Wd:
            n=int(q[o]); o+=1
            if n>128: img[y,x:x+n-128,c]=q[o]; o+=1; x+=n-128
            else: img[y,x:x+n,c]=q[o:o+n]; o+=n; x+=n
rgb=img[...,:3].astype(float)*np.ldexp(1.0,img[...,3].astype(int)-136)[...,None]; L=rgb@[.2126,.7152,.0722]; sm=ndi.uniform_filter(np.minimum(L,1e4),9); y,x=np.unravel_index(sm.argmax(),sm.shape)
el=(.5-(y+.5)/H)*math.pi; lon=(.5-(x+.5)/Wd)*2*math.pi; up=rgb[:H//2]; med=np.median(L[int(H*.1):int(H*.45)]); hz=np.median(rgb[int(H*.465):int(H*.495)].reshape(-1,3),0)
j=dict(sunElevation=el,sunLongitude=lon,skyLevel=float(med),horizon=hz.tolist()); json.dump(j,open(f'{A}/Sky/sky.json','w'),indent=1); print(j,'el deg',math.degrees(el),'peak',L.max())
t=rgb*(.42/med); Image.fromarray(((np.clip(t,0,1)**(1/2.2))*255).astype(np.uint8)).resize((1400,700)).save(f'{W}/sky.jpg')
