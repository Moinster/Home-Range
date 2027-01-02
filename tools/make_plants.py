"""Models the garden and wild plants that courses place by name (plants.json): leaves, petals and twigs are modeled one by one, photographed for
the leaf pictures, and set on modeled stems. Small plants get three levels of detail, trees four (the last is a picture). Run:
blender --background --factory-startup --python tools/make_plants.py -- azalea_pink willow ...      (no names: all of them)
-- preview <png> <names> draws them side by side instead of saving models.
-- models <names> makes only the models again and keeps every picture there is."""
import bpy, math, random, os, sys, json
import numpy as np
from mathutils import Vector as V, Matrix
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from treebend import Flex, timber
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); T=os.path.join(ROOT,'Assets','Art','Plants'); os.makedirs(T,exist_ok=True); W=os.path.join(ROOT,'tools','out','plants'); os.makedirs(W,exist_ok=True)
ARG=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []; PREVIEW=ARG[1] if ARG and ARG[0]=='preview' else None; MODELS=bool(ARG) and ARG[0]=='models'; ONLY=ARG[2:] if PREVIEW else ARG[1:] if MODELS else ARG
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; UP=V((0,0,1)); TAU=math.tau
lin=lambda c: tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c)
def mixc(a,b,t): return tuple(x+(y-x)*t for x,y in zip(a,b))
def jig(r,c,a=.12): k=1+r.uniform(-a,a); return tuple(max(0,min(1,x*k*(1+r.uniform(-a,a)*.35))) for x in c)
def rv(r,s=1.): return V((r.gauss(0,s),r.gauss(0,s),r.gauss(0,s)))
def side_of(d,hint=UP): s=d.cross(hint); return s.normalized() if s.length>1e-4 else V((1,0,0))

# ---------------------------------------------------------------- small parts for the pictures: seen from -y, z up, one unit wide
class Bits:
    def __init__(s): s.v=[];s.f=[];s.c=[]
    def grid(s,pts,cols,n):          # rows of n points
        b=len(s.v); s.v+=pts; s.c+=cols
        for i in range(len(pts)//n-1):
            for j in range(n-1): a=b+i*n+j; s.f.append((a,a+1,a+n+1,a+n))
    def leaf(s,p,d,face,L,w,col,r,fold=.22,curl=.25,tip=1.15,edge=None,seg=6):
        """A leaf from p along d. face = the way its upper side looks; fold lifts the halves, curl bends the tip away."""
        d=d.normalized(); q=(face-d*face.dot(d)); q=q.normalized() if q.length>1e-4 else side_of(d); x=d.cross(q).normalized(); pts=[];cs=[]; col=jig(r,col); mid=mixc(col,(.80,.86,.55),.22); rim=edge or mixc(col,(.05,.09,.03),.12)
        for i in range(seg+1):
            t=i/seg; k=math.sin(math.pi*min(1,t**(.75 if tip>1 else 1.1)))**.8*w/2 if 0<t<1 else w*.03; c=p+d*(L*t)-q*(curl*L*t*t)
            for j,o in enumerate((-1,-.5,0,.5,1)): pts.append(c+x*(o*k)+q*(abs(o)*k*fold*2)); g=1+.10*(t-.5); cc=(rim,col,mid,col,rim)[j]; cs.append(tuple(min(1,e*g) for e in cc))
        s.grid(pts,cs,5)
    def rod(s,pts,r0,r1,col):
        n=6; ps=[];cs=[]
        for i,p in enumerate(pts):
            d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized(); a=side_of(d,V((0,1,.1))); b=d.cross(a); k=r0+(r1-r0)*i/max(1,len(pts)-1)
            for j in range(n+1): t=j/n*TAU; ps.append(p+(a*math.cos(t)+b*math.sin(t))*k); cs.append(col)
        s.grid(ps,cs,n+1)
    def flower(s,p,n,size,petals,wide,cup,inner,outer,r,heart=None,hr=.14,notch=0,ruffle=.05,spin=None):
        n=n.normalized(); a=side_of(n,V((.2,.1,1))); b=n.cross(a); o=r.uniform(0,TAU) if spin is None else spin
        for k in range(petals):
            t=o+k/petals*TAU+r.gauss(0,.05); d=a*math.cos(t)+b*math.sin(t); x=n.cross(d); L=size*r.uniform(.9,1.08); pts=[];cs=[]; co=jig(r,outer,.07); ci=jig(r,inner,.05); w=wide*size
            for i in range(6):
                u=i/5; prof=(math.sin(math.pi*min(1,.10+.80*u))**.75)*w/2; out=L*u*math.cos(cup*(1-.35*u)); hi=L*u*math.sin(cup)*(1-.35*u)
                for j in(-1,-.5,0,.5,1):
                    back=notch*L*(1-abs(j))*(u==1); pts.append(p+d*(out-back)+x*(j*prof)+n*(hi+ruffle*size*math.sin(j*4+k)*u-abs(j)*0.05*size*(1-u)+k*.0015)); cs.append(mixc(ci,co,min(1,u*1.5)) if j else mixc(ci,mixc(co,ci,.25),min(1,u*1.3)))
            s.grid(pts,cs,5)
        if heart: s.dome(p+n*size*.03,n,hr*size,heart,r)
    def dome(s,p,n,R,col,r,h=.6):
        a=side_of(n,V((.2,.1,1))); b=n.cross(a); pts=[];cs=[]
        for i in range(5):
            e=i/4*math.pi/2
            for j in range(11): t=j/10*TAU; pts.append(p+(a*math.cos(t)+b*math.sin(t))*(R*math.cos(e))+n*(R*h*math.sin(e))); cs.append(jig(r,col,.18) if j<10 else pts and cs[-10])
        s.grid(pts,cs,11)
def shot(bits,w,h,x0,x1,z0,z1,back=None):
    """One picture of small parts, plain light from above and in front, dark where parts crowd."""
    if MODELS: return np.zeros((h,w,4),np.float32)
    me=bpy.data.meshes.new('bits'); me.from_pydata(bits.v,[],bits.f); ca=me.color_attributes.new('C','FLOAT_COLOR','POINT'); ca.data.foreach_set('color',np.array([(*lin(c[:3]),1) for c in bits.c],np.float32).ravel()); me.polygons.foreach_set('use_smooth',[True]*len(me.polygons)); o=bpy.data.objects.new('bits',me); sc.collection.objects.link(o)
    m=bpy.data.materials.new('bits'); m.use_nodes=True; nt=m.node_tree; nt.nodes.clear(); N=nt.nodes.new; k=nt.links.new; out=N('ShaderNodeOutputMaterial'); em=N('ShaderNodeEmission'); vc=N('ShaderNodeVertexColor'); vc.layer_name='C'; ao=N('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.10; ao.samples=6; ge=N('ShaderNodeNewGeometry'); dt=N('ShaderNodeVectorMath'); dt.operation='DOT_PRODUCT'; dt.inputs[1].default_value=V((-.25,-.55,.80)).normalized(); ab=N('ShaderNodeMath'); ab.operation='ABSOLUTE'
    r1=N('ShaderNodeMapRange'); r1.inputs['To Min'].default_value=.58; r1.inputs['To Max'].default_value=1.08; r2=N('ShaderNodeMapRange'); r2.inputs['To Min'].default_value=.30; mu=N('ShaderNodeMath'); mu.operation='MULTIPLY'; sl=N('ShaderNodeVectorMath'); sl.operation='SCALE'
    k(ge.outputs['Normal'],dt.inputs[0]); k(dt.outputs['Value'],ab.inputs[0]); k(ab.outputs[0],r1.inputs['Value']); k(ao.outputs['AO'],r2.inputs['Value']); k(r1.outputs[0],mu.inputs[0]); k(r2.outputs[0],mu.inputs[1]); k(vc.outputs['Color'],sl.inputs[0]); k(mu.outputs[0],sl.inputs['Scale']); k(sl.outputs[0],em.inputs['Color']); k(em.outputs[0],out.inputs[0]); me.materials.append(m)
    cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=max(x1-x0,z1-z0); cam.clip_end=20; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); co.location=((x0+x1)/2,-6,(z0+z1)/2); co.rotation_euler=(math.pi/2,0,0); sc.camera=co
    for q in sc.objects: q.hide_render=q is not o
    sc.render.engine='CYCLES'; sc.cycles.samples=20; sc.cycles.use_denoising=False; sc.render.film_transparent=True; sc.render.resolution_x=w; sc.render.resolution_y=h; sc.render.resolution_percentage=100; sc.view_settings.view_transform='Standard'; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; f=os.path.join(W,f'_{os.getpid()}.png'); sc.render.filepath=f; bpy.ops.render.render(write_still=True)
    im=bpy.data.images.load(f); im.colorspace_settings.name='Non-Color'; a=np.empty(w*h*4,np.float32); im.pixels.foreach_get(a); a=a.reshape(h,w,4); bpy.data.images.remove(im); bpy.data.objects.remove(o); bpy.data.objects.remove(co); bpy.data.meshes.remove(me)
    if back: al=a[...,3:]; a[...,:3]=a[...,:3]*al+np.array(back)*(1-al); a[...,3]=1
    return a
def save_png(a,path):
    h,w=a.shape[:2]; im=bpy.data.images.new('p',w,h,alpha=True); im.colorspace_settings.name='Non-Color'; im.alpha_mode='STRAIGHT'; im.pixels.foreach_set(np.ascontiguousarray(a,np.float32).ravel()); im.filepath_raw=path; im.file_format='PNG'; im.save(); bpy.data.images.remove(im)
class Atlas:
    """Pictures of one plant side by side; at() tells where each lies."""
    def __init__(s,w=1024,h=1024): s.a=np.zeros((h,w,4),np.float32); s.w,s.h=w,h; s.r={}
    def put(s,name,bits,x,y,w,h,box=None,back=None):
        b=box or (-.5*w/h,.5*w/h,0,1); s.a[y:y+h,x:x+w]=shot(bits,w,h,*b,back); m=1.5; s.r[name]=((x+m)/s.w,(y+m)/s.h,(x+w-m)/s.w,(y+h-m)/s.h)

# ---- the usual pictures: a spray, a rosette seen from outside, a thicket for the dark inside
def spray(r,greens,L,w,twigs=5,leaves=9,tips=None,stem=(.33,.27,.18),spread=1.,droop=.15,fold=.22):
    b=Bits()
    for i in range(twigs):
        t=(i/(max(1,twigs-1))-.5)*1.7*spread+r.gauss(0,.06); ln=(.86-.22*abs(t))*r.uniform(.86,1.); d=V((math.sin(t),r.gauss(0,.12),math.cos(t))); pts=[V((0,0,.01))+d*(ln*k/6)+V((math.sin(t)*.10*(k/6)**2,0,-droop*abs(math.sin(t))*(k/6)**2)) for k in range(7)]; b.rod(pts,.0065,.002,jig(r,stem))
        for j in range(leaves):
            f=.20+.78*j/(leaves-1); q=f*6; k=min(5,int(q)); p=pts[k].lerp(pts[k+1],q-k); sd=1 if j%2 else -1; e=(pts[k+1]-pts[k]).normalized(); x=V((e.z,0,-e.x)); dd=(e*(.55+.5*f)+x*sd*(1.05-.6*f)+V((0,r.gauss(0,.35),0))).normalized(); b.leaf(p,dd,V((r.gauss(0,.35),-1,r.gauss(.25,.3))),L*r.uniform(.75,1.15)*(1.1-.3*f),w*r.uniform(.8,1.1),r.choice(greens),r,fold,r.uniform(.05,.4))
        if tips: tips(b,pts[-1],(pts[-1]-pts[-2]).normalized(),r)
    return b
def rosette(r,greens,L,w,n=46,R=.40,over=None,c=V((0,0,.5)),fold=.22):
    b=Bits()
    for i in range(n):
        a=r.uniform(0,TAU); q=math.sqrt(r.uniform(0,1))*R*(1-.25*i/n); p=c+V((math.cos(a)*q,.16-.22*i/n+q*.25,math.sin(a)*q)); t=a+r.gauss(0,.7); d=V((math.cos(t),r.uniform(-.45,.1),math.sin(t))); b.leaf(p-d*L*.35,d,V((0,-1,.25))+rv(r,.25),L*r.uniform(.75,1.15),w*r.uniform(.8,1.1),r.choice(greens),r,fold,r.uniform(.0,.35))
    if over: over(b,c,R,r)
    return b
def thicket(r,greens,L,w,n=230,extra=None):
    b=Bits()
    for i in range(n): p=V((r.uniform(-.62,.62),.3*(1-i/n),r.uniform(-.1,1.1))); d=V((r.gauss(0,1),r.uniform(-.3,.3),r.gauss(0,1))); b.leaf(p-d.normalized()*L*.5,d,V((0,-1,.3))+rv(r,.4),L,w,r.choice(greens),r)
    if extra: extra(b,r)
    return b
def usual(r,greens,L,w,tips=None,over=None,extra=None,dark=(.05,.08,.03),**k):
    a=Atlas(); a.put('spray',spray(r,greens,L,w,tips=tips,**k),0,0,512,512,(-.52,.52,-.01,1.03)); a.put('rosette',rosette(r,greens,L,w,over=over),512,0,512,512); a.put('spray2',spray(r,greens,L,w,tips=tips,**k),0,512,512,512,(-.52,.52,-.01,1.03)); a.put('fill',thicket(r,greens,L,w,extra=extra),512,512,512,512,back=dark); return a

# ---------------------------------------------------------------- plants: stems as tubes, foliage as bent cards that carry the pictures
class Geo:
    def __init__(s,at,sway=False): s.v=[];s.f=[];s.uv=[];s.n=[];s.mi=[];s.c=[];s.at=at.r if at else {}; s.flex=Flex() if sway else None; s.b=[]
    def lay(s,root,loose=0.):
        """The newest leaves hang on the wood nearest to root. loose: they also give along their own length, such as a palm's fronds."""
        if not s.flex: return
        new=s.v[len(s.b):]; f=s.flex.at(root); far=max(max((q-root).length for q in new),1e-4)
        for q in new: t=(q-root).length/far; s.b.append((min(1.,f+loose*t**1.5),t))
    def timber(s,wood,lod,shade):
        """Trunk, limbs and twigs, as light as this level of detail allows."""
        for p,r,_,_ in wood: s.flex.add(p,r)
        for p,r,sd,l in wood:
            t=timber(p,r,sd,l,lod)
            if t: s.tube(t[0],t[1],t[2],shade,point=t[3],known=True)
    def tube(s,path,radii,sides,shade=.8,tile=(1,.5),ribs=0,deep=.0,point=False,known=False):
        base=len(s.v); L=0; give=(([s.flex.at(q) for q in path] if known else s.flex.add(path,radii)) if s.flex else None)
        for i,(p,r) in enumerate(zip(path,radii)):
            d=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized(); q=UP.rotation_difference(d)
            if i: L+=(p-path[i-1]).length
            if point and i==len(path)-1: s.v.append(p); s.n.append(d); s.uv.append((.5*max(1,round(radii[0]*5))*tile[0],L*tile[1])); s.c.append(shade); s.b+=[(give[i],0.)] if give else []; break
            if give: s.b+=[(give[i],0.)]*(sides+1)
            for k in range(sides+1):
                a=k/sides*TAU; m=1-deep*(.5+.5*math.cos(a*ribs)) if ribs else 1; e=q@V((math.cos(a),math.sin(a),0)); g=(1-m)/max(deep,1e-6) if ribs else 0; tn=q@V((-math.sin(a),math.cos(a),0)); s.v.append(p+e*(r*m)); s.n.append((e+tn*(-deep*ribs*.5*math.sin(a*ribs) if ribs else 0)*.9).normalized()); s.uv.append((k/sides*(ribs or max(1,round(radii[0]*5)))*tile[0],L*tile[1])); s.c.append(shade*(1-.45*g))
        for i in range(len(path)-1):
            for k in range(sides): a=base+i*(sides+1)+k; s.f.append((a,a+1,base+(i+1)*(sides+1)) if point and i==len(path)-2 else (a,a+1,a+sides+2,a+sides+1)); s.mi.append(0)
    def strip(s,mid,across,cell,shade,normal,turn=False,vee=0.,loose=0.,root=None):
        """A bent band through the points mid; the picture's foot lies at the first point. normal(p) lights it."""
        u0,v0,u1,v1=s.at[cell]; b=len(s.v); n=len(mid); cols=3 if vee else 2
        for i,(m,x) in enumerate(zip(mid,across)):
            t=i/(n-1); d=(mid[min(i+1,n-1)]-mid[max(i-1,0)]).normalized(); up=x.cross(d); up=up.normalized() if up.length>1e-6 else UP
            for j in range(cols):
                o=(-1,0,1)[j] if vee else (-1,1)[j]; p=m+x*o+up*(vee*abs(o)*x.length); s.v.append(p); s.n.append(normal(p)); u=j/(cols-1); s.uv.append((u0+(u1-u0)*u,v0+(v1-v0)*t)); s.c.append(shade(p,t) if callable(shade) else shade)
        for i in range(n-1):
            for j in range(cols-1): a=b+i*cols+j; s.f.append((a,a+1,a+cols+1,a+cols)); s.mi.append(1)
        s.lay(root or mid[0],loose)
    def card(s,p,up,side,w,h,cell,shade,normal,bend=0.,seg=1,mid=False):
        nn=up.cross(side).normalized(); q0=p-up*h*.5 if mid else p; pts=[q0+up*(h*t)-nn*(bend*h*((t-.5)**2*2 if mid else t*t)) for t in [i/seg for i in range(seg+1)]]; s.strip(pts,[side*(w/2)]*(seg+1),cell,shade,normal,root=p)
    def disc(s,p,n,r,cell,cup,shade,sides=8,normal=None):
        """A flower: a shallow cup that carries a picture of it seen from the front."""
        u0,v0,u1,v1=s.at[cell]; a=side_of(n,V((.3,.2,1))); b=n.cross(a); k=len(s.v); s.v.append(p); s.uv.append(((u0+u1)/2,(v0+v1)/2)); s.n.append(((normal or n)+n*.6).normalized()); s.c.append(shade*.95)
        for i in range(sides): t=i/sides*TAU; c,q=math.cos(t),math.sin(t); s.v.append(p+(a*c+b*q)*r+n*(cup*r)); s.uv.append(((u0+u1)/2+(u1-u0)/2*c,(v0+v1)/2+(v1-v0)/2*q)); s.n.append(((normal or n)+n*.6).normalized()); s.c.append(shade)
        for i in range(sides): s.f.append((k,k+1+i,k+1+(i+1)%sides)); s.mi.append(1)
    def ball(s,p,n,r,cell,shade,rings=3,sides=8):
        """A round flower head, such as a hydrangea's."""
        u0,v0,u1,v1=s.at[cell]; a=side_of(n,V((.3,.2,1))); b=n.cross(a); k=len(s.v); s.v.append(p+n*r*.8); s.uv.append(((u0+u1)/2,(v0+v1)/2)); s.n.append(n); s.c.append(shade)
        for i in range(1,rings+1):
            e=i/rings*2.0; o=min(1,i/rings*.98)/2
            for j in range(sides): t=j/sides*TAU+i*.3; d=a*math.cos(t)+b*math.sin(t); m=(n*math.cos(e)+d*math.sin(e)); s.v.append(p+n*(r*.8*math.cos(e))+d*(r*math.sin(e))); s.n.append((m+UP*.3).normalized()); s.c.append(shade*(1-.18*(i/rings)**2)); s.uv.append(((u0+u1)/2+(u1-u0)*o*math.cos(t),(v0+v1)/2+(v1-v0)*o*math.sin(t)))
        for j in range(sides): s.f.append((k,k+1+j,k+1+(j+1)%sides)); s.mi.append(1)
        for i in range(rings-1):
            for j in range(sides): q=k+1+i*sides; s.f.append((q+j,q+sides+j,q+sides+(j+1)%sides,q+(j+1)%sides)); s.mi.append(1)
    def lump(s,c,rad,cell,shade,sides=8,rings=4,rep=1.):
        """The dark inside of a bush: a dome that carries the thicket, so nothing shines through."""
        u0,v0,u1,v1=s.at[cell]; b=len(s.v)
        for i in range(rings+1):
            e=-.35+(math.pi/2+.35)*i/rings
            for j in range(sides+1): t=j/sides*TAU; d=V((math.cos(t)*math.cos(e),math.sin(t)*math.cos(e),math.sin(e))); s.v.append(c+V((d.x*rad.x,d.y*rad.y,d.z*rad.z))); s.n.append((d+UP*.3).normalized()); s.c.append(shade); f=lambda x:x if x<=1 else 2-x; s.uv.append((u0+(u1-u0)*f((j/sides*4)%2),v0+(v1-v0)*(.02+.96*i/rings)))
        for i in range(rings):
            for j in range(sides): a=b+i*(sides+1)+j; s.f.append((a,a+1,a+sides+2,a+sides+1)); s.mi.append(1)
        s.lay(c)
    def obj(s,name,mats):
        me=bpy.data.meshes.new(name); me.from_pydata([tuple(q) for q in s.v],[],s.f); uv=me.uv_layers.new(name='UV'); ca=me.color_attributes.new('Shade','BYTE_COLOR','CORNER'); li=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',li); uv.data.foreach_set('uv',np.array(s.uv,np.float32)[li].ravel())
        if s.flex: assert len(s.b)==len(s.v),(name,len(s.b),len(s.v)); me.uv_layers.new(name='Bend').data.foreach_set('uv',(np.array(s.b,np.float32)+np.array([1,0],np.float32))[li].ravel()); me.uv_layers.active_index=0
        c=np.clip(np.array(s.c,np.float32),0,1)[li]; ca.data.foreach_set('color',np.stack([c,c,c,np.ones_like(c)],1).ravel())
        for m in mats: me.materials.append(m)
        me.polygons.foreach_set('material_index',s.mi); me.polygons.foreach_set('use_smooth',[True]*len(me.polygons)); me.normals_split_custom_set_from_vertices([tuple(q) for q in s.n]); o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); return o
