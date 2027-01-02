"""Xuanjun OCR local child process. Pipe input only, no API server or cloud fallback."""
import os,sys,struct,json
from pathlib import Path

def offline(event,args):
    if event=='socket.connect':raise PermissionError('OFFLINE')
sys.addaudithook(offline)
def main():
    root=Path(__file__).resolve().parent
    manifest=json.loads((root/'services/ocr_engine/model_manifest.json').read_bytes())
    hashes={}
    for key,v in manifest['model_set']['files'].items():
        hashes[key]=v['sha256']
        os.environ['OCR_'+key.upper()+'_MODEL_PATH']=str(root/'models'/v['filename'])
    os.environ['OCR_MODEL_SHA256']=json.dumps(hashes)
    from enterprise_local import LocalReader
    engine=LocalReader()
    while True:
        size=sys.stdin.buffer.read(4)
        if len(size)!=4:return
        count=struct.unpack('<I',size)[0]
        if not 0<count<=8*1024*1024:return
        data=sys.stdin.buffer.read(count)
        if len(data)!=count:return
        try:
            result,lines=engine.read(data)
            texts=[l['text'] for l in lines]
            if len(texts)>512:raise ValueError()
            message='\n'.join(texts).encode('utf8')
            if len(message)>131072:raise ValueError()
        except Exception:message=b''
        finally:
            data=result=lines=texts=None
        sys.stdout.buffer.write(struct.pack('<I',len(message))+message)
        sys.stdout.buffer.flush()
        message=None
if __name__=='__main__':main()

