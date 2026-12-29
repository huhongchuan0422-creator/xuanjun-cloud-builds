from pathlib import Path
import math, csv, cadquery as cq
from datum import S
out=Path('out')
parts=[]
navy='193348';blue='156898';steel='99ACB5';grey='546B77';dark='293741';gold='E99925';teal='11857F';ivory='D3DFDF';rust='8D654B'
def add(g,n,s,c):
 assert s.isValid() and s.Volume()>0,n
 parts.append((g,n,s,c))
def box(g,n,x,y,z,a,b,h,c):
 add(g,n,cq.Solid.makeBox(a,b,h,(x-a/2,y-b/2,z-h/2)),c)
def cyl(g,n,x,y,z,r,len_,col,axis=(0,0,1),bore=0):
 base=cq.Vector(x,y,z)-cq.Vector(axis)*(.5*len_)
 s=cq.Solid.makeCylinder(r,len_,base,axis)
 if bore:s=s.cut(cq.Solid.makeCylinder(bore,len_+2,base-cq.Vector(axis),axis))
 add(g,n,s,col)
def bar(g,n,a,b,w,col):
 p=cq.Vector(a);v=cq.Vector(b)-p
 s=cq.Workplane(cq.Plane(origin=p,normal=v)).rect(w,w).extrude(v.Length).val()
 add(g,n,s,col)
X=(1,0,0);Y=(0,1,0)
# transverse section. Base geometry, wheel and rail contact.
g='01_Carrier'
box(g,'Deck',0,0,362,1300,3050,70,navy)
for q in (-1,1):
 box(g,'Sill',q*570,0,288.5,80,2970,77,blue)
 for j in (-1,1):
  cyl(g,'Wheel',q*460,j*1170,160,160,100,grey,X,43)
  cyl(g,'Cap',q*521,j*1170,160,72,22,gold,X,43)
  cyl(g,'Axlebox',q*569,j*1170,160,90,74,navy,X,43)
 cyl(g,'Axle',0,q*1170,160,43,1212,steel,X)
# side profile follows inclined lower part of drawn collector
g='02_Receiver'
def rectz(x,z,w,d):
 return cq.Workplane('XY',origin=(x,0,z)).rect(w,d).val()
def hopper(dz):
 return cq.Solid.makeLoft([rectz(180,510-dz,820-2*dz,2480-2*dz),rectz(0,1571,1180-2*dz,2810-2*dz)],True)
outer=hopper(0);inner=hopper(8)
add(g,'Collector',outer.cut(inner),blue)
box(g,'Cradle',180,0,453.5,820,2480,113,grey)
box(g,'Lip',0,0,1591,1240,2870,40,navy)
box(g,'Upper_case',0,0,1803.5,1180,2810,385,blue)
box(g,'Top',0,0,2016,1300,2980,40,navy)
for j in [-1,1]:
 for k in [-1,1]:
  box(g,'Upright',605*j,1445*k,984,66,66,1174,navy)
  box(g,'Bolt_plate',605*j,1445*k,414,86,86,34,steel) if False else None
 for y in [-927,0,927]:
  box(g,'Access',j*597,y,1805,14,875,309,teal)
  for z in [1670,1940]:
   for yy in [-405,405]:cyl(g,'Fastener',j*609,y+yy,z,10,10,steel,X)
 for i in range(7):box(g,'Louvre',250,1413*j,1692+i*36,430,16,14,steel)
# column, slide and suspended beam
g='03_Lift'
box(g,'Plinth',-383,0,2102.5,490,870,133,grey)
for q in [-1,1]:
 box(g,'Mast',-327.5,q*270,3534.5,195,142,2731,navy)
 box(g,'Wear_track',-220,q*270,3520,20,88,2680,steel)
 box(g,'Carriage',-176,q*270,3357,68,152,746,blue)
 box(g,'Slide_arm',-10,q*217,3402,264,46,90,steel)
 cyl(g,'Sheave',-328,q*156,4790,84,64,gold,Y,21)
 cyl(g,'Pin',-328,q*156,4790,21,86,steel,Y)