def limb(p,d,L,r,seg,rnd,wander,rise,end=.25):
    pts=[p.copy()]; rad=[r]; d=d.normalized()
    for i in range(seg): d=(d+rv(rnd,wander)+UP*rise).normalized(); p=p+d*(L/seg); pts.append(p.copy()); rad.append(r*(1-(1-end)*(i+1)/seg))
    return pts,rad
def warp(lv,wide=1.,tall=1.):
    """The same kind of tree grown wider or taller."""
    for g in lv: g.v=[V((q.x*wide,q.y*wide,q.z*tall)) for q in g.v]; g.n=[V((q.x/wide,q.y/wide,q.z/tall)).normalized() for q in g.n]
    return lv
def thin(p): return p[::2]+([p[-1]] if len(p)%2==0 else [])

def bush(at,seed,R,H,n,size,flower=None,lobes=9,cells=('spray','spray2','rosette'),share=.45,stem=.013,low=.12,open_=1.,bend=.25,wild=0.):
    """A rounded bush out of several clumps. n leaf cards; flower(g,p,out,shade,lod,rnd) may set a flower where a card stands."""
    out=[]
    for lod in range(3):
        rnd=random.Random(seed); g=Geo(at); L=[(V((0,0,H*.48)),V((R*.76,R*.76,H*.50)))]
        for i in range(lobes):
            a=i*2.4+rnd.gauss(0,.2); q=R*(.50+.12*(i%2)); k=rnd.uniform(.40,.54)*open_; z=H*(.26+.40*((i*.618)%1))
            if wild: q=R*rnd.uniform(.34,.74); k=rnd.uniform(.26,.50); z=H*(.15 if i%3==0 else rnd.uniform(.30,.74)*(1.15-.45*q/R))          # not clipped: shoots of every height, and leaves down to the ground
            L.append((V((math.cos(a)*q,math.sin(a)*q,z)),V((R*k,R*k,H*.36*k/.45))))
        c=V((0,0,H*.32)); norm=lambda p: ((p-c)+UP*H*.25).normalized()
        for k,(q,r) in enumerate(L[:1] if lod else L): g.lump(q,r*(.80,.90,.84)[lod],'fill',(.50,.64,.80)[lod],(8,8,6)[lod],(4,3,2)[lod])
        if lod<2 and stem:
            for q,r in L[1:]: p0=V((q.x*.12,q.y*.12,-.12)); m=p0.lerp(q,.5)+V((0,0,-.05*H)); g.tube([p0,m,q],[stem*R,stem*R*.8,stem*R*.4],5-lod,.55)
        m=(n,int(n*.46),int(n*.15))[lod]; gain=(1,1.45,2.3)[lod]; i=0; had=np.empty((m,3))
        def spot():
            for _ in range(400):
                q,r=L[rnd.randrange(len(L))]; d=rv(rnd).normalized(); p=q+V((d.x*r.x,d.y*r.y,d.z*r.z))
                if d.z<-.72 or p.z<H*.04: continue
                buried=min(((p-u).x/w.x)**2+((p-u).y/w.y)**2+((p-u).z/w.z)**2 for u,w in L if u is not q)
                if buried>=.80: return p,d,buried
        while i<m:          # of a few places, take the barest one, so no hole is left between the leaves
            p,d,buried=max((spot() for _ in range(7)),key=lambda t:((had[:i]-np.array(t[0]))**2).sum(1).min() if i else 0); had[i]=p; far=wild*size*max(0,rnd.gauss(.05,.30)); p=p+(d+UP*.35)*far
            o=(d*.7+norm(p)*.5).normalized(); sh=max(.40,min(1,.50+.34*min(1,p.z/(H*.75))+.22*min(1,(buried-.8)*1.3)))*rnd.uniform(.90,1.06); nn=lambda x,o=o: (o*.62+norm(x)*.5).normalized(); s=size*rnd.uniform(.8,1.2)*gain
            if rnd.random()<share or lod==2: up=(side_of(o,rv(rnd))); t=o+rv(rnd,.26); t.normalize(); up=(up-t*up.dot(t)).normalized(); g.card(p+o*size*.05,up,up.cross(t),s,s,cells[2],sh,nn,-bend,2 if lod==0 else 1,True)
            else: up=(o*.75+rv(rnd,.32)+UP*.28).normalized(); g.card(p-up*s*.42,up,side_of(up,rv(rnd)),s,s,cells[rnd.randrange(2)],sh,nn,bend*rnd.uniform(-1,1),2 if lod==0 else 1)
            if flower: flower(g,p,o,sh,lod,rnd)
            i+=1
        out.append(g)
    return out
def grove(at,seed,spots_wood,n,size,share=.5,cells=('spray','spray2','rosette'),extra=None,gains=(1,1.55),fracs=(1,.38),hang=0.,flat=0.,even=0,loose=.30):
    """Leaves of a tree on its twigs. spots_wood(rnd) -> spots (place, direction), wood (points, radii, sides, level), crown middle, crown radius."""
    out=[]
    for lod in range(3):          # the second level has every leaf of the first, unbent, so nothing is seen to change; the third has fewer and larger ones
        k=(0,0,1)[lod]; rnd=random.Random(seed); spots,wood,c,R=spots_wood(rnd); g=Geo(at,True); g.timber(wood,lod,.82)
        rnd=random.Random(seed+1); order=list(range(n)); rnd.shuffle(order); m=int(n*fracs[k]); where=np.array([tuple(q) for q,_ in spots]); near=np.full(len(spots),1e9)
        for i in range(m):
            if even:          # the barest of a few places, so the crown has no holes and no bare twigs
                j=max((rnd.randrange(len(spots)) for _ in range(even)),key=lambda j:near[j]); q,d=spots[j]
            else: q,d=spots[order[i]%len(spots)]
            p=q+rv(rnd,size*loose)
            if even: near=np.minimum(near,((where-np.array(tuple(p)))**2).sum(1)+1e-3*i/n)
            o=(p-c).normalized(); sh=max(.40,min(1,.34+.62*(p-c).length/R+.16*(p.z-c.z)/R))*rnd.uniform(.9,1.06); nn=lambda x,o=o: (o*.8+UP*.42+(x-q)*.25).normalized(); s=size*rnd.uniform(.8,1.2)*gains[k]
            if rnd.random()<share: t=(o*(1-flat)+UP*(.35+flat)+rv(rnd,.3)).normalized(); up=side_of(t,rv(rnd)); g.card(p,up,up.cross(t),s,s,cells[2],sh,nn,-.2,2 if lod==0 else 1,True)
            else: up=(o*.6+d*.5+rv(rnd,.4)+UP*(.25-hang)).normalized(); g.card(p-up*s*.4,up,side_of(up,rv(rnd)),s,s,cells[rnd.randrange(2)],sh,nn,.25*rnd.uniform(-1,1),2 if lod==0 else 1)
        if extra: extra(g,rnd,lod,spots,c,R)
        out.append(g)
    return out

# ---------------------------------------------------------------- each kind: its picture, then its three levels
def azalea(seed,cols):
    r=random.Random(seed); G=[(.22,.36,.14),(.28,.43,.17),(.18,.31,.13)]
    def bloom(b,p,n,r,s=.085): c=r.choice(cols); b.flower(p,n,s*r.uniform(.85,1.12),5,.74,.45,mixc(c[0],c[1],.35),c[1],r,None,ruffle=.09); [b.rod([p,p+n*s*.55+rv(r,s*.10)],.0018,.0012,mixc(c[0],(1,1,1),.25)) for _ in range(4)]
    def tips(b,p,d,r): [bloom(b,p+V((r.gauss(0,.055),-.04-r.random()*.05,r.gauss(-.02,.05))),V((r.gauss(0,.45),-1,r.gauss(.25,.4))),r) for _ in range(6)]
    def over(b,c,R,r):
        for _ in range(34): a=r.uniform(0,TAU); q=math.sqrt(r.random())*R*.95; bloom(b,c+V((math.cos(a)*q,-.13-r.random()*.07,math.sin(a)*q)),V((r.gauss(0,.35)+math.cos(a)*q,-1,r.gauss(.1,.35)+math.sin(a)*q)),r,.088)
    def extra(b,r): [bloom(b,V((r.uniform(-.5,.5),-.06,r.uniform(0,1))),V((r.gauss(0,.5),-1,r.gauss(0,.5))),r) for _ in range(38)]
    at=usual(r,G,.105,.042,tips,over,extra); return at,bush(at,seed,1.32,1.42,470,.40,lobes=9)
