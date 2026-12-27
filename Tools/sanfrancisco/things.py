"""Second half of streets.py: pictures, street furniture, trees, lanes, lights, and what the car needs to know."""
from load import *
import sys, pickle, math, cv2, struct, json
from collections import defaultdict, Counter
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import mapbox_earcut as ear, numba
from glass import mask as glassmask, pic, mi, L as WALLS
sys.path.insert(0,'/home/claude/apexdrive-unity/Tools'); import apx
Y0=10.208; X0,Z0,X1,Z1=-1280,-960,1312,1216; KERB=.213; HOME='/home/claude/apexdrive-unity/Assets/ApexDrive/'; TEX,WORLD=HOME+'Textures/',HOME+'World/'; WHAT=set(sys.argv[1:]) or {'walls','ground','things','numbers'}
F=np.load('fields.npz'); kerb,wall,landf,shore=F['kerb'],F['wall'],F['land'],F['shore']; G=pickle.load(open('ground.pkl','rb')); H=pickle.load(open('houses.pkl','rb')); tops=np.load('tops.npy'); rng=np.random.default_rng(4)
def at(f,x,z):
    x=np.clip(np.asarray(x,float)-X0-.5,0,f.shape[1]-1.001); z=np.clip(np.asarray(z,float)-Z0-.5,0,f.shape[0]-1.001); i,j=x.astype(int),z.astype(int); u,v=x-i,z-j; return (f[j,i]*(1-u)+f[j,i+1]*u)*(1-v)+(f[j+1,i]*(1-u)+f[j+1,i+1]*u)*v
