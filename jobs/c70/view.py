import vtk as v,math
from model import parts,out
from PIL import Image,ImageDraw,ImageFont
scene=v.vtkRenderer();scene.SetBackground(.93,.957,.977);scene.SetBackground2(.76,.83,.88);scene.GradientBackgroundOn()
win=v.vtkRenderWindow();win.SetOffScreenRendering(1);win.SetSize(2800,2100);win.SetMultiSamples(4);win.AddRenderer(scene)
actors=[]
for g,n,s,c in parts:
 pts=v.vtkPoints();polys=v.vtkCellArray()
 vv,ff=s.tessellate(.15,.13)
 for p in vv:pts.InsertNextPoint(*p.toTuple())
 for f in ff:
  polys.InsertNextCell(3)
  for j in f:polys.InsertCellPoint(j)
 mesh=v.vtkPolyData();mesh.SetPoints(pts);mesh.SetPolys(polys)
 normal=v.vtkPolyDataNormals();normal.SetInputData(mesh);normal.SetFeatureAngle(36);normal.ConsistencyOn()
 mp=v.vtkPolyDataMapper();mp.SetInputConnection(normal.GetOutputPort());a=v.vtkActor();a.SetMapper(mp)
 pr=a.GetProperty();pr.SetColor(*(int(c[k:k+2],16)/255 for k in (0,2,4)));pr.SetAmbient(.28);pr.SetDiffuse(.76);pr.SetSpecular(.23);pr.SetSpecularPower(26)
 scene.AddActor(a);actors.append((a,g,n))
cam=scene.GetActiveCamera();cam.ParallelProjectionOn()
def view(name,dir,aim,r,title,cap,mode=0):
 for a,g,n in actors:
  a.SetVisibility((g!='06_Site' if mode==0 else g=='05_Head' if mode==2 else True))
  if g=='06_Site' and n in ['C70_side','Rib','Post','Girder']:a.GetProperty().SetOpacity(.26)
 cam.SetFocalPoint(*aim);cam.SetPosition(*(x+12000*y for x,y in zip(aim,dir)));cam.SetViewUp(0,0,1);cam.SetParallelScale(r);scene.ResetCameraClippingRange()
 win.Render();w=v.vtkWindowToImageFilter();w.SetInput(win);w.ReadFrontBufferOff();w.Update()
 p=v.vtkPNGWriter();p.SetInputConnection(w.GetOutputPort());p.SetFileName(str(out/(name+'.png')));p.Write()
 im=Image.open(out/(name+'.png')).convert('RGB');draw=ImageDraw.Draw(im)
 def label(x,y,t,h,c):draw.text((x,y),t,font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',h),fill=c)
 draw.rectangle((0,0,2800,149),'#102f43');draw.rectangle((0,0,25,150),'#efab36')
 label(63,36,'C70    /    '+title,55,'#ffffff');label(2050,49,'GEOMETRY REVIEW     01',41,'#99e1d7')
 draw.rectangle((0,1984,2800,2100),'#ffffff');label(60,2015,cap,36,'#16344b')
 im.save(out/(name+'.png'))
 if name=='Assembly':im.resize((980,735)).save(out/'preview.jpg',quality=92)
view('Assembly',(1.25,-2.8,1.05),(1650,0,2450),3310,'CLEANING UNIT','01    /    Working position      +      casing and drive envelopes      /      Not for fabrication')
view('Section',(0,-1,0),(2300,0,2550),3670,'CROSS SECTION','02    /    mm       Pivot to C70 axis   3050        Floor   1050        Rim   3142        Beam underside   5000',1)
view('Head',(1,-2.4,1.42),(3050,0,1240),1320,'HEAD FRAME','03    /    Provisional brush and drive envelopes     /     Internal pickup path pending detail',2)
view('Rear',(-2,1.8,1),(1520,0,2400),3570,'LIFT AND CARRIER','04    /    Rear view       Rail and guide interfaces require detail confirmation')

