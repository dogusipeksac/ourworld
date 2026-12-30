#!/usr/bin/env python3
"""compare.py <etiket>...: Logs/Perf/<etiket>/run_*.json sonuclarini senaryo basina ortanca ile yan yana yazar."""
import json,sys,glob,statistics as st
def g(d,p):
    for k in p.split('.'):
        d=d.get(k) if isinstance(d,dict) else None
    return d
K=['frameMs.avg','frameMs.p95','cpuWorkMs.median','cpuWorkMs.avg','cpuWorkMs.p95','framesOver100Ms','counters.setPassCalls.avg','counters.triangles.avg','counters.totalUsedMemoryBytes.avg','counters.gcAllocatedInFrameBytes.avg','sceneCountsEnd.activeRenderers','sceneCountsEnd.visibleRenderers','sceneCountsEnd.shadowCastingRenderers','sceneCountsEnd.uniqueMaterials','sceneCountsEnd.activeCanvases','sceneCountsEnd.activeAnimators']
D={}
for l in sys.argv[1:]:
    for f in sorted(glob.glob(f'Logs/Perf/{l}/run_*.json')):
        for s in json.load(open(f,encoding='utf-8-sig'))['scenarios']: D.setdefault(s['name'],{}).setdefault(l,[]).append(s)
for n,b in D.items():
    print('==',n,{l:[x.get('valid') or x.get('invalidReason') for x in v] for l,v in b.items()})
    for k in K:
        r=[]
        for l in sys.argv[1:]:
            v=[g(x,k) for x in b.get(l,[])]; v=[x for x in v if isinstance(x,(int,float))]; r.append(f'{st.median(v):>14.2f}' if v else f'{"-":>14}')
        print(f'  {k:42}',*r)
    for l in sys.argv[1:]:
        if b.get(l):
            lm=b[l][-1].get('loopMs') or []; lm=lm if isinstance(lm,list) else [dict(name=a,**c) for a,c in lm.items()]
            print('  ',l,'; '.join(f"{x.get('name')}={x.get('avgMs')}" for x in lm[:9]))
