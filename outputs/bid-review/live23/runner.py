import json,sys
from pathlib import Path
R=Path(__file__).resolve().parent
sys.path.insert(0,str(R))
import engine

def run(out):
    req=json.loads((out/'request.json').read_text('utf8'))
    context=json.dumps({k:req[k] for k in ['name','pack','scope','terms','outline']},ensure_ascii=False)
    def progress(t):print(t,flush=True)
    answers=engine.generate(context,req['sections'],progress,public=req.get('public') is True)
    (out/'answers.json').write_text(json.dumps(dict(answers=answers,model=engine.MODEL,usage=engine.USAGE),ensure_ascii=False),encoding='utf8')

if __name__=='__main__':run(Path(sys.argv[1]))
