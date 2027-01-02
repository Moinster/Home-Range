"""A stand-in for the map servers and the Scottish height storage, with a small invented links course, so the Scottish
source can be tested without the internet: python tools/fake_scotland.py <port>. Two holes share one green, the sea lies
in the east, a survey has a gap that an older one fills, and gorse, a tree and a house stand on the land."""
import io,sys,struct,re,json,urllib.parse
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
import numpy as np
from PIL import Image
E0,N0=350000,718000                    # middle of the invented course, on the edge between two files
def ground(e,n): return 6+2*np.sin(e/60)+1.5*np.cos(n/45)+(e-E0)*-.004
SEA=E0+430
GORSE=(E0-150,N0+100,14); TREE=(E0-220,N0-60,3.5); HOUSE=(E0-300,N0-250)
def top(e,n):
    u=np.zeros_like(e); u[np.hypot(e-GORSE[0],n-GORSE[1])<GORSE[2]]=1.6; d=np.hypot(e-TREE[0],n-TREE[1]); u=np.maximum(u,np.where(d<TREE[2],9*np.sqrt(np.maximum(0,1-(d/TREE[2])**2)),0)); u[(abs(e-HOUSE[0])<8)&(abs(n-HOUSE[1])<6)]=7; return u
def lzw(a):
    b=io.BytesIO(); Image.fromarray(a.astype('<f4'),'F').save(b,'TIFF',compression='tiff_lzw',tiffinfo={278:a.shape[0]}); t=Image.open(io.BytesIO(b.getvalue())); o,l=t.tag_v2[273],t.tag_v2[279]; assert len(o)==1 and t.tag_v2.get(317,1)==1,(len(o),t.tag_v2.get(317)); return b.getvalue()[o[0]:o[0]+l[0]]
