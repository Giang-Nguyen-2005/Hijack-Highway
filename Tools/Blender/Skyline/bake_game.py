from pathlib import Path
import struct,json
root=Path(__file__).resolve().parent
out=root.parents[2]/'Assets/Resources/Grapple/Skyline'
out.mkdir(exist_ok=True)
for name,meta in json.loads((root/'manifest.json').read_text()).items():
 parts=json.loads((root/(name+'.json')).read_text())
 static=[] if name=='Courier' else [parts.pop(0)]
 with (out/(name+'.bytes')).open('wb') as f:
  def put(fmt,*values): f.write(struct.pack('<'+fmt,*values))
  def geometry(nodes):
   v=[];t=[]
   for bone,node in enumerate(nodes):
    table={}
    for tri in node['t']:
     for i in tri[:3]:
      x,y,z=node['v'][i]
      point=(x,z,y,*tri[3],bone)
      if point not in table:
       table[point]=len(v);v.append(point)
      t.append(table[point])
   put('ii',len(v),len(t))
   for a in v:put('fffBBBB',*a)
   put(str(len(t))+'H',*t)
  geometry(static);geometry(parts)
  put('ii',len(parts),next(i for i,p in enumerate(parts) if p['name']==meta['anchor']))
  for p in parts:
   for pose in p['poses']:
    for row in (0,2,1):put('4f',*(pose[row][col] for col in (0,2,1,3)))

