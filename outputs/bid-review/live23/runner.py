import json,sys,re
from pathlib import Path
from decimal import Decimal
R=Path(__file__).resolve().parent
sys.path.insert(0,str(R))
import engine,compose,intake

def run(out):
    req=json.loads((out/'request.json').read_text('utf8'))
    public=req.get('public') is True
    def progress(t):print(t,flush=True)
    pages=req.pop('pages')
    info=engine.structure(pages,req['pack'],public=public,progress=progress)
    usage=list(engine.USAGE)
    issues=info.get('issues') or []
    def norm(x):return intake.normalize(str(x)).replace(',','')
    text=norm(''.join(pages))
    for key in ('name','code','buyer'):
        value=info.get(key)
        if not value or (norm(value) not in text and norm(req.get(key,'')) in text and req.get(key)):
            info[key]=req.get(key,'')
    if not info.get('deadline'):info['deadline']=req.get('deadline','')
    limit=info.get('limit')
    if limit and not any(str(int(x)) in text if x==int(x) else str(x).rstrip('0') in text for x in (Decimal(str(limit)),Decimal(str(limit))/10000)):
        issues.append('无法核实限价，须对照原件或补遗')
        info['limit']=None
    budget=info.get('budget')
    if budget and not any(format(x.normalize(),'f') in text for x in (Decimal(str(budget)),Decimal(str(budget))/10000)):
        issues.append('预算金额待核')
        info['budget']=None
        info['budgetBinding']=False
    if not info.get('scope'):info['scope']=req['scope']
    if not info.get('scope'):issues.append('未确认本包服务范围')
    sections=info['sections']
    if not sections or not info['outline']:raise ValueError('未识别完整结构')
    if any(not 1<=s['page']<=len(pages) or not s['requirement'].strip() for s in sections):
        raise ValueError('评分出处缺失')
    if sum(Decimal(str(s['points'])) for s in sections)!=Decimal(str(info['total'])):
        raise ValueError('评分项分值与总分不符')
    if info.get('packCode') and norm(info['packCode']) not in text:info['packCode']=''
    info['outline']=compose.hydrate(pages,info['outline'])
    if not info['outline']:raise ValueError('未核实格式页码')
    info['issues']=issues
    info['scores']=[[s['title'],s['points'],s['page']] for s in sections]
    info['pack']=req['pack']
    project=norm(info.get('code') or '')
    if info['pack']=='整份文件' and project and len(project)>4:
        codes=set(re.findall(r'(?:包号|标包编号|包编号|标段编号).{0,200}?('+re.escape(project)+r'[-_/][0-9A-Za-z]{1,8})(?![0-9A-Za-z])',text))
        if len(codes)==1:
            info['pack']=info['packCode']=codes.pop()
        elif len(codes)>1:
            raise ValueError('多个标包，请分别选择')
    if info['pack']=='整份文件' and not info.get('packCode') and norm(info.get('name','')):
        header=re.search(r'包号标的名称.{0,80}?(?<![0-9])([0-9]{1,3})'+re.escape(norm(info['name'])),text)
        if header:
            info['pack']=info['packCode']='包'+header[1]
    if info['pack']=='整份文件' and re.fullmatch(r'[0-9A-Z一二三四五六七八九十]+',info.get('packCode') or '') and re.search(r'(?:包号|标包|采购包|合同包|包)[:(]?' + re.escape(info['packCode'])+r'(?![0-9])',text):
        info['pack']='包'+info['packCode']
    if info['pack']=='整份文件' and re.fullmatch(r'(?:包|标包|标段)[0-9A-Z一二三四五六七八九十]+|第?[0-9A-Z一二三四五六七八九十]+(?:包|标包|标段)',info.get('packCode') or ''):
        info['pack']=info['packCode']
    (out/'analysis.json').write_text(json.dumps(info,ensure_ascii=False),encoding='utf8')
    context={k:info.get(k) for k in ['name','pack','scope','code','limit']}
    context.update(terms={k:info.get(k) for k in ['validity','duration','quality','joint','packCode']},outline=[x['title'] for x in info['outline']])
    answers=engine.generate(context,sections,progress,public=public)
    (out/'answers.json').write_text(json.dumps(dict(answers=answers,model=engine.MODEL,usage=usage+engine.USAGE),ensure_ascii=False),encoding='utf8')

if __name__=='__main__':run(Path(sys.argv[1]))
