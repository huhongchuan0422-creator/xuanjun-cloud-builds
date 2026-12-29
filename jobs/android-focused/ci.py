import json,hashlib,urllib.request,io
from PIL import Image,ImageChops
from pathlib import Path
root=Path("evidence/android-content-1d2bc9fe")
sha=lambda b:hashlib.sha256(b).hexdigest()
data=(root/"index.json").read_bytes()
assert sha(data)=="154da06bbe62fa8bd015f9a4f916b83828fd35f5d99f2606dd41c17a8cded178"
images={}
main="18177968775"
accounts={"18177248476","18178492306"}
targets="empty-home overview packages withdraw-income withdraw account".split()
for run,art,n,w,h,s,size in json.loads(data):
    key=n[:-4]
    if not (art in accounts or art==main and key in targets or art=="18176959016" and key in ["profile","password"]):continue
    assert str(run)==("52599787151" if art in accounts else "52599377517")
    p=root/art/n
    assert sha(p.read_bytes())==s and p.stat().st_size==size
    im=Image.open(p).convert("RGB")
    assert im.size==(w,h)==(780,1688)
    assert len(im.getcolors(2048) or range(2049))>50
    images[art,key]=im
    print("verified",art,key,w,h)
def diff(a,b,label):
    d=ImageChops.difference(a,b)
    print(label,d.getbbox(),sum(1 for p in d.getdata() if max(p)>10))
for a in sorted(accounts):
    ref=images[a,"login"]
    for (art,k),i in images.items():
        if art==a and k!="login":diff(ref,i,a+" "+k)
assert len(images)==19
for k in targets[:-1]:
    art="18171840425" if k=="empty-home" else "18170777176"
    url="https://raw.githubusercontent.com/huhongchuan0422-creator/xuanjun-cloud-builds/2413266e2285930132819465c41f5fa962ea4fcc/evidence/android-client-390/"+art+"/"+k+".png"
    old=Image.open(io.BytesIO(urllib.request.urlopen(url,timeout=20).read())).convert("RGB")
    diff(old,images[main,k],k)