P_=[((.80,.16,.44),(.93,.42,.66)),((.86,.24,.52),(.96,.55,.75)),((.74,.12,.40),(.90,.34,.60))]; W_=[((.86,.88,.74),(.97,.96,.94)),((.90,.84,.80),(.98,.92,.94))]; R_=[((.66,.08,.10),(.86,.20,.17)),((.74,.14,.10),(.92,.34,.22)),((.60,.05,.10),(.80,.14,.18))]
def hibiscus():
    r=random.Random(21); G=[(.16,.34,.12),(.22,.41,.15),(.13,.28,.11)]; C=[((.45,.03,.09),(.86,.10,.12)),((.62,.06,.12),(.95,.42,.22)),((.60,.05,.20),(.93,.42,.55))]; at=usual(r,G,.19,.115,twigs=4,leaves=8)
    keep=at.a[512:,:512].copy(); b=[Bits() for _ in range(3)]
    for q,c in zip(b,C): q.flower(V((0,0,.5)),V((0,-1,.05)),.46,5,.86,.35,c[0],c[1],r,None,ruffle=.07,spin=.3); q.rod([V((0,-.05,.5)),V((.04,-.42,.58))],.018,.012,(.95,.72,.40)); [q.dome(V((.04,-.42,.58))+rv(r,.028),V((0,-1,0)),.016,(.97,.80,.25),r) for _ in range(14)]
    for i,q in enumerate(b[:2]): at.put(f'f{i}',q,i*256,512,256,256)
    at.put('f2',b[2],0,768,256,256); s=spray(r,G,.19,.115,4,8); at.put('spray2',s,256,768,256,256,(-.52,.52,-.01,1.03))
    def fl(g,p,o,sh,lod,rnd):
        if rnd.random()<(.26,.42,.80)[lod]: g.disc(p+o*.17,(o+rv(rnd,.25)+UP*.1).normalized(),(.095,.11,.15)[lod]*rnd.uniform(.85,1.15),f'f{rnd.randrange(3)}',.35,min(1,sh+.12),(8,5,4)[lod])
    return at,bush(at,22,1.25,1.85,430,.46,fl,lobes=10)
def hydrangea():
    r=random.Random(31); G=[(.20,.37,.14),(.26,.44,.17),(.17,.31,.13)]; at=usual(r,G,.24,.15,twigs=4,leaves=7); C=[(.46,.56,.86),(.62,.60,.90),(.78,.80,.94)]
    def head(col):
        b=Bits()
        for i in range(150): a=i*2.39996; q=math.sqrt((i+.5)/150)*.44; e=q/.46*1.35; d=V((math.cos(a)*math.sin(e),-math.cos(e),math.sin(a)*math.sin(e))); b.flower(V((0,0,.5))+d*.44,(d+rv(r,.18)).normalized(),.058,4,.95,.10,mixc(col,(1,1,.9),.35),jig(r,col,.10),r,mixc(col,(1,1,.8),.5),.16)
        return b
    at.put('spray2',spray(r,G,.24,.15,4,7),256,768,256,256,(-.52,.52,-.01,1.03))
    for i,(x,y) in enumerate(((0,512),(256,512),(0,768))): at.put(f'f{i}',head(C[i]),x,y,256,256,back=mixc(C[i],(.1,.15,.2),.55))
    hue=[0]
    def fl(g,p,o,sh,lod,rnd):
        if rnd.random()<(.21,.42,.85)[lod]: g.ball(p+o*.12,(o+UP*.35).normalized(),(.125,.135,.19)[lod]*rnd.uniform(.8,1.15),f'f{rnd.choice((0,0,1,1,2))}',min(1,sh+.14),(3,2,1)[lod],(9,6,5)[lod])
    return at,bush(at,32,1.30,1.45,330,.46,fl,lobes=9)
def bougainvillea():
    r=random.Random(41); G=[(.24,.42,.15),(.30,.48,.18),(.20,.35,.13)]; C=[(.80,.10,.46),(.88,.22,.56),(.72,.08,.50)]
    def bract(b,p,n,r,s=.066):
        c=r.choice(C); b.flower(p,n,s*r.uniform(.85,1.15),3,1.0,.62,mixc(c,(1,.7,.85),.15),c,r,None,ruffle=.12); b.dome(p+n*s*.25,n,.009,(.97,.95,.82),r)
    def tips(b,p,d,r): [bract(b,p-d*(r.random()*.42)+V((r.gauss(0,.045),-.04-r.random()*.05,r.gauss(0,.045))),V((r.gauss(0,.6),-1,r.gauss(.2,.6))),r) for _ in range(17)]
    def over(b,c,R,r):
        for _ in range(66): a=r.uniform(0,TAU); q=math.sqrt(r.random())*R; bract(b,c+V((math.cos(a)*q,-.13-r.random()*.07,math.sin(a)*q)),V((r.gauss(0,.5),-1,r.gauss(.1,.5))),r)
    def extra(b,r): [bract(b,V((r.uniform(-.5,.5),-.06,r.uniform(0,1))),V((r.gauss(0,.5),-1,r.gauss(0,.5))),r) for _ in range(70)]
    at=usual(r,G,.10,.062,tips,over,extra,spread=.8,droop=.3); lv=bush(at,42,1.30,1.50,450,.44,lobes=10,share=.38)
    for lod,g in enumerate(lv[:2]):          # long shoots that arch out of the bush
        rnd=random.Random(43)
        for i in range(16):
            a=i*2.4; d=V((math.cos(a),math.sin(a),0)); p=d*.75+UP*rnd.uniform(.8,1.25); L=rnd.uniform(.6,.95); pts=[p+d*(L*t*.85)+UP*(L*(.75*t-.95*t*t)) for t in (0,.25,.5,.75,1)]; x=side_of(d)*.15; g.strip(pts[::1 if lod==0 else 2],[x]*(5 if lod==0 else 3),'spray',.95,lambda q,d=d:(d*.5+UP).normalized())
    return at,lv
def low_cards(g,rnd,n,R,H,size,cell,sh=(.55,1.),lean=.8,seg=2):          # leaves of a low plant, fanning out from its middle
    for i in range(n): a=i*2.4+rnd.gauss(0,.2); f=math.sqrt((i+.5)/n); d=V((math.cos(a),math.sin(a),0)); up=(d*f*lean+UP*(1.10-.55*f)+rv(rnd,.12)).normalized(); s=size*rnd.uniform(.8,1.2); g.card(d*(R*f*.45)+UP*(H*.10*(1-f)),up,side_of(up,UP if f>.3 else d),s,s,cell,lambda p,t,f=f: sh[0]+(sh[1]-sh[0])*min(1,.35+.7*t),lambda p,d=d:(d*.45+UP).normalized(),.35,seg)
def lupine():
    r=random.Random(51); G=[(.30,.45,.22),(.36,.51,.26),(.25,.39,.19)]; at=Atlas()
    def palm(b,p,n,s):          # a leaf like a hand
        a=side_of(n,V((.3,.1,1))); c=n.cross(a); o=r.uniform(0,TAU); g=r.choice(G); [b.leaf(p,(a*math.cos(o+k*.785)+c*math.sin(o+k*.785)+n*.25).normalized(),n,s*r.uniform(.85,1.05),s*.27,g,r,.3,.15) for k in range(8)]
    b=Bits()
    for i in range(13): x=(i/12-.5); t=x*1.5; p=V((math.sin(t)*r.uniform(.5,.62),r.uniform(-.1,.1),.16+math.cos(t)*r.uniform(.25,.66))); b.rod([V((x*.08,0,0)),p*.5+V((0,0,.05)),p],.006,.004,(.36,.46,.24)); palm(b,p,V((x*.8,-1,.45)),.165)
    at.put('spray',b,0,0,512,512,(-.52,.52,0,1.04)); b=Bits(); [palm(b,V((r.gauss(0,.2),.1-i*.012,.5+r.gauss(0,.2))),V((r.gauss(0,.4),-1,r.gauss(.1,.4))),.17) for i in range(20)]; at.put('rosette',b,512,0,512,512); at.put('fill',thicket(r,G,.16,.045),512,512,256,256,back=(.07,.11,.05))
    for i,(c0,c1) in enumerate((((.36,.26,.68),(.58,.48,.86)),((.46,.32,.72),(.72,.60,.90)),((.78,.42,.62),(.93,.74,.84)))):
        b=Bits(); b.rod([V((0,0,0)),V((.01,0,.5)),V((0,0,.99))],.013,.004,(.40,.46,.26))
        for k in range(190):
            f=k/190; z=.27+.71*f; a=k*2.4; w=.082*(1-f**1.7)+.012; d=V((math.cos(a),math.sin(a),.45)); q=V((0,0,z)); c=mixc(c0,c1,r.random()*.8+.1*(f<.4)); c=mixc(c,(.60,.66,.45),max(0,f-.82)*4); b.leaf(q+d*w*.25,d,UP+d*-.4,w*1.02,w*.62,c,r,.5,-.5,seg=4)
        at.put(f's{i}',b,i*128,512,128,512,(-.125,.125,0,1))
    at.put('f',Bits(),384,512,8,8) if 0 else None; lv=[]
    for lod in range(3):
        rnd=random.Random(52); g=Geo(at); low_cards(g,rnd,(34,14,6)[lod],.55,.5,(.44,.54,.62)[lod],'spray',lean=(.8,.7,.5)[lod],seg=(2,1,1)[lod])
        if lod<2: [g.card(V((math.cos(a),math.sin(a),0))*.22*q+UP*(.30-.1*q),V((math.cos(a),math.sin(a),0)),V((-math.sin(a),math.cos(a),0)),.42,.42,'rosette',.85,lambda p:(p*.5+UP).normalized(),.2,1,True) for a,q in ((i*2.4,math.sqrt(i/9)) for i in range((9,4)[lod]))]
        for i in range((15,11,7)[lod]):
            a=i*2.4+rnd.gauss(0,.3); q=.40*math.sqrt((i+.3)/15); d=V((math.cos(a),math.sin(a),0)); p=d*q; h=rnd.uniform(.72,.98); up=(UP+d*q*.45+rv(rnd,.05)).normalized(); c=f's{rnd.choice((0,0,0,1,1,2))}'; w=h*.25*(1,1.15,1.6)[lod]
            for k in range((3,2,1)[lod]): x=side_of(up,V((math.cos(i+k*1.05),math.sin(i+k*1.05),0))); g.card(p,up,x,w,h,c,lambda p,t:.6+.4*min(1,t*2),lambda p,d=d:(d*.5+UP*.8).normalized(),.04)
        lv.append(g)
    return at,lv
def heather():
    r=random.Random(61); G=[(.32,.40,.22),(.38,.44,.26),(.28,.34,.19)]; C=[(.74,.46,.68),(.84,.60,.78),(.68,.38,.62)]; at=Atlas()
    def tuft():
        b=Bits()
        for i in range(24):
            t=(i/23-.5)*1.15+r.gauss(0,.05); L=(.96-.25*abs(t))*r.uniform(.72,1.); d=V((math.sin(t),r.gauss(0,.1),math.cos(t))); pts=[d*(L*k/5)+V((math.sin(t)*.04*k/5,0,0)) for k in range(6)]; b.rod(pts,.005,.002,(.40,.32,.22))
            for k in range(34):
                f=.12+.86*k/33; p=pts[0].lerp(pts[-1],f); a=k*2.4; e=(V((math.cos(a),math.sin(a),0))+d*.7).normalized(); c=r.choice(C) if f>.42 and r.random()<.86 else r.choice(G); s=.026 if f>.42 else .034; b.leaf(p,e,UP,s*1.15,s*.85,c,r,.4,-.3,seg=3)
        return b
    at.put('spray',tuft(),0,0,512,512,(-.52,.52,0,1.04)); at.put('spray2',tuft(),0,512,512,512,(-.52,.52,0,1.04)); at.put('rosette',tuft(),512,0,512,512,(-.52,.52,0,1.04)); b=thicket(r,G+C[:1],.05,.02,900); at.put('fill',b,512,512,512,512,back=(.22,.18,.16)); lv=[]
    for lod in range(3):
        rnd=random.Random(62); g=Geo(at); g.lump(V((0,0,.06)),V((.46,.46,.26)),'fill',.8,(9,7,5)[lod],(3,2,2)[lod])
        for i in range((190,70,24)[lod]):
            f=math.sqrt((i+.5)/(190,70,24)[lod]); a=i*2.4; d=V((math.cos(a),math.sin(a),0)); s=(.30,.42,.62)[lod]*rnd.uniform(.8,1.15); up=(d*f*.95+UP*(1.05-.35*f)+rv(rnd,.15)).normalized(); p=d*(.56*f)+UP*(.36*(1-f*f)*.75-.02); g.card(p,up,side_of(up,rv(rnd)),s,s,rnd.choice(('spray','spray2')),lambda q,t:.72+.28*t,lambda q,d=d,f=f:(d*f*.7+UP).normalized(),.15,1)
        lv.append(g)
    return at,lv
def frondbits(r,G,n=30,wide=.17,tooth=.030,taper=.8,stem=(.42,.44,.22)):
    b=Bits(); b.rod([V((0,0,0)),V((0,0,.5)),V((0,0,.985))],.007,.002,stem)
    for k in range(n):
        f=k/(n-1); z=.10+.88*f; L=wide*(math.sin(math.pi*(.13+.87*f**taper)))**.8+.008
        for sd in(-1,1):
            d=V((sd,r.gauss(0,.10),.34+.25*f)).normalized(); c=r.choice(G); m=max(3,int(L/.016))
            for j in range(m): u=(j+.5)/m; q=V((0,0,z))+d*(L*u); s=tooth*(1.1-u*.75); [b.leaf(q,(d*.5+V((0,0,e))).normalized(),V((0,-1,.2)),s,s*.5,c,r,.2,.1,seg=3) for e in(-1,1)]
            b.leaf(V((0,0,z)),d,V((0,-1,.2)),L,.008,c,r,.1,.0,seg=3)
    return b
def fern():
    r=random.Random(71); G=[(.27,.44,.16),(.33,.51,.20),(.23,.38,.14)]; at=Atlas(512,1024); at.put('a',frondbits(r,G),0,0,256,1024,(-.20,.20,0,1.0)) ; at.put('b',frondbits(r,G,26,.15),256,0,256,1024,(-.20,.20,0,1.0)); lv=[]
    for lod in range(3):
        rnd=random.Random(72); g=Geo(at); n=(26,15,8)[lod]; seg=(6,4,2)[lod]
        for i in range(n):
            f=(i+.5)/n; a=i*2.4+rnd.gauss(0,.15); d=V((math.cos(a),math.sin(a),0)); L=(.62+.30*f)*rnd.uniform(.88,1.1); e=1.35-.95*f; pts=[]; p=d*.03-UP*.02; an=e
            for k in range(seg+1): pts.append(p.copy()); an-=(1.35+.3*rnd.random())/seg*(k/seg+.25)*1.1; p=p+(d*math.cos(an)+UP*math.sin(an))*(L/seg)
            x=side_of(d)*(L*.17*(1,1.15,1.5)[lod]); g.strip(pts,[x]*(seg+1),rnd.choice('ab'),lambda q,t,f=f:(.55+.45*min(1,t*1.8))*(1.0-.18*f),lambda q,d=d:(d*.4+UP).normalized(),vee=.18 if lod==0 else 0)
        lv.append(g)
    return at,lv
