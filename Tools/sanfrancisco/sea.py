"""The bay around the city: CitySea.apx."""
import numpy as np, sys, pickle
from scipy.ndimage import distance_transform_edt as edt
sys.path.insert(0,'/home/claude/apexdrive-unity/Tools'); import apx
G=pickle.load(open('ground.pkl','rb')); D,W=G['shape']; land=np.unpackbits(G['land'],count=D*W).reshape(D,W)[::8,::8]; X0,Z0=-1280,-960; pad=300; land=np.pad(land,pad); out=edt(land==0)*2-edt(land>0)*2; X0-=pad*2; Z0-=pad*2
st=14; xs=np.arange(0,land.shape[1]-1,st); zs=np.arange(0,land.shape[0]-1,st); X=X0+xs*2.; Z=Z0+zs*2.; gx,gz=np.meshgrid(X,Z); d=out[np.ix_(zs,xs)]; n=len(xs); id_=np.arange(gx.size).reshape(gx.shape); q=np.minimum.reduce([-d[:-1,:-1],-d[1:,:-1],-d[:-1,1:],-d[1:,1:]])<45; a,b,c,e=id_[:-1,:-1][q],id_[1:,:-1][q],id_[1:,1:][q],id_[:-1,1:][q]
T=np.r_[np.stack([a,b,c],1),np.stack([a,c,e],1)]; P=np.stack([gx.ravel(),np.full(gx.size,-1.7),gz.ravel()],1); dd=np.maximum(d.ravel(),0); U=np.stack([dd,0*dd,np.clip(.45-dd/90,0,1),np.arctan2(P[:,2],P[:,0])*700],1)
# out to the horizon
ring=[]; x0,x1,z0,z1=X[0],X[-1],Z[0],Z[-1]; m=np.r_[[[x,z0] for x in np.linspace(x0,x1,12)],[[x1,z] for z in np.linspace(z0,z1,12)][1:],[[x,z1] for x in np.linspace(x1,x0,12)][1:],[[x0,z] for z in np.linspace(z1,z0,12)][1:-1]]; k=len(P); c0=np.array([(x0+x1)/2,(z0+z1)/2]); R=[m]+[c0+(m-c0)*f for f in(2.2,6.)]; L=len(m)
P=np.r_[P,*[np.c_[r[:,0],np.full(L,-1.7),r[:,1]] for r in R]]; U=np.r_[U,np.tile([600,0,0,0],(L*3,1))]
for r in range(2):
    i=np.arange(L); j=(i+1)%L; A,B=k+r*L,k+(r+1)*L; T=np.r_[T,np.stack([A+i,A+j,B+j],1),np.stack([A+i,B+j,B+i],1)]
v=P[T]; f=np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0])[:,1]; T=np.where((f<0)[:,None],T[:,::-1],T); at,T=apx.compact([('Position','f4',P),('TexCoord0','f4',U)],T); F=apx.File(); F.mesh('sea',at,T,2.); F.save('/home/claude/apexdrive-unity/Assets/ApexDrive/World/CitySea.apx'); print(len(T),F.size/1e6)
