"""Inspect the original native wallet views on an offline throwaway emulator."""
import hashlib,os,re,struct,subprocess,time

def check_wallet(device,shell,open_page,focused,nodes,geometry,journal,report,out,general,dp,scale):
    case="money-%d-%d"%(dp,scale)
    width,height=dp*scale,844*scale
    shell("wm","density",str(160*scale))
    geometry(device,width,height)
    density=shell("wm","density")
    if not re.search(r"(?:Override|Physical) density: "+str(160*scale)+r"\s*$",density.strip()):
        raise RuntimeError("Density did not settle")
    journal[case].update(size=[width,height],density=160*scale)
    def rect(node):
        box=list(map(int,re.findall(r"-?\d+",node.get("bounds",""))))
        if len(box)!=4 or not (0<=box[0]<box[2]<=width and 0<=box[1]<box[3]<=height):
            raise RuntimeError("View outside app bounds")
        return box
    def label(node,s):
        return s in (node.get("text"),node.get("content-desc"))
    def capture(suffix,values,markers=()):
        time.sleep(.55)
        screen=nodes()
        focused()
        data=device("exec-out","screencap","-p",stdout=subprocess.PIPE,timeout=20).stdout
        focused()
        if not data.startswith(b"\x89PNG") or struct.unpack(">II",data[16:24])!=(width,height):
            raise RuntimeError("Display changed")
        name=case+"-"+suffix
        file=out/(name+".png")
        file.write_bytes(data)
        rec=journal[name]=dict(case=case,caseState="incomplete",frame=file.name,
            entry="isolated native view",sha256=hashlib.sha256(data).hexdigest())
        report()
        for marker in markers:
            if not any(label(n,marker) for n in screen):raise RuntimeError(suffix+": missing "+marker)
        boxes=[]
        seen=set()
        for value in values:
            match=next((n for n in screen if n not in seen and n.get("text")==value),None)
            if match is None:raise RuntimeError(suffix+": amount missing "+value)
            seen.add(match)
            boxes.append(rect(match))
        rec["views"]=boxes
        if not general and suffix in ("stored","service","allowance","bill-1","bill-2"):
            rows=boxes if suffix in ("allowance","bill-1") else boxes[-1:]
            edge=subprocess.run(["java","-cp",os.environ["XJ_WORK"],"LedgerEdge",str(file),str(scale),
                                 *[str(b[3]) for b in rows]],stdout=subprocess.PIPE,text=True,timeout=20)
            rec["edges"]=[list(map(int,l.split())) for l in edge.stdout.splitlines()]
            print("LEDGER_EDGE",name,rec["edges"],flush=True)
            report()
            if edge.returncode or len(rec["edges"])!=len(rows):journal[case].setdefault("edgeIssues",[]).append(name)
        if boxes:
            command=["java","-Djava.awt.headless=true","-cp",os.environ["XJ_WORK"],"WalletMetrics",str(file)]
            result=subprocess.run(command+[str(x) for box in boxes for x in box],timeout=20,
                                  stdout=subprocess.PIPE,text=True,check=True)
            ink=[list(map(int,row.split())) for row in result.stdout.splitlines()]
            if len(ink)!=len(boxes):raise RuntimeError("Amount measurement count")
            rec["ink"]=ink
            rec["inkDp"]=[[round(x/scale,2) for x in box] for box in ink]
            print("WALLET_INK",name,rec["inkDp"],flush=True)
            if any((b-t)>23*scale for l,t,r,b in ink):raise RuntimeError("Amount split across lines")
        report()
        return screen
    def tap(text,context=None):
        if text not in {"返回","查看记录","¥100.00 ≈ 14.81 USDT","¥1,000.00 ≈ 148.15 USDT"}:
            raise ValueError("No such review action")
        screen=nodes()
        relevant=screen
        if context:
            # Restrict repeated 查看记录 actions to the card containing the chosen order.
            groups=[list(n.iter("node")) for n in screen if any(label(c,context) for c in n.iter("node"))
                    and any(label(c,text) for c in n.iter("node"))]
            if not groups:raise RuntimeError("Order is not visible")
            relevant=min(groups,key=len)
        hits=[n for n in relevant if n.get("enabled")=="true" and n.get("clickable")=="true"
              and any(label(c,text) for c in n.iter("node"))]
        if len(hits)!=1:raise RuntimeError("Unresolved view action "+text)
        l,t,r,b=rect(hits[0])
        if r-l<12*scale or b-t<12*scale:raise RuntimeError("Incomplete control")
        focused()
        shell("input","tap",(l+r)//2,(t+b)//2)
        return [l,t,r,b]
    if general:
        open_page("coupon-list")
        amounts=["¥6,000.00 ≈ 888.89 USDT","¥6,000.00 ≈ 888.89 USDT","¥0.00 ≈ 0.00 USDT","¥0.00 ≈ 0.00 USDT"]
        capture("list",amounts,["可用面额","累计获赠"])
        for key,face,expected in [("hundred","¥100.00 ≈ 14.81 USDT",["¥5,000.00 ≈ 740.74 USDT"]),
                                  ("newcomer","¥1,000.00 ≈ 148.15 USDT",[])]:
            tap(face)
            capture(key,[face]+expected,["每张面额" if expected else "面额"])
            focused()
            shell("input","keyevent","KEYCODE_BACK")
            capture(key+"-back",amounts,["可用面额","累计获赠"])
            if journal[case+"-"+key+"-back"]["views"]!=journal[case+"-list"]["views"]:
                raise RuntimeError("Coupon return position changed")
    else:
        open_page("stored-balance")
        capture("stored",["¥150.00","0.00","+¥30.00","−¥80.00"],["储值余额","人民币","USDT"])
        open_page("service-balance")
        capture("service",["¥100.00","0.00","+¥100.00"],["服务包余额","购入服务包"])
        open_page("coupon-balance")
        capture("allowance",["¥4,980.00 ≈ 737.78 USDT","−¥20.00 ≈ 2.96 USDT","+¥5,000.00 ≈ 740.74 USDT"],
                ["可用额度","使用记录"])
        open_page("wallet")
        capture("wallet",[],["储值余额","订单与流水"])
        for _ in range(3):
            focused()
            shell("input","swipe",22*scale,650*scale,22*scale,128*scale,410)
            time.sleep(.65)
            if len([n for n in nodes() if n.get("text")=="查看记录" and rect(n)[3]-rect(n)[1]>=28*scale])==2:break
        labels=["2026-12-24 · FW1042 · 人民币","2026-12-23 · FW1041 · 人民币"]
        capture("orders",["¥50.00","¥30.00"],labels)
        for i,amounts in enumerate([["¥50.00","+¥30.00","−¥80.00"],["¥30.00"]]):
            order="bill-"+str(i+1)
            tap("查看记录",labels[i])
            screen=capture(order,amounts,[labels[i],"关联流水"])
            if any(label(n,labels[1-i]) for n in screen):raise RuntimeError("Wrong order in detail")
            if i and not any(label(n,"暂无关联流水") for n in screen):
                raise RuntimeError("Missing known empty state")
            tap("返回")
            capture(order+"-back",["¥50.00","¥30.00"],labels)
            if journal[case+"-"+order+"-back"]["views"]!=journal[case+"-orders"]["views"]:
                raise RuntimeError("Order return position changed")

    if journal[case].get("edgeIssues"):raise RuntimeError("Ledger card edge unavailable")
