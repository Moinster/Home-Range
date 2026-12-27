"""Downloads the CC0 Poly Haven files the range uses into ../Poly Haven (outside Assets). Skips files already there."""
import json,os,hashlib,urllib.request
from concurrent.futures import ThreadPoolExecutor
OUT=os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),'Poly Haven'); H={'User-Agent':'home-range-asset-script'}
get=lambda u:urllib.request.urlopen(urllib.request.Request(u,headers=H),timeout=60).read()
info=lambda a:json.loads(get('https://api.polyhaven.com/files/'+a)); jobs=[]
def add(asset,rel,f):
    p=os.path.normpath(os.path.join(OUT,asset,rel)); assert p.startswith(os.path.join(OUT,asset)+os.sep),p; assert f['url'].startswith('https://dl.polyhaven.org/'),f['url']; jobs.append((p,f))
f=info('farm_field_puresky')['hdri']['4k']['hdr']; add('farm_field_puresky','farm_field_puresky_4k.hdr',f)
for a in('leafy_grass','sparse_grass','coast_sand_01','forest_leaves_02'):
    i=info(a)
    for k in('Diffuse','nor_gl','arm'): add(a,f'{a}_{k}.jpg',i[k]['2k']['jpg'])
for a in('island_tree_02','tree_small_02','fir_sapling_medium','grass_medium_01','grass_bermuda_01'):
    b=info(a)['blend']['1k']['blend']; add(a,a+'.blend',b)
    for rel,x in b.get('include',{}).items(): add(a,rel,x)
print(len(jobs),'files',round(sum(f['size'] for _,f in jobs)/1e6),'MB')
def run(j):
    p,f=j
    if os.path.exists(p) and os.path.getsize(p)==f['size']: return
    d=get(f['url']); assert hashlib.md5(d).hexdigest()==f['md5'],p; os.makedirs(os.path.dirname(p),exist_ok=True); open(p,'wb').write(d)
with ThreadPoolExecutor(6) as e: list(e.map(run,jobs))
print('ok')
