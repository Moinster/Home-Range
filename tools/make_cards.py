"""Pictures of real scanned foliage for the tree and grass cards, plus the fir model. Needs tools/get_polyhaven.py first.
blender --background --factory-startup --python tools/make_cards.py      (-- firs: only the second and third fir; -- models: only the models of all three, every picture stays)"""
import bpy, os, math, sys
MODELS='models' in sys.argv; ONLY='firs' in sys.argv or MODELS          # -- firs makes only the two other firs
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); P=os.path.join(os.path.dirname(ROOT),'Poly Haven'); T=os.path.join(ROOT,'Assets','Art','Trees'); W=os.path.join(ROOT,'tools','out')
def flat(m):
    """Show plain colour with cutout, no lighting."""
    nt=m.node_tree; im=[n for n in nt.nodes if n.type=='TEX_IMAGE' and n.image]
    d=next(n for n in im if 'dry' not in n.image.name and '_diff' in n.image.name); a=next((n for n in im if '_alpha' in n.image.name),None)
    out=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL' and n.is_active_output); em=nt.nodes.new('ShaderNodeEmission'); ao=nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.35; ao.samples=8
    mx=nt.nodes.new('ShaderNodeMapRange'); mx.inputs['To Min'].default_value=.45; mul=nt.nodes.new('ShaderNodeVectorMath'); mul.operation='SCALE'
    nt.links.new(ao.outputs['AO'],mx.inputs['Value']); nt.links.new(d.outputs[0],mul.inputs[0]); nt.links.new(mx.outputs[0],mul.inputs['Scale']); nt.links.new(mul.outputs[0],em.inputs[0])
    if a:
        tr=nt.nodes.new('ShaderNodeBsdfTransparent'); s=nt.nodes.new('ShaderNodeMixShader'); nt.links.new(a.outputs[0],s.inputs[0]); nt.links.new(tr.outputs[0],s.inputs[1]); nt.links.new(em.outputs[0],s.inputs[2]); nt.links.new(s.outputs[0],out.inputs['Surface'])
    else: nt.links.new(em.outputs[0],out.inputs['Surface'])
    return d.image,a.image if a else None
def shoot(objs,path,size,x0,x1,z0,z1):
    sc=bpy.context.scene
    for o in bpy.data.objects: o.hide_render=o not in objs
    cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; S=max(x1-x0,z1-z0); cam.ortho_scale=S; cam.clip_end=200; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); co.location=((x0+x1)/2,-60,z0+S/2); co.rotation_euler=(math.pi/2,0,0); sc.camera=co
    sc.render.engine='CYCLES'; sc.cycles.samples=32; sc.cycles.use_denoising=False; sc.cycles.transparent_max_bounces=48; sc.render.film_transparent=True; sc.render.resolution_x=sc.render.resolution_y=size; sc.render.resolution_percentage=100; sc.view_settings.view_transform='Standard'; sc.view_settings.look='None'; sc.view_settings.exposure=0; sc.view_settings.gamma=1
    sc.render.use_compositing=False; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=path; bpy.ops.render.render(write_still=True); print('SHOT',path,round(S,2)); return S
def show(o):
    if o.name not in bpy.context.scene.objects: bpy.context.scene.collection.objects.link(o)
    o.hide_viewport=False; o.hide_render=False
