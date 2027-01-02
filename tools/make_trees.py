"""Builds the tree models with levels of detail. Run:
blender --background --python tools/make_trees.py      (-- cypress shrub: only those; -- models: only the models, every picture stays)"""
import bpy, math, random, os, sys
ONLY=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []; MODELS='models' in ONLY; ONLY=[n for n in ONLY if n!='models']
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from treebend import Flex, timber
from mathutils import Vector, Matrix, Quaternion
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); T=os.path.join(ROOT,'Assets','Art','Trees')
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene

def material(name,image,cutout):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; nt.nodes.clear()
    out=nt.nodes.new('ShaderNodeOutputMaterial'); em=nt.nodes.new('ShaderNodeEmission'); tex=nt.nodes.new('ShaderNodeTexImage')
    tex.image=bpy.data.images.load(os.path.join(T,image)); col=nt.nodes.new('ShaderNodeVertexColor'); col.layer_name='Shade'
    mul=nt.nodes.new('ShaderNodeVectorMath'); mul.operation='MULTIPLY'
    nt.links.new(tex.outputs['Color'],mul.inputs[0]); nt.links.new(col.outputs['Color'],mul.inputs[1]); nt.links.new(mul.outputs[0],em.inputs['Color'])
    if cutout:
        tr=nt.nodes.new('ShaderNodeBsdfTransparent'); mix=nt.nodes.new('ShaderNodeMixShader'); gt=nt.nodes.new('ShaderNodeMath'); gt.operation='GREATER_THAN'; gt.inputs[1].default_value=.4
        nt.links.new(tex.outputs['Alpha'],gt.inputs[0]); nt.links.new(gt.outputs[0],mix.inputs[0]); nt.links.new(tr.outputs[0],mix.inputs[1]); nt.links.new(em.outputs[0],mix.inputs[2]); nt.links.new(mix.outputs[0],out.inputs[0])
    else: nt.links.new(em.outputs[0],out.inputs[0])
    return m

class Geo:
    def __init__(s): s.v=[];s.f=[];s.uv=[];s.n=[];s.mi=[];s.c=[];s.b=[];s.flex=Flex()
    def tube(s,path,radii,sides,shade=.8,point=False):
        base=len(s.v); L=0; give=[s.flex.at(q) for q in path]
        for i,(p,r) in enumerate(zip(path,radii)):
            d=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized(); q=Vector((0,0,1)).rotation_difference(d)
            if i: L+=(p-path[i-1]).length
            if point and i==len(path)-1: s.v.append(p); s.n.append(d); s.uv.append((.5*max(1,round(radii[0]*5)),L*.5)); s.c.append(shade); s.b.append((give[i],0.)); break
            s.b+=[(give[i],0.)]*(sides+1)
            for k in range(sides+1):
                a=k/sides*math.tau; n=q@Vector((math.cos(a),math.sin(a),0)); s.v.append(p+n*r); s.n.append(n); s.uv.append((k/sides*max(1,round(radii[0]*5)),L*.5)); s.c.append(shade)
        for i in range(len(path)-1):
            for k in range(sides):
                a=base+i*(sides+1)+k; s.f.append((a,a+1,base+(i+1)*(sides+1)) if point and i==len(path)-2 else (a,a+1,a+sides+2,a+sides+1)); s.mi.append(0)
    def card(s,p,up,side,w,h,center,rad,bend=0.):
        """A spray of leaves. bend folds it along its diagonal, for no more triangles than a flat one."""
        b=len(s.v); nc=up.cross(side).normalized(); give=s.flex.at(p)
        for u,v in((-.5,0),(.5,0),(.5,1),(-.5,1)):
            q=p+side*(u*w)+up*(v*h)+nc*(bend*h*(.5 if (u>0)==(v>0) else -.5)); s.b.append((give,v)); out=(q-center); n=(out.normalized()*.85+Vector((0,0,.35))+nc*.0).normalized()
            s.v.append(q); s.n.append(n); s.uv.append((u+.5,v)); s.c.append(max(.42,min(1.0,.30+.75*out.length/rad+.12*(q.z-center.z)/rad)))
        s.f.append((b,b+1,b+2,b+3)); s.mi.append(1)
    def obj(s,name,mats):
        me=bpy.data.meshes.new(name); me.from_pydata(s.v,[],s.f); uv=me.uv_layers.new(name='UV'); be=me.uv_layers.new(name='Bend'); uv=me.uv_layers['UV']; me.uv_layers.active_index=0; ca=me.color_attributes.new('Shade','BYTE_COLOR','CORNER')
        for l in me.loops: uv.data[l.index].uv=s.uv[l.vertex_index]; g=s.b[l.vertex_index]; be.data[l.index].uv=(1+g[0],g[1]); c=s.c[l.vertex_index]; ca.data[l.index].color=(c,c,c,1)
        for m in mats: me.materials.append(m)
        for p,i in zip(me.polygons,s.mi): p.material_index=min(i,len(mats)-1); p.use_smooth=True
        me.normals_split_custom_set_from_vertices(s.n); o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); return o