box(g,'Crown',-327.5,0,4923,195,693,46,blue)
cyl(g,'Vertical_lower',0,0,2468,118,864,grey,bore=109)
up=cq.Solid.makeCylinder(106,2388,(0,0,2735)).cut(cq.Solid.makeCylinder(98,2390,(0,0,2734))).cut(cq.Solid.makeCylinder(90,130,(0,0,3462),X))
add(g,'Vertical_upper',up,steel)
cyl(g,'Seal',0,0,2875,134,50,gold,bore=118)
cyl(g,'Top_plug',0,0,5136,109,26,navy)
for z in [3120,3290]:
 cyl(g,'Lift_bearing',0,0,z,138,78,gold,bore=107)
 for q in (-1,1):box(g,'Bridge',0,q*166,z,106,56,68,navy)
g='04_Arm'
for q in [-1,1]:
 box(g,'Web',1580,134*q,3264,2960,40,130,navy)
 box(g,'Stripe',1580,157*q,3264,2960,6,24,gold)
for x in (445,1045,1645,2245,2845):box(g,'Spacer',x,0,3240,52,228,70,blue)
cyl(g,'Horizontal',1525,0,3462,110,2460,steel,X,101)
for x in (365,1505,2685):cyl(g,'Band',x,0,3462,128,40,blue,X,110)
for q in [-1,1]:
 x=295 if q==-1 else 2755
 path=cq.Workplane('XZ').moveTo(x,3462).threePointArc((x+q*295/math.sqrt(2),3167+295/math.sqrt(2)),(x+q*295,3167)).wire()
 if q==1:
  elbow=cq.Workplane('YZ',origin=(x,0,3462)).circle(110).circle(101).sweep(path).val()
  add(g,'Sweep',elbow,steel)
 else:
  cyl(g,'Tee_branch',200.5,0,3462,98,189,steel,X,90)
cyl(g,'Drop',3050,0,2303.5,110,1727,blue,bore=101)
for z in [1510,3000]:cyl(g,'Clamp',3050,0,z,129,48,gold,bore=110)
g='05_Head'
for q in [-1,1]:
 for z in [1102,1338]:
  box(g,'Longitudinal',3050,q*273,z,2640,36,36,navy)
 for k in range(8):
  xa=1750+k*325
  bar(g,'Diagonal',(xa+9,q*273,1130 if k%2==0 else 1310),(xa+316,q*273,1310 if k%2==0 else 1130),21,teal)
 box(g,'End_cheek',3050+q*1300,0,1220,36,510,255,steel)
 for x in (1870,4240):
  box(g,'Crossrail',x,0,1338,45,510,36,blue) if q==1 else None
 for k in range(4):
  x=3050-960+k*640
  cyl(g,'Roll_segment',x,q*142,1150,100,626,dark,X,64)
  cyl(g,'Roll_hub',x,q*142,1150,64,626,grey,X,25)
  for t in [-1,1]:cyl(g,'Ring',x+t*310,q*142,1150,100,6,gold,X,64) if False else None
 cyl(g,'Roll_axle',3050,q*142,1150,25,2564,steel,X)
 x=3050+q*1340
 box(g,'Side_link',x,0,1376,154,134,20,blue)
 cyl(g,'Side_drive',x+q*39,0,1294,52,144,gold)
 cyl(g,'Side_spindle',x+q*39,0,1191,15,62,steel)
 cyl(g,'Side_disk',x+q*39,0,1149,58,22,navy)
 add(g,'Tuft_envelope',cq.Solid.makeCone(70,51,88,(x+q*39,0,1050)),teal)
add(g,'Head_plate',cq.Solid.makeBox(2410,336,40,(1845,-168,1356)).cut(cq.Solid.makeCylinder(101,50,(3050,0,1350))),blue)
cyl(g,'Flange',3050,0,1418,158,44,grey,bore=101)
for j in range(8):
 a=math.pi*j/4
 cyl(g,'Flange_bolt',3050+139*math.cos(a),139*math.sin(a),1449,8,18,gold)
g='03_Lift'
for q in [-1,1]:
 cyl(g,'Sheave_support',-328,188.5*q,4790,21,21,steel,Y)
 box(g,'Rope',-240,q*156,4260,8,8,1060,grey)
 box(g,'Rope_anchor',-196,q*184,3712,106,20,36,grey)
 box(g,'Rope_eye',-242,q*156,3712,20,36,36,gold)
 box(g,'Anchor_bracket',-163,q*184,3670,40,20,48,grey)
 box(g,'Coupling',0,q*166,3190,106,56,72,navy)
 box(g,'Yoke',72,q*156,3264,56,50,60,blue)
 box(g,'Web_mount',-40,q*166,3335,26,56,24,grey)
 box(g,'Tie',0,q*166,3402,90,56,110,blue)