def ext(o): b=[o.matrix_world@v.co for v in o.data.vertices]; return min(p.x for p in b),max(p.x for p in b),min(p.z for p in b),max(p.z for p in b)
os.makedirs(W,exist_ok=True)
# A leafy spray per tree kind: the scan's own twigs set along a fan of thin stems, with gaps, so crowns look airy
import random
from mathutils import Vector, Matrix
def leaves():
    for a,n,pre,ks,seed in(('tree_small_02','leaves_a','tree_small_02_leaves_%s_LOD0','abcd',3),('island_tree_02','leaves_b','island_tree_leaves_%s_LOD0','abc',7)):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(P,a,a+'.blend'),use_scripts=False); rnd=random.Random(seed); src=[bpy.data.objects[pre%k] for k in ks]; done=set(); objs=[]
        for o in src:
            for m in o.data.materials:
                if m.name not in done: flat(m); done.add(m.name)
        stem=bpy.data.materials.new('stem'); stem.use_nodes=True; nt=stem.node_tree; em=nt.nodes.new('ShaderNodeEmission'); em.inputs[0].default_value=(.10,.075,.05,1); nt.links.new(em.outputs[0],next(q for q in nt.nodes if q.type=='OUTPUT_MATERIAL').inputs['Surface'])
        def twig(p,d,k):
            o=src[rnd.randrange(len(src))].copy(); vs=[v.co for v in o.data.vertices]; far=max(vs,key=lambda q:q.length); q=far.normalized().rotation_difference(d); sc_=k/far.length
            o.matrix_world=Matrix.Translation(p)@Matrix.Rotation(rnd.random()*6.28,4,d)@q.to_matrix().to_4x4()@Matrix.Scale(sc_,4); bpy.context.scene.collection.objects.link(o); o.hide_viewport=False; objs.append(o)
        def rod(p,q,r):
            cu=bpy.data.curves.new('rod','CURVE'); cu.dimensions='3D'; cu.bevel_depth=r; sp=cu.splines.new('POLY'); sp.points.add(1); sp.points[0].co=(*p,1); sp.points[1].co=(*q,1); cu.materials.append(stem); o=bpy.data.objects.new('rod',cu); bpy.context.scene.collection.objects.link(o); objs.append(o)
        for b in range(7):
            t=-1.05+b*.35+rnd.gauss(0,.05); L=(.92-.22*abs(t))*(.88+.2*rnd.random()); base=Vector((0,0,.02+.12*(1-abs(t)))); d=Vector((math.sin(t),rnd.gauss(0,.12),math.cos(t)*.95+.05)).normalized(); rod(base,base+d*L*.85,.0035)
            for i in range(9):
                f=.22+.78*i/8; sd=1 if i%2 else -1; w=(d+Vector((math.cos(t)*sd*.75,rnd.gauss(0,.45),-math.sin(t)*sd*.75))*(1.15-f*.8)).normalized(); twig(base+d*L*f*.85,w,.15+.07*rnd.random())
        bpy.context.view_layer.update(); shoot(objs,os.path.join(W,n+'_raw.png'),1024,-.75,.75,0,1.1)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(P,'grass_medium_01','grass_medium_01.blend'),use_scripts=False)
    gs=[bpy.data.objects['grass_medium_01_geonodes_large_%s_LOD0'%k] for k in'abc']; done=set()
    for i,o in enumerate(gs):
        show(o); o.location=((i-1)*.055,i*.05,0); o.rotation_euler=(0,0,i*2)
        for m in o.data.materials:
            if m.name not in done: flat(m); done.add(m.name)
    bpy.context.view_layer.update(); e=[ext(o) for o in gs]; shoot(gs,os.path.join(W,'tuft_raw.png'),1024,min(q[0] for q in e),max(q[1] for q in e),0,max(q[3] for q in e))
if not ONLY: leaves()
def less(o,wood,part,gain,thick):
    """Takes a scanned fir down: wood = share of the bark's triangles to keep, part = share of the twigs, which then grow by gain. thick: branches thinner than this go."""
    import bmesh, random
    me=o.data; rnd=random.Random(3); bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); seen=set(); gone=[]; H=max(v.co.z for v in bm.verts)
    for v0 in bm.verts:
        if v0.index in seen: continue
        st=[v0]; seen.add(v0.index); isl=[]
        while st:
            a=st.pop(); isl.append(a)
            for e in a.link_edges:
                q=e.other_vert(a)
                if q.index not in seen: seen.add(q.index); st.append(q)
        f=isl[0].link_faces; root=min(isl,key=lambda q:q.co.x**2+q.co.y**2+.05*q.co.z**2).co.copy()
        if len(f) and f[0].material_index==1:
            if rnd.random()>part: gone+=isl; continue
            far=max(max((q.co-root).length for q in isl),1e-4); mid=sum((q.co for q in isl),Vector())/len(isl)
            for q in isl: t=(q.co-root).length/far; q.co=mid+(q.co-mid)*gain; q.co.z-=.10*far*(t*t-.33)          # twigs hang over a little
        elif thick and max(q.co.z for q in isl)-min(q.co.z for q in isl)<H*.5 and max((q.co-root).length for q in isl)<thick: gone+=isl
    bmesh.ops.delete(bm,geom=gone,context='VERTS'); bm.to_mesh(me); bm.free()
    if wood<1:          # only the bark is simplified; its seam stays shut
        g=o.vertex_groups.new(name='bark'); g.add(list({i for p in me.polygons if p.material_index==0 for i in p.vertices}),1,'REPLACE'); n=sum(len(p.vertices)-2 for p in me.polygons); w=sum(len(p.vertices)-2 for p in me.polygons if p.material_index==0)
        m=o.modifiers.new('less','DECIMATE'); m.ratio=max(.01,(n-w*(1-wood))/n); m.vertex_group='bark'; m.vertex_group_factor=1; m.use_collapse_triangulate=True
        bpy.context.view_layer.update(); new=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.vertex_groups.clear(); o.data=new; new.name=o.name
