from pathlib import Path
from datum import S
import cadquery as cq, vtk
out=Path('out')
out.mkdir(exist_ok=True)
assert S.depth==2092 and S.overhead==1858
if Path('model.py').exists():
 import model
 if Path('view.py').exists(): import view
(out/'datum.txt').write_text('C70 / millimetres / section references only\n'+str(S)+'\n'+str(S.report())+'\n')

import review
