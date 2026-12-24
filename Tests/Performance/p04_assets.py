"""P04 source audit. Run from any folder with Python 3.10+. No Unity imports."""
from pathlib import Path
from collections import defaultdict, Counter
import hashlib, re, struct, csv
here = Path(__file__).resolve().parent
root = here.parents[1]/'Assets'/'Resources'
sizes, formats, groups = Counter(), Counter(), defaultdict(list)
textures = []
for f in sorted(root.rglob('*')):
    if not f.is_file() or f.suffix.lower()=='.meta': continue
    path=f.relative_to(root).as_posix()
    size=f.stat().st_size
    sizes[path.split('/')[0]] += size
    if f.suffix.lower() not in {'.png','.jpg','.jpeg','.tga','.psd','.webp'}: continue
    data=f.read_bytes()
    groups[hashlib.sha256(data).hexdigest()].append(path)
    w,h=struct.unpack('>II',data[16:24]) if data.startswith(b'\x89PNG') else (0,0)
    meta=Path(str(f)+'.meta')
    text=meta.read_text(encoding='utf-8-sig') if meta.exists() else ''
    def field(src,key,default='?'):
        m=re.search(r'(?m)^\s*'+key+r':\s*([^\s]+)',src)
        return m[1] if m else default
    platforms={field(b,'buildTarget'):b for b in re.split(r'(?m)^  - serializedVersion:',text)[1:]}
    android=platforms.get('Android','')
    override=field(android,'overridden','0')=='1'
    active=android if override else platforms.get('DefaultTexturePlatform','')
    fmt=field(active,'textureFormat')
    formats['Android '+fmt if override else 'default '+fmt]+=1
    textures.append((path,size,w,h,int(override),fmt,field(active,'maxTextureSize',field(text,'maxTextureSize')),field(text,'isReadable'),field(text,'enableMipMap')))
dups=[g for g in groups.values() if len(g)>1]
print('MiB',round(sum(sizes.values())/2**20,2),[(k,round(v/2**20,2)) for k,v in sizes.most_common(9)])
print(len(textures),'textures',formats,'readable',sum(r[-2]=='1' for r in textures),'large',sum(max(r[2:4])>=2048 for r in textures))
print('duplicate groups',len(dups),'extra source bytes',sum((len(g)-1)*(root/g[0]).stat().st_size for g in dups))
for g in sorted(dups,key=lambda g:-(root/g[0]).stat().st_size)[:4]: print(g[:3])
for t in sorted(textures,key=lambda t:-t[2]*t[3])[:5]: print(t)
ids={path:i for i,g in enumerate(dups,1) for path in g}
with (here/'P04-textures.csv').open('w',encoding='utf-8-sig',newline='') as out:
    writer=csv.writer(out)
    writer.writerow('path source_bytes png_width png_height android_override format_id max_size readable mipmaps duplicate_group'.split())
    for row in textures: writer.writerow((*row,ids.get(row[0],'')))