def fir(name,which,K):
    A='fir_sapling_medium'; bpy.ops.wm.open_mainfile(filepath=os.path.join(P,A,A+'.blend'),use_scripts=False); objs=[]
    for i,(l,wood,part,gain,thick) in enumerate((('LOD1',.42 if which=='a' else .5,1,1,0),('LOD2',.20,1,1,0),('LOD2',.11,.55,1.30,1.1))):
        o=bpy.data.objects[f'{A}_{which}_{l}'].copy(); bpy.context.scene.collection.objects.link(o); show(o); o.parent=None; me=o.data.copy(); o.data=me; o.location=(0,0,0); o.name=f'{name}_LOD{i}'; me.name=o.name; objs.append(o)
        idx=[1 if 'twigs' in m.name else 0 for m in me.materials]; bark=next(m for m in me.materials if m.name==A+'_branches'); tw=next(m for m in me.materials if 'twigs' in m.name); pi=[idx[p.material_index] for p in me.polygons]
        me.materials.clear(); me.materials.append(bark); me.materials.append(tw)
        for p,q in zip(me.polygons,pi): p.material_index=q
        for v in me.vertices: v.co*=K
        # the scan keeps its UVs as a plain attribute, which FBX export drops, so turn it into a real UV map of the same name
        at=me.attributes['UVMap']; co=[tuple(d.vector)[:2] for d in at.data]; me.attributes.remove(at); u=me.uv_layers.new(name='UVMap'); assert u.name=='UVMap'
        for d,c in zip(u.data,co): d.uv=c
        less(o,wood,part,gain,thick); me=o.data
        # bark faces first, so Unity's first material is always the bark; darker needles near the trunk; and how much each place gives in the wind, by height and reach, so twigs stay on their branches
        ca=me.color_attributes.new('Shade','BYTE_COLOR','CORNER'); be=me.uv_layers.new(name='Bend'); me.uv_layers.active_index=0; H=max(v.co.z for v in me.vertices); R=max(math.hypot(v.co.x,v.co.y) for v in me.vertices)
        for p in me.polygons:
            for j in p.loop_indices:
                q=me.vertices[me.loops[j].vertex_index].co; r=math.hypot(q.x,q.y); c=max(.4,min(1,.45+.6*r/(.24*H*max(.08,1-q.z/H)))); ca.data[j].color=(c,c,c,1); be.data[j].uv=(1+min(1,.5*(max(0,q.z)/H)**1.8+.5*(r/R)**1.5),.5*r/R if p.material_index else 0)
        import bmesh; bm=bmesh.new(); bm.from_mesh(me); bm.faces.sort(key=lambda f:f.material_index); bm.to_mesh(me); bm.free()
    flat(bark); flat(tw); bpy.context.view_layer.update(); x0,x1,z0,z1=ext(objs[0]); r=max(-x0,x1); S=max(2*r,z1); MODELS or shoot([objs[0]],os.path.join(T,name+'_billboard.png'),1024,-max(r,z1/2),max(r,z1/2),0,z1)
    v=[];f=[];uv=[]
    for a in(0,math.pi/2):
        b=len(v); c,s=math.cos(a)*S/2,math.sin(a)*S/2; v+=[(-c,-s,0),(c,s,0),(c,s,S),(-c,-s,S)]; f.append((b,b+1,b+2,b+3)); uv+=[(0,0),(1,0),(1,1),(0,1)]
    me=bpy.data.meshes.new(name+'_LOD3'); me.from_pydata(v,[],f); u=me.uv_layers.new(name='UV')
    for l in me.loops: u.data[l.index].uv=uv[l.vertex_index]
    me.materials.append(bark); me.normals_split_custom_set_from_vertices([(q[0]/S,q[1]/S,.6) for q in v]); o=bpy.data.objects.new(name+'_LOD3',me); bpy.context.scene.collection.objects.link(o); objs.append(o)
    for q in bpy.data.objects: q.select_set(False) if q.name in bpy.context.view_layer.objects else None
    for q in objs: q.hide_set(False); q.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(T,name+'.fbx'),use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,colors_type='LINEAR',path_mode='STRIP',mesh_smooth_type='OFF')
    print('FIR',name,round(S,1),[len(q.data.polygons) for q in objs])
if not ONLY or MODELS: fir('conifer','a',1.9)
fir('conifer_2','b',2.1); fir('conifer_3','c',2.2)
