from pathlib import Path
import json,re,hashlib,threading,subprocess,sys,zipfile,html,secrets,base64,io,os
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from urllib.parse import urlsplit,unquote
import pypdf,docx
from docx.table import Table
import runner
R=Path(__file__).resolve().parent
ROOT=Path(os.getenv('BID_WORKSPACE',str(R.parents[2])))
ASSETS=Path(os.getenv('BID_ASSETS',str(ROOT/'outputs/bid-review/live23')))
OUTPUT=Path(os.getenv('BID_OUTPUT',str(ASSETS/'runs')))
PY=ROOT/'work/desktop-installer-1219/release-audit/payload/python.exe'
PORT=int(os.getenv('BID_PORT','18766'))
ADDR=f'127.0.0.1:{PORT}'
origin='http://'+ADDR
files={}; tasks={}; pending={}; register=threading.Lock(); serial=threading.Lock()
sha=lambda b:hashlib.sha256(b).hexdigest()
ref='a7a0bca2d2b0079376e2728a9c5d18b92f078284ff41d40c8c7cfc5911b55694'
def parse(b):
 h=sha(b)
 if h in files:return files[h][0]
 r=pypdf.PdfReader(io.BytesIO(b))
 pages=[p.extract_text() for p in r.pages]
 txt=[''.join(p.split()) for p in pages]
 if len(''.join(txt))<300:raise ValueError('未读取到足够正文，请使用文字版 PDF')
 flat='\n'.join(pages[:10])
 packs=[]
 if h==ref:
  title=pages[0].strip().splitlines()[1]
  sections=runner.items(pages)
  scores=[['投标价格',20,22],['技术方案五项',25,22],['服务要求承诺',10,22],['同类业绩',9,22],['体系证书',9,22],['项目人员',11,23],['劳动合同、工资和保险',6,23],['应急管理',3,23],['岗位及质量保障',4,23],['分类清运与消杀管理',3,24]]
  assert all(str(w)+'分' in txt[p-1] for _,w,p in scores)
  assert '107人' in txt[34] and '2100元' in txt[30]
 else:
  m=re.search(r'项目名称[ ：:]+([^\n]{4,90})',flat)
  title=m[1].strip() if m else next((x.strip() for x in flat.splitlines() if len(x.strip())>6),'招标文件')
  sections=[];scores=[]
  marks=[(n,m[1]) for n,t in enumerate(txt,1) if (m:=re.search(r'评标办法前附表[（(]([A-Z]包)[）)]',t))]
  for j,(n,k) in enumerate(marks):
   end=marks[j+1][0]-1 if j+1<len(marks) else next((u-1 for u in range(n+1,len(txt)+1) if '第四章合同' in txt[u-1]),len(txt))
   packs.append(dict(name=k,start=n,end=end))
  seen=set()
  for n,t in enumerate(txt,1):
   group=next((g['name'] for g in packs if g['start']<=n<=g['end']),None)
   if packs and not group:continue
   for m in re.finditer(r'([\u4e00-\u9fff]{2,16})[（(](\d{1,2})分[）)]',t):
    k=m[1]
    if k in ['报价部分','商务部分','技术部分','综合部分'] or (group,k) in seen:continue
    seen.add((group,k))
    scores.append([k,int(m[2]),n])
    sections.append(dict(title=k,page=n,requirement=t[m.start():m.start()+320]))
  if not sections:
   for n,t in enumerate(txt,1):
    m=re.search('评分标准|评审标准|技术要求|服务要求|采购需求|服务内容',t)
    if m:sections.append(dict(title=m[0]+' · 第'+str(n)+'页',page=n,requirement=t[m.start():m.start()+400]))
  if not sections:raise ValueError('未识别到评分或服务条款，请核对原件')
 info=dict(id=h,name=title,pages=len(pages),packs=packs,sections=sections,scores=scores,xy=h==ref)
 files[h]=(info,pages,b)
 return info