g='04_Arm'
for q in [-1,1]:
 box(g,'End_lug',3020,q*134,3160,80,40,78,navy)
 box(g,'Suspension',3020,q*134,3083,80,40,76,navy)
 box(g,'Collar_link',3020,q*113,3022,20,2,40,navy) if False else None
 for xx in (560,2550):
  box(g,'Lower_stay',xx,q*81,3350,44,44,74,steel) if False else None
g='05_Head'
for q in [-1,1]:
 box(g,'Disk_support',3050+q*1300,0,1349.25,36,134,33.5,grey)
 for k in range(8):
  x=1750+k*325+162.5
  for j in (-1,1):
   cyl(g,'Truss_cap',x+j*142,302*q,1337 if (k+(j==1))%2 else 1103,8,14,gold,Y)
 for i in range(9):
  x=1750+i*325
  z=1337 if i%2 else 1103
  box(g,'Node',x,q*293,z,61,4,66,steel)
  
 for x in (1870,4240):
  box(g,'End_joint',x,213*q,1361,45,84,10,steel) if False else None
 for x in [2170,2610,3490,3930]:
  box(g,'Spacer',x,q*228,1338,40,54,36,blue)
  box(g,'Rail_tab',x,q*184.5,1338,40,33,36,blue)
  cyl(g,'Tab_bolt',x,q*144,1402,10,12,gold)
# fixed reference
# transparent context in a separate STEP
g='06_Site'
box(g,'C70_floor',3050,0,988,3242,13000,124,grey)
for q in [-1,1]:
 box(g,'C70_side',3050+q*1500,0,2096,100,13000,2092,slate if False else '547478')
 for j in range(-6,7):
  box(g,'Rib',3050+q*1585,j*1000,2096,70,90,2092,navy)
 box(g,'Rail',q*460,0,-75,90,15000,150,steel)
 box(g,'Train_rail',3050+q*717.5,0,-227,90,15000,150,grey)
 box(g,'Post',2300+q*3250,0,1900,400,300,6200,steel)
box(g,'Girder',2300,0,5300,6900,300,600,steel)
def assy(name,subset):
 a=cq.Assembly(name=name)
 for group in sorted(set(p[0] for p in subset)):
  b=cq.Assembly(name=group)
  for i,(gg,n,s,c) in enumerate(subset):
   if gg==group:b.add(s,name=n+'_%03d'%i,color=cq.Color(*(int(c[j:j+2],16)/255 for j in (0,2,4))))
  a.add(b)
 a.save(str(out/(name+'.step')))
 if name=='C70_machine':a.save(str(out/'C70.glb'))
 r=cq.importers.importStep(str(out/(name+'.step'))).solids().vals()
 assert r and all(z.isValid() for z in r)
 print(name,len(r),'valid solids',flush=True)
def check():
 boxes=[s.BoundingBox() for g,n,s,c in parts];bad=[]
 for i,(g,n,s,c) in enumerate(parts):
  a=boxes[i]
  for j,b in enumerate(boxes[:i]):
   if min(min(getattr(a,k+'max'),getattr(b,k+'max'))-max(getattr(a,k+'min'),getattr(b,k+'min')) for k in 'xyz')<.001:continue
   vol=s.intersect(parts[j][2]).Volume()
   if vol>.1:bad.append((n,parts[j][1],round(vol,2)))
 print('intersections',len(bad),sorted(set(bad))[:20],flush=True)
 (out/'check.txt').write_text('Nominal working pose only / threshold 0.1 mm3 / collisions '+str(len(bad))+'\n'+str(bad))
 return bad
assy('C70_reference',parts)
reference=check()
for i,(group,n,s,col) in enumerate(parts):
 if n=='Vertical_upper':parts[i]=(group,n,s.cut(cq.Solid.makeBox(500,500,600,(-250,-250,4874))),col)
 if n=='Top_plug':parts[i]=(group,n,s.translate((0,0,-249)),col)
bad=check()
assy('C70_machine',[p for p in parts if p[0]!='06_Site'])
assy('C70_section',parts)
(out/'reference-conflicts.txt').write_text(str(reference))
with open(out/'parts.csv','w',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['Group','ID','Name','X mm','Y mm','Z mm'])
 for i,(g,n,s,c) in enumerate(parts):
  b=s.BoundingBox();w.writerow([g,i,n,round(b.xlen,2),round(b.ylen,2),round(b.zlen,2)])

