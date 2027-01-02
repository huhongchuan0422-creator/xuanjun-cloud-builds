from pathlib import Path
import json,re,hashlib,threading,subprocess,sys,zipfile,html,os,secrets
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlsplit,unquote
import docx,openpyxl
from docx.table import Table
from openpyxl.styles import Font,PatternFill,Alignment
from intake import read_pdf
from compose import build
from audit import review
R=Path(__file__).resolve().parent
ROOT=Path(os.getenv('BID_WORKSPACE',str(R.parents[2])))
ASSETS=Path(os.getenv('BID_ASSETS',str(ROOT/'outputs/bid-review/live23')))
OUTPUT=Path(os.getenv('BID_OUTPUT',str(ASSETS/'runs')))
PORT=int(os.getenv('BID_PORT','18768'))
ADDR=f'127.0.0.1:{PORT}'
origin='http://'+ADDR
files={}; tasks={}; pending={}; register=threading.Lock(); serial=threading.Lock(); public_queue=threading.BoundedSemaphore(2)
sha=lambda b:hashlib.sha256(b).hexdigest()
def allowed_source(b):
    # Only public material designated by the operator. Never accept a client flag.
    for name in os.getenv('BID_PUBLIC_FILES','').split(os.pathsep):
        if name and Path(name).is_file() and Path(name).read_bytes()==b:return True
    return False
def parse(b):
    h=sha(b)
    if h not in files:
        info,pages=read_pdf(b)
        files[h]=(info,pages,b)
    return files[h][0]
def select(info,key):
    pack=next(p for p in info['packs'] if p['name']==key)
    parts={**info,**pack,'name':info['name'],'pack':key}
    parts.pop('packs')

    return parts

