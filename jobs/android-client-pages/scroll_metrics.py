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

def row_minima(screen_dp,density=1):
    # Same frame width, clamping and Math.round as WorkspacePages.scale / dp.
    # The replay supplies the measured width at its enforced 160 dpi.
    if screen_dp<=0 or density<=0:raise ValueError("Invalid viewport")
    scale=max(.82,min(1.08,screen_dp/390))
    return tuple(int(value*scale*density+.5) for value in (20,25))

def complete_item(rows,expected,top,bottom,screen_dp=390,density=1):
    label_height,value_height=row_minima(screen_dp,density)
    def last_box(value):
        return next((b for t,b in reversed(rows) if t==value),None)
    header,caption,tail=map(last_box,expected)
    complete=bool(rows and rows[-1][0]==expected[-1] and fits_bounds(header,caption,tail,top,bottom,screen_dp,density))
    return dict(expectedRowHeights=[label_height,value_height],lastTitle=header,lastLabel=caption,lastValue=tail,completeLastRow=complete)

def fits_bounds(header,caption,tail,top,bottom,screen_dp,density=1):
    label_height,value_height=row_minima(screen_dp,density)
    return bool(header and caption and tail and top<=header[1]<header[3]<=caption[1]
                  and caption[3]-caption[1]>=label_height and caption[3]<=tail[1]
                  and tail[3]-tail[1]>=value_height and tail[3]<bottom)

def scroll_result(first,last,stable,moved):
    failures=[]
    if stable<2 or not last["completeLastRow"]:failures.append("last-row")
    if first==last and (first["scrollable"] or not first["completeLastRow"] or moved):
        failures.append("no-displacement")
    position="unverified" if failures else "moved" if first!=last else "fits-no-scroll"
    return position,failures

def return_checks(first,last,back,tab):
    return dict(backPosition=back==last,tabAtTop=tab==first)
