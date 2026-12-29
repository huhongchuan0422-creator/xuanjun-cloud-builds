import os
from pathlib import Path
import subprocess
import sys
import zipfile

source = Path(__file__).resolve().parent
library = Path(os.environ['ANDROID_HOME']) / 'platforms/android-35/android.jar'
work = Path(os.environ['XJ_WORK'])
out = Path(os.environ['XJ_OUT']) / 'XuanjunAndroidUiLanguage.jar'
review = Path(os.environ['XJ_EXTRACT'])
entry = 'com/xuanjun/mobile/UiLanguage.class'

def build():
    subprocess.run(['javac', '--release', '8', '-encoding', 'UTF-8',
                    '-classpath', str(library), '-d', str(work),
                    str(source / 'UiLanguage.java')], check=True)
    subprocess.run(['jar', 'cf', str(out), '-C', str(work), 'com'], check=True)

def unpack():
    with zipfile.ZipFile(out) as jar:
        (review / 'UiLanguage.class').write_bytes(jar.read(entry))

def test():
    version = (review / 'UiLanguage.class').read_bytes()
    if version[:4] != bytes.fromhex('cafebabe'):
        raise ValueError('Missing compiled Android class')
    subprocess.run(['javap', '-classpath', str(out), 'com.xuanjun.mobile.UiLanguage'], check=True)

{'build': build, 'unpack': unpack, 'test': test}[sys.argv[1]]()
