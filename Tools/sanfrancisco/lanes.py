from load import *
import pickle
from collections import Counter
m=open(SF+'Prefabs/MapSanFrancisco.prefab',encoding='utf8',errors='ignore').read()
docs=re.split(r'(?=^--- !u!)',m,flags=re.M); tr={}; go2tr={}; names={}
num=r'(-?[\d.eE+-]+)'
def vec(k,d,n):
    s=re.search(k+r': \{([^}]*)\}',re.sub(r'\n\s+',' ',d)); return [float(v) for v in re.findall(r'[xyzw]: ?'+num,s.group(1))][:n]
for d in docs:
    h=re.match(r'--- !u!(\d+) &(-?\d+)( stripped)?',d)
    if not h: continue
    c,i,st=h.group(1),h.group(2),h.group(3)
    if c=='4' and not st:
        g=re.search(r'm_GameObject: \{fileID: (-?\d+)',d).group(1); f=re.search(r'm_Father: \{fileID: (-?\d+)',d).group(1); tr[i]=(vec('m_LocalRotation',d,4),vec('m_LocalPosition',d,3),vec('m_LocalScale',d,3),f); go2tr[g]=i
    if c=='1' and not st: names[i]=re.search(r'm_Name: (.*)',d).group(1)
for i,v in list(tr.items()):
    if v[3]=='0': tr[i]=([0,-0.7132504,0,0.7009094],[0,10.14,0],v[2],v[3])
def R(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def world(i,p):
    p=np.asarray(p,float)
    while i in tr: q,t,s,f=tr[i]; p=(p*s)@R(q).T+t; i=f
    return p
KIND={'9831043d1d406904f94c37f46236d5e5':'lane','613f24b8a758814488caacc1ee3aabf8':'line','2a4048a99ebfed540967d9820db2c826':'ped','474b5c4c553545430becf8426ac45366':'cross','01d328b91ed6cd544810cb127b479f83':'junction','5b2335a3c04c90d448cca31ec53b67f3':'inter'}
out=[]
for d in docs:
    if not d.startswith('--- !u!114 '): continue
    s=re.search(r'm_Script: \{fileID: \d+, guid: (\w+)',d)
    if not s or s.group(1) not in KIND: continue
    g=re.search(r'm_GameObject: \{fileID: (-?\d+)',d).group(1); i=go2tr.get(g)
    if not i: continue
    P=np.array([[float(v) for v in q] for q in re.findall(r'- \{x: '+num+', y: '+num+', z: '+num+r'\}',d)]); W=world(i,P) if len(P) else world(i,[[0,0,0]])
    f=dict(re.findall(r'^  (\w+): (.+)$',d,re.M)); fid=re.match(r'--- !u!\d+ &(-?\d+)',d).group(1)
    out.append(dict(kind=KIND[s.group(1)],id=fid,name=names.get(g),pts=W,f=f,parent=tr[i][3]))
pickle.dump(out,open('/tmp/sfw/map.pkl','wb'))
print([v for v in tr.values() if v[3]=='0'][:3]); print(Counter(o['kind'] for o in out)); L=[o for o in out if o['kind']=='lane']; A=np.concatenate([o['pts'] for o in L]); print(A.min(0),A.max(0)); ln=[np.linalg.norm(np.diff(o['pts'],axis=0),axis=1).sum() for o in L]; print('km',sum(ln)/1000,Counter(o['f'].get('laneTurnType') for o in L),Counter(o['f'].get('speedLimit') for o in L)); o=max(L,key=lambda o:len(o['pts'])); print(o['name'],len(o['pts']),o['pts'][:2])
