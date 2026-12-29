"""Inspect the OpenAI Codex client protocol using only an empty runner profile."""
from pathlib import Path
import sys,json,hashlib,subprocess,threading,time,shutil,queue,platform
exe,out,rev=sys.argv[1:]
run=[shutil.which('node'),exe]
def cmd(*args):
    result=subprocess.run([*run,*args],capture_output=True,text=True,encoding='utf8',timeout=30)
    if result.returncode: raise RuntimeError('codex native command failed '+str(result.returncode))
    return result.stdout.strip()
version=cmd('--version')
print('CLIENT_VERSION',version,flush=True)
assert '0.180.0' in version
def schema(name,extra):
    folder=Path(name)
    folder.mkdir()
    cmd('app-server','generate-json-schema','--out',str(folder),*extra)
    methods=set()
    definitions={}
    def walk(v):
        if isinstance(v,dict):
            p=v.get('properties')
            if type(p)==dict and 'method' in p and type(p['method'])==dict:
                m=p['method']
                for method in m.get('enum',[])+[m.get('const')]:
                    if isinstance(method,str) and method.startswith('thread/realtime/'):methods.add(method)
            for k,x in v.items():
                if 'Realtime' in k and isinstance(x,dict) and 'properties' in x:
                    definitions[k]={'properties':sorted(x['properties']),'required':sorted(x.get('required',[]))}
                walk(x)
        if isinstance(v,list):
            for el in v:walk(el)
    files=list(folder.rglob('*.json'))
    assert files
    for f in files: walk(json.loads(f.read_bytes()))
    print("PROTOCOL",name,len(files),sorted(methods),flush=True)
    return dict(methods=sorted(methods),types=definitions)
data=dict(revision=rev,binary=version,host=platform.system(),profile='fresh',scope='local protocol only, no login, model, audio or product session')
data['stable']=schema('stable',[])
help_text=cmd('app-server','generate-json-schema','--help')
data['experimental']=schema('experimental',['--experimental']) if '--experimental' in help_text else None
needed=['thread/realtime/start','thread/realtime/appendAudio','thread/realtime/outputAudio/delta','thread/realtime/stop','thread/realtime/error','thread/realtime/closed']
available=set(data['stable']['methods'])|set((data['experimental'] or {}).get('methods',[]))
data['missing']=sorted(set(needed)-available)
print('MISSING',data['missing'],flush=True)
for k,d in (data['experimental'] or data['stable'])['types'].items():
    if k in ('ThreadRealtimeStartParams','ThreadRealtimeAppendAudioParams','ThreadRealtimeOutputAudioDeltaNotification','ThreadRealtimeAudioChunk','ThreadRealtimeStopParams'):
        print("SHAPE",k,d,flush=True)
child=subprocess.Popen([*run,'app-server','--listen','stdio://'],stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True,bufsize=1)
try:
    init={"id":1,"method":"initialize","params":{"clientInfo":{"name":"meeting_voice_contract","version":"1.0.0"},"capabilities":{"experimentalApi":True}}}
    child.stdin.write(json.dumps(init)+'\n')
    child.stdin.flush()
    incoming=queue.Queue()
    def readlines():
        for line in child.stdout:incoming.put(line)
        incoming.put('')
    threading.Thread(target=readlines,daemon=True).start()
    deadline=time.monotonic()+22
    while time.monotonic()<deadline:
        try:line=incoming.get(timeout=1)
        except queue.Empty:continue
        if not line:raise RuntimeError('native connection closed')
        response=json.loads(line)
        if response.get('id')==1:
            assert isinstance(response.get('result'),dict) and 'error' not in response
            child.stdin.write(json.dumps({"method":"initialized","params":{}})+'\n')
            child.stdin.flush()
            data['handshake']=True
            break
    assert data.get('handshake')
finally:
    child.stdin.close()
    try:child.wait(timeout=5)
    except subprocess.TimeoutExpired:
        child.terminate()
        child.wait(timeout=8)
print('CLIENT_HANDSHAKE',True,'NO_LOGIN NO_TURN NO_AUDIO',flush=True)
(Path(out)/'codex-client.json').write_text(json.dumps(data,indent=2))
