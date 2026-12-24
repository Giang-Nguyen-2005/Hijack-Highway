"""P05: conservative source review, no writes to Assets. Run from project root."""
from pathlib import Path
import re,csv,hashlib,collections
A=Path("Assets")
assert (A/"Scenes/SampleScene.unity").exists()
out=Path(__file__).resolve().parent
files=sorted(p for p in A.rglob('*') if p.is_file())
guids={}
refs=collections.defaultdict(set)
unread=[]
guidpat=re.compile(rb'\bguid:\s*([0-9a-f]{32})\b')
scripts=[]
for f in files+sorted(Path('ProjectSettings').glob('*.asset')):
    if f.suffix=='.cs':
        scripts.append(f.read_text('utf-8-sig',errors='replace'))
    if f.suffix not in {'.meta','.anim','.controller','.mat','.prefab','.asset','.unity','.overrideController','.playable','.spriteatlas','.shadergraph','.uxml','.renderTexture','.mask','.guiskin','.vfx','.fontsettings','.physicMaterial','.lighting','.preset','.mixer','.shader','.shadervariants','.inputactions','.cs','.json','.asmdef'}:continue
    b=f.read_bytes()
    if b'\0' in b[:1024]:
        unread.append(f.as_posix())
        continue
    if f.suffix=='.meta':
        f=f.with_suffix('')
        match=re.search(rb'(?m)^guid: ([a-f0-9]{32})',b)
        if match:guids[f]=match[1]
    for key in guidpat.findall(b):
        if key!=guids.get(f):refs[key].add(f)
code='\n'.join(scripts).lower()
rows=[]
sizes=collections.Counter()
dups=collections.defaultdict(list)
for f in files:
    if f.suffix=='.meta':continue
    size=f.stat().st_size
    sizes[f.parts[1]]+=size
    if size>=1024 and f.suffix.lower() in ('.png','.jpg','.jpeg','.tga','.wav','.ogg','.mp3','.fbx','.obj','.ttf','.psd','.otf'):
        dups[hashlib.sha256(f.read_bytes()).hexdigest()].append(f)
    if 'Resources' not in f.parts:continue
    path=f.as_posix().split('/Resources/',1)[1].rsplit('.',1)[0]
    refsTo=refs[guids[f]] if f in guids else None
    rows.append((f.as_posix(),size,len(refsTo) if refsTo!=None else -1,int(path.lower() in code),int(f.stem.lower() in code),';'.join(sorted(p.as_posix() for p in (refsTo or [])))))
def write(name,head,it):
    with (out/name).open('w',encoding='utf-8-sig',newline='') as stream:
        w=csv.writer(stream)
        w.writerow(head.split())
        w.writerows(it)
write('P05-resources.csv','path bytes guid_sources path_in_code stem_in_code sources',rows)
pairs=[(i,p.stat().st_size,p.as_posix(),len(refs.get(guids.get(p),[]))) for i,g in enumerate((g for g in dups.values() if len(g)>1),1) for p in g]
write('P05-duplicates.csv','group bytes path guid_sources',pairs)
print('assets',sum(sizes.values()),'resources',len(rows),sum(r[1] for r in rows),'missing_meta',sum(r[2]<0 for r in rows),'binary',len(unread),unread[:5])
print('duplicates',len(pairs),len(set(r[0] for r in pairs)))

# Reference graph is an upper bound on possible removals; retain Editor tooling and all client content.
byid={v:k for k,v in guids.items()}
edges=collections.defaultdict(set)
for gid,sources in refs.items():
    if gid in byid:
        for src in sources: edges[src].add(byid[gid])
roots={p for p in files if 'Resources' in p.parts or 'StreamingAssets' in p.parts or p.suffix=='.cs'}
roots.update(Path('ProjectSettings').glob('*.asset'))
roots.add(Path("Assets/Scenes/SampleScene.unity"))
seen=set(roots)
todo=list(roots)
while todo:
    for child in edges[todo.pop()]:
        if child not in seen:
            todo.append(child)
            seen.add(child)
outside=sorted(((p.stat().st_size,p.as_posix()) for p in files if p not in seen and p.suffix!='.meta' and p.stat().st_size>=256*1024),reverse=True)
write('P05-review.csv','source_bytes outside_static_graph_review_only',outside)
print('outside graph >=256KiB',len(outside),sum(x[0] for x in outside))
print(*outside[:8],sep='\n')

