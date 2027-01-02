"""How much each part of a tree gives in the wind, and lighter wood. Shared by make_trees.py, make_plants.py and make_cards.py.
Every vertex gets a second UV: x = 1 + how far it goes with the wind (0 at the foot of the trunk, 1 at the tips), y = how much it flutters on its own (only leaves:
0 where they are attached, 1 at their far edge). Shaders/Wind.hlsl moves wood and leaves by these numbers. A model without them sways by its height."""
import math
from mathutils import Vector
from mathutils.kdtree import KDTree
class Flex:
    """Trunk, limbs and twigs are added from the thickest to the thinnest; each starts with what the wood it grows from has there."""
    def __init__(s): s.p=[]; s.f=[]; s.tree=None
    def add(s,path,radii):
        r=max(radii[len(radii)//4],.004); ground=path[0].z<.15; f0=0. if ground else s._near(path[0]); L=0.; out=[]
        for i,p in enumerate(path):
            if i: L+=(p-path[i-1]).length
            q=6.7e-4*max(0,p.z)**2/r if ground else 2.7e-3*L*L/r; out.append(min(1.,f0+.5*math.tanh(q/.5)))
        s.p+=[p.copy() for p in path]; s.f+=out; s.tree=None; return out
    def _near(s,q): return s.f[min(range(len(s.p)),key=lambda i:(s.p[i]-q).length_squared)] if s.p else 0.
    def at(s,q):
        """What the nearest wood has: leaves go where their twig goes."""
        if not s.p: return 0.
        if s.tree is None:
            s.tree=KDTree(len(s.p)); [s.tree.insert(p,i) for i,p in enumerate(s.p)]; s.tree.balance()
        return s.f[s.tree.find(q)[1]]
def keep(path,tol):
    """The points a path needs to stay within tol of its shape."""
    def part(a,b):
        d=path[b]-path[a]; n=d.length; far,at=0.,0
        for i in range(a+1,b):
            e=path[i]-path[a]; o=(e-d*(e.dot(d)/(n*n))).length if n>1e-6 else e.length
            if o>far: far,at=o,i
        return part(a,at)+part(at,b)[1:] if far>tol else [a,b]
    return part(0,len(path)-1)
def timber(path,radii,sides,level,lod):
    """Which points, how many sides and whether it ends in a point, for one piece of wood. level 0 trunk, 1 limb, 2 twig. None = not drawn."""
    n=len(path); pick=lambda ix,s,pt: ([path[i] for i in ix],[radii[i] for i in ix],s,pt); half=list(range(0,n,2))+([n-1] if n%2==0 else [])
    if lod==0:
        if level==2: return pick(sorted({0,(n-1)//2,n-1}),3,True)          # twigs hide in the leaves
        r=max(radii); return pick(keep(path,max(.006,.07*r)),sides+2 if level==0 and r>.2 else sides,radii[-1]<.03)
    if lod==1:
        if level==2: return pick([0,n-1],3,True)
        return pick(half,max(4,sides-2),radii[-1]<.05)
    return pick(half,max(3,sides//2),False) if level<2 else None
