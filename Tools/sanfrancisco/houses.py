"""Houses of San Francisco (LGSVL's repo SanFrancisco, MPL 2.0) for the phone: each kind once, fine and flat; where they stand."""
from load import *
import sys, pickle
from collections import defaultdict
from concurrent.futures import ProcessPoolExecutor
import shapely, mapbox_earcut as ear
from shapely.geometry import Polygon
from shapely.ops import unary_union
sys.path.insert(0,'/home/claude/apexdrive-unity/Tools'); import apx
Y0=10.208
tri=np.array([int(m[3]) for m in M])
G=defaultdict(list)
for t in things:
    if t.on and t.lod==0 and t.way.split('/')[1].startswith('Buildings') and 'Tree' not in t.way and 'Tree' not in M[t.mesh][6]: G[(M[t.mesh][6],tuple(t.m.round(3).ravel()))].append(t)
T=defaultdict(list); 
for (f,m),l in G.items(): T[(f,tuple(sorted(set((t.mesh,tuple(t.mats)) for t in l))))].append(l[0].m)
used=sorted({i for f,k in T for _,b in k for i in b}); INFO={i:matinfo(i) for i in used}
layer={}
for i in used: layer.setdefault(INFO[i]['tex'].get('_BaseColorMap','-'),len(layer))
LAYER={i:layer[INFO[i]['tex'].get('_BaseColorMap','-')] for i in used}
def glassy(i): n=INFO[i]['name'].lower(); return n.startswith('window') or n.startswith('door')
def corners(k):
    """All corners of a kind: place, normal, uv, layer, tint, glassy; triangles."""
    P,N,U,A,I=[],[],[],[],[]; n=0
    for mi,ms in k:
        p,nn,u,c,t=mesh(mi)
        for s,x in enumerate(t):
            if not len(x): continue
            i=ms[min(s,len(ms)-1)]; sx,sy,ox,oy=INFO[i]['scale'].get('_BaseColorMap',(1,1,0,0)); tint=np.clip(INFO[i]['col'].get('_BaseColor',(1,1,1,1))[:3],0,1)
            ids,inv=np.unique(x,return_inverse=True); inv=inv.reshape(-1,3); v=u[ids]*[sx,sy]+[ox,oy] if u is not None else np.zeros((len(ids),2))
            # each connected piece near zero
            import scipy.sparse as sp; from scipy.sparse.csgraph import connected_components as cc
            m=sp.coo_matrix((np.ones(len(inv)*2),(np.r_[inv[:,0],inv[:,1]],np.r_[inv[:,1],inv[:,2]])),shape=(len(ids),)*2); _,lab=cc(m,directed=False); lo=np.full((lab.max()+1,2),1e9); hi=-lo.copy(); np.minimum.at(lo,lab,v); np.maximum.at(hi,lab,v); v=v-np.floor((lo+hi)/2)[lab]
            P.append(p[ids]); N.append(nn[ids]); U.append(v); A.append(np.tile([LAYER[i],*tint,glassy(i)],(len(ids),1))); I.append(inv+n); n+=len(ids)
    return [np.concatenate(x).astype(float) for x in (P,N,U,A)]+[np.concatenate(I)]
