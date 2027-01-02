"""Picks the camera spots for comparing trees on a course. Usage: python tools/spots.py <course folder>"""
import json,sys,math
c=json.load(open(sys.argv[1]+'/course.json',encoding='utf-8')); T=c['trees']; H=c['holes']; o=[]
def add(n,x,z,back,turn,up,aim): o.append(f'{n},{x:.1f},{z:.1f},{back:.0f},{turn:.0f},{up:g},{aim:g}')
def clear(t,turn,d):      # nothing between the camera and the tree
    s,k=math.sin(math.radians(turn)),math.cos(math.radians(turn)); return sum(1 for q in T if q is not t and 0<(t[1]-q[1])*s+(t[2]-q[2])*k<d+3 and abs((t[1]-q[1])*k-(t[2]-q[2])*s)<5)
for kind,name in((0,'leafy'),(2,'needle'),(4,'cypress')):
    L=[t for t in T if t[0]==kind and t[3]>.8]
    if not L: continue
    n,turn,t=min(((clear(t,a,26),a,t) for t in L[::max(1,len(L)//150)] for a in range(0,360,30)),key=lambda q:q[0]); add(name+'_near',t[1],t[2],14,turn,1.7,5); add(name+'_close',t[1],t[2],6,turn,1.7,3)
    if kind==2: add('above',t[1],t[2],40,turn,55,0)
for i in(0,len(H)//2,len(H)-1):
    h=H[i]; t=next(iter(h['tees'].values())); to=(h.get('way') or [h['pin']])[0]; a=math.degrees(math.atan2(to[0]-t[0],to[1]-t[1])); add(f'tee{i+1}',t[0]+60*math.sin(math.radians(a)),t[1]+60*math.cos(math.radians(a)),65,a,2,2.5)
# middle and far: the most trees 120-220 m and 250-500 m ahead
def many(lo,hi):
    best=(0,)
    for h in H:
        for p in [next(iter(h['tees'].values())),h['pin']]:
            for a in range(0,360,20):
                s,k=math.sin(math.radians(a)),math.cos(math.radians(a)); n=m=0
                for t in T:
                    f=(t[1]-p[0])*s+(t[2]-p[1])*k; w=abs((t[1]-p[0])*k-(t[2]-p[1])*s)
                    if w<f*.5: n+=lo<f<hi; m+=0<f<lo*.6
                if n-6*m>best[0]: best=(n-6*m,p,a)
    return best
for n,lo,hi in(('middle',110,220),('far',250,520)): b=many(lo,hi); s=math.radians(b[2]); add(n,b[1][0]+100*math.sin(s),b[1][1]+100*math.cos(s),100,b[2],2,4)
print(';'.join(o))