def poppy():
    r=random.Random(81); G=[(.42,.54,.40),(.48,.60,.46),(.37,.48,.35)]; at=Atlas()
    def lace():
        b=Bits()
        for i in range(17):
            t=(i/16-.5)*1.7; L=r.uniform(.55,.95)*(1-.25*abs(t)); d=V((math.sin(t),r.gauss(0,.15),math.cos(t))); b.rod([V((0,0,0)),d*L*.55],.005,.003,G[0]); c=r.choice(G)
            for k in range(11):
                p=d*(L*(.42+.05*k)); [b.leaf(p,(d+V((d.z,0,-d.x))*sd*.8+rv(r,.12)).normalized(),V((0,-1,0)),.15*(1.15-k*.07),.017,c,r,.1,.1,seg=3) for sd in(-1,1)]
        return b
    at.put('spray',lace(),0,0,512,512,(-.52,.52,0,1.04)); at.put('spray2',lace(),512,0,512,512,(-.52,.52,0,1.04)); b=Bits(); b.flower(V((0,0,.5)),V((0,-1,0)),.47,4,1.25,.30,(.90,.36,.03),(.98,.62,.08),r,(.86,.46,.05),.12,ruffle=.05,spin=.4); [b.rod([V((0,-.12,.5)),V((math.cos(k)*.10,-.26,.5+math.sin(k)*.10))],.008,.006,(.99,.74,.15)) for k in range(12)]; at.put('f',b,0,512,256,256)
    b=Bits(); b.flower(V((0,0,.40)),V((0,-.12,1)),.52,4,1.15,.95,(.88,.38,.03),(.98,.60,.08),r,ruffle=.05,spin=.4); at.put('g',b,256,512,256,256); b=Bits(); b.rod([V((0,0,0)),V((.02,0,.5)),V((0,0,1))],.035,.028,(.45,.56,.38)); at.put('stem',b,512,512,64,512,(-.0625,.0625,0,1)); lv=[]
    for lod in range(3):
        rnd=random.Random(82); g=Geo(at); low_cards(g,rnd,(40,16,7)[lod],.62,.4,(.36,.46,.62)[lod],'spray',(.6,1.),1.0,(2,1,1)[lod]); 
        for i in range((21,15,9)[lod]):
            a=i*2.4+rnd.gauss(0,.3); q=.52*math.sqrt((i+.5)/21); d=V((math.cos(a),math.sin(a),0)); h=rnd.uniform(.36,.54); base=d*q*.6; top=d*q*1.15+UP*h
            if lod==0: g.strip([base,base.lerp(top,.5)+UP*.05,top],[side_of(top-base,V((math.sin(i),math.cos(i),0)))*.010]*3,'stem',.8,lambda p:UP)
            R=(.062,.072,.10)[lod]*rnd.uniform(.85,1.2); n=(UP+d*.35+rv(rnd,.22)).normalized(); g.disc(top,n,R,'f',.62 if rnd.random()<.6 else .95,1.,(8,6,4)[lod],UP)
        lv.append(g)
    return at,lv
def iceplant():
    r=random.Random(91); G=[(.38,.50,.22),(.46,.52,.22),(.52,.36,.22),(.34,.46,.24)]; at=Atlas()
    def mat():
        b=Bits()
        for i in range(120): a=r.uniform(0,TAU); q=math.sqrt(r.random())*.38; p=V((math.cos(a)*q,.2-.2*i/120,.5+math.sin(a)*q)); t=a+r.gauss(0,.9); d=V((math.cos(t),-.8,math.sin(t))).normalized(); c=jig(r,r.choice(G)); b.rod([p,p+d*.06+V((0,0,.004)),p+d*.115+V((0,-.02,.012)),p+d*.135+V((0,-.02,.016))],.014,.004,c)
        return b
    b=mat(); at.put('rosette',b,0,0,512,512); b=mat()
    def fl(b,p,s,c): b.flower(p,V((r.gauss(0,.2),-1,r.gauss(0,.2))),s,26,.15,.18,mixc(c,(1,1,.8),.4),c,r,(.95,.85,.35),.26,ruffle=.02)
    for _ in range(8): a=r.uniform(0,TAU); q=r.uniform(.03,.32); fl(b,V((math.cos(a)*q,-.22,.5+math.sin(a)*q)),.075,r.choice(((.86,.24,.60),(.92,.40,.70),(.95,.86,.45))))
    at.put('spray',b,512,0,512,512); t=thicket(r,G,.12,.035,420); at.put('fill',t,0,512,512,512,back=(.20,.22,.10)); b=Bits(); fl(b,V((0,0,.5)),.47,(.88,.26,.62)); at.put('f0',b,512,512,256,256); b=Bits(); fl(b,V((0,0,.5)),.47,(.96,.87,.48)); at.put('f1',b,768,512,256,256); lv=[]
    for lod in range(3):
        rnd=random.Random(92); g=Geo(at); hump=lambda q: .17*max(0,1-(q/1.25)**2)
        for a,q,k in ((0,0,1.),(1,.55,.8),(3.2,.6,.75),(5,.5,.8)): g.lump(V((math.cos(a)*q,math.sin(a)*q,-.02)),V((.75*k,.75*k,.17*k)),'fill',.85,(10,7,5)[lod],(3,2,2)[lod]) if lod<2 or q==0 else None
        n=(130,46,16)[lod]
        for i in range(n):
            f=math.sqrt((i+.5)/n); a=i*2.4; d=V((math.cos(a),math.sin(a),0)); q=1.18*f*(1+.14*math.sin(a*3)); p=d*q+UP*(hump(q)+.02); t=(UP+d*f*.55+rv(rnd,.28)).normalized(); up=side_of(t,rv(rnd)); s=(.32,.52,.85)[lod]*rnd.uniform(.8,1.2); g.card(p,up,up.cross(t),s,s,'spray' if rnd.random()<.3 else 'rosette',rnd.uniform(.82,1.02),lambda x,d=d,f=f:(UP+d*f*.4).normalized(),-.15,1,True)
            if lod<2 and rnd.random()<(.42,.7)[lod]: g.disc(p+UP*.05,(UP+rv(rnd,.25)).normalized(),.042*(1,1.3)[lod],f'f{int(rnd.random()<.25)}',.15,1.,(7,5)[lod],UP)
        lv.append(g)
    return at,lv
def brittlebush():
    r=random.Random(101); G=[(.62,.66,.55),(.68,.72,.61),(.55,.60,.49)]; at=usual(r,G,.15,.075,twigs=5,leaves=8,stem=(.55,.52,.42),dark=(.16,.17,.12)); at.put('spray2',spray(r,G,.15,.075,5,8,stem=(.55,.52,.42)),256,768,256,256,(-.52,.52,-.01,1.03)); b=Bits(); b.flower(V((0,0,.5)),V((0,-1,0)),.46,13,.36,.06,(.93,.68,.06),(.97,.82,.14),r,(.62,.40,.08),.26,ruffle=.03); at.put('f',b,0,512,256,256); b=Bits(); b.rod([V((0,0,0)),V((0,0,1))],.03,.02,(.58,.58,.38)); at.put('stem',b,0,768,64,256,(-.125,.125,0,1)); lv=bush(at,102,.68,.68,210,.26,None,lobes=7,stem=.02)
    for lod,g in enumerate(lv):
        rnd=random.Random(103); n=(46,24,12)[lod]
        for i in range(n):
            f=math.sqrt((i+.5)/n); a=i*2.4+rnd.gauss(0,.2); d=V((math.cos(a),math.sin(a),0)); p=d*(.60*f)+UP*(.66*math.sqrt(max(0,1-(f*.93)**2))*.92); q=p+(d*f*.6+UP).normalized()*rnd.uniform(.12,.22)
            if lod==0: g.card(p,(q-p).normalized(),side_of(q-p,V((math.sin(i),math.cos(i),.1))),.045,(q-p).length,'stem',.85,lambda x:UP)
            g.disc(q,(UP+d*f*.7+rv(rnd,.2)).normalized(),(.036,.046,.075)[lod],'f',.12,1.,(8,6,4)[lod],UP)
    return at,lv
def bladebits(r,c0,c1,n=60,spread=.30,wide=.010,seeds=None):
    b=Bits()
    for i in range(n):
        x=r.gauss(0,.05); ln=r.uniform(.45,.98); e=r.gauss(0,spread)*ln; c=jig(r,mixc(c0,c1,r.random())); w=wide*r.uniform(.7,1.3); pts=[];cs=[]
        for k in range(9): t=k/8; p=V((x+e*t*t,.1*(i/n)-.05,ln*t*(1-.10*abs(e)*t))); ww=w*(1-t**2.2)+.0008; pts+=[p+V((-ww,0,0)),p+V((0,-ww*.5,0)),p+V((ww,0,0))]; g=.62+.45*t; cs+=[tuple(min(1,q*g) for q in c)]*3
        b.grid(pts,cs,3)
        if seeds and r.random()<.45: [b.leaf(pts[-2]-V((e*.02*k,0,.022*k)),V((r.gauss(0,.4),0,1)),V((0,-1,0)),.035,.011,seeds,r,.2,0,seg=3) for k in range(6)]
    return b
def grass(seed,c0,c1,R,H,seeds,wide=.010,spread=.22):
    r=random.Random(seed); at=Atlas(1024,512); at.put('a',bladebits(r,c0,c1,58,spread,wide,seeds),0,0,512,512,(-.5,.5,0,1.)); at.put('b',bladebits(r,c0,c1,46,spread*1.3,wide,seeds),512,0,512,512,(-.5,.5,0,1.)); lv=[]
    for lod in range(3):
        rnd=random.Random(seed+1); g=Geo(at); n=(30,13,5)[lod]
        for i in range(n):
            f=math.sqrt((i+.5)/n); a=i*2.4+rnd.gauss(0,.2); d=V((math.cos(a),math.sin(a),0)); s=H*rnd.uniform(.82,1.12)*(1.05-.12*f); up=(UP+d*f*.42+rv(rnd,.06)).normalized(); x=side_of(up,d if i%3 else V((d.y,-d.x,.1))); g.card(d*(R*.42*f)-UP*.04,up,x,s*(.8,.95,1.4)[lod],s,rnd.choice('ab'),lambda p,t:.55+.45*min(1,t*1.6),lambda p,d=d:(d*.35+UP).normalized(),-.22*f if i%3 else .1,(3,2,1)[lod])
        lv.append(g)
    return at,lv
def sunflower():
    r=random.Random(121); G=[(.34,.46,.18),(.40,.52,.22)]; at=Atlas(); b=Bits(); b.flower(V((0,.02,.5)),V((0,-1,0)),.47,17,.34,.08,(.93,.62,.05),(.97,.76,.10),r); b.flower(V((0,0,.5)),V((0,-1,0)),.41,17,.34,.16,(.93,.62,.05),(.98,.80,.14),r); b.dome(V((0,-.02,.5)),V((0,-1,0)),.19,(.30,.18,.09),r,.35); [b.dome(V((math.cos(a)*q,-.05-.05*(1-q/.18),.5+math.sin(a)*q)),V((0,-1,0)),.011,jig(r,(.42,.26,.12),.3),r) for a,q in ((i*2.4,.18*math.sqrt(i/120)) for i in range(120))]; at.put('f',b,0,0,512,512)
    b=Bits(); b.flower(V((0,0,.5)),V((0,-1,0)),.40,15,.36,.05,(.36,.46,.18),(.46,.56,.24),r,(.38,.48,.20),.5); at.put('back',b,512,0,256,256); b=Bits(); b.leaf(V((0,0,.0)),UP,V((0,-1,0)),.98,.68,G[0],r,.12,.1,seg=9); at.put('leaf',b,512,256,256,256); b=Bits(); b.rod([V((0,0,0)),V((0,0,1))],.055,.045,(.42,.50,.22)); at.put('stem',b,768,0,64,512,(-.0625,.0625,0,1)); lv=[]
    for lod in range(3):
        rnd=random.Random(122); g=Geo(at)
        for i in range((11,9,7)[lod]):
            a=i*2.4; d=V((math.cos(a),math.sin(a),0)); q=.62*math.sqrt((i+.3)/11); p=d*q; h=rnd.uniform(.85,1.35); top=p+d*.10+UP*h; k=.5+rnd.gauss(0,.35); look=V((math.cos(k),math.sin(k),.38)).normalized(); mid=p.lerp(top,.5)+d*.02
            for x in ((0,1.57) if lod==0 else (0,)): g.strip([p-UP*.05,mid,top][::1 if lod==0 else 2],[V((math.cos(x),math.sin(x),0))*.016*(1,1.3,2)[lod]]*(3 if lod==0 else 2),'stem',.75,lambda z,d=d:(d+UP*.5).normalized())
            for j in range((7,4,2)[lod]): f=.18+.68*j/(7,4,2)[lod]; t=j*2.4+i; e=V((math.cos(t),math.sin(t),.25)).normalized(); L=.27*(1.15-.6*f)*(1,1.2,1.7)[lod]; c=p.lerp(top,f); g.strip([c,c+e*L*.55,c+e*L*.95-UP*L*.28],[side_of(e)*L*.36]*3,'leaf',.62+.35*f,lambda z:UP)
            R=(.125,.13,.15)[lod]*rnd.uniform(.85,1.15); g.disc(top+look*.02,look,R,'f',.10,1.,(12,8,5)[lod]); g.disc(top-look*.006,-look,R*.8,'back',-.15,.75,(8,5,4)[lod]) if lod<2 else None
        lv.append(g)
    return at,lv
def agave():
    r=random.Random(131); at=Atlas(256,1024); b=Bits(); C=(.50,.62,.56); pts=[];cs=[]
    for i in range(41):
        t=i/40; w=.105*(.62+.85*math.sin(math.pi*min(1,.10+.62*t)))*(1-t**3.2)+.002
        for j in range(9): o=j/4-1; k=1-.20*abs(o)**2+.05*math.sin(o*9+t*4); c=mixc((.66,.74,.62),C,min(1,t*3)); c=tuple(q*k for q in c); c=(.42,.30,.18) if abs(o)==1 or t>.965 else c; pts.append(V((o*w,-.02*(1-o*o),t*.985))); cs.append(c)
        if i%2 and i<38: [b.leaf(V((sd*w,0,t*.985)),V((sd,0,-.35)),V((0,-1,0)),.014,.010,(.34,.22,.13),r,seg=2) for sd in(-1,1)]
    b.grid(pts,cs,9); at.put('a',b,0,0,256,1024,(-.125,.125,0,1)); lv=[]
    for lod in range(3):
        rnd=random.Random(132); g=Geo(at); n=(38,22,12)[lod]; seg=(5,3,2)[lod]
        for i in range(n):
            f=i/(n-1); a=i*2.39996; d=V((math.cos(a),math.sin(a),0)); L=(.80-.28*f**2)*rnd.uniform(.93,1.06); e=.16+1.30*f**.9; pts=[]; p=d*(.07*(1-f))+UP*(-.03+.10*f)
            for k in range(seg+1): t=k/seg; q=e+.40*t*(1-f)-.12*t; pts.append(p.copy()); p=p+(d*math.cos(q)+UP*math.sin(q))*(L/seg)
            g.strip(pts,[side_of(d)*(L*.125*(1,1.1,1.35)[lod])]*(seg+1),'a',lambda x,t,f=f:(.50+.50*min(1,t*1.5)),lambda x,d=d,f=f:(UP*(1.1-f*.5)+d*(-.3+.9*f)).normalized(),vee=.42)
        lv.append(g)
    return at,lv
def rings(prof,sides,ribs,deep,g,shade=.95):          # a ribbed body from (height, radius)
    g.tube([V((0,0,z)) for z,_ in prof],[max(.002,q) for _,q in prof],sides,shade,(1,1.),ribs,deep)
