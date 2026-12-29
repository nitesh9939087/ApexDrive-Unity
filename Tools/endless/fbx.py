"""Reads the shapes of a binary FBX file: corners, faces, directions, places in the picture."""
import struct, zlib, sys, numpy as np
def load(path):
    b=open(path,'rb').read(); assert b[:18]==b'Kaydara FBX Binary', path; ver=struct.unpack('<I',b[23:27])[0]; wide=ver>=7500
    def prop(p):
        t=chr(b[p]); p+=1
        if t in 'YCIFDL': f={'Y':'<h','C':'<b','I':'<i','F':'<f','D':'<d','L':'<q'}[t]; n=struct.calcsize(f); return struct.unpack(f,b[p:p+n])[0],p+n
        if t in 'fdlib':
            n,enc,size=struct.unpack('<III',b[p:p+12]); p+=12; raw=b[p:p+size]; p+=size
            if enc: raw=zlib.decompress(raw)
            return np.frombuffer(raw,{'f':'<f4','d':'<f8','l':'<i8','i':'<i4','b':'i1'}[t],n),p
        n=struct.unpack('<I',b[p:p+4])[0]; return b[p+4:p+4+n],p+4+n
    def node(p):
        if wide: end,n,_=struct.unpack('<QQQ',b[p:p+24]); p+=24
        else: end,n,_=struct.unpack('<III',b[p:p+12]); p+=12
        l=b[p]; name=b[p+1:p+1+l].decode(); p+=1+l
        if end==0: return None,p
        props=[]
        for _ in range(n): v,p=prop(p); props.append(v)
        kids=[]
        while p<end:
            k,p=node(p)
            if k is None: break
            kids.append(k)
        return (name,props,kids),end
    p=27; out=[]
    while p<len(b)-160:
        k,p=node(p)
        if k is None: break
        out.append(k)
    return out,ver
def kid(n,name): return next((k for k in n[2] if k[0]==name),None)
def kids(n,name): return [k for k in n[2] if k[0]==name]
def shapes(path):
    tree,ver=load(path); objs=next(k for k in tree if k[0]=='Objects'); res=[]
    for g in kids(objs,'Geometry'):
        v=kid(g,'Vertices')
        if v is None: continue
        v=v[1][0].reshape(-1,3); idx=kid(g,'PolygonVertexIndex')[1][0]; polys=[]; cur=[]
        for k,i in enumerate(idx):
            if i<0: cur.append((~i,k)); polys.append(cur); cur=[]
            else: cur.append((i,k))
        def layer(name,data,index,dim):
            l=kid(g,name)
            if l is None: return None
            d=kid(l,data)[1][0].reshape(-1,dim); m=kid(l,'MappingInformationType')[1][0].decode(); ix=kid(l,index); return d,m,ix[1][0] if ix else None
        res.append((g[1][1].split(b'\0')[0].decode(),v,polys,layer('LayerElementNormal','Normals','NormalsIndex',3),layer('LayerElementUV','UV','UVIndex',2)))
    models=[(m[1][1].split(b'\0')[0].decode(),{q[1][0].decode():q[1][4:] for q in kids(kid(m,'Properties70'),'P')}) for m in kids(objs,'Model') if kid(m,'Properties70')]
    up=[ (q[1][0].decode(),q[1][4:]) for k in tree if k[0]=='GlobalSettings' for q in kids(kid(k,'Properties70'),'P') if q[1][0].decode() in('UpAxis','UnitScaleFactor','FrontAxis','CoordAxis')]
    return res,models,up
if __name__=='__main__':
    for f in sys.argv[1:]:
        r,m,u=shapes(f); print(f.split('/')[-1],u,[ (a,{k:v for k,v in b.items() if k in('Lcl Translation','Lcl Rotation','Lcl Scaling','PreRotation')}) for a,b in m][:4])
        for n,v,p,no,uv in r: print('   ',n,len(v),'corners',len(p),'faces, tris',sum(len(q)-2 for q in p),'box',v.min(0).round(2),v.max(0).round(2),'uv',None if uv is None else (uv[1],uv[0].min(0).round(2),uv[0].max(0).round(2)))