def tile(e0,n1,wide,px,kind,hole):
    w=int(wide/px); k=-(-w//256); off,ln,body=[],[],[]; at=8+2+14*12+4+64+k*k*8
    for r in range(k):
        for c in range(k):
            y,x=np.mgrid[0:256,0:256]; e=e0+(c*256+x+.5)*px; n=n1-(r*256+y+.5)*px
            if abs(e-E0).min()>900 or abs(n-N0).min()>900: off.append(at); ln.append(0); continue
            z=ground(e,n)+(top(e,n) if kind=='dsm' else 0); z=np.where(e>SEA,-9999,z); z=np.where((e>=e0+wide)|(n<=n1-wide),0,z)      # real files hold zeros past their edge
            if hole: z=np.where(np.hypot(e-E0-60,n-N0+80)<40,-9999,z)
            d=lzw(z); off.append(at); ln.append(len(d)); body.append(d); at+=len(d)
    x=8+2+14*12+4; T=[(256,4,1,w),(257,4,1,w),(258,3,1,32),(259,3,1,5),(262,3,1,1),(277,3,1,1),(322,3,1,256),(323,3,1,256),(324,4,k*k,x+64+4*0),(325,4,k*k,x+64+k*k*4),(339,3,1,3),(33550,12,3,x),(33922,12,6,x+24-8),(42113,2,6,0)]
    ex=struct.pack('<3d',px,px,0)+struct.pack('<5d',0,0,e0,n1,0)          # scale, then tie point, sharing one zero
    h=b'II*\0'+struct.pack('<I',8)+struct.pack('<H',len(T))
    for t,ty,c,v in T: h+=struct.pack('<HHI',t,ty,c)+(struct.pack('<I',v) if t!=42113 else struct.pack('<I',x+64+k*k*8))
    h+=struct.pack('<I',0)+ex+struct.pack(f'<{k*k}I',*[o+8 for o in off])+struct.pack(f'<{k*k}I',*ln)+b'-9999\0\0\0'; return h+b''.join(body)
F={}
for kind in ('dtm','dsm'):
    for sq,e in (('NO41NE',345000),('NO51NW',350000)): F[f'lidar/phase-5/{kind}/27700/gridded/{sq}_50CM_{kind.upper()}_PHASE5.tif']=tile(e,720000,5000,2,kind,True)
    for sq,e in (("NO41",340000),("NO51",350000)): F[f'lidar/phase-2/{kind}/27700/gridded/{sq}_1M_{kind.upper()}_PHASE2.tif']=tile(e,720000,10000,4,kind,False)
# The map, placed by the same grid formula turned round by small steps
import math
def grid(lat,lon):
    A,B,F0=6377563.396,6356256.909,.9996012717; p,l=map(math.radians,(lat,lon)); a=6378137; e2=.00669437999014; v=a/math.sqrt(1-e2*math.sin(p)**2); x,y,z=v*math.cos(p)*math.cos(l),v*math.cos(p)*math.sin(l),v*(1-e2)*math.sin(p); s=math.pi/648000; k=1+20.4894e-6; rx,ry,rz=-.1502*s,-.2470*s,-.8421*s
    X,Y,Z=-446.448+k*x-rz*y+ry*z,125.157+rz*x+k*y-rx*z,-542.060-ry*x+rx*y+k*z; f=1-B*B/A/A; q=math.hypot(X,Y); p=math.atan2(Z,q*(1-f))
    for _ in range(8): v=A/math.sqrt(1-f*math.sin(p)**2); p=math.atan2(Z+f*v*math.sin(p),q)
    l=math.atan2(Y,X); sn,cs,t=math.sin(p),math.cos(p),math.tan(p)**2; n=(A-B)/(A+B); v=A*F0/math.sqrt(1-f*sn*sn); r=A*F0*(1-f)/(1-f*sn*sn)**1.5; h=v/r-1; d,u=p-math.radians(49),p+math.radians(49)
    m=B*F0*((1+n+1.25*n*n+1.25*n**3)*d-(3*n+3*n*n+2.625*n**3)*math.sin(d)*math.cos(u)+(1.875*n*n+1.875*n**3)*math.sin(2*d)*math.cos(2*u)-35/24*n**3*math.sin(3*d)*math.cos(3*u)); k=l-math.radians(-2)
    return 400000+k*v*cs+k**3*v/6*cs**3*(v/r-t), m-100000+k*k*v/2*sn*cs+k**4*v/24*sn*cs**3*(5-t+9*h)
def back(e,n):
    la,lo=56.35,-2.81
    for _ in range(8): a,b=grid(la,lo); la+=(n-b)/111300; lo+=(e-a)/(111300*math.cos(math.radians(la)))
    return la,lo
N=[];W=[]
def way(pts,closed=False,**tags):
    ids=[]
    for x,y in pts: la,lo=back(E0+x,N0+y); N.append(f'<node id="{len(N)+1}" lat="{la:.7f}" lon="{lo:.7f}"/>'); ids.append(len(N))
    if closed: ids.append(ids[0])
    W.append((f'<way id="{900+len(W)}">'+''.join(f'<nd ref="{i}"/>' for i in ids)+''.join(f'<tag k="{k.replace("__",":")}" v="{v}"/>' for k,v in tags.items())+'</way>'))
ring=lambda x,y,a,b:[(x+a*math.cos(i*math.pi/12),y+b*math.sin(i*math.pi/12)) for i in range(24)]
way([(-350,-300),(380,-300),(380,300),(-350,300)],True,leisure='golf_course',name='Invented Links')
way([(-250,-150),(100,0)],golf='hole',ref='1',par='4'); way([(330,220),(145,8)],golf='hole',ref='2',par='4')
way(ring(122,4,40,16),True,golf='green'); way(ring(-250,-150,6,4),True,golf='tee'); way(ring(330,220,6,4),True,golf='tee'); way(ring(60,-25,5,5),True,golf='bunker')
way([(-200,-160),(90,-40),(80,10),(-210,-110)],True,golf='fairway'); way([(300,170),(170,20),(140,40),(280,200)],True,golf='fairway')
way([(430,-1500),(430,1500)],natural='coastline'); way([(x-300,y-250) for x,y in ((-8,-6),(8,-6),(8,6),(-8,6))],True,building='house')
OSM='<?xml version="1.0" encoding="UTF-8"?><osm version="0.6">'+''.join(N)+''.join(W)+'</osm>'
la,lo=back(E0,N0); FOUND=[dict(type='golf_course',osm_type='way',osm_id=900,name='Invented Links',lat=str(la),lon=str(lo),address=dict(town='St Andrews',state='Alba / Scotland',country_code='gb'),boundingbox=[str(back(E0,N0-300)[0]),str(back(E0,N0+300)[0]),str(back(E0-350,N0)[1]),str(back(E0+380,N0)[1])])]
SENT=[0]
class Q(BaseHTTPRequestHandler):
    def log_message(s,*a): pass
    def out(s,b,code=200): s.send_response(code); s.send_header('Content-Length',str(len(b))); s.end_headers(); s.wfile.write(b); SENT[0]+=len(b)
    def do_POST(s): s.rfile.read(int(s.headers['Content-Length'])); s.out(OSM.encode())
    def do_GET(s):
        u=urllib.parse.urlparse(s.path); q=urllib.parse.parse_qs(u.query)
        if u.path=='/sent': return s.out(str(SENT[0]).encode())
        if u.path=='/search': return s.out(json.dumps(FOUND).encode())
        if 'prefix' in q: return s.out(('<R>'+''.join(f'<Contents><Key>{k}</Key></Contents>' for k in F if k.startswith(q['prefix'][0]))+'</R>').encode())
        b=F.get(u.path[1:]); m=re.match(r'bytes=(\d+)-(\d+)',s.headers.get('Range',''))
        if b is None or not m: return s.out(b'no',404)
        s.out(b[int(m[1]):int(m[2])+1],206)
if __name__=='__main__': print('ready',{k.split('/')[-1]:len(v) for k,v in F.items()},flush=True); ThreadingHTTPServer(('127.0.0.1',int(sys.argv[1])),Q).serve_forever()
