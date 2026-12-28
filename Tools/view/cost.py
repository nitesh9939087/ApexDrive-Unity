"""What a pixel costs on a phone, roughly, for each shader: steps of arithmetic (a half number counts half, phones do two of them at once) and pictures read.
    python3 cost.py [OTHER/Assets/ApexDrive]      now, and beside it another state of the game
Each pair: what every pixel pays / with everything that only some pixels need. MORE=Road tells which steps. Good for comparing, not for milliseconds.
"""
import sys,re,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import view, collections
SH='''#ifndef VIEW_SHADOWS
#define VIEW_SHADOWS
Texture2D _Map; SamplerComparisonState sampler_Map; float4x4 _MainLightWorldToShadow[5]; float4 _CascadeShadowSplitSpheres0,_CascadeShadowSplitSpheres1,_CascadeShadowSplitSpheres2,_CascadeShadowSplitSpheres3,_CascadeShadowSplitSphereRadii; float4 _Off0,_Off1; float4 _Par;
float4 TransformWorldToShadowCoord(float3 w){ float3 a=w-_CascadeShadowSplitSpheres0.xyz,b=w-_CascadeShadowSplitSpheres1.xyz,c=w-_CascadeShadowSplitSpheres2.xyz,d=w-_CascadeShadowSplitSpheres3.xyz; float4 q=float4(dot(a,a),dot(b,b),dot(c,c),dot(d,d)); half4 k=half4(q<_CascadeShadowSplitSphereRadii); k.yzw=saturate(k.yzw-k.xyz); int i=(int)(4.0-dot(k,half4(4,3,2,1))); return float4(mul(_MainLightWorldToShadow[i],float4(w,1)).xyz,0); }
half MainLightRealtimeShadow(float4 c){ half4 s; s.x=_Map.SampleCmpLevelZero(sampler_Map,c.xy+_Off0.xy,c.z); s.y=_Map.SampleCmpLevelZero(sampler_Map,c.xy+_Off0.zw,c.z); s.z=_Map.SampleCmpLevelZero(sampler_Map,c.xy+_Off1.xy,c.z); s.w=_Map.SampleCmpLevelZero(sampler_Map,c.xy+_Off1.zw,c.z); half a=dot(s,half4(.25,.25,.25,.25)); a=lerp(1.0,a,_Par.x); return c.z<=0||c.z>=1?1.0:a; }
float GetMainLightShadowFade(float3 w){ float3 d=w-_WorldSpaceCameraPos; return saturate(dot(d,d)*_Par.z+_Par.w); }
float3 ApplyShadowBias(float3 p, float3 n, float3 l) { return p; }
float4 ApplyShadowClamping(float4 p) { return p; }
#endif
'''
SKIES=dict(day='float4(0.01,0,0,1)',night='float4(0.01,1,0,3)',rain='float4(0.01,0,0.8,1.5)')
def cost(n,defs=(),sky='day',root=None,show=False,fine=1,speed='0.0'):
    if root: view.ROOT=root
    text,_=view.source(n,'Forward'); t=''.join(f'#define {d} 1\n' for d in defs)+'#define _MAIN_LIGHT_SHADOWS_CASCADE 1\n#define MAIN_LIGHT_CALCULATE_SHADOWS 1\n'+view.included(re.sub(r'^\s*#pragma.*$','',text,flags=re.M))
    t=t.replace('#define half float\n','#define half min16float\n').replace('#define half2 float2','#define half2 min16float2').replace('#define half3 float3','#define half3 min16float3').replace('#define half4 float4','#define half4 min16float4')
    a=t.index('#ifndef VIEW_SHADOWS'); b=t.index('#endif',t.index('ApplyShadowClamping'))+6; t=t[:a]+SH+t[b:]
    t=re.sub(r'\bfloat4 _ApexMood;',f'static const float4 _ApexMood={SKIES[sky]};',t); t=re.sub(r'\bfloat4 _ApexTime;',f'static const float4 _ApexTime=float4(1,1,{speed},{speed});',t); t=re.sub(r'\bfloat _ApexFine;',f'static const float _ApexFine={fine};',t)
    base=f'{view.TMP}/{os.getpid()}c'; open(base+'.hlsl','w').write(t); r={}
    for stage in ('vert','frag'):
        view.run(['glslangValidator','-D','-V','--auto-map-bindings','--auto-map-locations','-e',stage,'-S',stage,base+'.hlsl','-o',base+'.spv'],n); view.run(['spirv-opt','--target-env=vulkan1.1','-O','--relax-float-ops' if False else '-O',base+'.spv','-o',base+'.spv'],n); s=view.run(['spirv-dis','--no-indent',base+'.spv'],n)
        sure=[0,0]; size={}; soft=set(re.findall(r'OpDecorate (%\S+) RelaxedPrecision',s)); w=0; reads=0; full=collections.Counter(); kind=collections.Counter()
        for m in re.finditer(r'(%\S+) = OpType(\w+)(.*)',s):
            k=m.group(2); size[m.group(1)]={'Float':1,'Int':1,'Bool':1}.get(k,0)
            if k=='Vector': size[m.group(1)]=int(m.group(3).split()[-1])
        ends=[]; pend=None
        for l in s.split('\n'):
            if l.startswith('OpSelectionMerge') or l.startswith('OpLoopMerge'): pend=l.split()[1]
            elif pend and l.startswith(('OpBranchConditional','OpSwitch')): ends.append(pend); pend=None
            z=re.match(r'(%\S+) = OpLabel',l)
            while z and z.group(1) in ends: ends=ends[:ends.index(z.group(1))]
            m=re.match(r'(%\S+) = Op(\w+) (%\S+) ?(.*)',l)
            if not m: continue
            i,op,ty,rest=m.groups(); c=size.get(ty,1); h=.5 if i in soft else 1.
            if op.startswith('ImageS') : reads+=1; sure[1]+=not ends; continue
            if op in('FAdd','FSub','FMul','FNegate','VectorTimesScalar','IAdd','ISub','IMul','Select') : q=c*h*(.7 if op!='Select' else .5)
            elif op=='FDiv': q=c*h*2
            elif op.startswith(('FOrd','FUn','S','U','Log','Any','All','Convert','I')): q=c*h*.5
            elif op=='Dot': q=3*h*.8
            elif op.startswith('Matrix'): q=12*h*.8
            elif op.startswith('DP'): q=c*h
            elif op=='ExtInst':
                f=rest.split()[1]; q=c*h*{'Exp2':3,'Exp':4,'Log2':3,'Pow':7,'Sqrt':2,'InverseSqrt':2,'Sin':4,'Cos':4,'Normalize':4,'Length':4,'FMix':1.5,'SmoothStep':4,'Reflect':4,'Floor':.5,'Fract':1,'FClamp':1,'NClamp':1,'Step':1}.get(f,1.)
            else: continue
            w+=q; kind['half' if h<1 else 'full']+=q
            if not ends: sure[0]+=q; full[(op if op!='ExtInst' else rest.split()[1],'half' if h<1 else 'full')]+=q
        r[stage]=(round(w),reads,round(sure[0]),sure[1],full,dict((k,round(v)) for k,v in kind.items()))
    return r
if __name__=='__main__':
    roots=[None]+sys.argv[1:]
    for root in roots:
        print(root or 'now')
        for n,d in (('Road',()),('Road',('APEX_MARKS',)),('Racer',()),('Rival',()),('Car',()),('Side',()),('Ground',()),('Town',()),('Coast',()),('Stands',()),('Plants',()),('Sea',())):
            q=[cost(n,d,s,root) for s in ('day','night','rain')]; print(f"{n+' '+' '.join(d):18}",'  '.join(f"{s} {x['frag'][2]:4}/{x['frag'][0]:4} +{x['frag'][3]:2}/{x['frag'][1]:2}p" for s,x in zip(('day','night','rain'),q)),q[0]['frag'][5])
            if os.environ.get('MORE')==n: print(q[0]['frag'][4].most_common(24))