def flat(P,N,U,A,I):
    """The same house without the depth of its windows: big faces with the holes closed, windows laid upon them."""
    q=P[I]; n=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); a=np.linalg.norm(n,axis=1); ok=a>1e-7; I=I[ok]; q=q[ok]; n=n[ok]/a[ok][:,None]; a=a[ok]/2
    g=A[I[:,0],4]>.5; d=(n*q[:,0]).sum(1); out=[[],[],[],[],[]]; c=0; walls=[]
    def put(p,nn,u,at,i):
        nonlocal c; out[0].append(p); out[1].append(nn); out[2].append(u); out[3].append(at); out[4].append(i+c); c+=len(p)
    w=~g; key=np.c_[n[w].round(1),d[w].round(1),A[I[w][:,0],:4].round(3)]; _,inv=np.unique(key,axis=0,return_inverse=True); W=np.where(w)[0]
    order=np.argsort(inv.ravel()); cuts=np.r_[0,np.flatnonzero(np.diff(inv.ravel()[order]))+1,len(order)]
    for s,e in zip(cuts[:-1],cuts[1:]):
        t=W[order[s:e]]; area=a[t].sum()
        if area<1.2: continue
        nn=np.average(n[t],axis=0,weights=a[t]); nn/=np.linalg.norm(nn); h=np.cross([0,1,0],nn) if abs(nn[1])<.9 else np.cross([1,0,0],nn); h/=np.linalg.norm(h); v=np.cross(nn,h); o=q[t].reshape(-1,3).mean(0)
        xy=np.stack([(q[t]-o)@h,(q[t]-o)@v],-1)
        try: u=unary_union([Polygon(x).buffer(.004,join_style=2) for x in xy])
        except Exception: continue
        ps=list(u.geoms) if u.geom_type=='MultiPolygon' else [u]
        X=np.c_[xy.reshape(-1,2),np.ones(len(t)*3)]; Y=U[I[t]].reshape(-1,2); big=np.repeat(a[t]>np.quantile(a[t],.6),3); X_,Y_=(X[big],Y[big]) if big.sum()>=6 else (X,Y); F=np.linalg.lstsq(X_,Y_,rcond=None)[0]
        if np.abs(X_@F-Y_).max()>.35:      # pieces with another start: take one triangle's own mapping
            k=np.argmax(a[t]); F=np.linalg.lstsq(np.c_[xy[k],np.ones(3)],U[I[t[k]]],rcond=None)[0]
        done=False
        for p in ps:
            holes=[r for r in p.interiors if Polygon(r).area>42]; p=Polygon(p.exterior,holes)
            b=p.minimum_rotated_rectangle; bc=np.array(b.exterior.coords) if b.geom_type=='Polygon' else None
            if bc is None: continue
            side=sorted([np.linalg.norm(bc[1]-bc[0]),np.linalg.norm(bc[2]-bc[1])])
            if side[0]<.75 and side[1]<9 or p.area<1.2: continue
            p=p.simplify(.03)
            if p.is_empty or p.geom_type!='Polygon': continue
            rings=[np.array(r.coords)[:-1] for r in [p.exterior,*p.interiors]]; pt=np.concatenate(rings); e_=np.cumsum([len(r) for r in rings]).astype(np.uint32); ix=ear.triangulate_float64(pt,e_).reshape(-1,3).astype(int)
            if not len(ix): continue
            z=pt[ix]; f=(z[:,1,0]-z[:,0,0])*(z[:,2,1]-z[:,0,1])-(z[:,1,1]-z[:,0,1])*(z[:,2,0]-z[:,0,0]); 
            wp=o+pt[:,:1]*h+pt[:,1:]*v; gn=np.cross(wp[ix[:,1]]-wp[ix[:,0]],wp[ix[:,2]]-wp[ix[:,0]])@nn; ix=np.where((gn<0)[:,None],ix[:,::-1],ix)
            uv=np.c_[pt,np.ones(len(pt))]@F
            if np.ptp(uv,axis=0).max()>70: uv=np.c_[pt[:,0]/4,pt[:,1]/4]
            uv-=np.floor((uv.min(0)+uv.max(0))/2); put(wp,np.tile(nn,(len(pt),1)),uv,np.tile(A[I[t[0],0]],(len(pt),1)),ix); done=True
        if done and abs(nn[1])<.5: walls.append((nn,(q[t]@nn).mean(),area))
    if g.any():
        J=I[g]; ids,inv=np.unique(J,return_inverse=True); inv=inv.reshape(-1,3); p=P[ids].copy(); move=np.zeros(len(ids)); nt=n[g]; dt=d[g]
        if walls:
            wn=np.array([x[0] for x in walls]); wd=np.array([x[1] for x in walls]); wa=np.array([x[2] for x in walls]); s=nt@wn.T; off=wd-dt[:,None]; cost=np.where((s>.985)&(off>-.06)&(off<1.1)&(wa>8),off,9); b=cost.min(1); m=np.where(b<5,b+.045,.0); np.maximum.at(move,inv.ravel(),np.repeat(m,3))
        first=np.zeros((len(ids),3)); first[inv.ravel()]=np.repeat(nt,3,axis=0); put(p+first*move[:,None],first,U[ids],A[ids],inv)
    if not out[0]: return P,N,U,A,I
    r=[np.concatenate(x) for x in out]; return r if len(r[4])<len(I)*.85 else (P,N,U,A,I)