def saveDoc(out,info,company,answers):
 from docx import Document
 if info['xy']:
  import document
  document.build(out,files[info['id']][1],company,info['sections'],answers)
 else:
  doc=Document();doc.add_heading(info['name'],0);doc.add_paragraph('响应草稿 · 未签署 · 待按原件核对格式')
  for key in ('name','scope','cases'):doc.add_paragraph(company.get(key) or '待提供')
  for part,text in zip(info['sections'],answers):
   doc.add_heading(part['title'],1);doc.add_paragraph('来源 · PDF 第 %s 页'%part['page']);doc.add_paragraph(text)
  code='郑财招标采购-2025-318'
  rawpages=files[info['id']][1]
  if len(rawpages)==76 and code in ''.join(rawpages[0].split()) and info['name'].endswith('A包'):
   sys.path.insert(0,str(R.parent/'real21'))
   import forms,tech
   info['zzA']=True
   combined=Document();forms.cover(combined,company)
   for i in range(1,9):
    part=Document()
    for obj in [combined,part]:
     if obj is combined:obj.add_page_break()
     if i==5:
      tech.section(obj)
     else:forms.section(obj,i,pages=rawpages,company=company)
     for p in obj.paragraphs:p.text=p.text.replace('【投标人全称】',company['name'])
    part.save(out/f'{i:02d}.docx')
   doc=combined
  doc.save(out/'bid.docx')
def append_review(wb,info):
 w=wb.create_sheet('企业补件')
 w.append(['事项','材料与核对依据','影响','状态'])
 common=[('授权与身份','执照、法定代表人及授权人证明、签字盖章','资格'),('财务与信用','核实财税社保、履约能力、信用记录及关联关系','资格'),('报价','唯一授权报价、大小写、成本明细与平台金额一致','符合性')]
 if info['xy']:
  specific=[('划型','物业管理行业，按企业上年数据声明，不能以本项目107人替代','资格 · P59–61'),('同类业绩','2022年起每套物业合同、中标通知书、公告截图三件齐全，最多3套','9分 · P22'),('体系认证','质量、环境、职业健康安全三证加盖公章及认监委查询截图','9分 · P22–23'),('经理','大专及以上、物业岗位证、3年管理经历及2025年起本单位3个月社保','6分 · P23'),('主管','1年管理经历、岗位证和同口径社保','5分 · P23'),('承诺','劳动合同、工资保障、意外险与第五章全部响应须企业审批','16分 · P22–23'),('专项责任','核实院方批准的制度、专业负责人、设备及增援条件','技术与综合')]
 elif info.get('zzA'):
  specific=[('划型','P12与P14的行业不同，取得书面澄清再填声明','资格'),('投标承诺函','依 P26 核对承诺函和正式签章','符合性'),('业绩','2022年起同类运维或软件技术服务合同复印件，最多3份','6分 · P28'),('软著','不动产平台相关软件著作权证书复印件或扫描件，最多3份','9分 · P28'),('拟派人员','姓名、分工、可用性、岗位经历与替补安排','6分 · P28'),('供货','两台设备适配与报价、验收口径及响应时限确认','履约 · P49')]
 else:specific=[('项目要求','逐项核对招标文件及评分附件，当前仅生成响应草稿','待核')]
 for r in common+specific:w.append([*r,'待企业核实'])
 for k,v in zip('ABCD',[20,76,22,20]):w.column_dimensions[k].width=v
 w.freeze_panes='A2'
 if info['xy']:
  c=wb['工资与成本']
  for i in range(2,9):c[f'D{i}']=f'=IF(AND(ISNUMBER(C{i}),C{i}>=2100,B{i}>0),ROUND(B{i}*C{i}*12,2),"核工资")'
  for i in range(9,14):c[f'D{i}']=f'=IF(AND(ISNUMBER(C{i}),C{i}>=0),C{i},"待补")'
  c.append(['拟投年度含税报价（元）',None,None,None])
  c.append(['核对结果',None,None,'=IF(OR(COUNT(D2:D13)<>12,SUM(B2:B8)<>107,NOT(ISNUMBER(D16))),"待核",IF(D16>3017400,"超限价",IF(D16<SUM(D2:D13),"低于测算成本","复核成本依据")))'])
 elif info.get('zzA'):
  c=wb.create_sheet('报价与评分')
  for r in [('更正后限价（元）',2715000),('投标报价（元）',None),('最低合格评审价（元）',None),('价格得分试算','=IF(OR(COUNT(B2:B3)<>2,B2<=0,B3<=0,B3>B2,B2>B1),"待核",ROUND(15*B3/B2,2))'),('依据','2025年9月28日更正公告 1855150，原限价263万元已调整')]:c.append(r)
  c.column_dimensions['A'].width=32;c.column_dimensions['B'].width=75

