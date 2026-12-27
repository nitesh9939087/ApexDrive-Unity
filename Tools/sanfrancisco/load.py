import numpy as np, struct, re, os, glob
D='/tmp/sf/'; SF='/home/claude/lgsvl/sanfrancisco/'
M=[l.rstrip('\n').split('\t') for l in open(D+'meshes.tsv')]
buf=np.memmap(D+'meshes.bin',dtype=np.uint8,mode='r')
def mesh(i):
    at=int(M[i][1]); h=np.frombuffer(buf[at:at+20],np.int32); n,ns,hn,hu,hc=h; at+=20
    f=lambda c:(np.frombuffer(buf[at:at+n*c*4],np.float32).reshape(n,c))
    P=f(3); at+=n*12; N=U=C=None
    if hn: N=f(3); at+=n*12
    if hu: U=f(2); at+=n*8
    if hc: C=np.frombuffer(buf[at:at+n*4],np.uint8).reshape(n,4); at+=n*4
    T=[]
    for s in range(ns):
        k=int(np.frombuffer(buf[at:at+4],np.int32)[0]); at+=4; T.append(np.frombuffer(buf[at:at+k*4],np.int32).reshape(-1,3)); at+=k*4
    return P,N,U,C,T
class Thing: pass
things=[]; cols=[]
for l in open(D+'things.tsv'):
    w=l.rstrip('\n').split('\t'); t=Thing(); t.on=w[1]=='1'; t.m=np.array([float(v) for v in w[6].split()]).reshape(3,4) if w[0]=='R' else np.array([float(v) for v in w[6].split()]).reshape(3,4); t.way=w[7]
    if w[0]=='R': t.mesh=int(w[2]); t.group=int(w[3]); t.lod=int(w[4]); t.mats=[int(v) for v in w[5].split(',')] if w[5] else []; things.append(t)
    else: t.what=w[2]; t.trigger=w[3]=='1'; cols.append(t)
mats=[l.rstrip('\n').split('\t') for l in open(D+'materials.tsv')]
guid={}
for p in glob.glob(SF+'**/*.meta',recursive=True):
    m=re.search(r'guid: (\w+)',open(p,encoding='utf8',errors='ignore').read(400)); 
    if m: guid[m.group(1)]=p[:-5]
def texname(p): return os.path.relpath(p,SF).replace('/','__')
def matinfo(i):
    k,g,_,name,path=mats[i]; p=guid.get(g); o=dict(name=name,path=path,tex={},scale={},col={},flt={},key=[])
    if not p or not p.endswith('.mat'): return o
    t=open(p,encoding='utf8',errors='ignore').read()
    for m in re.finditer(r'- (_\w+):\n\s+m_Texture: \{fileID: (\d+)(?:, guid: (\w+))?.*?\}\n\s+m_Scale: \{x: (\S+), y: (\S+)\}\n\s+m_Offset: \{x: (\S+), y: (\S+)\}',t):
        if m.group(3) in guid: o['tex'][m.group(1)]=texname(guid[m.group(3)])
        elif m.group(3): o['tex'][m.group(1)]='?'+m.group(3)
        o['scale'][m.group(1)]=tuple(float(v) for v in m.groups()[3:7])
    for m in re.finditer(r'- (_\w+): \{r: (\S+), g: (\S+), b: (\S+), a: (\S+)\}',t): o['col'][m.group(1)]=tuple(float(v) for v in m.groups()[1:])
    for m in re.finditer(r'- (_\w+): (-?[\d.e+-]+)\n',t): o['flt'][m.group(1)]=float(m.group(2))
    k=re.search(r'm_ShaderKeywords: (.*)',t); o['key']=k.group(1).split() if k else []
    return o
