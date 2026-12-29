from pathlib import Path
from PIL import Image,ImageChops
from collections import Counter
import hashlib,json
def collect(root,pin=None):
 d=Path('evidence')/root
 m=(d/'index.json').read_bytes()
 if pin:assert hashlib.sha256(m).hexdigest()==pin
 out={}
 for run,asset,file,w,h,digest,size in json.loads(m):
  name=Path(file).name
  if name not in ['822-'+k+'.png' for k in ('company','staff','help')] and not file.startswith('windows-wallet-six/evidence/'):continue
  if pin: assert str(run)=='52602855855' and str(asset)=='18179506672'
  p=d/asset/file
  assert p.stat().st_size==size and hashlib.sha256(p.read_bytes()).hexdigest()==digest
  im=Image.open(p).convert('RGB')
  assert im.size==(w,h) and name not in out
  out[name]=im
 return out
a=collect('installed-windows-196-157')
b=collect('windows-197-continuity','b14f963c6a6a52ca27003e5cb6bbea3da3d2c4d5f40291024ef28c5bc5be5c4b')
for k in ['822-company.png','822-help.png','822-staff.png']:
 old,new=a[k],b[k]
 box=ImageChops.difference(old,new).getbbox()
 print(k,box,'old->new',Counter((u,v) for u,v in zip(old.getdata(),new.getdata()) if u!=v).most_common(3))
 for im in (old,new):
  crop=im.crop(box)
  print('foreground',sum(1 for r,g,b0 in crop.getdata() if b0-r>80),'colors',Counter(crop.getdata()).most_common(3))
assert len(b)==27
for k in ['maintenance','seats','patent','copyright','trademark','geo']:
 before,overlay,dialog,after=[b[k+'-'+s+'.png'] for s in ('before','overlay','dialog','returned')]
 assert before.size==after.size==overlay.size and dialog.width==500
 assert ImageChops.difference(before,overlay).getbbox()
 print(k,'modal',dialog.size,'return-diff',ImageChops.difference(before,after).getbbox())