def make(out,info,co,state):
 raw=json.loads((out/'answers.json').read_text(encoding='utf8'));answers=raw['answers']
 if len(answers)!=len(info['sections']):raise ValueError('模型章节数量不一致')
 saveDoc(out,info,co,answers)
 output=[];names=[]
 for path in sorted(out.glob('*.docx')):
  if path.name=='bid.docx':continue
  pieces=[]
  for b in docx.Document(path).iter_inner_content():
   if isinstance(b,Table):pieces.append('<div class="scroll"><table>'+''.join('<tr>'+''.join('<td>'+html.escape(c.text)+'</td>' for c in row.cells)+'</tr>' for row in b.rows)+'</table></div>')
   elif b.text.strip():pieces.append('<p>'+html.escape(b.text)+'</p>')
  output.append(''.join(pieces));names.append(path.name)
 import openpyxl
 wb=openpyxl.Workbook();w=wb.active;w.title='评分索引';w.append(['评审因素','分值','PDF页'])
 for row in info['scores']:w.append(row)
 w.column_dimensions['A'].width=36
 if info['xy']:
  w=wb.create_sheet('工资与成本');w.append(['费用项目','人数','月工资或年费用','年成本'])
  for i,(label,n) in enumerate(zip(['管理','普通保洁','医废回收','生活垃圾回收','地巾清洗','设备机洗','应急保障'],[2,91,3,2,2,3,4]),2):w.append([label,n,2100,f'=B{i}*C{i}*12'])
  for i,x in enumerate(['社保及保险','替班及加班','耗材设备','培训及管理','税费及其他'],9):w.append([x,None,None,f'=IF(ISNUMBER(C{i}),C{i},"待补")'])
  w.append(['可用余额（元）',None,None,'=IF(COUNT(D2:D13)=12,3017400-SUM(D2:D13),"成本未齐")']);w.append(['2100 为文件下限，按当年法定标准调整，不能直接作为本企业工资承诺。'])
  for col in 'ABCD':w.column_dimensions[col].width=24
 append_review(wb,info)
 suggestions=wb.create_sheet('逐项研读')
 suggestions.append(['条款','PDF页','模型建议（须人工核实）'])
 for row,answer in zip(info['sections'],answers):
  suggestions.append([row['title'],row['page'],answer])
  suggestions.cell(suggestions.max_row,3).data_type='s'
 suggestions.column_dimensions['A'].width=32;suggestions.column_dimensions['C'].width=96
 wb.save(out/'核算.xlsx')
 with zipfile.ZipFile(out/'package.zip','w',zipfile.ZIP_DEFLATED) as z:
  for p in [*out.glob('*.docx'),out/'核算.xlsx']:z.write(p,p.name)
  z.writestr('source.pdf',files[info['id']][2])
 state.update(done=True,message='已生成',views=output,names=names,answers=answers if not output else [])
def worker(out,info,co,state):
 try:
  with serial:
   (out/'request.json').write_text(json.dumps(dict(company=co,name=info['name'],sections=info['sections']),ensure_ascii=False),encoding='utf8')
   proc=subprocess.Popen([str(PY),'-I','-B','-X','utf8',str(R/'runner.py'),str(out)],stdout=subprocess.PIPE,encoding='utf8',creationflags=subprocess.CREATE_NO_WINDOW)
   for line in proc.stdout:state['message']=line.strip()
   if proc.wait():raise ValueError('推理失败')
   state['message']='正在编排 Word 分册和核算表';make(out,info,co,state)
 except Exception as e:
  state.update(error='生成未完成，请核对原文');print(type(e).__name__,flush=True)