def book(out,info,rows):
    wb=openpyxl.Workbook()
    w=wb.active;w.title='评分索引'
    w.append(['包段','评分因素','分值','PDF页','原件条款'])
    for s in info['sections']:w.append([info['pack'],s['title'],s['points'],s['page'],s['requirement']])
    w.append(['','已提取分值合计',sum(x[1] for x in info['scores']),'应为',info['total']])
    for title,subset in [('逐条审标',rows),('企业补件',[x for x in rows if x['status']=='待企业补件'])]:
        w=wb.create_sheet(title);w.append(['分类','事项','分值上限','PDF页','状态','依据','下一步'])
        for x in subset:w.append([x['category'],x['title'],x['points'],x['page'],x['status'],x['reason'],x['action']])
    if info.get('mandatory'):
        w=wb.create_sheet('实质性要求')
        w.append(['原件页码','实质性要求','拟响应','所需证明','确认状态'])
        for item in info['mandatory']:
            w.append([item['page'],item['requirement'],item['response'],item['proof'],'待企业确认'])
    w=wb.create_sheet('报价核算')
    w.append(['核对项','金额或分值','依据'])
    bound=info.get('limit') is None and info.get('budgetBinding') and info.get('budget')
    w.append(['预算上限（元）' if bound else '最高限价（元）',bound or info.get('limit'),'仅按本包原文。遇变更需复核'])
    w.append(['本企业报价（元）',None,'由企业审批后填写'])
    w.append(['最低合格报价（元）',None,'仅供试算'])
    price=next((s for s in info['sections'] if re.search('报价|价格',s['title'])),None)
    w.append(['价格分上限',price['points'] if price else None,'以原件计分口径为准'])
    w.append(['限价核对','=IF(OR(NOT(ISNUMBER(B2)),NOT(ISNUMBER(B3)),B3<=0),"待核",IF(B3>B2,"超限","限价以内"))'])
    if price and re.search('低价优先|报价最低|最低.{0,8}基准价',price['requirement']):
        w.append(['价格分试算','=IF(OR(COUNT(B2:B5)<>4,B4<=0,B4>B3,B3>B2),"待核",ROUND(B4/B3*B5,2))','不代表实际得分'])
    for sheet in wb:
        sheet.freeze_panes='A2'
        for i,width in enumerate([25,35,16,13,52,60,52],1):sheet.column_dimensions[chr(64+i)].width=width
        for r in sheet.rows:
            sheet.row_dimensions[r[0].row].height=min(360,max(36,16*max(len(str(c.value))//26+1 for c in r)))
            for c in r:
                if c.data_type=='f' and not(sheet.title=='报价核算' and c.coordinate in ('B6','B7')):c.data_type='s'
                c.alignment=Alignment(wrap_text=True,vertical='center')
                if c.row==1:
                    c.font=Font(bold=True,color='FFFFFF');c.fill=PatternFill('solid',fgColor='1852AA')
    if info.get('splitQuote'):
        q=info['splitQuote']
        w.append([q['fixed'],q['price'],'原件固定金额（元）'])
        w.append([q['other'],'=IF(ISNUMBER(B3),B3-'+str(q['price'])+',"待核")','分项上限（元）',q['cap']])
    wb.save(out/'核算.xlsx')

def make(out,info,co,state):
    assessed=json.loads((out/'analysis.json').read_text(encoding='utf8'))
    info.update({k:assessed[k] for k in ('name','pack','packCode','code','scope','limit','budget','budgetBinding','splitQuote','payment','deadline','validity','duration','quality','joint','buyer','issues','sections','scores','outline','forms','noSubcontract','mandatory','total') if k in assessed})
    raw=json.loads((out/'answers.json').read_text(encoding='utf8'))
    answers=raw['answers']
    if len(answers)!=len(info['sections']):raise ValueError('章节数量不一致')
    chapters=build(out,files[info['id']][1],info,co,answers)
    output=[];names=[]
    for path in sorted(out.glob('*.docx')):
        if path.name=='bid.docx':continue
        pieces=[]
        for b in docx.Document(path).iter_inner_content():
            if isinstance(b,Table):pieces.append('<div class="scroll"><table>'+''.join('<tr>'+''.join('<td>'+html.escape(c.text)+'</td>' for c in row.cells)+'</tr>' for row in b.rows)+'</table></div>')
            elif b.text.strip():pieces.append('<p>'+html.escape(b.text)+'</p>')
        output.append(''.join(pieces));names.append(path.name)
    if len(names)!=len(chapters):raise ValueError('分册不齐')
    state['message']='正在逐条审标'
    rows=review(info,co,answers,docx.Document(out/'bid.docx'),chapters)
    if info.get('mandatory'):
        document=docx.Document(out/'bid.docx')
        body=''.join([p.text for p in document.paragraphs]+[c.text for t in document.tables for row in t.rows for c in row.cells])
        body=re.sub(r'\s+','',body)
        for item in info['mandatory']:
            proposed=re.sub(r'\s+','',item['response'])
            present=proposed and proposed in body
            rows.append(dict(category='实质性要求',title=item['requirement'],points='',page=item['page'],
                             status='待企业补件' if present else '不通过',
                             reason='拟响应已列入，请确认履约能力' if present else '合册未定位到本条响应',
                             action=item['proof'] or '核对原件并确认是否满足'))
    book(out,info,rows)
    with zipfile.ZipFile(out/'package.zip','w',zipfile.ZIP_DEFLATED) as z:
        for p in [*out.glob('*.docx'),out/'核算.xlsx']:z.write(p,p.name)
        z.writestr('source.pdf',files[info['id']][2])
    state.update(done=True,analysis=assessed,message='已生成',views=output,names=names,chapters=chapters,review=rows)

def worker(out,info,co,state):
    try:
        public=allowed_source(files[info['id']][2])
        with (public_queue if public else serial):
            request=dict(pages=files[info['id']][1],code=info['code'],deadline=info['deadline'],buyer=info['buyer'],public=public,name=info['name'],pack=info['pack'],packCode=info.get('packCode',''),scope=info['scope'],sections=info['sections'],outline=[x['title'] for x in info['outline']],terms={k:info.get(k) for k in ['duration','quality','validity','code','limit']})
            (out/'request.json').write_text(json.dumps(request,ensure_ascii=False),encoding='utf8')
            proc=subprocess.Popen([sys.executable,'-I','-B','-X','utf8',str(R/'runner.py'),str(out)],stdout=subprocess.PIPE,encoding='utf8',creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
            for line in proc.stdout:
                if line.startswith('起草 ') and 'analysis' not in state:
                    state['analysis']=json.loads((out/'analysis.json').read_text(encoding='utf8'))
                state['message']=line.strip()
            if proc.wait():raise ValueError('模型未完成，检查授权和可用服务')
            state['message']='正在编排 Word 分册和核算表'
            make(out,info,co,state)
    except Exception as e:
        state.update(error='生成未完成，请核对原文和可用的模型服务')
        print(type(e).__name__,flush=True)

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
    info=select(info,req['pack'])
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
  m=re.fullmatch(r'/download/([a-f0-9]{24})/(bid\.docx|\d{2,3}\.docx|package\.zip|核算\.xlsx)',path)
  if m and m[1] in tasks:
   f=OUTPUT/m[1]/m[2]
   if f.is_file():return self.send(f.read_bytes(),'application/octet-stream',True)
  if path=='/real21/source.pdf':
   f=(ASSETS.parent/path[1:]).resolve()
   if f.parent==ASSETS.parent/'real21' and f.is_file() and f.suffix in ('.pdf','.docx','.zip','.xlsx'):return self.send(f.read_bytes(),'application/pdf' if f.suffix=='.pdf' else 'application/octet-stream',f.suffix!='.pdf')
  self.send_error(404)
if __name__=='__main__':ThreadingHTTPServer(('127.0.0.1',PORT),Web).serve_forever()