def grad(f,x,z,d=.6): g=np.array([at(f,x+d,z)-at(f,x-d,z),at(f,x,z+d)-at(f,x,z-d)]); n=np.linalg.norm(g); return g/n if n>.05 else np.array([0.,0.])
fs={f[:f.rfind('.')]:f for f in os.listdir('/tmp/sf/tex')}
def tex(n,s): return Image.open('/tmp/sf/tex/'+fs[n]).resize((s,s),Image.LANCZOS)
def sheet(cells,cols,rows,s,path,mode='RGB',q=93):
    im=Image.new(mode,(cols*s,rows*s)); [im.paste(c,(k%cols*s,k//cols*s)) for k,c in enumerate(cells)]; im.save(path,**(dict(quality=q,subsampling=0) if path.endswith('jpg') else {})); print(os.path.basename(path),im.size,os.path.getsize(path)//1000,'kB')
if 'walls' in WHAT:
    day,shape=[],[]
    for q,(n,_) in enumerate(WALLS):
        day.append(pic(n).convert('RGB')); g,_=glassmask(q); low=np.array(pic(n).convert('RGB'),float).max(2)/255
        if q in (2,9,12,37,52,53): g=None
        if q in (30,): g=np.clip((low-.25)*6,0,1)
        if q==43: g=np.clip((low-.42)*8,0,1)
        if q==7: g=np.zeros((512,512)); g[75:470,36:236]=.8; g[75:470,272:476]=.8
        if q==25: g=g*.35
        m=mi[q]['tex'].get('_NormalMap'); nm=np.array(pic(m).convert('RGB')) if m and pic(m) else np.full((512,512,3),(128,128,255),np.uint8); nm[...,2]=0 if g is None else np.clip(g*255,0,255); shape.append(Image.fromarray(nm))
    blank=Image.new('RGB',(512,512),(128,128,128)); sheet(day+[blank]*(64-len(day)),8,8,512,TEX+'sf_day.jpg'); sheet(shape+[Image.new('RGB',(512,512),(128,128,0))]*(64-len(shape)),8,8,512,TEX+'sf_shape.jpg',q=95)
if 'ground' in WHAT:
    cells=[tex(v[1],1024).convert('RGB') for v in sorted(G['layer'].values())]
    paint=np.full((1024,1024,3),205.); noise=cv2.resize(rng.normal(size=(128,128)).astype(np.float32),(1024,1024),interpolation=cv2.INTER_CUBIC)+rng.normal(size=(1024,1024))*.6; paint-=np.clip(noise*14,-20,70)[...,None]; cells.append(Image.fromarray(np.clip(paint,0,255).astype(np.uint8)))      # 10: paint
    cells.append(tex(next(n for n in fs if n.endswith('AConcreteGrey.png') or n.endswith('ConcreteGreyDiffuse.png') or 'ConcreteGrey' in n and 'Normal' not in n and 'Spec' not in n),1024).convert('RGB')); sheet(cells,4,3,1024,TEX+'sf_ground.jpg',q=92)
    f=apx.File(); n=0
    # Arrows on the road, from the picture's own outline.
    a=np.array(Image.open('/tmp/sf/tex/'+next(v for k,v in fs.items() if 'SFRoadArrowsDiffuse' in k)).getchannel('A')); co,_=cv2.findContours((a>127).astype(np.uint8),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE); shapes=[cv2.approxPolyDP(c,1.5,True)[:,0]/1024. for c in co if cv2.contourArea(c)>900]
    heap=G['heap']
    for t in things:
        if not t.on or t.lod or os.path.basename(M[t.mesh][6])!='SFRoadArrows.fbx': continue
        p,_,u,_,T=mesh(t.mesh); w=p@t.m[:,:3].T+t.m[:,3]; w[:,1]-=Y0; A_,*_=np.linalg.lstsq(np.c_[u,np.ones(len(u))],w,rcond=None); lo,hi=u.min(0),u.max(0)
        for s in shapes:
            s=np.c_[s[:,0],1-s[:,1]]; c=(s.min(0)+s.max(0))/2
            if (c<lo).any() or (c>hi).any(): continue
            q=np.c_[np.clip(s,lo,hi),np.ones(len(s))]@A_; q[:,1]=.016; ix=ear.triangulate_float64(q[:,[0,2]].copy(),np.array([len(q)],np.uint32)).reshape(-1,3).astype(int); z=np.cross(q[ix[:,1]]-q[ix[:,0]],q[ix[:,2]]-q[ix[:,0]])[:,1]; ix=np.where((z<0)[:,None],ix[:,::-1],ix); k=int((q[:,0].mean()-X0)//162)*100+int((q[:,2].mean()-Z0)//162); h=heap[k]
            h[0].append(q); h[1].append(np.tile([0,1.,0],(len(q),1))); h[2].append(np.tile([1,1,1,10/255],(len(q),1))); h[3].append(q[:,[0,2]]/3); h[4].append(ix+h[5]); h[5]+=len(q); n+=1
    print('arrows',n)
    # A low wall all round, where the land ends.
    s=shore; k0=[i for i in range(len(s))]
    for a0,a1,b0,b1 in s:
        d=np.array([b0-a0,b1-a1]); l=np.linalg.norm(d); d/=max(l,1e-9); o=np.array([d[1],-d[0]]); mx,mz=(a0+b0)/2,(a1+b1)/2; o=o if at(landf,mx+o[0]*2,mz+o[1]*2)<at(landf,mx-o[0]*2,mz-o[1]*2) else -o; m=max(1,int(l//40))
        for e in range(m):
            p0=np.array([a0,a1])+d*(l*e/m-(.2 if e==0 else 0)); p1=np.array([a0,a1])+d*(l*(e+1)/m+(.2 if e==m-1 else 0)); I=-o; P,N,U,T=[],[],[],[]
            def face(p,q,y0,y1,nn,off0=0.,off1=0.):
                b=len(P); a_=[(p+I*off0,y0),(q+I*off0,y0),(q+I*off1,y1),(p+I*off1,y1)]; P.extend([[v[0],y,v[1]] for v,y in a_]); N.extend([nn]*4); ll=np.linalg.norm(q-p); hh=abs(y1-y0)+abs(off1-off0); U.extend([[0,0],[ll/3,0],[ll/3,hh/3],[0,hh/3]]); c=np.cross(np.subtract(P[b+1],P[b]),np.subtract(P[b+2],P[b])); T.extend([[b,b+1,b+2],[b,b+2,b+3]] if c@np.array(nn)>0 else [[b,b+2,b+1],[b,b+3,b+2]])
            face(p0,p1,0,.86,[I[0],0,I[1]],.42,.34); face(p0,p1,.86,.86,[0,1,0],.34,.0); face(p0,p1,-3.2,.86,[o[0],0,o[1]],0,0); x,z=(p0+p1)/2; k=int((x-X0)//162)*100+int((z-Z0)//162); h=heap[k] if k in heap else heap.setdefault(k,[[],[],[],[],[],0])
            h[0].append(np.array(P)); h[1].append(np.array(N)); h[2].append(np.tile([.86,.85,.82,11/255],(len(P),1))); h[3].append(np.array(U)); h[4].append(np.array(T)+h[5]); h[5]+=len(P)
    nt=0
    for k,h in sorted(heap.items()):
        P,N,C,U,T=(np.concatenate(x) for x in h[:5]); f.mesh(f'ground {k:04d}',[('Position','f4',P),('Normal','s1',np.c_[N,np.zeros(len(N))]),('Color','u1',C),('TexCoord0','f4',U)],T); nt+=len(T)
    f.save(WORLD+'CityGround.apx'); print('ground',nt,'tris',f.size/1e6,'MB',len(heap))
# --- Street furniture -------------------------------------------------------------------------------------------------------------
KEEP=dict(ParkingMeter='meter',Mailbox='mailbox',NewspaperBox='news',TrashCan='bin',FireHydrant='hydrant',TrafficCone='cone',MetalFence='fence',barrier_metal='barrier',chairwood='chair',diningtable='table',diningtable_small='table2',portajohn='john',AdsPillar='pillar')
STILL={'awningStraightSlope','awningRoundedEntrance','OneWayLeft','OneWayRight','SignsSF','busstop','SFVariousStreetSigns','dumpster','GrassPlanter','Divider_SF','barrier_concrete','NoTurnLeft','NoTurnRight','officecontainer','DoNotEnter','StopSign'}
prop={}; T_=defaultdict(list); f=apx.File(); still=defaultdict(lambda:[[],[],[],[],[],0]); MESH=defaultdict(dict)
def pl(i):
    m=matinfo(i); n=m['tex'].get('_BaseColorMap'); n=n if n in fs else next(k for k in fs if k.endswith('PostAluminumDiffuse.png')); return prop.setdefault(n,len(prop)),np.clip(m['col'].get('_BaseColor',(1,1,1,1))[:3],0,1)
def turned(R): return math.atan2(R[0,2],R[2,2])
for t in things:
    if not t.on or t.lod or t.way.split('/')[1].startswith('Buildings') : continue
    b=os.path.basename(M[t.mesh][6])[:-4]
    if b in KEEP: MESH[KEEP[b]].setdefault((t.mesh,tuple(t.mats)),[]).append(t)
    elif b in STILL:
        p,n,u,_,T=mesh(t.mesh); R=t.m[:,:3]; w=p@R.T+t.m[:,3]; w[:,1]-=Y0; nn=n@np.linalg.inv(R); nn/=np.maximum(1e-9,np.linalg.norm(nn,axis=1,keepdims=True)); flip=np.linalg.det(R)<0; k=int((w[:,0].mean()-X0)//162)*100+int((w[:,2].mean()-Z0)//162); h=still[k]
        for s,I in enumerate(T):
            q,tint=pl(t.mats[min(s,len(t.mats)-1)]); ids,inv=np.unique(I[:,::-1] if flip else I,return_inverse=True); h[0].append(w[ids]); h[1].append(nn[ids]); h[2].append(np.tile([*tint**(1/2.2),q/255],(len(ids),1))); h[3].append(u[ids]); h[4].append(inv.reshape(-1,3)+h[5]); h[5]+=len(ids)
worst=0
for name,kinds in MESH.items():
    (mi_,ms),ts=max(kinds.items(),key=lambda x:len(x[1])); R0=ts[0].m[:,:3]; p,n,u,_,T=mesh(mi_); a=turned(R0); W=p@R0.T; nn=n@np.linalg.inv(R0); nn/=np.maximum(1e-9,np.linalg.norm(nn,axis=1,keepdims=True)); base=W[:,1].min(); W=W-[0,base,0]; inv0=np.linalg.inv(R0); P,N,C,U,I_=[],[],[],[],[]; c=0
    for s,I in enumerate(T):
        q,tint=pl(ms[min(s,len(ms)-1)]); ids,inv=np.unique(I[:,::-1] if np.linalg.det(R0)<0 else I,return_inverse=True); P.append(W[ids]); N.append(nn[ids]); C.append(np.tile([*tint**(1/2.2),q/255],(len(ids),1))); U.append(u[ids]); I_.append(inv.reshape(-1,3)+c); c+=len(ids)
    P,N,C,U,I_=map(np.concatenate,(P,N,C,U,I_)); f.mesh(name,[('Position','f4',P),('Normal','s1',np.c_[N,np.zeros(len(N))]),('Color','u1',C),('TexCoord0','f2',U)],I_); size=P.max(0)-P.min(0)
    for kk,l in kinds.items():
        for t in l:
            Q=t.m[:,:3]@inv0; k=np.cbrt(abs(np.linalg.det(Q))); worst=max(worst,abs(Q[1,1]/k-1)); T_[name].append([t.m[0,3],0,t.m[2,3],math.atan2(Q[0,2],Q[2,2]),k,rng.random()])
    print(name,len(T_[name]),'size',size.round(2),'tris',len(I_),'kinds',len(kinds))
print('worst lean',worst,'still',len(still),sum(len(np.concatenate(h[4])) for h in still.values()))
for k,h in sorted(still.items()): P,N,C,U,T=(np.concatenate(x) for x in h[:5]); f.mesh(f'still {k:04d}',[('Position','f4',P),('Normal','s1',np.c_[N,np.zeros(len(N))]),('Color','u1',C),('TexCoord0','f4',U-np.floor(U.min(0)))],T)
# Trees: near in full, far as three crossed pictures. Layers 0 bark, 1 twigs, 2 whole tree.
ts=[t for t in things if t.on and M[t.mesh][6].endswith('SFTreeKeyaki.fbx')]
for lod,name in ((1,'tree near'),(2,'tree far')):
    t=next(t for t in ts if t.lod==lod); R0=t.m[:,:3]; p,n,u,_,T=mesh(t.mesh); W=p@R0.T; nn=n@np.linalg.inv(R0); nn/=np.maximum(1e-9,np.linalg.norm(nn,axis=1,keepdims=True)); P,N,C,U,I_=[],[],[],[],[]; c=0; hi=W[:,1].max(); mid=np.array([0,hi*.62,0])
    for s,I in enumerate(T):
        q=(0,1)[s] if lod==1 else 2; ids,inv=np.unique(I,return_inverse=True); o=W[ids]-mid; o/=np.linalg.norm(o,axis=1,keepdims=True); m_=nn[ids] if q==0 else o*.8+nn[ids]*.2+[0,.15,0]; m_=m_/np.linalg.norm(m_,axis=1,keepdims=True); deep=np.clip(np.linalg.norm((W[ids]-mid)/[hi*.4,hi*.38,hi*.4],axis=1),0,1); P.append(W[ids]); N.append(np.c_[m_,.35+.65*deep**1.5 if q else np.full(len(ids),.8)]); C.append(np.tile([1,1,1,q/255],(len(ids),1))); U.append(u[ids]); I_.append(inv.reshape(-1,3)+c); c+=len(ids)
    P,N,C,U,I_=map(np.concatenate,(P,N,C,U,I_)); s0=np.cbrt(abs(np.linalg.det(R0))); f.mesh(name,[('Position','f4',P/s0),('Normal','s1',N),('Color','u1',C),('TexCoord0','f2',U)],I_,.5); print(name,len(I_),'high',hi/s0)
for t in ts:
    if t.lod==1: Q=t.m[:,:3]; T_['tree'].append([t.m[0,3],0,t.m[2,3],rng.random()*6.28,np.cbrt(abs(np.linalg.det(Q))),rng.random()])
# A ramp to jump from: 6 m wide, 9 m long, 1.75 m high. Runs to +z.
RAMP=prop.setdefault('*ramp',len(prop)); P,N,C,U,I_=[],[],[],[],[]
def quad(a,b,c,d,uv):
    n=np.cross(np.subtract(b,a),np.subtract(c,a)); n/=np.linalg.norm(n); k=len(P); P.extend([a,b,c,d]); N.extend([n]*4); U.extend(uv); C.extend([[1,1,1,RAMP/255]]*4); I_.extend([[k,k+1,k+2],[k,k+2,k+3]])
hi=lambda f_: 1.75*f_*(.45+.55*f_); ST=9
for k in range(ST):
    a,b=k/ST,(k+1)/ST; za,zb=-4.5+9*a,-4.5+9*b; quad([-3,hi(a),za],[-3,hi(b),zb],[3,hi(b),zb],[3,hi(a),za],[[0,a*.82],[0,b*.82],[1,b*.82],[1,a*.82]])
    for s_ in (-1,1):
        q=[[s_*3,0,za],[s_*3,0,zb],[s_*3,hi(b),zb],[s_*3,hi(a),za]]; u=[[a*3%1,.84],[a*3%1+1/3,.84],[a*3%1+1/3,.98],[a*3%1,.98]]; quad(*(q if s_>0 else q[::-1]),u if s_>0 else u[::-1])
quad([3,0,4.5],[-3,0,4.5],[-3,1.75,4.5],[3,1.75,4.5],[[0,.84],[1,.84],[1,.98],[0,.98]]); P,N,C,U,I_=map(np.array,(P,N,C,U,I_)); f.mesh('ramp',[('Position','f4',P),('Normal','s1',np.c_[N,np.zeros(len(N))]),('Color','u1',C),('TexCoord0','f2',U)],I_)
if 'things' in WHAT:
    f.save(WORLD+'CityThings.apx'); print('things',f.size/1e6,'MB'); cells=[]
    font=lambda s: ImageFont.truetype(HOME+'Fonts/BarlowCondensed-BoldItalic.ttf',s)
    for n,_ in sorted(prop.items(),key=lambda x:x[1]):
        if n=='*ramp':
            p=Image.new('RGB',(1024,1024),(58,60,64)); d=ImageDraw.Draw(p); [d.line((x,190,x,1024),fill=(40,41,44),width=5) for x in range(0,1025,128)]
            for y in (900,700,500): d.polygon([(130,y),(512,y-190),(894,y),(894,y-90),(512,y-280),(130,y-90)],fill=(255,196,20))
            d.rectangle((0,0,1024,186),fill=(20,20,22)); [d.polygon([(x,186),(x+90,186),(x+180,0),(x+90,0)],fill=(255,196,20)) for x in range(-180,1024,180)]; a=np.array(p).astype(int); a+=(rng.normal(size=(1024,1024))*7).astype(int)[...,None]; cells.append(Image.fromarray(np.clip(a,0,255).astype(np.uint8)).resize((512,512),Image.LANCZOS)); continue
        p=tex(n,1024).convert('RGB')
        if 'NewspaperBox' in n:     # no real newspaper, no real makers' marks
            d=ImageDraw.Draw(p)
            for y in (18,358): d.rectangle((668,y,990,y+290),fill=(226,224,216)); d.text((690,y+8),'APEX CITY NEWS',font=font(52),fill=(20,20,22)); d.text((690,y+66),'FASTEST LAP IN TOWN',font=font(38),fill=(30,30,32)); d.rectangle((690,y+116,826,y+226),fill=(96,104,112)); [d.rectangle((842,y+118+k*15,966,y+122+k*15),fill=(120,118,112)) for k in range(11)]; [d.rectangle((690,y+238+k*14,966,y+242+k*14),fill=(120,118,112)) for k in range(3)]
            a=np.array(p); a[290:380,410:640]=a[290:380,360:361]; p=Image.fromarray(a)
        if 'AdsPillar' in n: d=ImageDraw.Draw(p); g=Image.linear_gradient('L').resize((514,660)); p.paste(Image.composite(Image.new('RGB',(514,660),(214,34,30)),Image.new('RGB',(514,660),(24,16,34)),g),(504,10)); d=ImageDraw.Draw(p); [ (d.text((760,120+k*216),'APEX',font=font(150),fill=(255,255,255),anchor='mm'),d.text((760,204+k*216),'DRIVE',font=font(60),fill=(255,210,30),anchor='mm')) for k in range(3)]
        if 'Mailbox' in n: pass
        cells.append(p.resize((512,512),Image.LANCZOS))
    rows=-(-len(cells)//8); print('layers of things',len(cells),rows); sheet(cells+[Image.new('RGB',(512,512),(90,90,90))]*(rows*8-len(cells)),8,rows,512,TEX+'sf_things.jpg'); json.dump(rows,open('rows.json','w'))
    leaf=[next(k for k in fs if k.endswith(e)) for e in ('SFTreeKeyakiTrunkDiffuse.png','SFTreekeyakiGreenLOD01Diffuse.png','SFTreekeyakiGreenLOD2Diffuse.png')]; cells=[]
    for k,n in enumerate(leaf):
        p=tex(n,1024).convert('RGBA'); a=np.array(p)
        if k==0: a[...,3]=255
        else:
            m=(a[...,3]>120).astype(np.uint8); _,lab=cv2.distanceTransformWithLabels(1-m,cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); ys,xs=np.nonzero(m); idx=np.zeros(lab.max()+1,int); idx[lab[ys,xs]]=np.arange(len(ys)); near=idx[lab]; a[...,:3]=a[ys[near],xs[near],:3]; rgb=a[...,:3].astype(float); g=rgb.mean(2,keepdims=True); rgb=(g+(rgb-g)*.92)*[.82,1.04,.95]; a[...,:3]=np.clip(rgb,0,255)
        cells.append(Image.fromarray(a))
    sheet(cells,1,3,1024,TEX+'sf_trees.png','RGBA')
pickle.dump(dict(T=dict(T_)),open('things.pkl','wb')); print({k:len(v) for k,v in T_.items()})