def branch(p,d,L,r,seg,rnd,wander,rise):
    pts=[p.copy()]; rad=[r]
    for i in range(seg):
        d=(d+Vector((rnd.gauss(0,wander),rnd.gauss(0,wander),rnd.gauss(0,wander)+rise))).normalized(); p=p+d*(L/seg); pts.append(p.copy()); rad.append(r*(1-.75*(i+1)/seg))
    return pts,rad,d

def broadleaf(seed,H,spread,cards,trunk_h):
    rnd=random.Random(seed); wood=[]; spots=[]
    pts,rad,_=branch(Vector((0,0,-.3)),Vector((0,0,1)),H*.72,H*.028,9,rnd,.05,.05); rad[0]*=1.5; wood.append((pts,rad,10,0))
    for i in range(11):
        f=trunk_h+(1-trunk_h)*(i/10); k=min(len(pts)-2,int(f*(len(pts)-1))); a=i*2.4+rnd.random(); up=.35+.75*(f-trunk_h)
        q,qr,_=branch(pts[k],Vector((math.cos(a),math.sin(a),up)).normalized(),H*spread*(1.05-.5*(f-trunk_h)),rad[k]*.55,6,rnd,.16,.05); wood.append((q,qr,6,1))
        for j in range(2,7):
            for s in range(2):
                b=rnd.random()*math.tau; t,tr,_=branch(q[j],Vector((math.cos(b),math.sin(b),.35)).normalized(),H*.13*(1+rnd.random()*.6),qr[j]*.6+.01,3,rnd,.2,.02); wood.append((t,tr,4,2)); spots+=t[1:]
    c=sum(spots,Vector())/len(spots); R=max((s-c).length for s in spots)
    out=[]
    for i in range(cards):
        p=spots[i%len(spots)]+Vector([rnd.gauss(0,H*.03) for _ in range(3)]); o=(p-c).normalized(); up=(o*.8+Vector([rnd.gauss(0,.5) for _ in range(3)])+Vector((0,0,.2))).normalized()
        side=up.cross(Vector([rnd.gauss(0,1) for _ in range(3)])).normalized(); w=max(1.1,H*.125)*(.8+.45*rnd.random()); out.append((p-up*w*.45,up,side,w,w))
    rnd.shuffle(out); return wood,out,c,R*1.1

def conifer(seed,H):
    rnd=random.Random(seed); wood=[]; out=[]; pts,rad,_=branch(Vector((0,0,-.3)),Vector((0,0,1)),H,H*.016,10,rnd,.012,.05); wood.append((pts,rad,8,0)); z=H*.1
    while z<H*.985:
        f=z/H; L=H*.21*(1-f)**.8+.25; n=7 if f<.8 else 5; o=rnd.random()*6
        for i in range(n):
            a=o+i/n*math.tau+rnd.gauss(0,.12); d=Vector((math.cos(a),math.sin(a),-.28+.75*f+rnd.gauss(0,.07))).normalized(); l=L*(.8+.35*rnd.random()); p=Vector((0,0,z+rnd.gauss(0,.12)))
            side=d.cross(Vector((0,0,1))).normalized(); t=rnd.gauss(0,.35); nn=side.cross(d); out.append((p,d,(side*math.cos(t)+nn*math.sin(t)).normalized(),l*.8,l))
            if l>1.2: out.append((p+d*l*.15,(d+Vector((0,0,-.22))).normalized(),(side*math.cos(t+1.2)+nn*math.sin(t+1.2)).normalized(),l*.6,l*.8))
        z+=H*.026*(1.15-.55*f)
    rnd.shuffle(out); return wood,out,Vector((0,0,H*.42)),H*.42

