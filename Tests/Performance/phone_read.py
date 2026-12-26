# Sums up what a phone sent: python -I phone_read.py <log>
import sys,json,collections
rows=[]
for l in open(sys.argv[1],encoding='utf8'):
    try: rows.append(json.loads(l.split(' ',1)[1]))
    except (ValueError,IndexError): pass
# A line whose receipt got lost was sent twice.
runs=collections.OrderedDict(); seen=set()
for r in rows:
    key=(r['id'],r['s'],r['k'],r.get('ms'))
    if key in seen: continue
    seen.add(key); runs.setdefault(r['id'],[]).append(r)
for i,run in runs.items():
    op=next((r for r in run if r['k']=='open'),{}); f=[r for r in run if r['k']=='fps']; h=[r for r in run if r['k']=='hitch']
    if not f: continue
    print(f"== {i} {op.get('device','')} {op.get('screen','')} target {op.get('target')} | {f[-1]['s']-f[0]['s']:.0f} s, {f[-1]['m']} m")
    by=collections.OrderedDict()
    for r in f: by.setdefault(r['in'],[]).append(r)
    print(f"{'part':16}{'sec':>5}{'fps':>6}{'p50':>6}{'p95':>6}{'p99':>6}{'max':>6}{'>20':>6}{'>34':>5}{'>50':>5}{'cpu':>6}{'gpu':>6}{'rt':>6}")
    def line(n,q):
        fr=sum(r['n'] for r in q); ms=sum(r['n']*1000/r['fps'] for r in q if r['fps']); a=lambda k:sum(r[k]*r['n'] for r in q)/fr
        print(f"{n:16}{ms/1000:5.0f}{1000*fr/ms:6.1f}{a('p50'):6.1f}{a('p95'):6.1f}{a('p99'):6.1f}{max(r['max'] for r in q):6.0f}{sum(r['o20'] for r in q)/fr*100:5.1f}%{sum(r['o34'] for r in q):5}{sum(r['o50'] for r in q):5}{a('cpu'):6.1f}{a('gpu'):6.1f}{a('rt'):6.1f}")
    for n,q in by.items(): line(n,q)
    line('ALL',f)
    print('over time (each minute): fps, over 34 ms, memory MB, heat 0-3, battery %')
    t0=f[0]['s']
    for m in range(int((f[-1]['s']-t0)//60)+1):
        q=[r for r in f if m*60<=r['s']-t0<m*60+60]
        if q: fr=sum(r['n'] for r in q); ms=sum(r['n']*1000/r['fps'] for r in q if r['fps']); print(f"  {m:2} {1000*fr/ms:5.1f} {sum(r['o34'] for r in q):4} {q[-1]['mem']:5} {q[-1]['heat']:3} {q[-1]['batt']:4} {'low power' if q[-1]['low']==1 else ''} q{q[-1]['q']} scale {q[-1]['scale']}")
    print('hitches',len(h)); 
    for r in sorted(h,key=lambda r:-r['ms'])[:14]: print(f"  {r['s']:7.1f}s {r['ms']:6.0f} ms in {r['in']}->{r['next']} after {r['after']} s cpu {r['cpu']} gpu {r['gpu']} gc {r['gc']} z {r['z']}")
