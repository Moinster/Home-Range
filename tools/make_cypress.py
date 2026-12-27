"""The dense, dark spray a cypress carries, laid out from the twigs of the scanned fir. Then: blender --background --factory-startup --python tools/make_trees.py -- cypress"""
import os, math, random
from PIL import Image, ImageEnhance, ImageFilter
T=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'Assets','Art','Trees'); a=Image.open(T+'/needles.png').convert('RGBA'); k=a.width/1024
twig=[a.crop([int(v*k) for v in b]) for b in ((310,405,665,800),(645,460,985,855),(660,35,970,385))]; twig=[t.crop(t.getbbox()) for t in twig]; r=random.Random(6); N=1024; W=Image.new('RGBA',(N,N))
def put(x,y,deg,size,light):
    t=twig[r.randrange(3)]; t=t.resize((max(8,int(t.width*size/t.height*.9)),int(size)),3); t=ImageEnhance.Brightness(t).enhance(light); d=Image.new('RGBA',(int(size*2.6),)*2); c=d.width//2; d.paste(t,(c-t.width//2,c-t.height)); d=d.rotate(-deg,3); W.alpha_composite(d,(max(0,min(N-d.width,int(x-c))),max(0,min(N-d.height,int(y-c)))))
for layer,(light,size) in enumerate(((.55,185),(.75,165),(1,140))):
    for b in range(9):
        t=-1.15+b*.2875+r.gauss(0,.06); L=N*(.80-.20*abs(t))*(.9+.14*r.random())
        for i in range(9): f=.12+.80*i/8; s=1 if i%2 else -1; put(N/2+math.sin(t)*L*f*.92,N*.97-math.cos(t)*L*f,math.degrees(t)+s*(46-26*f)+r.gauss(0,9),size*(1.05-.3*f),light*(.8+.25*f))
A=W.getchannel('A').point(lambda v:255 if v>90 else int(v*1.4)); rgb=W.convert('RGB'); m=W.getchannel('A').point(lambda v:255 if v>128 else 0); px=Image.new('RGB',(N,N),(38,50,26)); px.paste(rgb,(0,0),m); px.putalpha(A); px.save(T+'/cypress_leaves.png')
