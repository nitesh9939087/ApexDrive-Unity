import pickle,os,sys
from load import *
from PIL import Image, ImageDraw
d=pickle.load(open('houses.pkl','rb')); L=sorted(d['layer'].items(),key=lambda x:x[1]); fs={f[:f.rfind('.')]:f for f in os.listdir('/tmp/sf/tex')}
mi={}
for i,q in d['LAYER'].items(): mi.setdefault(q,matinfo(i))
def pic(n,s=512):
    f=fs.get(n); return Image.open('/tmp/sf/tex/'+f).resize((s,s),Image.LANCZOS) if f else None
def mask(q):
    m=mi[q]; n=m['name'].lower(); n0=L[q][0].split('__')[-1]
    if not any(k in n for k in('window','door','highrise','mosconewest','moscone03','metreon')) or 'wall' in n: return None,'-'
    p=pic(L[q][0]); a=np.array(p.getchannel('A'),float)/255 if p.mode=='RGBA' else None; rgb=np.array(p.convert('RGB'),float)/255
    e=[v for k,v in m['tex'].items() if 'miss' in k]; em=None
    for x in [L[q][0].replace('Diffuse',s) for s in('EmissionOn','Emissionon','Emission_On','EmissionON','Emission')]+e:
        if x in fs: em=np.array(pic(x).convert('L'),float)/255; break
        y=[k for k in fs if k.split('__')[-1].lower()==x.split('__')[-1].lower()]
        if y: em=np.array(pic(y[0]).convert('L'),float)/255; break
    if a is not None and a.min()<.3 and .04<(a>.5).mean()<.97: return a,'A'
    if em is not None and em.max()>.1: return np.clip(em/np.quantile(em,.98)*1.6,0,1),'E'
    return None,'?'
if __name__=='__main__':
    S=190;k=10; im=Image.new('RGB',(k*S,6*(S+13)),(40,40,40)); dr=ImageDraw.Draw(im); w=0
    for q in range(len(L)):
        m,t=mask(q)
        if t=='-': continue
        x=(np.array(pic(L[q][0]).convert('RGB').resize((S,S)))*(.35 if m is None else .25+.75*np.array(Image.fromarray((m*255).astype(np.uint8)).resize((S,S)),float)[...,None]/255)).astype(np.uint8)
        im.paste(Image.fromarray(x),(w%k*S,w//k*(S+13)+13)); dr.text((w%k*S,w//k*(S+13)+1),f'{q} {t} {mi[q]["name"][:22]} {0 if m is None else m.mean():.2f}',fill=(255,255,0)); w+=1
    im.save('gl.jpg',quality=85)