class Web(BaseHTTPRequestHandler):
 def log_message(self,*args):pass
 def send(self,data,kind='application/json',download=False):
  if not isinstance(data,bytes):data=json.dumps(data,ensure_ascii=False).encode()
  self.send_response(200);self.send_header('Content-Type',kind);self.send_header('Cache-Control','no-store');self.send_header('Content-Length',str(len(data)))
  if download:self.send_header('Content-Disposition','attachment')
  self.end_headers();self.wfile.write(data)
 def do_POST(self):
  if self.headers.get('Host')!=ADDR or self.headers.get('Origin')!=origin or self.headers.get('X-Bid')!='23':return self.send_error(403)
  try:
   n=int(self.headers['Content-Length'])
   if not 0<n<=33554432:return self.send_error(413)
   b=self.rfile.read(n)
   if self.path=='/read':return self.send(parse(b))
   if self.path=='/generate':
    req=json.loads(b);info=files[req['id']][0];co=req['company']
    if req.get('confirmTrial') is not True or not co.get('name','').strip():return self.send_error(400)
    if info['packs']:
     pack=next(x for x in info['packs'] if x['name']==req['pack'])
     info=dict(info,sections=[x for x in info['sections'] if pack['start']<=x['page']<=pack['end']],scores=[x for x in info['scores'] if pack['start']<=x[2]<=pack['end']],name=info['name']+' · '+pack['name'])
    if not info['sections']:raise ValueError('无可核对的评分条款')
    request_id=sha(json.dumps([info['id'],req['pack'],co],sort_keys=True).encode())
    with register:
     previous=pending.get(request_id)
     if previous and not (tasks[previous].get('done') or tasks[previous].get('error')):
      return self.send(dict(key=previous))
     key=secrets.token_hex(12);out=OUTPUT/key;out.mkdir(parents=True)
     tasks[key]=dict(message='等待模型',key=key)
     pending[request_id]=key
     threading.Thread(target=worker,args=(out,info,co,tasks[key]),daemon=True).start()
    return self.send(dict(key=key))
   self.send_error(404)
  except Exception:self.send(dict(error='无法处理该文件或标包'))
 def do_GET(self):
  if self.headers.get('Host')!=ADDR:return self.send_error(403)
  path=unquote(urlsplit(self.path).path)
  if path=='/':
   body=(R/'index.source.html').read_text(encoding='utf-8-sig')
   supplied=os.getenv('BID_COMPANY')
   if supplied:
    profile=json.loads(Path(supplied).read_text(encoding='utf-8-sig'))
    public={k:profile.get(k,'') for k in ('name','scope','cases')}
    payload=json.dumps(public,ensure_ascii=True).replace('<',r'\u003c')
    body=body.replace("profile.body={name:'',scope:'',cases:'',records:[]}","profile.body=Object.assign({records:[]},"+payload+")")
   return self.send(body.encode(),'text/html; charset=utf-8')
  if path in ('/pdf.min.mjs','/pdf.worker.min.mjs') and os.getenv('BID_PDFJS'):
   return self.send((Path(os.getenv('BID_PDFJS'))/path[1:]).read_bytes(),'text/javascript')
  if path=='/tender.pdf':return self.send((ASSETS/'tender.pdf').read_bytes(),'application/pdf')
  if path.startswith('/file/') and path[6:] in files:return self.send(files[path[6:]][2],'application/pdf')
  if path.startswith('/status/') and path[8:] in tasks:return self.send(dict(tasks[path[8:]]))
  m=re.fullmatch(r'/download/([a-f0-9]{24})/(bid.docx|\d\d.docx|package.zip|核算.xlsx)',path)
  if m and m[1] in tasks:
   f=OUTPUT/m[1]/m[2]
   if f.is_file():return self.send(f.read_bytes(),'application/octet-stream',True)
  if path=='/real21/source.pdf':
   f=(ASSETS.parent/path[1:]).resolve()
   if f.parent==ASSETS.parent/'real21' and f.is_file() and f.suffix in ('.pdf','.docx','.zip','.xlsx'):return self.send(f.read_bytes(),'application/pdf' if f.suffix=='.pdf' else 'application/octet-stream',f.suffix!='.pdf')
  self.send_error(404)
if __name__=='__main__':ThreadingHTTPServer(('127.0.0.1',PORT),Web).serve_forever()

