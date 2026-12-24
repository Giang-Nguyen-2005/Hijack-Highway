"""Read P04 probes. Pass the folder containing the captured .bin files."""
from pathlib import Path
import struct, sys, math, collections
fmt=struct.Struct('<8i3f6i')
Row=collections.namedtuple('Row','frame scene state tier fps zone flags gc ms cpu gpu alloc draws batches tris kb objects')

def string(f):
    n=0
    for shift in range(0,35,7):
        b=f.read(1)[0]
        n|=(b&127)<<shift
        if b<128: return f.read(n).decode()
    raise ValueError('Invalid string')

def quant(vals,q=.95):
    return round(vals[math.ceil(len(vals)*q)-1],2) if vals else 'NA'

def stats(rows):
    v=sorted(r.ms for r in rows if r.ms>0)
    if not v: return 'no complete frames'
    out=[f'n={len(v)}',f's={sum(v)/1000:.1f}',f'fps={1000*len(v)/sum(v):.2f}',
         'p50/95/99='+ '/'.join(str(quant(v,q)) for q in (.5,.95,.99)),
         f'peakMs={max(v):.2f}',f'>50ms={sum(x>50 for x in v)}']
    for key in ('cpu','gpu','draws','batches','tris','alloc','kb','objects'):
        a=sorted(x for r in rows if (x:=getattr(r,key))>0 or (key=='alloc' and x==0))
        peak=key in ('kb','objects')
        out.append(key+('Peak=' if peak else '95=')+str(quant(a,1 if peak else .95)))
        if key in ('cpu','gpu','draws','alloc'): out.append(key+'Samples='+str(len(a)))
        if key=='alloc' and a: out.append(f'allocMean={sum(a)/len(a):.1f}')
    return ' '.join(out)

def report(path):
    with path.open('rb') as f:
        if string(f)!='HH04': raise ValueError('not P04')
        model=string(f)
        playing,n=struct.unpack('<ii',f.read(8))
        data=f.read()
    if len(data)!=fmt.size*n: raise ValueError('incomplete file')
    rows=[Row(*r) for r in fmt.iter_unpack(data)]
    print('\n',path.name,model,'GC0 delta',rows[-1].gc-rows[0].gc)
    buckets=collections.defaultdict(list)
    for r in rows:
        if r.ms>0: buckets[(r.state==playing,r.tier,r.fps)].append(r)
    for (game,tier,target),items in buckets.items():
        print('drive' if game else 'other','tier',tier,'target',target,stats(items))
    for bit,label in [(1,'swing'),(2,'zone'),(4,'photo'),(8,'retry')]:
        events=[i for i,r in enumerate(rows) if r.flags&bit]
        print(label,len(events))
        for j,i in enumerate(events[:10]):
            # Include neighbouring frames because render counters can lag.
            print(label,j+1,'scene',rows[i].scene,'frame',rows[i].frame,
                  stats(rows[max(0,i-2):i+13]))
    for scene in sorted({r.scene for r in rows}):
        chunk=[r for r in rows if r.scene==scene]
        print('scene',scene,'last 60 frames',stats(chunk[-60:]))

if __name__=='__main__':
    folder=Path(sys.argv[1]) if len(sys.argv)>1 else Path.cwd()
    files=sorted(folder.glob('P04-*.bin')) if folder.is_dir() else [folder]
    if not files: sys.exit('No P04-*.bin captures found')
    for path in files:
        try: report(path)
        except (OSError, ValueError, IndexError, struct.error) as e: print('Skipped',path,e)

