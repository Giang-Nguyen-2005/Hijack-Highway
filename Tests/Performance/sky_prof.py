# python sky_prof.py <out>.prof.json <phases,comma separated> <lines>: time per function and phase, and what frames over 40 ms were doing
import json,sys,collections
P=json.load(open(sys.argv[1])); want=sys.argv[2].split(',') if len(sys.argv)>2 else None; top=int(sys.argv[3]) if len(sys.argv)>3 else 30
def short(n): return n.replace('_m','Â·').split('Â·')[0][:70] if len(n)>70 else n
agg={}
for ph,p in P:
    if want and ph not in want: continue
    N={n['id']:n for n in p['nodes']}; par={}
    for n in p['nodes']:
        for c in n.get('children',[]): par[c]=n['id']
    name=lambda i:N[i]['callFrame']['functionName'] or '(anon)'
    def stack(i):
        s=[]
        while i in par: s.append(name(i)); i=par[i]
        return s
    st={i:stack(i) for i in N}
    a=agg.setdefault(ph,dict(self=collections.Counter(),inc=collections.Counter(),busy=0,frames=0,long=[]))
    run=0; rc=collections.Counter()
    for i,d in zip(p['samples'],p['timeDeltas']):
        s=st[i]
        if not s or s[0] in('(idle)','(program)'):
            if run>0:
                if run>1500: a['frames']+=1
                if run>40000: a['long'].append((run/1000,rc))
            run=0; rc=collections.Counter(); continue
        a['busy']+=d; run+=d; a['self'][s[0]]+=d
        for f in set(s): a['inc'][f]+=d; rc[f]+=d
for ph,a in agg.items():
    f=max(1,a['frames']); print(f'\n### {ph} frames~{f} busy {a["busy"]/f/1000:.2f} ms/frame')
    print(' inclusive ms/frame'); [print(f'  {v/f/1000:6.3f} {k[:110]}') for k,v in a['inc'].most_common(top)]
    for ms,rc in a['long'][:4]:
        print(f' LONG {ms:.0f} ms:'); [print(f'   {v/1000:6.1f} {k[:120]}') for k,v in rc.most_common(75)]