def barrel():
    r=random.Random(141); at=Atlas(256,256); b=Bits(); b.flower(V((0,0,.5)),V((0,-1,0)),.46,14,.30,.5,(.95,.55,.10),(.97,.80,.25),r,(.90,.70,.20),.2); at.put('f',b,0,0,128,128); b=Bits(); [b.rod([V((0,0,.12)),V((math.sin(t)*.42,-.1,.12+math.cos(t)*.8))],.022,.006,(.80,.36,.22) if i%3 else (.88,.70,.42)) for i,t in enumerate(np.linspace(-1.2,1.2,11))]; at.put('spine',b,128,0,128,128); lv=[]
    for lod in range(3):
        g=Geo(at); rb=(21,21,10)[lod]; body=[(-.08,.20),(.05,.29),(.20,.345),(.38,.35),(.52,.31),(.62,.235),(.67,.14),(.675,.02)]; rings(body if lod<2 else body[::2]+body[-1:],rb*(4,2,1)[lod],rb if lod<2 else 0,.17,g); rnd=random.Random(142)
        if lod<2:
            for k in range(21):
                a=(k+.5)/21*TAU; d=V((math.cos(a),math.sin(a),0))
                for z,q in ((.06,.295),(.14,.328),(.22,.347),(.30,.351),(.38,.35),(.46,.332),(.53,.303),(.59,.262),(.64,.20))[::1+lod]: n=(d+UP*(z-.32)*2.2).normalized(); x=side_of(n); s=.075*(1,1.5)[lod]; g.card(d*(q-.004)+UP*z-UP*s*.12,(UP+n*.75).normalized(),x,s,s,'spine',1.,lambda p,n=n:(n+UP*.4).normalized())
            for k in range(9): a=k/9*TAU; d=V((math.cos(a),math.sin(a),0)); g.disc(d*.13+UP*.685,(UP+d*.35).normalized(),.042,'f',.6,1.,(7,5)[lod],UP)
        for q in g.v: q.z-=.06          # sits in the ground
        lv.append(g)
    return at,lv
ARMS={1:((.4,2.35,2.1,1.),(2.75,2.9,1.5,.9),(4.6,1.95,1.25,.82)),2:((1.1,2.6,1.7,.95),(4.0,3.1,1.0,.8)),3:(),4:((.2,2.0,2.3,1.),(1.6,2.9,1.2,.85),(2.9,2.3,1.9,.95),(4.2,3.2,1.3,.8),(5.4,2.5,.8,.75))}
def saguaro(kind=1):
    lv=[]
    for lod in range(3):
        g=Geo(None); rb=(19,13,0)[lod]; sd=(76,26,8)[lod]; H=6.2; body=[(-.3,.22),(0,.235),(1,.265),(2.2,.29),(3.6,.295),(4.8,.275),(5.5,.24),(5.85,.19),(6.05,.12),(6.17,.05),(6.2,.004)]; g.tube([V((.02*math.sin(z),.02*math.cos(z*1.3),z)) for z,_ in body],[q for _,q in body],sd,.95,(1,.8),rb,.15)
        for a,f,rise,k in ARMS[kind]:
            d=V((math.cos(a),math.sin(a),0)); pts=[d*.10+UP*f]+[d*(.16+.46*math.sin(t)*1.0)+UP*(f+.42*(1-math.cos(t))) for t in np.linspace(.35,1.5,5)]; e=pts[-1]; pts+=[e+UP*(rise*t)+d*.04*t for t in(.15,.4,.7,.88,.96,1.)]; rad=[.10,.125,.145,.155,.16,.165,.175,.185,.17,.125,.07,.004]; g.tube(pts,[q*k for q in rad],(48,16,6)[lod],.95,(1,.8),(12,8,0)[lod],.15)
        lv.append(g)
    return None,warp(lv,*{1:(1,1),2:(.95,.88),3:(.9,.62),4:(1,1)}[kind])