def cypress(seed,H,lean=.22,limbs=12,flat=1.):
    """A Monterey cypress shaped by the sea wind, which blows towards +x: a leaning, forked trunk and flat plates of foliage."""
    rnd=random.Random(seed); wood=[]; out=[]; plates=[]
    pts,rad,_=branch(Vector((0,0,-.3)),Vector((lean,.05,1)),H*.56,H*.036,8,rnd,.10,.0); rad[0]*=1.55; wood.append((pts,rad,10,0))
    for i in range(limbs):
        a=i*2.4+rnd.random()*.7; k=3+i%5; f=k/8; down=.5+.5*math.cos(a); d=Vector((math.cos(a)+.55,math.sin(a)*.95,.42+.75*f)).normalized(); L=H*(.24+.34*down)*(1.12-.35*f)
        q,qr,_=branch(pts[k],d,L,rad[k]*.62,7,rnd,.15,-.015); wood.append((q,qr,7,1)); plates.append((q[-1],H*(.115+.05*rnd.random()))); plates.append((q[5]+Vector((rnd.gauss(0,.3),rnd.gauss(0,.3),.25)),H*(.09+.04*rnd.random())))
        for j in(3,4,5):
            b=a+rnd.choice((-1,1))*(.6+.5*rnd.random()); t,tr,_=branch(q[j],Vector((math.cos(b)+.4,math.sin(b),.35)).normalized(),H*(.11+.07*rnd.random()),qr[j]*.6+.012,4,rnd,.18,.03); wood.append((t,tr,4,2)); plates.append((t[-1],H*(.08+.045*rnd.random())))
    for z in(.04,.10,.16): plates.append((pts[-1]+Vector((rnd.gauss(.5,.6),rnd.gauss(0,.8),H*z)),H*.13))
    n=46
    for p,r in plates:
        for i in range(n):
            a=rnd.random()*math.tau; m=math.sqrt(rnd.random()); o=Vector((math.cos(a)*m*r*1.25+.12*r,math.sin(a)*m*r,(1-m*m)*r*.42*flat*rnd.random()+rnd.gauss(0,.04)*r)); u=Vector((o.x/r+.35,o.y/r,.42+.5*(1-m)+rnd.gauss(0,.18))).normalized(); side=u.cross(Vector((rnd.gauss(0,.45),rnd.gauss(0,.45),1))).normalized(); w=r*(.62+.3*rnd.random()); out.append((p+o-u*w*.4,u,side,w,w*.95,p-Vector((0,0,r*.55)),r*1.25))
    rnd.shuffle(out); c=sum((p for p,_ in plates),Vector())/len(plates); return wood,out,c,H*.5

def build(name,wood,cards,c,R,leafimg):
    if ONLY and name not in ONLY: return
    bark=material(name+'_bark','bark_albedo.png',False); lv=material(name+'_leaves',leafimg,True); objs=[]
    for lod,(frac,gain) in enumerate(((1,1),(.66,1.2),(.40,1.55))):
        g=Geo(); rnd=random.Random(7)
        for p,r,s,l in wood: g.flex.add(p,r)
        for p,r,s,l in wood:
            t=timber(p,r,s,l,lod)
            if t: g.tube(t[0],t[1],t[2],point=t[3])
        for p,u,s,w,h,*own in cards[:int(len(cards)*frac)]: g.card(p,u,s,w*gain,h*(gain if name!='conifer' else 1.15),*(own or (c,R)),bend=.24*rnd.choice((-1,1))*rnd.uniform(.5,1))
        objs.append(g.obj(f'{name}_LOD{lod}',[bark,lv]))
    o=objs[0]; zs=[v.co.z for v in o.data.vertices]; w=2*max(max(abs(v.co.x),abs(v.co.y)) for v in o.data.vertices); h=max(zs)
    # Billboard picture for far trees
    for q in objs[1:]: q.hide_render=True
    cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; S=max(w,h)*1.02; cam.ortho_scale=S; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); co.location=(0,-80,S/2); co.rotation_euler=(math.pi/2,0,0); sc.camera=co
    sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.transparent_max_bounces=64; sc.cycles.use_denoising=False; sc.render.film_transparent=True; sc.render.resolution_x=sc.render.resolution_y=1024
    sc.view_settings.view_transform='Standard'; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=os.path.join(T,name+'_billboard.png'); MODELS or bpy.ops.render.render(write_still=True)
    g=Geo()
    for a in(0,math.pi/2,): 
        side=Vector((math.cos(a),math.sin(a),0)); g.card(Vector((0,0,0)),Vector((0,0,1)),side,S,S,c,R)
    b=g.obj(name+'_LOD3',[material(name+'_far','bark_albedo.png',False)]); objs.append(b)
    for q in objs: q.hide_render=False
    bpy.ops.object.select_all(action='DESELECT')
    for q in objs: q.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(T,name+'.fbx'),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,colors_type='LINEAR',path_mode='STRIP',mesh_smooth_type='OFF')
    print('TREE',name,[len(q.data.polygons) for q in objs],'size',round(w,1),round(h,1))
    for q in objs+[co]: q.hide_render=True; bpy.data.objects.remove(q)

build('broadleaf_a',*broadleaf(3,15,.36,1500,.28),'leaves_a.png')
build('broadleaf_b',*broadleaf(8,12.5,.42,1300,.22),'leaves_b.png')
if not os.path.exists(os.path.join(T,'firbark_albedo.png')): build('conifer',*conifer(5,18),'needles.png')   # the scanned fir replaces this one
build('shrub',*broadleaf(12,4.2,.5,520,.05),'leaves_a.png')
build('cypress',*cypress(4,14),'cypress_leaves.png')
build('cypress_2',*cypress(9,13.2,.34,10),'cypress_leaves.png')          # more of them, so that neighbors differ
build('cypress_3',*cypress(15,14.6,.12,13,1.5),'cypress_leaves.png')
build('cypress_4',*cypress(22,11.8,.42,11),'cypress_leaves.png')
