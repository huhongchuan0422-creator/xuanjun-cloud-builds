"""Loopback-only GEO writing helper. No model/API access outside this computer."""
import hashlib,json,os,pathlib,secrets,socket,subprocess,tempfile,time,urllib.request,zipfile
from contextlib import contextmanager
D=pathlib.Path(__file__).resolve().parent
A=D/'assets'
MODEL='74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db'
def digest(p):
 with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
@contextmanager
def inference():
 model=A/'qwen2.5-0.5b-instruct-q4_k_m.gguf'
 runtime=json.loads((A/'runtime.json').read_bytes())
 package=A/'llama-b13523-bin-win-cpu-x64.zip'
 if digest(model)!=MODEL or 'sha256:'+digest(package)!=runtime['digest']:raise ValueError('模型或运行包校验未通过')
 with zipfile.ZipFile(package) as z:
  for p in (A/'runtime').iterdir():
   if p.suffix in ('.dll','.exe') and p.read_bytes()!=z.read(p.name):raise ValueError('运行文件不匹配')
 with socket.socket() as s:
  s.bind(('127.0.0.1',0));port=s.getsockname()[1]
 key=secrets.token_urlsafe(32)
 url='http://127.0.0.1:'+str(port)
 client=urllib.request.build_opener(urllib.request.ProxyHandler({}))
 def request(route,data=None):
  if proc.poll() is not None:raise RuntimeError('模型服务已退出')
  req=urllib.request.Request(url+route,data=json.dumps(data,ensure_ascii=False).encode() if data else None,headers={'Content-Type':'application/json','Authorization':'Bearer '+key})
  with client.open(req,timeout=150 if data else 2) as resp:return json.load(resp)
 with tempfile.TemporaryDirectory() as td:
  path=pathlib.Path(td)/'access'
  path.write_text(key,encoding='ascii')
  proc=subprocess.Popen([str(A/'runtime/llama-server.exe'),'-m',str(model),'--host','127.0.0.1','--port',str(port),'--offline','--api-key-file',str(path),'--no-webui','--no-slots','--log-disable','-t','3','-c','2048','-np','1','-ngl','0'],cwd=A/'runtime',stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
  try:
   for i in range(450):
    try:
     if request('/health').get('status')=='ok':break
    except OSError:time.sleep(.2)
   else:raise RuntimeError('模型未就绪')
   path.unlink(missing_ok=True)
   def generate(instruction,prompt):
    data={'messages':[{'role':'system','content':instruction},{'role':'user','content':prompt}],'max_tokens':176,'temperature':0.12,'seed':73,'stream':False}
    reply=request('/v1/chat/completions',data)['choices'][0]
    if reply['finish_reason']!='stop':raise ValueError('回答不完整，请缩短材料后再试')
    return reply['message']['content'].strip()
   yield generate
  finally:
   if proc.poll() is None:proc.terminate()
   proc.wait(timeout=10)