# ---- trees
def willow(seed=152,wide=1.,tall=1.):
    r=random.Random(151); G=[(.42,.53,.22),(.48,.59,.26),(.37,.47,.19)]; at=Atlas()
    def whip(n,x0,x1):          # hanging shoots; the picture's foot is where they hang from, so it is drawn upside down
        b=Bits()
        for i in range(n):
            x=x0+(x1-x0)*(i+.5)/n+r.gauss(0,.006); L=r.uniform(.55,.985); y=.05*(i%3); w=r.uniform(-.012,.012); pts=[V((x*(1-.25*math.exp(-t*5))+w*math.sin(t*5),y,L*t)) for t in np.linspace(0,1,9)]; b.rod(pts,.0026,.0011,(.62,.58,.30)); m=int(L*64)
            for k in range(m): f=.05+.95*k/m; q=f*8; j=min(7,int(q)); p=pts[j].lerp(pts[j+1],q-j); sd=1 if k%2 else -1; b.leaf(p,V((sd*r.uniform(.25,.6),r.gauss(0,.3),1)),V((r.gauss(0,.5),-1,0)),r.uniform(.045,.066)*(1.1-.35*f),.0088,r.choice(G),r,.2,.2,seg=4)
        return b
    at.put('a',whip(6,-.105,.105),0,0,256,1024,(-.125,.125,0,1)); at.put('b',whip(5,-.10,.10),256,0,256,1024,(-.125,.125,0,1)); at.put('spray',spray(r,G,.15,.024,6,13,droop=.5,stem=(.55,.50,.28)),512,0,512,512,(-.52,.52,-.01,1.03)); at.put('rosette',rosette(r,G,.16,.026,120),512,512,512,512); at.r['spray2']=at.r['spray']
    def frame(rnd):
        wood=[]; spots=[]; tr,rad=limb(V((0,0,-.3)),V((.03,.02,1)),3.5,.40,6,rnd,.03,.05,.72); rad[0]*=1.35; wood.append((tr,rad,12,0))
        for i in range(14):
            a=i*2.4+rnd.gauss(0,.15); inner=i%2==0; up=(8.,3.4,6.)[i//2%3]; d=V((math.cos(a),math.sin(a),up if inner else 2.4)); L=((7.2,6.6,7.0)[i//2%3] if inner else 5.4)*rnd.uniform(.93,1.06); pts=[tr[-1-(i%2)].copy()]; rr=[.20]; dd=d.normalized()
            for k in range(8): dd=(dd+rv(rnd,.09)+(V((math.cos(a),math.sin(a),0))*.13-UP*(.12 if inner else .20))).normalized(); pts.append(pts[-1]+dd*(L/8)); rr.append(.20*(1-.88*(k+1)/8))
            wood.append((pts,rr,7,1))
            for k in range(2,9):
                spots.append((pts[k],dd))
                for m in range(2): b=a+rnd.uniform(-1.3,1.3); t,tr2=limb(pts[k],V((math.cos(b),math.sin(b),.55)),rnd.uniform(.9,1.7),rr[k]*.5+.012,4,rnd,.14,-.12,.3); wood.append((t,tr2,4,2)); spots+=[(q,V((math.cos(b),math.sin(b),-.2))) for q in t[1:]]
        return spots,wood,V((0,0,6.4)),5.4
    def strands(g,rnd,lod,spots,c,R):
        n=(980,980,370)[lod]
        for i in range(n):
            q,d=spots[rnd.randrange(len(spots))]
            if rnd.random()<.62: a=rnd.uniform(0,TAU); w=5.3*math.sqrt(rnd.random())*(1+.10*math.sin(a*3+1)+.07*math.sin(a*5)); q=V((math.cos(a)*w,math.sin(a)*w,4.3+4.9*math.sqrt(max(0,1-(w/6.3)**2))+.35*math.sin(a*4+w)))          # the round top of the crown
            out=V((q.x,q.y,0)); f=min(1,out.length/4.2); out=(out.normalized() if out.length>.1 else V((1,0,0))); out=(out+V((rnd.gauss(0,.5),rnd.gauss(0,.5),0))).normalized(); p=q+rv(rnd,.22); floor=.7+rnd.random()**1.3*3.2+(1-f)*1.8; L=max(1.0,min((p.z-floor),rnd.uniform(1.8,5.2))); go=rnd.uniform(.25,.6); m=(5,3,3)[lod]; pts=[]
            for k in range(m+1): t=k/m; pts.append(p+out*(go*(1-math.exp(-t*3.2)))+UP*(.16*math.sin(min(1,t*4)*math.pi)*.8-L*t**1.12)+V((math.sin(i+t*3),math.cos(i*1.7+t*3),0))*.05*t)
            x=side_of(out,UP); x=(x+out*rnd.gauss(0,.55)).normalized()*(.30,.30,.44)[lod]*rnd.uniform(.85,1.2); sh=(.46+.50*max(f,min(1,(q.z-5)/4)))*rnd.uniform(.88,1.05); g.strip(pts,[x]*(m+1),rnd.choice('ab'),lambda z,t,sh=sh:min(1,sh*(1.06-.14*t)),lambda z,out=out:(out*.8+UP*.45).normalized(),loose=.35)
    return at,warp(grove(at,seed,frame,760,.85,.45,extra=strands,hang=.3),wide,tall)
def liveoak(seed=162,wide=1.,tall=1.):
    r=random.Random(161); G=[(.23,.33,.13),(.28,.39,.16),(.19,.28,.12)]; at=usual(r,G,.105,.048,twigs=7,leaves=14,dark=(.05,.07,.03)); b=Bits()
    for i in range(70):          # Spanish moss, drawn upside down as well
        x=r.gauss(0,.055); L=r.uniform(.35,.98); c=jig(r,(.58,.62,.52)); b.rod([V((x+.03*math.sin(t*9+i)*t,.05*r.random(),L*t)) for t in np.linspace(0,1,12)],.0040,.0015,c)
    at.put('moss',b,512,512,256,512,(-.25,.25,0,1))
    def frame(rnd):
        wood=[];spots=[]; tr,rad=limb(V((0,0,-.3)),V((.05,0,1)),2.5,.62,5,rnd,.05,.0,.8); rad[0]*=1.5; rad[1]*=1.12; wood.append((tr,rad,14,0))
        for i in range(13):
            a=i*2.39996+rnd.gauss(0,.10); up=(.52,.95,2.0)[i%3]; L=(6.9,6.4,5.4)[i%3]*rnd.uniform(.94,1.06); d=V((math.cos(a),math.sin(a),up)); pts,rr=limb(tr[-1-(i%2)],d,L,.25,9,rnd,.10,.035,.16); wood.append((pts,rr,8,1))
            for k in range(3,10):
                for m in range(3): b=a+rnd.uniform(-1.7,1.7); t,q=limb(pts[k],V((math.cos(b),math.sin(b),rnd.uniform(.25,1.1))),rnd.uniform(.9,1.9),rr[k]*.5+.015,4,rnd,.22,.04,.25); wood.append((t,q,4,2)); spots+=[(z,V((math.cos(b),math.sin(b),.5))) for z in t[1:]]
        return spots,wood,V((0,0,3.8)),6.9
    def moss(g,rnd,lod,spots,c,R):
        low=sorted(spots,key=lambda s:s[0].z-.25*math.hypot(s[0].x,s[0].y))[:len(spots)//2]
        for i in range((80,80,34)[lod]): p=low[rnd.randrange(len(low))][0]; L=rnd.uniform(.7,1.7); x=V((math.cos(i*1.3),math.sin(i*1.3),0))*.22*(1,1,1.4)[lod]; g.strip([p,p-UP*L*.5+rv(rnd,.03),p-UP*L],[x]*3,'moss',.80,lambda z:V((z.x*.1,z.y*.1,1)).normalized(),loose=.2)
    return at,warp(grove(at,seed,frame,1900,1.10,.5,extra=moss),wide,tall)
def eucalyptus(seed=172,wide=1.,tall=1.):
    r=random.Random(171); G=[(.41,.50,.33),(.47,.56,.38),(.36,.44,.28),(.52,.53,.32)]; at=Atlas()
    def tuft():
        b=Bits()
        for i in range(8):
            t=(i/7-.5)*1.9; d=V((math.sin(t),r.gauss(0,.15),.35+.5*math.cos(t))); L=r.uniform(.42,.62); pts=[V((0,0,.38))+d*(L*k/5)-UP*(.20*(k/5)**2) for k in range(6)]; b.rod(pts,.0055,.002,(.52,.36,.24))
            for k in range(13): f=.2+.8*k/12; q=f*5; j=min(4,int(q)); p=pts[j].lerp(pts[j+1],q-j); b.leaf(p,V((r.gauss(d.x*.35,.32),r.gauss(0,.3),-1)),V((r.gauss(0,.7),-1,0)),r.uniform(.17,.25),.030,r.choice(G),r,.12,r.uniform(-.25,.25),seg=6)
        return b
    at.put('spray',tuft(),0,0,512,512); at.put('spray2',tuft(),0,512,512,512); at.put('rosette',tuft(),512,0,512,512); at.put('fill',thicket(r,G,.2,.03),512,512,512,512,back=(.08,.1,.06))
    def frame(rnd):
        wood=[];spots=[]; tr,rad=limb(V((0,0,-.4)),V((.05,.02,1)),14.5,.40,12,rnd,.045,.05,.18); rad[0]*=1.35; wood.append((tr,rad,11,0))
        for i in range(12):
            f=.40+.58*i/11; k=f*12; j=min(11,int(k)); p=tr[j].lerp(tr[j+1],k-j); a=i*2.4+rnd.gauss(0,.2); L=(5.6-3.4*f)*rnd.uniform(.85,1.15); pts,rr=limb(p,V((math.cos(a),math.sin(a),1.15)),L,rad[j]*.48,7,rnd,.12,.05,.15); wood.append((pts,rr,6,1))
            for k in range(3,8):
                for m in range(2): b=a+rnd.uniform(-1.5,1.5); t,q=limb(pts[k],V((math.cos(b),math.sin(b),.7)),rnd.uniform(.6,1.25),rr[k]*.5+.01,3,rnd,.2,.03,.25); wood.append((t,q,4,2)); spots+=[(z,V((math.cos(b),math.sin(b),0))) for z in t[1:]]
        return spots,wood,V((0,0,10.5)),6.6
    g=warp(grove(at,seed,frame,1000,1.05,0.,hang=0.),wide,tall)
    return at,g
def dogwood(seed=182,wide=1.,tall=1.):
    r=random.Random(181); G=[(.34,.46,.20),(.40,.52,.24),(.30,.41,.18)]
    def bloom(b,p,n,s=.105): b.flower(p,n,s*r.uniform(.88,1.1),4,.92,.14,(.90,.92,.76),(.97,.96,.93),r,(.66,.70,.30),.15,notch=.10,ruffle=.03)
    def tips(b,p,d,r): [bloom(b,p-d*(.12*k)+V((r.gauss(0,.04),-.06-.02*k,.03)),V((r.gauss(0,.35),-1,r.gauss(.5,.3)))) for k in range(3)]
    def over(b,c,R,r): [bloom(b,c+V((math.cos(a)*q,-.14-r.random()*.05,math.sin(a)*q)),V((r.gauss(0,.25),-1,r.gauss(.1,.25)))) for a,q in ((i*2.4,.37*math.sqrt((i+.4)/13)) for i in range(13))]
    at=usual(r,G,.15,.085,tips,over,twigs=5,leaves=7)
    def frame(rnd):
        wood=[];spots=[]; tr,rad=limb(V((0,0,-.2)),V((.06,.03,1)),4.3,.13,9,rnd,.07,.04,.25); rad[0]*=1.4; wood.append((tr,rad,9,0))
        for i in range(13):
            f=.34+.64*i/12; k=f*9; j=min(8,int(k)); p=tr[j].lerp(tr[j+1],k-j); a=i*2.4+rnd.gauss(0,.15); L=(3.25-1.9*f)*rnd.uniform(.88,1.1); pts,rr=limb(p,V((math.cos(a),math.sin(a),.62)),L,rad[j]*.55,6,rnd,.09,-.05,.2); wood.append((pts,rr,5,1))          # flat tiers
            for k in range(2,7):
                for m in(-1,1): b=a+m*rnd.uniform(.5,1.1); t,q=limb(pts[k],V((math.cos(b),math.sin(b),.35)),rnd.uniform(.35,.8),rr[k]*.5+.006,3,rnd,.12,.03,.3); wood.append((t,q,4,2)); spots+=[(z,V((math.cos(b),math.sin(b),.2))) for z in t[1:]]
        return spots,wood,V((0,0,3.3)),2.9
    return at,warp(grove(at,seed,frame,1000,.50,.62,flat=.2),wide,tall)
def palm(seed=192,H=10.2,bow=.9,fat=1.,fronds=(34,20),long=1.):
    r=random.Random(191); G=[(.32,.46,.17),(.38,.52,.20),(.28,.41,.15)]; at=Atlas(512,1024)
    def frond(G,stem,n=50):
        b=Bits(); b.rod([V((0,0,0)),V((0,0,.5)),V((0,0,.98))],.013,.003,stem)
        for k in range(n):
            f=k/(n-1); z=.10+.875*f; L=.225*(math.sin(math.pi*(.16+.80*f**.85)))**.7+.01
            for sd in(-1,1): b.leaf(V((sd*.006,0,z)),V((sd*(1.0-.45*f),r.gauss(0,.05),.42+.55*f+r.gauss(0,.07))),V((sd*.3,-1,0)),L*r.uniform(.88,1.06),.0185,r.choice(G),r,.25,r.uniform(.0,.12),seg=5)
        return b
    at.put('a',frond(G,(.55,.56,.26)),0,0,256,1024,(-.25,.25,0,1.)) if 0 else None
    def two(name,G,stem,x): a=shot(frond(G,stem),512,1024,-.25,.25,0,1); at.a[:,x:x+256]=(a[:,::2]*a[:,::2,3:]+a[:,1::2]*a[:,1::2,3:])/np.maximum(a[:,::2,3:]+a[:,1::2,3:],1e-4); at.a[:,x:x+256,3]=(a[:,::2,3]+a[:,1::2,3])/2; at.r[name]=((x+1.5)/512,.0015,(x+254.5)/512,.9985)
    two('a',G,(.55,.56,.26),0); two('dead',[(.50,.40,.26),(.44,.34,.21)],(.48,.38,.24),256); lv=[]
    for lod in range(2):
        rnd=random.Random(seed); g=Geo(at,True); pts=[V((bow*t*t,.15*math.sin(t*2),-.3+(H+.3)*t)) for t in np.linspace(0,1,(15,7)[lod])]; rad=[fat*(.155+.10*math.exp(-t*9))+.012*math.cos(t*40)*(lod==0) for t in np.linspace(0,1,len(pts))]; g.tube(pts,rad,(12,6)[lod],.85,(1,.9)); top=pts[-1]; g.tube([top-UP*.1,top+UP*.35,top+UP*.75],[.17,.20,.05],(8,5)[lod],.7)
        n=fronds[lod]; seg=(8,4)[lod]
        for i in range(n):
            f=i/(n-1); a=i*2.39996+rnd.gauss(0,.1); d=V((math.cos(a),math.sin(a),0)); dead=f>.90; L=long*rnd.uniform(2.9,3.5)*(1 if not dead else .75); e=1.42-1.75*f if not dead else -.95; p=top+UP*.42+d*.10; q=[]; an=e
            for k in range(seg+1): q.append(p.copy()); an-=(1.15+.25*rnd.random())/seg*(.45+1.1*k/seg)*(1 if not dead else .4); p=p+(d*math.cos(an)+UP*math.sin(an))*(L/seg)
            x=side_of(d)*(L*.25*(1,1.1)[lod]); g.strip(q,[x]*(seg+1),'dead' if dead else 'a',lambda z,t,f=f:(.55+.45*min(1,t*2))*(1-.25*f),lambda z,d=d:(d*.35+UP).normalized(),vee=-.30 if lod==0 else -.2,loose=.30)
        for i in range(7 if lod==0 else 0): a=i*.9; g.lump(top+V((math.cos(a)*.22,math.sin(a)*.22,.18)),V((.10,.10,.12)),'dead',.5,6,3)
        lv.append(g)
    return at,lv

# ---- woodland trees: every kind grows into its own outline, and every model of a kind is another tree
def mapleleaf(b,p,d,face,L,w,c,r,*_):
    d=d.normalized(); x=side_of(d,face)
    for t,k in ((-1.15,.62),(1.15,.62),(-.55,.9),(.55,.9),(0,1.)): b.leaf(p,d*math.cos(t)+x*math.sin(t),face,L*k,L*.36*k,c,r,.10,.12,seg=4)
def oakleaf(b,p,d,face,L,w,c,r,*_):
    d=d.normalized(); q=(face-d*face.dot(d)).normalized(); x=d.cross(q); pts=[];cs=[]; col=jig(r,c); n=11
    for i in range(n):
        t=i/(n-1); k=w/2*(.12+math.sin(math.pi*t**.8)*(.72+.38*math.cos(t*TAU*3.5))) if 0<t<1 else .002; m=p+d*(L*t)-q*(.12*L*t*t)
        for o in(-1,0,1): pts.append(m+x*(o*k)+q*(abs(o)*k*.3)); cs.append(col if o else mixc(col,(.80,.86,.55),.2))
    b.grid(pts,cs,3)
def shaped(leaf,r,G,L,w,twigs=6,leaves=11,n=110,**k):
    """The usual pictures, with leaves of another outline."""
    P=Bits
    class B(P):
        def leaf(s,p,d,face,L,w,c,r,*a,**q): s.__class__=P; leaf(s,p,d,face,L,w,c,r); s.__class__=B
    globals()['Bits']=B
    try: at=Atlas(); at.put('spray',spray(r,G,L,w,twigs,leaves,**k),0,0,512,512,(-.52,.52,-.01,1.03)); at.put('rosette',rosette(r,G,L,w,n),512,0,512,512); at.put('spray2',spray(r,G,L,w,twigs,leaves,**k),0,512,512,512,(-.52,.52,-.01,1.03)); at.put('fill',thicket(r,G,L,w),512,512,512,512,back=(.05,.08,.03)); return at
    finally: globals()['Bits']=P
def crown(H,base,R,widest,limbs,trunk,stems=1,wild=.15,twigs=2,rise=.02,lobed=.12,top=.9):
    """Trunk and limbs that reach out to an egg-shaped outline: base = where the leaves begin, widest = how far up it is widest (0-1), lobed = how uneven it is."""
    def frame(rnd):
        wood=[];spots=[]; ph=[rnd.uniform(0,TAU) for _ in range(4)]; zc=base+(H-base)*widest
        def edge(a,u):          # how far out the leaves go at height u (0-1)
            q=(u-widest)/(widest if u<widest else 1-widest); return R*math.sqrt(max(.02,1-abs(q)**2.2))*(1+lobed*(math.sin(a*2+ph[0]+u*3)+.7*math.sin(a*3+ph[1]-u*5)))/(1+lobed*.6)
        leaders=[]
        for s in range(stems):
            a=ph[2]+s*TAU/stems; lean=V((math.cos(a),math.sin(a),0))*(.42/stems if stems>1 else .03); tr,rad=limb(V((0,0,-.3))+lean*.3,UP+lean,H*top+.3,trunk*(1 if stems==1 else .74),10,rnd,.035,.045,.14); rad[0]*=1.45; rad[1]*=1.08; wood.append((tr,rad,10,0)); leaders.append((tr,rad)); spots+=[(q,UP) for q in tr[7:]]
        for i in range(limbs):
            u=.04+.90*((i+.5)/limbs)**.9; a=i*2.39996+rnd.gauss(0,.2); tr,rad=leaders[i%stems]; z=base+(H-base)*u; tip=V((math.cos(a),math.sin(a),0))*(edge(a,u)*.86*rnd.uniform(.88,1.04))+UP*z; f=max(base*.72,z-(.30+.55*(1-u))*tip.xy.length*rnd.uniform(.8,1.2)); k=min(9.4,max(.5,(f+.3)/(tr[-1].z+.3)*10)); j=int(k); p=tr[j].lerp(tr[j+1],k-j); L=(tip-p).length; mid=p.lerp(tip,.5)-UP*L*.10+rv(rnd,L*wild*.35); n=7; pts=[p*(1-t)**2+mid*(2*t*(1-t))+tip*t*t+(rv(rnd,L*.018) if 0<t<1 else V((0,0,0))) for t in [q/n for q in range(n+1)]]; r0=min(rad[j]*.62,.030*L+.03); rr=[r0*(1-.86*q/n) for q in range(n+1)]; wood.append((pts,rr,6,1)); d=(tip-p).normalized()
            for q in range(2,n+1):
                spots.append((pts[q],d))
                for m in range(twigs): b=a+rnd.choice((-1,1))*rnd.uniform(.4,1.5); t,tr2=limb(pts[q],V((math.cos(b),math.sin(b),rnd.uniform(-.1,.9))),R*rnd.uniform(.16,.30),rr[q]*.5+.008,3,rnd,.2,rise,.3); wood.append((t,tr2,3,2)); spots+=[(e,V((math.cos(b),math.sin(b),.3))) for e in t[1:]]
        return spots,wood,V((0,0,zc-.05*H)),max(R,(H-base)*.55)
    return frame
def maple(k):
    r=random.Random(201); at=shaped(mapleleaf,r,[(.27,.42,.14),(.33,.48,.17),(.22,.36,.12),(.38,.50,.18)],.115,.10,6,8,95); return at,grove(at,202+k,[crown(14.6,2.9,5.2,.42,24,.27),crown(12.4,2.3,5.6,.48,24,.29,lobed=.09),crown(14.2,2.6,5.0,.52,24,.27,stems=2,lobed=.17),crown(15,3.8,4.2,.38,22,.24,lobed=.10)][k],(1050,1050,1050,950)[k],1.25,.60,even=9,loose=.18)
def oak(k):
    r=random.Random(211); at=shaped(oakleaf,r,[(.24,.35,.13),(.29,.40,.16),(.20,.30,.11),(.33,.42,.18)],.16,.085,6,10,100); return at,grove(at,214+k,[crown(12.6,2.6,6.0,.50,20,.36,wild=.42,lobed=.20,top=.72),crown(14.4,3.4,5.4,.60,20,.33,wild=.34,lobed=.22,top=.78),crown(13.2,2.2,5.6,.42,20,.36,stems=2,wild=.38,lobed=.26,top=.80)][k],1000,1.28,.60,even=9,loose=.18)
def birch(k):
    r=random.Random(221); G=[(.38,.52,.20),(.44,.57,.24),(.33,.46,.17)]; at=usual(r,G,.085,.055,twigs=7,leaves=13,stem=(.38,.28,.20)); return at,grove(at,222+k,[crown(14.6,3.6,3.1,.40,22,.155,lobed=.16,rise=-.05),crown(13.6,2.4,3.5,.45,24,.125,stems=3,lobed=.18,rise=-.05),crown(14.8,5.4,2.5,.45,18,.15,lobed=.15)][k],(780,820,560)[k],1.0,.5,hang=(.35,.35,0.)[k],even=9,loose=.18)
def shrubs(k):
    r=random.Random(231); G=[(.27,.40,.15),(.33,.46,.18),(.22,.34,.13)]; at=usual(r,G,.135,.078,twigs=7,leaves=11); at.put('rosette',rosette(r,G,.135,.078,95),512,0,512,512); return at,bush(at,232+k,(1.9,1.75,2.1)[k],(2.8,3.4,2.0)[k],(600,620,580)[k],.72,None,share=.45,lobes=(13,15,16)[k],wild=1.)
def needles(b,p,d,L,n,r,G,wide=.0065,open_=.9):
    d=d.normalized(); a=side_of(d,V((.2,.9,.1))); c=d.cross(a)
    for i in range(n): t=i*2.4; e=(d*r.uniform(.35,1.)+(a*math.cos(t)+c*math.sin(t))*open_*r.uniform(.5,1.)); b.leaf(p,e,V((0,-1,.3)),L*r.uniform(.8,1.1),wide,r.choice(G),r,.1,.12,seg=2)
def pine(k):
    r=random.Random(241); G=[(.24,.37,.17),(.29,.43,.20),(.20,.31,.15),(.34,.45,.20)]; at=Atlas()
    def tuft(n=9):
        b=Bits()
        for i in range(n):
            t=(i/(n-1)-.5)*2.0; d=V((math.sin(t),r.gauss(0,.15),.30+.75*math.cos(t))); L=r.uniform(.40,.68); pts=[V((0,0,.02))+d*(L*q/4)+UP*(.06*(q/4)**2) for q in range(5)]; b.rod(pts,.010,.005,(.42,.30,.20)); [needles(b,pts[q],pts[q]-pts[q-1],.20,(16,22,34)[q-2],r,G) for q in(2,3,4)]
        return b
    def burst():
        b=Bits()
        for _ in range(26): a=r.uniform(0,TAU); q=.31*math.sqrt(r.random()); needles(b,V((math.cos(a)*q,.1-.2*r.random(),.5+math.sin(a)*q)),V((math.cos(a)*q*1.8,-.55,math.sin(a)*q*1.8+.2)),.19,26,r,G,open_=1.1)
        return b
    at.put('spray',tuft(),0,0,512,512,(-.52,.52,-.01,1.03)); at.put('spray2',tuft(8),0,512,512,512,(-.52,.52,-.01,1.03)); at.put('rosette',burst(),512,0,512,512); at.put('fill',burst(),512,512,512,512,back=(.05,.08,.04))
    H,base,R,limbs,flat,trunk=[(17.4,8.2,3.4,26,.0,.25),(17.6,3.4,3.7,34,.3,.27),(15.2,6.2,4.0,24,.5,.27),(17.0,10.2,3.1,22,.1,.23)][k]
    def frame(rnd):
        wood=[];spots=[]; tr,rad=limb(V((0,0,-.3)),V((.02,.01,1)),H-.3,trunk,12,rnd,.022,.03,.16); rad[0]*=1.35; wood.append((tr,rad,10,0)); spots+=[(tr[-1],UP)]*3
        for i in range(limbs):
            u=(i+.3)/limbs; z=base+(H-base)*u*.97; a=i*2.39996+rnd.gauss(0,.25); out=(math.sin(math.pi*min(1,.30+.72*u))**.8 if k!=1 else (1-u)**.65*.95+.10)*R*rnd.uniform(.70,1.08); j=min(11,int(z/H*12)); p=tr[j].lerp(tr[j+1],z/H*12-j); pts,rr=limb(p,V((math.cos(a),math.sin(a),.15+.45*u)),out,min(rad[j]*.5,.018*out+.03),5,rnd,.10,.07,.3); wood.append((pts,rr,5,1))
            for q in (3,4,5):
                for m in range(2): b=a+rnd.uniform(-1.3,1.3); t,q2=limb(pts[q],V((math.cos(b),math.sin(b),.5)),rnd.uniform(.35,.75),rr[q]*.5+.008,2,rnd,.15,.05,.4); wood.append((t,q2,3,2)); spots+=[(e,V((math.cos(b),math.sin(b),.7))) for e in t[1:]]
        return spots,wood,V((0,0,base+(H-base)*.42)),max(R,(H-base)*.5)
    return at,grove(at,244+k,frame,(720,860,680,560)[k],1.12,.42,flat=flat*.4,even=6,loose=.2)
def spruce(k):
    r=random.Random(251); G=[(.22,.34,.22),(.27,.40,.26),(.18,.28,.18),(.32,.45,.30)]; at=Atlas(512,1024)
    def bough():          # one flat branch, its twigs set with needles all around
        b=Bits(); b.rod([V((0,0,z)) for z in(0,.5,.97)],.012,.004,(.36,.26,.18))
        def twig(p,d,L):
            m=max(4,int(L*46)); b.rod([p,p+d*L],.005,.002,(.40,.30,.20))
            for i in range(m):
                q=p+d*(L*i/m); x=side_of(d,V((0,1,0)))
                for sd in(-1,-.5,.5,1): b.leaf(q,d*.75+x*sd+V((0,-.5+abs(sd)*.4,0)),V((0,-1,.2)),.040*r.uniform(.8,1.15),.0095,r.choice(G),r,.1,.1,seg=2)
        for i in range(17):
            f=i/16; z=.05+.90*f; L=.25*(1-f**2.2)*r.uniform(.82,1.08)*(.70+.30*min(1,f*4))+.03
            for sd in(-1,1): twig(V((0,.02*sd,z+r.gauss(0,.012))),V((sd*r.uniform(.60,.95),r.gauss(0,.12),r.uniform(.45,.75))).normalized(),L*r.uniform(.72,1.05))
        twig(V((0,0,.86)),UP,.12); return b
    for i,n in enumerate('ab'): a=shot(bough(),512,1024,-.25,.25,0,1); al=a[:,::2,3:]+a[:,1::2,3:]; at.a[:,i*256:i*256+256,:3]=(a[:,::2,:3]*a[:,::2,3:]+a[:,1::2,:3]*a[:,1::2,3:])/np.maximum(al,1e-4); at.a[:,i*256:i*256+256,3]=al[...,0]/2; at.r[n]=((i*256+1.5)/512,.0015,(i*256+254.5)/512,.9985)
    H,R,droop,gap=[(17.4,3.3,.30,.52),(16.2,3.6,.10,.50),(17.8,2.4,.48,.50)][k]; lv=[]
    for lod in range(3):
        far=lod==2; rnd=random.Random(252+k); g=Geo(at,True); tr,rad=limb(V((0,0,-.3)),UP,H+.1,.22,10,rnd,.008,.05,.05); rad[0]*=1.35; g.tube(tr if lod==0 else thin(tr),rad if lod==0 else thin(rad),(10,6,4)[lod],.7); z=.75
        i=0
        while z<H*.985:
            f=z/H; i+=1; a=i*2.39996+rnd.gauss(0,.35); d=V((math.cos(a),math.sin(a),0)); L=(R*(1-f)**.80*1.06+.24)*rnd.triangular(.66,1.12,1.0); p=UP*z; e=(-droop*(1-f)+.60*f**2)+rnd.gauss(0,.10); m=(3,2,1)[lod]; curl=.24*(1-f)*(1 if droop<.45 else .3); pts=[p+d*(L*t)+UP*(L*(e*t+curl*t*t)) for t in [q/m for q in range(m+1)]]; w=L*(.36 if L>1.2 else .46)*(1.5 if far else 1)*rnd.uniform(.85,1.15); tilt=rnd.gauss(0,.42); tone=rnd.uniform(.86,1.06)
            x=(side_of(d)*math.cos(tilt)+UP*math.sin(tilt)); sh=lambda q,t,f=f,tone=tone:min(1,(.36+.60*t**.8+.12*f)*tone); nn=lambda q,d=d:(d*.75+UP*.65).normalized(); c='ab'[rnd.randrange(2)]
            g.strip(pts,[x*w]*(m+1),c,sh,nn,vee=0. if far else -.40,loose=.13*L)
            if L>.7:          # twigs hang below the bough
                t2=rnd.choice((-1,1))*rnd.uniform(.35,.95); h=[q-UP*(.16*L*(j/m)) for j,q in enumerate(pts)]; h=[pts[0]]+h[1:] if lod!=1 else [pts[0],h[-1]]; g.strip(h,[(UP*math.cos(t2)+side_of(d)*math.sin(t2))*w*.72]*len(h),c,lambda q,t,tone=tone:min(1,(.32+.52*t)*tone),nn,loose=.13*L)
            z+=gap*(1.10-.55*f)*(1.5 if far else 1)/7.6*rnd.uniform(.6,1.4)
        lv.append(g)
    return at,lv
def fanpalm(k):
    r=random.Random(261); G=[(.36,.48,.20),(.41,.53,.23),(.31,.43,.17)]; at=Atlas(1024,512)
    def fan(G,sag):
        b=Bits(); b.rod([V((0,0,0)),V((0,0,.36))],.016,.012,mixc(G[0],(.75,.70,.35),.4))
        for i in range(38):
            t=(i/37-.5)*4.3; d=V((math.sin(t),0,math.cos(t))); L=.60*(1-.16*abs(t)/2.15)*r.uniform(.93,1.04); b.leaf(V((0,.01*(i%2),.36)),d+V((0,0,-sag*abs(t)*.12)),V((.3*(1 if i%2 else -1),-1,0)),L,.050,r.choice(G),r,.3,.12,tip=1.)
        return b
    at.put('a',fan(G,0),0,0,512,512,(-.52,.52,-.02,1.02)); at.put('dead',fan([(.52,.42,.28),(.45,.36,.23),(.40,.31,.20)],1.),512,0,512,512,(-.52,.52,-.02,1.02)); lv=[]; H,bow,skirt=((10.6,.35,16),(8.2,-.5,34))[k]
    for lod in range(2):
        rnd=random.Random(262+k); g=Geo(at,True); ts=np.linspace(0,1,(12,6)[lod]); pts=[V((bow*t*t,.12*math.sin(t*3),-.3+(H+.3)*t)) for t in ts]; g.tube(pts,[.13+.13*math.exp(-t*8) for t in ts],(10,5)[lod],.85,(1,.9)); top=pts[-1]; n=(30,17)[lod]
        for i in range(n+skirt//(1,2)[lod]):
            dead=i>=n; f=(i+.5)/n if not dead else 0; a=i*2.39996; d=V((math.cos(a),math.sin(a),0)); L=rnd.uniform(1.55,1.95)*(1 if not dead else .85); e=1.40-1.75*f if not dead else -1.25+rnd.gauss(0,.10); o=d*math.cos(e)+UP*math.sin(e); p=top+UP*(.25 if not dead else -.05-.95*rnd.random()*(skirt/34))+d*.08; q=[p,p+o*L*.45,p+o*L*.93-UP*L*(.10 if not dead else .04)]; x=side_of(d).lerp(UP.cross(d),0).normalized()*(L*.52*(1,1.15)[lod]); g.strip(q if lod==0 else [q[0],q[2]],[x]*(3 if lod==0 else 2),'dead' if dead else 'a',lambda z,t,f=f,dead=dead:(.58+.42*t)*(1-.22*f)*(.85 if dead else 1),lambda z,d=d:(d*.45+UP).normalized(),vee=-.22 if lod==0 else 0.,loose=.22)
        lv.append(g)
    return at,lv

# ---- two trees that everybody knows: the cypresses in the 18th fairway of Pebble Beach
# Their outlines as seen from beside the green, back towards the tee (# leaves, + thin, . open), foot = column and row where the trunk stands, cell = metres,
# away = which way the viewer looks (east, north). Position and size: README "The cypresses on the 18th".
EIGHTEEN=[dict(cell=.329,foot=(18.4,27.2),away=(.57,-.82),rows="""
.............+.+###+.+++##+.............
.............+############..............
......#++##################.............
......+##############+######.+..........
.......+###########+.##########.........
......#############+#########+#.........
.....+#########################+........
.....###############################....
..#+.###############################+...
..#####+#...+###+###################+...
...#++.++...######################++....
..........++###+#############+.+####+...
........+######+###+#######+########....
...+##+.########+##+#+####++########++..
..############.++####.#+#############+..
.########################+++###########.
.#########################+############+
+##############################++###+...
.###########################++#######+..
.+#######++..+#######+####.#####.####+..
..############++####++#++.+######+##.+..
................+#####...+#####+#.++....
................+####.....###+.....+...."""),dict(cell=.277,foot=(13.4,27.5),away=(.19,-.98),rows="""
.....................+##+.....
................+#######+.....
.............+++#########.....
..........#+############+.....
..........++#########+........
.....+...#########+...........
.....##+###########+....+++...
...#..##+.###+##.+##.+####+...
.++##############+++###.+#....
+#####################+++++...
.######################++##+..
.############+###+#+#######+..
..+#######++..##+###++######+.
...#########+##+####...#####+.
...#################++####++#.
.#++#######################...
.+#####..+############..##+...
..###################+#+#+....
..+.+.+++##+++###+###+###.....""")]
def eighteen(k):
    r=random.Random(271); G=[(.20,.29,.12),(.25,.34,.14),(.16,.24,.10),(.30,.37,.16)]; at=Atlas()
    def twig(b,p,d,L,face):          # a branchlet: short scaly shoots close along a thin stem
        x=side_of(d,face); n=max(5,int(L*46)); b.rod([p,p+d*L*.5,p+d*L],.0055,.002,(.30,.21,.14))
        for i in range(n): f=(i+.5)/n; sd=1 if i%2 else -1; e=(d*(.62+.3*f)+x*sd*(.85-.35*f)+rv(r,.16)).normalized(); l=(.085-.045*f)*r.uniform(.75,1.2); b.leaf(p+d*L*f,e,face,l,.021,r.choice(G),r,.35,.15,seg=3); b.leaf(p+d*L*f,(e+d*.8+rv(r,.3)).normalized(),face,l*.7,.018,r.choice(G),r,.35,.15,seg=3)
    def fan(n):
        b=Bits(); F=V((0,-1,.25))
        for i in range(n):
            t=(i/(n-1)-.5)*2.3+r.gauss(0,.05); L=(.90-.20*abs(t))*r.uniform(.84,1.); d=V((math.sin(t),r.gauss(0,.12),math.cos(t))); m=9; pts=[V((0,0,.01))+d*(L*q/m)-UP*(.10*abs(math.sin(t))*(q/m)**2) for q in range(m+1)]; b.rod(pts,.009,.003,(.33,.24,.16))
            for q in range(2,m+1):
                e=(pts[q]-pts[q-1]).normalized(); x=side_of(e,F)
                for sd in (1,-1): twig(b,pts[q],(e*r.uniform(.6,1.)+x*sd*r.uniform(.5,.9)+V((0,r.gauss(0,.25),0))).normalized(),r.uniform(.10,.19)*(1.15-.35*q/m),F)
            twig(b,pts[-1],e,.10,F)
        return b
    def pad(n):          # the same twigs seen from outside
        b=Bits()
        for i in range(n): a=r.uniform(0,TAU); q=.36*math.sqrt(r.random()); t=a+r.gauss(0,.5); twig(b,V((math.cos(a)*q*.8,.25-.4*i/n,.5+math.sin(a)*q*.8)),V((math.cos(t),-.25,math.sin(t))).normalized(),r.uniform(.12,.20),V((0,-1,.25)))
        return b
    at.put('spray',fan(9),0,0,512,512,(-.52,.52,-.01,1.03)); at.put('spray2',fan(7),0,512,512,512,(-.52,.52,-.01,1.03)); at.put('rosette',pad(70),512,0,512,512); at.put('fill',pad(130),512,512,512,512,back=(.05,.07,.03))
    T=EIGHTEEN[k]; rows=T['rows'].split(); cell=T['cell']; fu,fv=T['foot']; away=V((*T['away'],0)).normalized(); right=V((away.y,-away.x,0))          # towards the right of the picture
    def frame(rnd):
        wood=[]; spots=[]; cells=[]
        for j,row in enumerate(rows):
            on=[i for i,c in enumerate(row) if c!='.']; mid=(min(on)+max(on))/2; half=(max(on)-min(on)+1)/2
            for i in on: cells.append(((i+.5-fu)*cell,(fv-j-.5)*cell,(mid+.5-fu)*cell,half*cell,1 if row[i]=='#' else .4))
        ok=lambda u,z: 0<=int(fv-z/cell)<len(rows) and 0<=int(u/cell+fu)<len(rows[0]) and rows[int(fv-z/cell)][int(u/cell+fu)]!='.'
        # Flat plates of leaves that fill the outline, as deep as they are wide: always the place farthest from the plates there are
        def anywhere():
            while 1:
                u,z,m,h,w=cells[rnd.randrange(len(cells))]
                y=h*(.96,.90)[k]*rnd.uniform(-1,1)*math.sqrt(max(.03,1-((u-m)/h)**2)); p=right*(u+rnd.uniform(-.5,.5)*cell)+away*y+UP*z
                if rnd.random()<w and (k or z>6.2 or p.xy.length>2.6): return p          # the big limbs stay in sight from below
        plates=[]
        for i in range((128,74)[k]): plates.append(max((anywhere() for _ in range(26)),key=lambda p:min(((p-q)*1).length+abs(p.z-q.z)*.9 for q in plates) if plates else 0))
        top=(fv*cell)*.97; axis=lambda z:sum((q for q in plates if abs(q.z-z)<1.3),V())/max(1,sum(abs(q.z-z)<1.3 for q in plates))
        mains=[]
        if k==0:          # a short stout bole that opens like a candlestick
            tr,rad=limb(V((0,0,-.35)),V((.02,.01,1)),2.5,.44,6,rnd,.02,0,1.12); rad[0]*=1.12; wood.append((tr,rad,14,0))
            for i in range(11):
                a=i*2.39996+.5; out=(.95,2.3,3.6)[i%3]*rnd.uniform(.9,1.1); z=(top*.88,top*.72,top*.54)[i%3]; tip=V((math.cos(a)*out,math.sin(a)*out,z)); p=tr[-1-(i%3)//2]; mains.append((p,tip,(.19,.16,.14)[i%3]))
        else:             # one leaning trunk, its top blown over to the right of the picture
            path=[V((0,0,-.3)),right*.06+UP*1.0,right*.22+UP*2.3,right*.25+UP*3.6,right*.42+UP*4.8,right*1.15+UP*5.9,right*2.0+UP*6.6]; pts=[]; 
            for i in range(len(path)-1): pts+=[path[i].lerp(path[i+1],t/3) for t in range(3)]
            pts.append(path[-1]); rad=[.30*(1-.86*(i/(len(pts)-1))**1.15) for i in range(len(pts))]; rad[0]*=1.5; rad[1]*=1.3; rad[2]*=1.12; wood.append((pts,rad,12,0)); tr=pts
        lines=[]
        for p,tip,r0 in mains:
            n=9; m=p.lerp(tip,.45)+UP*(tip-p).length*-.02+V((tip.x-p.x,tip.y-p.y,0))*.10; pts=[p*(1-t)**2+m*(2*t*(1-t))+tip*t*t+(rv(rnd,.05) if 0<t<1 else V((0,0,0))) for t in [q/n for q in range(n+1)]]; rr=[r0*(1-.78*q/n) for q in range(n+1)]; wood.append((pts,rr,9,0)); lines+=[(q,w) for q,w in list(zip(pts,rr))[2:]]
        if k: lines=[(q,w) for q,w in list(zip(tr,rad))[6:]]
        for q in plates:          # a bough to every plate, from the nearest wood below it
            s,w=min(lines,key=lambda l:(q-l[0]).length+1.6*max(0,l[0].z-q.z+(.25,.0)[k])); L=(q-s).length; n=6; m=s.lerp(q,.55)+UP*(-.10*L)+rv(rnd,.06*L); pts=[s*(1-t)**2+m*(2*t*(1-t))+q*t*t for t in [e/n for e in range(n+1)]]; r0=min(w*.6,.022*L+.028); wood.append((pts,[r0*(1-.8*e/n) for e in range(n+1)],6,1 if L>1 else 2)); d=(q-s).normalized(); out=V((q.x,q.y,0)); out=out.normalized() if out.length>.3 else V((1,0,0)); R=rnd.uniform(.60,1.05)*(1.05-.35*max(0,q.z/top-.55)/.45,.82)[k]
            for i in range(26):
                a=rnd.uniform(0,TAU); e=R*math.sqrt(rnd.random()); p=q+V((math.cos(a)*e,math.sin(a)*e,.22*R*(1-(e/R)**2)-.05+rnd.gauss(0,.05))); u=p.dot(right)
                if not ok(u,p.z): continue
                spots.append((p,(out*.75+V((math.cos(a),math.sin(a),0))*.7+UP*.12).normalized()))
                if i<4: wood.append(([q-d*.1,q.lerp(p,.6)-UP*.04,p],[r0*.3+.006,.010,.005],3,2))
        c=UP*(top*.52); return spots,wood,c,(5.4,3.9)[k]
    # Leaves lie flat on their plates: lit from above, dark below
    lv=[]
    for lod in range(3):
        rnd=random.Random(272+k); spots,wood,c,R=frame(rnd); g=Geo(at,True); rnd=random.Random(280+k); n=(5200,2300)[k]; n=(n,n,int(n*.36))[lod]; gain=(1,1,1.62)[lod]; g.timber(wood,lod,.86)
        order=list(range(len(spots))); rnd.shuffle(order)
        for i in range(n):
            q,d=spots[order[i%len(order)]]; p=q+V((rnd.gauss(0,.10),rnd.gauss(0,.10),rnd.gauss(0,.05))); o=(p-c); s=(.68,.64)[k]*rnd.uniform(.75,1.2)*gain; sh=max(.42,min(1,.40+.46*V((o.x,o.y,o.z*1.3)).length/R+.12*o.z/R))*rnd.uniform(.88,1.06); up=(d+rv(rnd,.28)+UP*rnd.uniform(-.12,.42)).normalized(); flat=(UP+rv(rnd,.55)).normalized(); side=up.cross(flat); side=side.normalized() if side.length>.1 else side_of(up,rv(rnd)); nn=lambda x,o=o.normalized(): (UP*.75+o*.62).normalized()
            if i%5==0: t=(UP*.6+o.normalized()*.8+rv(rnd,.3)).normalized(); a=side_of(t,rv(rnd)); g.card(p,a,a.cross(t),s,s,'rosette',sh,nn,-.15,2 if lod==0 else 1,True)
            else: g.card(p-up*s*.45,up,side,s*.92,s,('spray','spray2')[rnd.randrange(2)],sh,nn,.18*rnd.uniform(-.4,1),2 if lod==0 else 1)
        lv.append(g)
    return at,warp(lv,(.88,.90)[k],.96)          # the leaves reach out past the outline they were given

KINDS=dict(azalea_pink=lambda:azalea(11,P_),azalea_white=lambda:azalea(12,W_),azalea_red=lambda:azalea(13,R_),hibiscus=hibiscus,hydrangea=hydrangea,bougainvillea=bougainvillea,lupine=lupine,heather=heather,fern=fern,poppy=poppy,iceplant=iceplant,brittlebush=brittlebush,
    cordgrass=lambda:grass(111,(.36,.46,.20),(.62,.62,.34),1.5,1.15,None,.009,.24),prairie=lambda:grass(115,(.52,.44,.24),(.76,.66,.40),1.3,1.0,(.66,.52,.32),.0075,.26),sunflower=sunflower,agave=agave,barrel=barrel,saguaro=saguaro,willow=willow,liveoak=liveoak,eucalyptus=eucalyptus,dogwood=dogwood,palm=palm)
KINDS.update(palm_2=lambda:palm(193,8.3,1.9,1.,(30,18)),palm_3=lambda:palm(194,9.6,-.5,.92,(26,16),.94),palm_4=lambda:palm(195,6.4,.15,1.75,(52,28),1.02),willow_2=lambda:willow(158,.94,.93),liveoak_2=lambda:liveoak(166,.96,1.),liveoak_3=lambda:liveoak(169,.88,.90),eucalyptus_2=lambda:eucalyptus(176,1.05,.92),eucalyptus_3=lambda:eucalyptus(179,.92,.98),dogwood_2=lambda:dogwood(186,1.,.92),dogwood_3=lambda:dogwood(189,.9,.98),saguaro_2=lambda:saguaro(2),saguaro_3=lambda:saguaro(3),saguaro_4=lambda:saguaro(4))
for _f,_n in ((maple,4),(oak,3),(birch,3),(shrubs,3),(pine,4),(spruce,3),(fanpalm,2),(eighteen,2)): KINDS.update({('wildbush' if _f is shrubs else _f.__name__)+f'_{_k+1}':(lambda f=_f,k=_k:f(k)) for _k in range(_n)})
base=lambda n:n[:-2] if n[-2]=='_' and n[-1].isdigit() else n
BARK=dict(fanpalm='palmbark',birch='birchbark',pine='pinebark',spruce='pinebark',maple='greybark',oak='greybark',palm='palmbark',eucalyptus='gumbark',saguaro='cactus',barrel='cactus'); TREES=('maple','oak','birch','pine','spruce','fanpalm','willow','liveoak','eucalyptus','dogwood','palm','eighteen')
def pg(r,kx,ky,n=512):          # soft noise without a seam
    a=np.tile(r.random((ky,kx)),(1,1)); y=np.arange(n)/n*ky; x=np.arange(n)/n*kx; yi=y.astype(int); xi=x.astype(int); fy=(y-yi)[:,None]; fx=(x-xi)[None]; fy=fy*fy*(3-2*fy); fx=fx*fx*(3-2*fx); g=lambda i,j:a[np.ix_((yi+i)%ky,(xi+j)%kx)]; return (g(0,0)*(1-fy)+g(1,0)*fy)*(1-fx)+(g(0,1)*(1-fy)+g(1,1)*fy)*fx
def barks():
    r=np.random.default_rng(5); y,x=np.mgrid[0:512,0:512]/512.; one=np.ones((512,512,1))
    a=np.array([.56,.50,.42])*(.62+.45*pg(r,30,40)[...,None]); ring=np.abs(((y*9+.12*pg(r,5,9))%1)-.5)*2; a*=(.55+.5*np.clip(ring*2.2,0,1))[...,None]; a*=(.85+.3*pg(r,90,12))[...,None]; save_png(np.concatenate([np.clip(a,0,1),one],2),os.path.join(T,'palmbark_albedo.png'))
    v=pg(r,7,3)*.55+pg(r,24,7)*.45; c0=np.array([.80,.75,.67]); c1=np.array([.60,.55,.48]); c2=np.array([.66,.50,.38]); m=np.clip((v-.45)*9,0,1)[...,None]; q=np.clip((pg(r,9,4)-.66)*12,0,1)[...,None]; a=(c0*(1-m)+c1*m)*(1-q)+c2*q; a*=(.88+.22*pg(r,120,10))[...,None]; save_png(np.concatenate([np.clip(a,0,1),one],2),os.path.join(T,'gumbark_albedo.png'))
    a=np.array([.36,.47,.26])*(.84+.26*pg(r,16,16)[...,None]); u=np.abs(x-.5); s=np.exp(-(u/.035)**2)*np.exp(-((((y*8)%1)-.5)/.17)**2); a=a*(1-.8*s[...,None])+np.array([.86,.80,.62])*(.8*s[...,None])          # one rib across the picture; its crest, with the spines, in the middle
    save_png(np.concatenate([np.clip(a,0,1),one],2),os.path.join(T,'cactus_albedo.png'))

def woods():          # bark of the woodland trees
    r=np.random.default_rng(9); y,x=np.mgrid[0:512,0:512]/512.; one=np.ones((512,512,1)); out=lambda a,n: save_png(np.concatenate([np.clip(a,0,1),one],2),os.path.join(T,n+'_albedo.png'))
    v=pg(r,14,4)*.5+pg(r,34,9)*.35+pg(r,80,20)*.15; ridge=np.clip(np.abs(v-.5)*7,0,1)[...,None]; out(np.array([.47,.42,.36])*(.38+.68*ridge)*(.86+.28*pg(r,60,60)[...,None]),'greybark')
    v=pg(r,9,7)*.6+pg(r,21,13)*.4; crack=np.clip(np.abs(v-.5)*11,0,1)[...,None]; out((np.array([.50,.36,.27])*(1-pg(r,8,8)[...,None]*.5)+np.array([.46,.40,.35])*pg(r,8,8)[...,None]*.5)*(.34+.72*crack)*(.85+.3*pg(r,40,90)[...,None]),'pinebark')
    dash=np.clip((pg(r,7,64)-.74)*14,0,1)*np.clip((pg(r,12,20)-.35)*5,0,1); scar=np.clip((pg(r,4,7)-.80)*14,0,1); m=np.clip(dash*.75+scar,0,1)[...,None]; out(np.array([.87,.85,.80])*(.86+.18*pg(r,8,20)[...,None])*(1-m)+np.array([.17,.15,.14])*m,'birchbark')

def relief():
    """Normal maps for the barks that are drawn here, from their own pictures: dark cracks lie deep. The pictures themselves stay as they are."""
    for n,deep,soft in(('greybark',2.6,1),('pinebark',2.8,1),('birchbark',1.1,1),('gumbark',1.2,2),('palmbark',2.0,1)):
        im=bpy.data.images.load(os.path.join(T,n+'_albedo.png')); im.colorspace_settings.name='Non-Color'; w,h=im.size; a=np.empty(w*h*4,np.float32); im.pixels.foreach_get(a); g=a.reshape(h,w,4)[...,:3].mean(-1); bpy.data.images.remove(im)
        for _ in range(soft): g=sum(np.roll(g,d,x)*k for x in(0,1) for d,k in((-1,.125),(0,.25),(1,.125)))          # without a seam
        wide=g.copy()
        for d in(1,2,4,8): wide=(wide+np.roll(wide,d,0)+np.roll(wide,-d,0)+np.roll(wide,d,1)+np.roll(wide,-d,1))/5
        g=(g+.6*wide)/max(1e-3,float(g.std()))*.12; x=(np.roll(g,-1,1)-np.roll(g,1,1))*deep*2; y=(np.roll(g,-1,0)-np.roll(g,1,0))*deep*2; v=np.stack([-x,-y,np.ones_like(x)],-1); v/=np.linalg.norm(v,axis=-1,keepdims=True)
        save_png(np.concatenate([v*.5+.5,np.ones((h,w,1))],-1),os.path.join(T,n+'_normal.png')); print('RELIEF',n,'mean tilt',round(float(np.degrees(np.arccos(v[...,2])).mean()),1))

def material(name,image,cut):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; nt.nodes.clear(); N=nt.nodes.new; k=nt.links.new; out=N('ShaderNodeOutputMaterial'); em=N('ShaderNodeEmission'); tex=N('ShaderNodeTexImage'); tex.image=bpy.data.images.load(image,check_existing=False); col=N('ShaderNodeVertexColor'); col.layer_name='Shade'; ge=N('ShaderNodeNewGeometry'); dt=N('ShaderNodeVectorMath'); dt.operation='DOT_PRODUCT'; dt.inputs[1].default_value=V((-.45,-.55,.70)).normalized(); mr=N('ShaderNodeMapRange'); mr.inputs['From Min'].default_value=-.6; mr.inputs['To Min'].default_value=.42 if PREVIEW else 1; mr.inputs['To Max'].default_value=1.05 if PREVIEW else 1; a=N('ShaderNodeVectorMath'); a.operation='MULTIPLY'; b=N('ShaderNodeVectorMath'); b.operation='SCALE'
    k(ge.outputs['Normal'],dt.inputs[0]); k(dt.outputs['Value'],mr.inputs['Value']); k(tex.outputs['Color'],a.inputs[0]); k(col.outputs['Color'],a.inputs[1]); k(a.outputs[0],b.inputs[0]); k(mr.outputs[0],b.inputs['Scale']); k(b.outputs[0],em.inputs['Color'])
    if cut: tr=N('ShaderNodeBsdfTransparent'); mix=N('ShaderNodeMixShader'); gt=N('ShaderNodeMath'); gt.operation='GREATER_THAN'; gt.inputs[1].default_value=.4; k(tex.outputs['Alpha'],gt.inputs[0]); k(gt.outputs[0],mix.inputs[0]); k(tr.outputs[0],mix.inputs[1]); k(em.outputs[0],mix.inputs[2]); k(mix.outputs[0],out.inputs[0])
    else: k(em.outputs[0],out.inputs[0])
    return m
def picture(objs,path,x0,x1,z0,z1,w,h,elev=0.):
    for q in sc.objects: q.hide_render=q not in objs
    cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=max(x1-x0,z1-z0); cam.clip_end=400; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); co.location=((x0+x1)/2,-90*math.cos(elev),(z0+z1)/2+90*math.sin(elev)); co.rotation_euler=(math.pi/2-elev,0,0); sc.camera=co
    sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.transparent_max_bounces=96; sc.cycles.use_denoising=False; sc.render.film_transparent=not PREVIEW; sc.render.resolution_x=w; sc.render.resolution_y=h; sc.view_settings.view_transform='Standard'; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=path; bpy.ops.render.render(write_still=True); bpy.data.objects.remove(co)

if not PREVIEW and not ONLY or ONLY==['barks'] or not os.path.exists(os.path.join(T,'cactus_albedo.png')): barks()
if not PREVIEW and not ONLY or ONLY==['barks'] or not os.path.exists(os.path.join(T,'birchbark_albedo.png')): woods()
if not PREVIEW and not ONLY or ONLY in(['barks'],['relief']) or not os.path.exists(os.path.join(T,'greybark_normal.png')): relief()
row=0.; shown=[]; info={}
for name in (ONLY or KINDS):
    if name not in KINDS: continue
    at,lv=KINDS[name](); leaf=os.path.join(T,base(name)+'_leaves.png')
    if at and not MODELS: save_png(at.a,leaf)
    bark=BARK.get(base(name),'bark'); bf=os.path.join(T,bark+'_albedo.png'); bf=bf if os.path.exists(bf) else os.path.join(ROOT,'Assets','Art','Trees','bark_albedo.png'); mats=[material(name+'_bark',bf,False)]+([material(name+'_leaves',leaf,True)] if at else []); objs=[g.obj(f'{name}_LOD{i}',mats) for i,g in enumerate(lv)]
    co=np.array([v.co for v in objs[0].data.vertices]); r=float(np.abs(co[:,:2]).max()); h=float(co[:,2].max()); tris=[sum(len(p.vertices)-2 for p in o.data.polygons) for o in objs]
    if PREVIEW:
        for i,o in enumerate(objs): o.location=(row+r,0,0); row+=2*r+.25*max(r,.6); shown.append(o)
        print('PLANT',name,tris,'radius',round(r,2),'height',round(h,2)); info[name]=h; continue
    if base(name) in TREES:
        S=max(2*r,h)*1.02; MODELS or picture([objs[0]],os.path.join(T,name+'_billboard.png'),-S/2,S/2,0,S,1024,1024); g=Geo(None); g.at={'all':(0,0,1,1)}
        for a in(0,math.pi/2): g.card(V((0,0,0)),UP,V((math.cos(a),math.sin(a),0)),S,S,'all',1.,lambda p:((p-V((0,0,h*.5)))*(1/h)+UP*.4).normalized())
        g.mi=[0]*len(g.mi); objs.append(g.obj(f'{name}_LOD{len(lv)}',[material(name+'_far',bf,False)])); tris.append(4)
    for o in sc.objects: o.hide_render=False
    bpy.ops.object.select_all(action='DESELECT'); [q.select_set(True) for q in objs]
    bpy.ops.export_scene.fbx(filepath=os.path.join(T,name+'.fbx'),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,colors_type='LINEAR',path_mode='STRIP',mesh_smooth_type='OFF')
    print('PLANT',name,tris,'radius',round(r,2),'height',round(h,2)); [bpy.data.objects.remove(q) for q in objs]
if PREVIEW:
    w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.35,.45,.55,1); H=max(info.values()); k=1500/row; picture(shown,PREVIEW,0,row,-.08*H,H*1.05,1500,max(64,int(H*1.13*k)),.12)
