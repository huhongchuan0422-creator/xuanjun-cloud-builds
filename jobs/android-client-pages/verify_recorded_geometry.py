"""Read previously captured synthetic frames. Do not change or sign off the original result."""
import hashlib,json,os,struct
from pathlib import Path
from scroll_metrics import row_minima,fits_bounds,return_checks
from android_pages import validate_failure_reporting
if os.getenv("RUNNER_ENVIRONMENT")!="github-hosted":raise SystemExit("Cloud runner required")
validate_failure_reporting()
root=Path("evidence/native-ui/52459788112/general")
info=json.loads((root/"index.json").read_text())
assert info["revision"]=="454cc189d62021e9ffa192b9b1bf071d7eca34a8"
assert info["archiveSHA"]=="ecabb7b4b36b803d2bb86d593c5e48a61dbc4d859fe6010c70b41181f2994dda"
source=Path("clients/general-android/WorkspacePages.java").read_text()
assert "Math.max(.82f,Math.min(1.08f,a.getResources().getConfiguration().screenWidthDp/390f))" in source
assert "Math.round(n*scale()*a.getResources().getDisplayMetrics().density)" in source
assert "recordHeight(label,20)" in source and "recordHeight(value,25)" in source
frames={r["file"]:r for r in info["frames"]}
checks=[]
for width in (320,390):
    floors=row_minima(width)
    assert floors==((16,21) if width==320 else (20,25))
    for route in ("benefits","invite","share-records"):
        name=f"{route}-{width}"
        def read(suffix):
            key=f"{name}-{suffix}.png"
            item=frames[key]
            image=(root/key).read_bytes()
            assert len(image)==item["bytes"] and hashlib.sha256(image).hexdigest()==item["sha256"]==item["route"]["sha256"]
            assert struct.unpack(">II",image[16:24])==(width,844)
            assert item["route"]["case"]==name and item["route"]["frame"]==key
            if width==320:assert item["route"]["caseState"]=="incomplete" and item["route"]["originalIssues"]==["last-row"]
            else:assert item["route"]["caseState"]=="recorded"
            return item["route"]
        first,last,back,tab=map(read,("top","after-scroll","back","returned"))
        start,end=first["geometry"],last["geometry"]
        assert last["stableSwipes"]>=2 and last["actualScroll"] and end["rowsSha256"]!=start["rowsSha256"]
        assert back["sameAsBeforeLeaving"] and tab["sameAsEntry"] and not tab["sameAsEnd"]
        assert all(return_checks(start,end,back["geometry"],tab["geometry"]).values())
        title,label,value=(end[key] for key in ("lastTitle","lastLabel","lastValue"))
        a,b=end["contentTop"],end["contentBottom"]
        assert fits_bounds(title,label,value,a,b,width)
        assert not fits_bounds(title,label,[*value[:3],value[1]+floors[1]-1],a,b,width)
        assert not fits_bounds(title,[*label[:3],label[1]+floors[0]-1],value,a,b,width)
        assert not fits_bounds(title,label,value,a,value[3],width)
        assert not fits_bounds(title,label,None,a,b,width)
        rec=dict(case=name,originalCaseState=last["caseState"],heights=[label[3]-label[1],value[3]-value[1]],
                 minimum=floors,freeSpace=b-value[3],backToEnd=True,tabToTop=True,negativeCases=4)
        print("ROW_GEOMETRY",json.dumps(rec))
        checks.append(rec)
receipt=dict(scope="existing frames and recorded bounds only, no device acceptance",source=info["source"],
             correction=os.environ["GITHUB_SHA"],cases=checks)
Path(os.environ["RUNNER_TEMP"],"geometry.json").write_text(json.dumps(receipt,indent=2))
