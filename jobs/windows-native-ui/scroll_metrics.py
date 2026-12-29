"""Geometry only. No identifiers, account text, or customer data in receipts."""
from collections import Counter

def displacement(previous,current,top,bottom):
    # Measure only fully visible shared rows. Repeated labels are not reliable anchors.
    def unique(rows):
        selected=[(s,b) for s,b in rows if top<b[1] and b[3]<bottom]
        counts=Counter(s for s,b in selected)
        return {s:b[1] for s,b in selected if counts[s]==1}
    a,b=map(unique,(previous,current))
    deltas={a[k]-b[k] for k in a.keys() & b.keys()}
    return deltas.pop() if len(deltas)==1 else None

def complete_item(rows,expected,top,bottom):
    def last_box(value):
        return next((b for t,b in reversed(rows) if t==value),None)
    header,caption,tail=map(last_box,expected)
    complete=bool(header and caption and tail and top<=header[1]<header[3]<=caption[1]
                  and caption[3]-caption[1]>=20 and caption[3]<=tail[1]
                  and tail[3]-tail[1]>=25 and tail[3]<bottom and rows[-1][0]==expected[-1])
    return dict(lastTitle=header,lastLabel=caption,lastValue=tail,completeLastRow=complete)

def scroll_result(first,last,stable,moved):
    failures=[]
    if stable<2 or not last["completeLastRow"]:failures.append("last-row")
    if first==last and (first["scrollable"] or not first["completeLastRow"] or moved):
        failures.append("no-displacement")
    position="unverified" if failures else "moved" if first!=last else "fits-no-scroll"
    return position,failures

def return_checks(first,last,back,tab):
    return dict(backPosition=back==last,tabAtTop=tab==first)
