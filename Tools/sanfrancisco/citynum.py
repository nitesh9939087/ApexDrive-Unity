"""Lanes, signals, parked cars, lamps, the light on the ground and the map: city.bytes, sf_light.png, city_map.png."""
import sys; sys.argv=[sys.argv[0],'none']
exec(open('things.py').read().split('# --- Street furniture')[0])
import struct
T=dict(pickle.load(open('things.pkl','rb'))['T']); mp=pickle.load(open('map.pkl','rb'))
# --- Lanes ----------------------------------------------------------------------------------------------------------------------
L=[o['pts'][:,[0,2]] for o in mp if o['kind']=='lane']; F_=[o['f'] for o in mp if o['kind']=='lane']; A=np.array([p[0] for p in L]); B=np.array([p[-1] for p in L]); Dm=np.linalg.norm(B[:,None]-A[None],axis=2); np.fill_diagonal(Dm,1e9); NXT=[np.flatnonzero(Dm[k]<.8) for k in range(len(L))]
# A junction is where lanes cross: its middle from the map, its lanes those that lie between a stop line and the next road.
J=np.array([o['pts'].mean(0)[[0,2]] for o in mp if o['kind']=='junction']); JP=[o['pts'][:,[0,2]] for o in mp if o['kind']=='junction']; JR=np.array([np.linalg.norm(p-p.mean(0),axis=1).max() for p in JP])
lens=np.array([np.linalg.norm(np.diff(p,axis=0),axis=1).sum() for p in L]); mid=np.array([p[len(p)//2] for p in L]); turn=np.array([int(f['laneTurnType']) for f in F_]); IN=np.full(len(L),-1)
has=np.array([f.get('stopLine','{fileID: 0}')!='{fileID: 0}' for f in F_]); print('with a stop line',has.sum())
inside=np.zeros(len(L),bool)
for k in np.flatnonzero(has): inside[NXT[k]]=True
inside|=turn>1; inside&=~has&(lens<80)
for k in np.flatnonzero(inside): IN[k]=int(np.argmin(np.linalg.norm(J-(A[k]+B[k])/2,axis=1)))
print('farthest from its junction',max(np.linalg.norm(J[IN[k]]-(A[k]+B[k])/2) for k in np.flatnonzero(inside)))
print('lanes',len(L),'in junctions',(IN>=0).sum(),'turns outside',((turn>1)&(IN<0)).sum(),'straight inside',((turn==1)&(IN>=0)).sum())
head=lambda p: np.arctan2(*(p[min(1,len(p)-1)]-p[0])); tail=lambda p: np.arctan2(*(p[-1]-p[-2]))
# Lanes that end at a junction: who drives together has green together.
PH=np.zeros(len(L),int); STOP=np.full(len(L),-1); arms=defaultdict(list)
for k in range(len(L)):
    if IN[k]>=0: continue
    n=[q for q in NXT[k] if IN[q]>=0]
    if n: STOP[k]=Counter(IN[q] for q in n).most_common(1)[0][0]; arms[STOP[k]].append(k)
SIG=np.zeros(len(J),int)
for j,l in arms.items():
    h=np.array([tail(L[k]) for k in l]); z=h[0]
    ph=[int(abs(math.sin(a-z))>.707) for a in h]
    for k,p in zip(l,ph): PH[k]=p
    SIG[j]=1 if len(set(ph))==2 else 0
print('junctions with lights',SIG.sum(),'of',len(J),'arms',len(arms))
def straight(p,off=2.2):    # the point where the lane runs is kept, evenly spread
    d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; n=max(2,int(math.ceil(d[-1]/off))+1); s=np.linspace(0,d[-1],n); q=np.stack([np.interp(s,d,p[:,0]),np.interp(s,d,p[:,1])],1); return q
def light(p):  # few points where it is straight
    q=[p[0]]; 
    for i in range(1,len(p)-1):
        a,b=p[i]-q[-1],p[i+1]-p[i]
        if abs(a[0]*b[1]-a[1]*b[0])>.004*np.linalg.norm(a)*np.linalg.norm(b) : q.append(p[i])
    return np.array(q+[p[-1]])
LP=[light(p) for p in L]; print('points',sum(map(len,LP)))
# --- Signals: over the far right corner, seen by who drives up --------------------------------------------------------------------
S=[]
for j,l in arms.items():
    if not SIG[j]: continue
    by=defaultdict(list); [by[int(round(math.degrees(tail(L[k]))/30))%12].append(k) for k in l]
    for g in by.values():
        h=tail(L[g[0]]); f_=np.array([math.sin(h),math.cos(h)]); r=np.array([f_[1],-f_[0]]); k=max(g,key=lambda k:B[k]@r); p=B[k]; ok=gap=False
        for s in np.arange(3,46,.4):
            o=next((o for o in np.arange(1.2,8.4,.4) if at(kerb,*(p+f_*s+r*o))>.45),None)
            if o is None: gap=True
            elif gap: q=p+f_*s+r*o; ok=True; break
        if ok and at(wall,*q)<-.4: S.append([q[0],0,q[1],h,1+PH[k],j])
T['light']=S; print('signals',len(S))
# --- Lamps ------------------------------------------------------------------------------------------------------------------------
T['lamp'],T['lamp2']=[],[]
for t in things:
    if not t.on or t.lod: continue
    b=os.path.basename(M[t.mesh][6]); x,z=t.m[0,3],t.m[2,3]
    if b in('streetlight.fbx','lamppost.fbx') and len(t.mats)>=1:
        g=grad(kerb,x,z); n='lamp2' if b[0]=='s' else 'lamp'
        if any((x-o[0])**2+(z-o[2])**2<1 for o in T[n]): continue
        T[n].append([x,0,z,math.atan2(-g[0],-g[1]) if g.any() else 0,1,rng.random()])
# --- Cars at the kerb, beside the parking meters ----------------------------------------------------------------------------------
P0=np.concatenate([straight(p) for k,p in enumerate(L)]); D0=np.concatenate([np.full(len(straight(p)),k) for k,p in enumerate(L)]); from scipy.spatial import cKDTree; tree=cKDTree(P0); PK=[]
for x,_,z,*_ in T['meter']:
    if rng.random()>.62: continue
    g=grad(kerb,x,z)
    if not g.any(): continue
    e=at(kerb,x,z); c=np.array([x,z])-g*(e+1.12)
    if abs(at(kerb,*c)+1.12)>.25: continue
    d,i=tree.query(c); 
    if d<2.35 or d>9: continue
    p=L[D0[i]]; h=math.atan2(*(P0[min(i+1,len(P0)-1)]-P0[i])) if D0[min(i+1,len(P0)-1)]==D0[i] else tail(p); w=math.atan2(-g[1],g[0]); w=w if math.cos(w-h)>0 else w+math.pi; f_=np.array([math.sin(w),math.cos(w)])
    if any(at(kerb,*(c+f_*s))>-.55 for s in(-2.4,2.4)) or any((c[0]-o[0])**2+(c[1]-o[2])**2<5.7**2 for o in PK): continue
    if IN[D0[i]]>=0: continue
    PK.append([c[0],0,c[1],w,1,rng.random()])
T['parked']=PK; print('parked',len(PK),'lamps',len(T['lamp']),len(T['lamp2']))
for n,l in T.items():
    for o in l:
        o[1]=KERB if at(kerb,o[0],o[2])>.17 else 0.
# Nothing in a wall or in the way of a lane.
for n in ('meter','mailbox','news','bin','hydrant','cone','fence','barrier','chair','table','table2','john','tree','lamp','lamp2'):
    l=T[n]; k=[o for o in l if at(wall,o[0],o[2])<.2 and at(landf,o[0],o[2])>.3 and (n in('cone','barrier','fence') or tree.query([o[0],o[2]])[0]>1.7)]; 
    if len(k)<len(l): print(n,len(l),'->',len(k)); 
    T[n]=k
# --- Ramps: where there is a long way to drive up and to land ----------------------------------------------------------------------
R_=[]; trees_=cKDTree([[o[0],o[2]] for o in T['tree']+T['pillar']]); best=[]
for _ in range(60000):
    x,z,h=rng.uniform(-1000,1050),rng.uniform(-700,1000),rng.uniform(0,2*math.pi)
    if at(wall,x,z)>-5 or tree.query([x,z])[0]<7: continue
    f_=np.array([math.sin(h),math.cos(h)]); r=np.array([f_[1],-f_[0]]); c=np.array([x,z]); fp=np.array([c+f_*a+r*b for a in(-5,-2,2,5) for b in(-3.2,0,3.2)]); k=at(kerb,fp[:,0],fp[:,1])
    if not ((k>.6).all() or (k<-.8).all()): continue
    s_=np.arange(-42,78,2.5); l=np.concatenate([c+np.outer(s_,f_)+r*b for b in(-2.2,2.2)]); w=at(wall,l[:,0],l[:,1])
    if (w>-1.4).any(): continue
    if trees_.query(l)[0].min()<2.3: continue
    best.append((tree.query([x,z])[0],x,z,h))
best.sort(key=lambda b:b[0])     # near the streets first, where one passes
for d,x,z,h in best:
    if all((x-o[0])**2+(z-o[2])**2>150**2 for o in R_): R_.append([x,0,z,h,1,rng.random()])
    if len(R_)>=26: break
for o in R_: o[1]=KERB if at(kerb,o[0],o[2])>.17 else 0.
T['ramp']=R_; print('ramps',len(R_),'of',len(best))
for n in list(T):      # nothing stands on a ramp
    if n not in('ramp','light'): T[n]=[o for o in T[n] if all((o[0]-q[0])**2+(o[2]-q[2])**2>6.5**2 for q in R_)]
POSTS=[[o[0],o[2],.45] for o in T['tree']]+[[o[0],o[2],.8] for o in T['pillar']]
# --- Light on the ground at night and how much sky a place sees ----------------------------------------------------------------------
W,D=1024,860; sx,sz=(X1-X0)/W,(Z1-Z0)/D; gx=X0+(np.arange(W)+.5)*sx; gz=Z0+(np.arange(D)+.5)*sz; GX,GZ=np.meshgrid(gx,gz)
lt=np.zeros((D,W)); lamps=[(o[0]+math.sin(o[3])*1.9,o[2]+math.cos(o[3])*1.9,1.) for o in T['lamp2']]+[(o[0]+math.sin(o[3]),o[2]+math.cos(o[3]),.62) for o in T['lamp']]
for x,z,p in lamps:
    i,j=int((x-X0)/sx),int((z-Z0)/sz); s=(slice(max(0,j-18),j+19),slice(max(0,i-18),i+19)); d2=(GX[s]-x)**2+(GZ[s]-z)**2; lt[s]+=p/(1+d2/62)**1.7
@numba.njit(parallel=True,cache=True)
def sky(tops,W,D,sx,sz):
    o=np.zeros((D,W))
    for j in numba.prange(D):
        for i in range(W):
            x,z=(i+.5)*sx*.5,(j+.5)*sz*.5; s=0.
            for a in range(20):
                dx,dz=np.cos(a*np.pi/10+.1),np.sin(a*np.pi/10+.1); t=0.; r=1.5
                while r<75:
                    u,v=int(x+dx*r),int(z+dz*r)
                    if 0<=u<tops.shape[1] and 0<=v<tops.shape[0] and tops[v,u]>1: q=(tops[v,u]-1.)/(r*2); t=max(t,q)
                    r+=1.+r*.06
                s+=1/(1+t*t)
            o[j,i]=s/20
    return o
np.save('tops.npy',tops.astype(np.float32)); np.save('wall.npy',wall.astype(np.float32)); op=sky(tops,W,D,sx,sz); inside=at(wall,GX,GZ)>0
# Under a house the values of the street beside it count, so walls are lit up to their foot.
for f_ in (lt,op):
    m=(~inside).astype(np.float32); a=cv2.GaussianBlur((f_*m).astype(np.float32),(0,0),2.2); b=cv2.GaussianBlur(m,(0,0),2.2); f_[inside]=np.where(b>.02,a/np.maximum(b,.02),.5)[inside]
im=np.stack([np.clip(lt/1.6,0,1),np.clip(cv2.GaussianBlur(op.astype(np.float32),(0,0),1.),0,1),0*op],-1); Image.fromarray((im[::-1]*255).astype(np.uint8)).save(TEX+'sf_light.png'); print('light',lt.max(),np.quantile(op[~inside],[.05,.5,.95]))
# --- The map in the corner of the picture ----------------------------------------------------------------------------------------------
span=2300.; cx,cz=22.,140.; S_=1536; gx=cx+(np.arange(S_)+.5-S_/2)*span/S_; gz=cz+(np.arange(S_)+.5-S_/2)*span/S_; GX,GZ=np.meshgrid(gx,gz); k=at(kerb,GX,GZ); w=at(wall,GX,GZ); l=at(landf,GX,GZ); px=span/S_
st=lambda f_: np.clip(f_/px+.5,0,1)[...,None]; c=np.zeros((S_,S_,4)); c[:]=[22,42,60,150]; g=np.array([44,48,54,235.]); r=np.array([196,202,208,255.]); hh=np.array([78,84,92,245.]); c=c+(g-c)*st(l); road=st(-k)*st(l); c=c+(r-c)*road; c=c+(hh-c)*st(w)*st(l-1.2); Image.fromarray(c[::-1].astype(np.uint8)).save(TEX+'city_map.png',optimize=True); print('map',os.path.getsize(TEX+'city_map.png')//1000)
# --- File ---------------------------------------------------------------------------------------------------------------------------------
out=bytearray(b'CTY2')
def floats(a): a=np.asarray(a,np.float32).ravel(); out.extend(struct.pack('<i',len(a))+a.tobytes())
floats([X0,Z0,kerb.shape[1],kerb.shape[0],KERB,cx,cz,span,-1.6]); kk=np.clip(np.round(kerb*40),-127,127).astype(np.int8); ww=np.clip(np.round(wall*1000),-8000,8000).astype(np.int16); ld=np.clip(np.round(landf*15),-127,127).astype(np.int8); out.extend(kk.tobytes()+ww.tobytes()+ld.tobytes())
first=np.r_[0,np.cumsum([len(p) for p in LP])]; floats(first); floats(np.concatenate(LP)); floats(np.stack([IN,STOP,PH,turn],1)); nf=np.r_[0,np.cumsum([len(n) for n in NXT])]; floats(nf); floats(np.concatenate(NXT)); floats(np.c_[J,SIG]); floats(POSTS)
names=sorted(T); out.extend(struct.pack('<i',len(names)))
for n in names: b=n.encode(); out.extend(struct.pack('<i',len(b))+b); floats(T[n])
hb=bytearray(struct.pack('<i',len(H['place'])))
for k,m,lo,size,name in H['place']: A3=m[:,:3]*size; t_=m[:,:3]@lo+m[:,3]-[0,Y0,0]; hb.extend(struct.pack('<i12f',k,*A3.ravel(),*t_))
open(WORLD+'houses.bytes','wb').write(hb); __import__('shutil').copy('out/Houses.apx',WORLD+'Houses.apx')
open(WORLD+'city.bytes','wb').write(out); print('bytes',len(out)/1e6); pickle.dump(dict(T=T,L=LP,IN=IN,STOP=STOP,PH=PH,NXT=NXT,SIG=SIG),open('city.pkl','wb'))
