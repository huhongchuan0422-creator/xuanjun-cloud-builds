import sys,json,hashlib,re
from pathlib import Path
R=Path(__file__).resolve().parent
sys.path.insert(0,str(R))
def items(p):
 a,b,c=[re.sub(r'\s+','',p[i]) for i in [21,22,23]]
 def sl(t,s,e):return t[t.index(s):t.index(e,t.index(s)+len(s))]
 return [dict(title=t,requirement=v,page=i) for i,t,v in [
 (22,'失职责任与损失处理',sl(a,'1、为避免','2、提供')),
 (22,'考核、纪律与换岗',sl(a,'2、提供','3、根据')),
 (22,'制度和档案管理',sl(a,'3、根据','4、根据')),
 (22,'文明作业与人员保障',sl(a,'4、根据','5、根据')),
 (22,'接管、退场与移交',sl(a,'5、根据','服务内容及要求承诺')),
 (22,'服务要求核对',sl(a,'服务内容及要求承诺','综合部分（45分）')),
 (23,'项目经理与主管配备',sl(b,'人员配备（11分）','承诺（6分）')),
 (23,'薪资及保险保障',sl(b,'承诺（6分）','应急方案')+'。工资标准见第31页，至少2100元且随法定标准调整。'),
 (23,'应急联络与职责分工','针对台风、暴雨、停水停电等情形，明确通知、人员调度、恢复核验和记录。'),
 (23,'排班、培训及质量考评',sl(b,'人员岗位设置及服务质量保障方案','1、投标人对每项内容')),
 (24,'分类清运与交接管理','仅写生活垃圾和杂物清运台账、职责、质量检查和交接记录。专业事项由院方指定责任人按院方制度管理。')]]
def run(out):
 import engine
 req=json.loads((out/'request.json').read_text('utf-8-sig'))
 co=req['company']
 ctx=req['name']+'。企业：'+co['name']+'，业务：'+co.get('scope','')+'，公开资料：'+co.get('cases','')+'。企业证明须另核。'
 def progress(t):print(t,flush=True)
 answers=engine.generate(ctx,req['sections'],progress)
 (out/'answers.json').write_text(json.dumps(dict(model=engine.MODEL,sha=engine.MODEL_SHA256,answers=answers),ensure_ascii=False),encoding='utf8')
if __name__=='__main__':run(Path(sys.argv[1]))