def fit(P,U,I):
    import scipy.sparse as sp; from scipy.sparse.csgraph import connected_components as cc
    if np.abs(U).max()<63.9: return U
    m=sp.coo_matrix((np.ones(len(I)*2),(np.r_[I[:,0],I[:,1]],np.r_[I[:,1],I[:,2]])),shape=(len(P),)*2); _,l=cc(m,directed=False); big=np.zeros(l.max()+1); np.maximum.at(big,l,np.abs(U).max(1)); return U*np.minimum(1,63.9/np.maximum(big,1e-6))[l][:,None]
def number(P,I,g):
    """Windows get a number, .55 to 1, the same in both versions of a house: the light behind them goes on and off by it."""
    if not (g>.5).any(): return g
    import scipy.sparse as sp; from scipy.sparse.csgraph import connected_components as cc
    # Points at the same place belong together, also where the picture has a seam.
    _,w=np.unique(P.round(2),axis=0,return_inverse=True); w=w.ravel(); m=sp.coo_matrix((np.ones(len(I)*2),(np.r_[w[I[:,0]],w[I[:,1]]],np.r_[w[I[:,1]],w[I[:,2]]])),shape=(len(P),)*2); _,l=cc(m,directed=False); l=l[w]; n=np.bincount(l,minlength=l.max()+1); c=np.stack([np.bincount(l,P[:,k],minlength=len(n))/np.maximum(n,1) for k in range(3)],1); q=np.round(c/1.2); h=np.sin(q@[12.9898,78.233,37.719])*43758.5453; h-=np.floor(h); return np.where(g>.5,.55+.45*h[l],0)
def one(j):
    (f,k),ms=KEYS[j]; a=corners(k); b=flat(*a); P=a[0]; lo=P.min(0); size=float((P.max(0)-lo).max()); q=[]
    for p,n,u,at,i in (a,b):
        u=fit(p,u,i); at=at.copy(); at[:,4]=number(p,i,at[:,4])
        v=np.clip((p-lo)/size,0,1); q.append(([('Position','u2',np.c_[v,np.ones(len(v))]),('Normal','s1',np.c_[n/np.maximum(1e-9,np.linalg.norm(n,axis=1,keepdims=True)),at[:,4]]),('Color','u1',np.c_[at[:,1:4]**(1/2.2),at[:,0]/255]),('TexCoord0','u2',u/128+.5)],i.astype(np.int64),float(np.abs(u).max())))
    return j,q,lo,size,ms,os.path.basename(f)[:-4]
KEYS=sorted(T.items(),key=lambda x:x[0][0])
if __name__=='__main__':
    print('kinds',len(KEYS),'layers',len(layer)); F=apx.File(); place=[]; near=far=dn=df=0; worst=0
    with ProcessPoolExecutor() as ex:
        for j,q,lo,size,ms,name in ex.map(one,range(len(KEYS)),chunksize=4):
            for w,(at,i,big) in zip(('fine','flat'),q): F.mesh(f'{w} {j:03d}',at,i); worst=max(worst,big)
            near+=len(q[0][1]); far+=len(q[1][1]); dn+=len(q[0][1])*len(ms); df+=len(q[1][1])*len(ms)
            for m in ms: place.append((j,m,lo,size,name))
    print('tris fine',near,'flat',far,'drawn',dn,df,'uv',worst); F.save('out/Houses.apx'); print('MB',F.size/1e6)
    pickle.dump(dict(place=place,layer=layer,LAYER=LAYER),open('houses.pkl','wb'))
    R=[p[1][:,:3] for p in place]; print('scales',np.unique(np.round([np.linalg.norm(r,axis=0) for r in R],2),axis=0)[:12],'shear',max(np.abs((r.T@r)-np.diag(np.diag(r.T@r))).max() for r in R),'mirrored',sum(np.linalg.det(r)<0 for r in R),len(place))
