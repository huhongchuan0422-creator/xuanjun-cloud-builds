from pathlib import Path
import subprocess
import sys
subprocess.run([sys.executable,'-B',str(Path(__file__).resolve().parents[1]/'bid/native.py'),'general-windows',sys.argv[1]],check=True)
