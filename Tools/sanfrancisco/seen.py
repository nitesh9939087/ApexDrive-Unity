"""What one can see from where: World/seen.bytes. For each square of 16 m of the city the houses, pieces of ground and pieces of street that are
not hidden behind houses, for an eye up to 5 m above the street. After citynum.py (tops.npy, wall.npy). python3 seen.py WORLD"""
import sys, json, struct, time
import numpy as np, numba, cv2
W_=sys.argv[1]; X0,Z0,W,D=-1280.,-960.,2592,2176; EYE=5.; CELL=16; S=2; began=time.time()
def head(f): b=open(f'{W_}/{f}.apx','rb').read(); n=struct.unpack('<i',b[4:8])[0]; return b,json.loads(b[8:8+n])['meshes'],8+n
tops=np.load('tops.npy'); wall=np.load('wall.npy'); h,w=tops.shape; assert (w,h)==(W//S,D//S),(tops.shape)
# Only what stands on the ground and is thick enough hides something: a street under a house stays open.
solid=cv2.resize(wall,(w,h),interpolation=cv2.INTER_AREA)>.5; hide=np.where(solid,cv2.erode(tops.astype(np.float32),np.ones((3,3)))-1.,0.).astype(np.float32)
# --- The number of the house at each place, and how high it is there ---------------------------------------------------------------------
b,M,base=head('Houses'); M={m['name']:m for m in M}; raw=open(W_+'/houses.bytes','rb').read(); many=struct.unpack('<i',raw[:4])[0]
lost=set(); who=np.full((5,h,w),-1,np.int32); high=np.zeros((5,h,w),np.float32)
for i in range(many):
    k,*v=struct.unpack('<i12f',raw[4+i*52:56+i*52]); m=M[f'flat {k:03d}']; a=np.frombuffer(b,np.uint8,m['vertices']*m['stride'],base+m['at']).reshape(-1,m['stride']); p=a[:,:8].copy().view(np.uint16)[:,:3]/65535.; R=np.array(v[:9]).reshape(3,3); q=p@R.T+np.array(v[9:]); t=np.frombuffer(b,np.uint32 if m['wide'] else np.uint16,m['indices'],base+m['indexAt']).reshape(-1,3)
    px=((q[:,0]-X0)/S*16).astype(np.int32); pz=((q[:,2]-Z0)/S*16).astype(np.int32); x0,x1,z0,z1=max(0,px.min()//16-2),min(w,px.max()//16+3),max(0,pz.min()//16-2),min(h,pz.max()//16+3)
    if x1<=x0 or z1<=z0: continue
    own=np.zeros((z1-z0,x1-x0),np.float32); T=q[t]; o=np.argsort(T[:,:,1].max(1))
    for f in t[o]: cv2.fillConvexPoly(own,np.stack([px[f]-x0*16,pz[f]-z0*16],1).reshape(-1,1,2),float(q[f,1].max()),lineType=8,shift=4)
    own=cv2.dilate(own,np.ones((3,3)))
    # Up to five houses share a place (a tower on its foot, walls that touch).
    s=(slice(z0,z1),slice(x0,x1)); left=own>.3
    for j in range(5): free=left&(who[j][s]<0); who[j][s]=np.where(free,i,who[j][s]); high[j][s]=np.where(free,own,high[j][s]); left&=~free
    if left.sum()>.5*(own>.3).sum(): lost.add(i)
    if left.sum()>6: print('house',i,'has no room at',left.sum(),'places')
print('houses drawn on the map',len(np.unique(who))-1,'of',many,round(time.time()-began,1),'s')
# --- Rays --------------------------------------------------------------------------------------------------------------------------------
B=8; bw,bh=w//B+1,h//B+1    # squares of 16 m for the ground
@numba.njit(parallel=True,cache=True)
def look(ex,ez,first,hide,who,high,many,bw,bh,rays,tallest):
    n=len(first)-1; H=np.zeros((n,many),np.uint8); G=np.zeros((n,bw*bh),np.uint8); L=np.zeros((n,bw*bh),np.uint8); h,w=hide.shape
    for c in numba.prange(n):
        for e in range(first[c],first[c+1]):
            for r in range(rays):
                a=(r+(e%4)*.25)*2*np.pi/rays; dx,dz=np.cos(a),np.sin(a); most=-1e9; d=0.
                while True:
                    d+=1. if d<250 else 1.25; i=int(ex[e]+dx*d); j=int(ez[e]+dz*d)
                    if i<1 or j<1 or i>=w-1 or j>=h-1: break
                    m=d*S; k=(j//B)*bw+i//B
                    if (-EYE)/m>most: G[c,k]=1
                    if (9.-EYE)/m>most: L[c,k]=1      # signs, lamps, awnings up to 9 m
                    for q in range(5):
                        o=who[q,j,i]
                        if o<0: break
                        if (high[q,j,i]+.5-EYE)/m>most: H[c,o]=1
                    if hide[j,i]>EYE and (hide[j,i]-EYE)/m>most: most=(hide[j,i]-EYE)/m
                    if (tallest-EYE)/m<most: break
    return H,G,L
nx,nz=W//CELL,D//CELL; ex,ez,first,cells=[],[],[0],[]
at=np.linspace(-4,CELL+4,5)
for cz in range(nz):
    for cx in range(nx):
        k=0
        for u in at:
            for v in at:
                x,z=cx*CELL+u,cz*CELL+v; i,j=int(np.clip(x,0,W-1)),int(np.clip(z,0,D-1))
                if wall[j,i]<.2: ex.append(x/S); ez.append(z/S); k+=1
        # Mostly inside of a house: nobody is there.
        if k<3: del ex[len(ex)-k:],ez[len(ez)-k:]; continue
        cells.append((cx,cz)); first.append(len(ex))
ex,ez,first=np.array(ex),np.array(ez),np.array(first); print('squares',len(cells),'eyes',len(ex))
part=int(sys.argv[2]) if len(sys.argv)>2 else 0
if part: k=np.random.default_rng(1).permutation(len(cells))[:part]; sel=np.concatenate([np.arange(first[c],first[c+1]) for c in k]); n_=np.r_[0,np.cumsum([first[c+1]-first[c] for c in k])]; cells=[cells[c] for c in k]; ex,ez,first=ex[sel],ez[sel],n_
H,G,L=look(ex,ez,first,hide,who,high,many,bw,bh,480,float(tops.max())); print('rays',round(time.time()-began,1),'s, houses seen',H.sum(1).mean(),'most',H.sum(1).max())
H[:,sorted(set(range(many))-set(np.unique(who))|lost)]=1
# --- Pieces of ground and street: seen if any square they lie on is seen -------------------------------------------------------------------
def pieces(f,start,V):
    _,m,_=head(f); m=sorted((q for q in m if q['name'].startswith(start)),key=lambda q:q['name']); V=V.reshape(-1,bh,bw); V=np.stack([cv2.dilate(v,np.ones((3,3),np.uint8)) for v in V]); out=np.zeros((len(V),len(m)),np.uint8)
    for k,q in enumerate(m):
        lo=[(q['center'][a]-q['size'][a]/2-o)/(S*B) for a,o in((0,X0),(2,Z0))]; hi=[(q['center'][a]+q['size'][a]/2-o)/(S*B) for a,o in((0,X0),(2,Z0))]; i0,i1=[int(np.clip(v,0,bw-1)) for v in(lo[0],hi[0])]; j0,j1=[int(np.clip(v,0,bh-1)) for v in(lo[1],hi[1])]; out[:,k]=V[:,j0:j1+1,i0:i1+1].any((1,2))
        # What lies outside of the map is always there.
        if lo[0]<0 or lo[1]<0 or hi[0]>bw-1 or hi[1]>bh-1: out[:,k]=1
    return out
Q=pieces('CityGround','',G); U=pieces('CityThings','still',L); print('ground seen',Q.sum(1).mean(),'of',Q.shape[1],'street',U.sum(1).mean(),'of',U.shape[1])
rows=np.concatenate([np.packbits(x,axis=1,bitorder='little') for x in(H,Q,U)],1); uni,inv=np.unique(rows,axis=0,return_inverse=True); table=np.full(nx*nz,-1,np.int32)
for (cx,cz),r in zip(cells,inv.ravel()): table[cz*nx+cx]=r
with open(W_+'/seen.bytes','wb') as f: f.write(struct.pack('<10i',0x4E454553,CELL,nx,nz,int(X0),int(Z0),many,Q.shape[1],U.shape[1],len(uni))); f.write(table.tobytes()); f.write(uni.tobytes())
print('MB',(40+table.nbytes+uni.nbytes)/1e6,'different',len(uni),round(time.time()-began,1),'s')
