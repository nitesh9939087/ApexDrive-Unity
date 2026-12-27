"""The streets of San Francisco (LGSVL's repo SanFrancisco, MPL 2.0) for the phone: ground in pieces, what stands along them, and the numbers
that the car, the traffic and the people need (city.bytes)."""
from load import *
import sys, pickle, math, cv2, numba
from collections import defaultdict
from scipy.ndimage import distance_transform_edt as edt, gaussian_filter
from shapely.geometry import Polygon
sys.path.insert(0,'/home/claude/apexdrive-unity/Tools'); import apx
Y0=10.208; KERB=.213; X0,Z0,X1,Z1=-1280,-960,1312,1216   # the numbers' field: 2592 x 2176 m
GROUND=('SFRoads','SFParking','SFParkingV5')
def way(t): return t.way.split('/')[1]
H=pickle.load(open('houses.pkl','rb'))
# --- Ground -------------------------------------------------------------------------------------------------------------------
layer={}; heap=defaultdict(lambda:[[],[],[],[],[],0]); allT=[]; allK=[]; CH=162
for t in things:
    if not t.on or t.lod or way(t) not in GROUND: continue
    p,n,u,c,T=mesh(t.mesh); R=t.m[:,:3]; w=p@R.T+t.m[:,3]; w[:,1]-=Y0; nn=n@np.linalg.inv(R); nn/=np.maximum(1e-9,np.linalg.norm(nn,axis=1,keepdims=True)); flip=np.linalg.det(R)<0
    for s,I in enumerate(T):
        if not len(I): continue
        i=t.mats[min(s,len(t.mats)-1)]; m=matinfo(i); tex=m['tex']['_BaseColorMap'].split('__')[-1].lower(); q=layer.setdefault(tex,(len(layer),m['tex']['_BaseColorMap']))[0]; tint=np.clip(m['col'].get('_BaseColor',(1,1,1,1))[:3],0,1); I=I[:,::-1] if flip else I
        a=w[I]; allT.append(a[:,:,[0,2]]); up=np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0])[:,1]; allK.append(np.where(np.abs(up)<1e-4,-1,np.full(len(I),2 if 'grass' in tex else 1 if 'sidewalk' in tex else 0))); cx=((a[:,:,0].mean(1)-X0)//CH).astype(int); cz=((a[:,:,2].mean(1)-Z0)//CH).astype(int)
        for k in np.unique(cx*100+cz):
            J=I[cx*100+cz==k]; ids,inv=np.unique(J,return_inverse=True); h=heap[k]; v=u[ids]; v=v-np.floor((v.min(0)+v.max(0))/2); h[0].append(w[ids]); h[1].append(nn[ids]); h[2].append(np.tile([*tint**(1/2.2),q/255],(len(ids),1))); h[3].append(v); h[4].append(inv.reshape(-1,3)+h[5]); h[5]+=len(ids)
tri=np.concatenate(allT); kind=np.concatenate(allK); print('ground',len(tri),'pieces',len(heap),layer)
# --- Fields: pavement or road, land or sea, walls ------------------------------------------------------------------------------
RS=4; W,D=(X1-X0)*RS,(Z1-Z0)*RS; px=lambda p: np.round((np.asarray(p)-[X0,Z0])*RS*16-8).astype(np.int32)
land=np.zeros((D,W),np.uint8); pave=land.copy(); green=land.copy()
for k in (0,1,2):
    for t in px(tri[kind==k]):
        cv2.fillConvexPoly(land,t,255,shift=4)
        if k: cv2.fillConvexPoly(pave,t,255,shift=4)
        if k==2: cv2.fillConvexPoly(green,t,255,shift=4)
# where a road lies over the pavement the road counts
for t in px(tri[kind==0]): cv2.fillConvexPoly(pave,t,0,shift=4)
land=cv2.morphologyEx(land,cv2.MORPH_CLOSE,np.ones((5,5),np.uint8)); pave=cv2.morphologyEx(pave,cv2.MORPH_CLOSE,np.ones((3,3),np.uint8)); pave&=land
n,lab,st,_=cv2.connectedComponentsWithStats(land); land=np.where(lab==1+np.argmax(st[1:,4]),255,0).astype(np.uint8)
@numba.njit(cache=True)
def high(f,a,h):
    for k in range(len(a)):
        x0,x1=int(a[k,:,0].min()),int(a[k,:,0].max()); y0,y1=int(a[k,:,1].min()),int(a[k,:,1].max())
        for y in range(max(0,y0),min(f.shape[0],y1+1)):
            for x in range(max(0,x0),min(f.shape[1],x1+1)):
                if f[y,x]<h[k]: f[y,x]=h[k]
house=np.zeros_like(land); tops=np.zeros((D//8,W//8),np.float32)
meshes={}
for g,m,lo,size,name in H['place']: pass
for t in things:
    if not t.on or t.lod or not way(t).startswith('Buildings') or 'Tree' in t.way or 'Tree' in M[t.mesh][6]: continue
    p,*_,T=mesh(t.mesh); w=p@t.m[:,:3].T+t.m[:,3]; w[:,1]-=Y0; a=w[np.concatenate([x for x in T if len(x)])]; lo,hi=a[:,:,1].min(1),a[:,:,1].max(1); low=a[(lo<2.2)&(hi>.75)]
    for q in px(low[:,:,[0,2]]): cv2.fillConvexPoly(house,q,255,shift=4); cv2.polylines(house,[q],True,255,1,shift=4)
    high(tops,(a[:,:,[0,2]]-[X0,Z0])*.5,hi)
co,_=cv2.findContours(house,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE); house[:]=0; big=[c for c in co if cv2.contourArea(c)>12*RS*RS/4]; cv2.drawContours(house,big,-1,255,cv2.FILLED)
print('houses on the ground',len(big))
STANDS=[]
for t in things:
    f=os.path.basename(M[t.mesh][6]) if t.on and not t.lod else ''
    if f in('GrassPlanter.fbx','Divider_SF.fbx','barrier_concrete.fbx','dumpster.fbx','officecontainer.fbx','AdsPillar.fbx','busstop.fbx'):
        p,*_,T=mesh(t.mesh); w=(p@t.m[:,:3].T+t.m[:,3])[:,[0,2]]
        if f in('GrassPlanter.fbx','Divider_SF.fbx'): STANDS+=[q for q in px(w[np.concatenate([x for x in T if len(x)])])]
        else: STANDS.append(cv2.convexHull(px(w))[:,0])
@numba.njit(cache=True)
def near(seg,W,D,R):
    f=np.full((D,W),R*R,np.float32)
    for k in range(len(seg)):
        ax,az,bx,bz=seg[k]; dx,dz=bx-ax,bz-az; l=dx*dx+dz*dz+1e-12
        for j in range(max(0,int(np.floor(min(az,bz)-R))),min(D,int(np.ceil(max(az,bz)+R))+1)):
            for i in range(max(0,int(np.floor(min(ax,bx)-R))),min(W,int(np.ceil(max(ax,bx)+R))+1)):
                x,z=i+.5,j+.5; t=min(1.,max(0.,((x-ax)*dx+(z-az)*dz)/l)); u,v=ax+dx*t-x,az+dz*t-z; q=u*u+v*v
                if q<f[j,i]: f[j,i]=q
    return np.sqrt(f)
def signed(mask,eps,R=8.):
    """Distance to the edge of a field for each square metre, above 0 inside; the edge as smooth lines and not as steps."""
    co,_=cv2.findContours(mask,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE); seg=[]
    for c in co:
        if cv2.contourArea(c)<RS*RS*.6: continue
        a=cv2.approxPolyDP(c,eps*RS,True)[:,0].astype(float); 
        if len(a)>2: a=(a+.5)/RS; seg.append(np.c_[a,np.roll(a,-1,0)])
    s=mask[RS//2::RS,RS//2::RS]>0; f=near(np.concatenate(seg),W//RS,D//RS,R); f=np.where(s,f,-f); return np.clip(f+.125,-R,R),np.concatenate(seg)
for n in STANDS:   # what stands there for good
    cv2.polylines(house,[n],True,255,max(1,int(1.1*RS)),shift=4); cv2.fillConvexPoly(house,n,255,shift=4)
kerb,_=signed(pave,.14); w1,walls=signed(house,.3); w2,shore=signed(land,.5); wall=np.maximum(w1,-w2+.35)
np.savez('fields.npz',kerb=kerb.astype(np.float32),wall=wall.astype(np.float32),land=w2.astype(np.float32),shore=shore); cv2.imwrite('f_land.png',land[::-4,::4]); cv2.imwrite('f_house.png',np.maximum(house//2,pave//4)[::-4,::4]); np.save('tops.npy',tops)
pickle.dump(dict(heap={k:v for k,v in heap.items()},layer=layer,land=np.packbits(land>0),shape=land.shape),open('ground.pkl','wb'))
print('tops',tops.max(),kerb.shape)
