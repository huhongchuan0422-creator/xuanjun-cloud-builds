from scroll_metrics import complete_item,displacement,scroll_result,return_checks
def check():
    rows=[("A",(10,340,120,365)),("B",(10,380,120,400)),("C",(10,400,120,425))]
    labels=("A","B","C")
    assert complete_item(rows,labels,200,500)["completeLastRow"]
    assert not complete_item(rows,labels,200,425)["completeLastRow"]
    assert not complete_item(rows,labels,342,500)["completeLastRow"]
    assert not complete_item(rows[:-1],labels,200,500)["completeLastRow"]
    assert not complete_item(rows+rows[:1],labels,200,500)["completeLastRow"]
    shifted=[(s,(x,y-32,r,b-32)) for s,(x,y,r,b) in rows]
    assert displacement(rows,shifted,200,500)==32
    assert displacement(rows,rows,200,500)==0
    assert displacement(rows,[],200,500) is None
    assert displacement(rows,shifted[:1]+rows[1:],200,500) is None
    start={"scrollable":True,"completeLastRow":False}
    end={"scrollable":True,"completeLastRow":True}
    fits={"scrollable":False,"completeLastRow":True}
    assert scroll_result(start,end,2,True)==("moved",[])
    assert scroll_result(start,end,1,True)[0]=="unverified"
    assert scroll_result(start,start,2,False)[0]=="unverified"
    assert scroll_result(end,end,2,False)[0]=="unverified"
    assert scroll_result(fits,fits,2,False)==("fits-no-scroll",[])
    assert scroll_result(fits,fits,2,True)[0]=="unverified"
    assert return_checks(start,end,end,start)==dict(backPosition=True,tabAtTop=True)
    assert return_checks(start,end,start,end)==dict(backPosition=False,tabAtTop=False)
    return 17
