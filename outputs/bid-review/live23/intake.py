"""Read the supplied tender. Page numbers are physical PDF pages, starting at one."""
import hashlib,io,re,unicodedata
from datetime import datetime,timezone,timedelta
import pypdf
from scoring import analyze
from compose import outline

def normalize(s):
    return re.sub(r'\s+','',unicodedata.normalize('NFKC',s)).replace('∶',':')
def first(t,pat,stop,maxlen=100):
    m=re.search(pat,t)
    if m:
        return re.split(stop,t[m.end():m.end()+maxlen],1)[0].strip('、,。:;.- ')
    return ''

def basics(pages):
    front='\n'.join(normalize(p) for p in pages[:14])
    cover=normalize(pages[0])
    title=first(front,r'(?:采购)?项目名称[:】]+',r'(?:[一二三四五六七八九\d]+[.、])?(?:采购(?:项目)?编号|项目编号|采购方式|采购人|采购预算|预算金额|包号|项目名称|项目地点|招标人|采购机构|服务地点|标段|招标范围|资金来源|项目概况|标的名称)|[;。\n]')
    if not title or len(title)<6:
        title=first(cover,r'^[\d—-]*',r'(?:公开)?招标文件|采购文件|竞争性磋商文件|采购编号|项目编号')
    # Some covers put the procurement category above the title.
    if not title or re.fullmatch(r'(?:服务|货物|工程|采购|通用|政府采购)(?:类|类项目)?',title):
        title=first(cover,r'(?:招标|采购|竞争性磋商)文件(?:采购项目名称|项目名称)?[:】]*',r'(?:采购项目|项目|采购|招标)编号|招标人|采购人|采购单位|招标代理|代理机构')
        if not title or len(title)>75:
            title=first(front,r'现对',r'进行(?:公开招标|竞争性磋商|采购)|[。\n]')
    code=first(front,r'(?:(?:采购|招标)?项目|招标|采购)编号[:】]+',r'[一二三四五六七八九十]+、|\d\.(?=\D)|[;。\n]|(?:招标人|代理机构|采购人|采购单位|采购方式|采购项目名称|项目名称|项目预算|采购预算|采购代理|招标代理|预算金额|标段编号|招标文件|包号|时间|日期)[:、]?',65)
    buyer=first(front,r'(?:采购人|招标人|采购单位)(?:名称)?:',r'(?:招标代理|代理机构|集中采购机构|采购代理|地址|时间|日期|联系人|电话|邮编|项目名称)[:、]?|[;。\n]',60)
    dates=[]
    pat=r'(\d{4})[年./-](\d{1,2})[月./-](\d{1,2})日?(?:上午|下午|北京时间|T)?(\d{1,2})[:时点](\d{1,2})(?:[:分](\d\d)秒?)?'
    for i,page in enumerate(pages[:16],1):
        line=normalize(page)
        for m in re.finditer(pat,line):
            before=line[max(0,m.start()-28):m.start()]
            after=line[m.end():m.end()+35]
            if not (re.search(r'(投标截止|递交截止|提交截止|开标时间|响应文件提交截止|开启时间|递交投标文件截止)',before) or re.search(r'前(?:递交|提交|上传)(?:加密)?(?:投标|响应)',after)):continue
            try:
                dt=datetime(*(int(n or 0) for n in m.groups()),tzinfo=timezone(timedelta(hours=8)))
                if '下午' in before and dt.hour<12:dt=dt.replace(hour=dt.hour+12)
                dates.append((i,dt.isoformat()))
            except ValueError:pass
    unique=set(t for _,t in dates)
    def pick(label):
        return first(front,label+r'[:：]?',r'[;。\n]|(?:\d+[.、])+(?=[^\d])|(?:投标保证金|服务质量|服务地点|服务期限|验收标准|本项目|是否接受|投标承诺函|是否允许)',68)
    joint='不接受' if re.search('不(?:接受|允许)联合体|是否接受联合体投标:否',front) else '接受' if re.search('接受联合体投标:是|允许联合体投标',front) else '待核实'
    return dict(joint=joint,name=title or '项目名称待核',code=code,buyer=buyer,
        deadline=next(iter(unique)) if len(unique)==1 else '',dates=dates,
        duration=pick(r'(?:合同履行期限|服务期限|服务期|合同期限):'),
        quality=pick('(?:服务质量|质量要求):'),
        validity=first(front,r'投标有效期:?(?=(?:自|从|不少于|\d|投标截止))',r'[;。\n]|(?<=天)|(?<=日)\d\.',55))

def attach_scope(pages,pack,names):
    name=normalize(pack['name'])
    demand=False;chunks=[]; active=True
    for i,page in enumerate(pages,1):
        clean=normalize(page)
        begin=re.search(r'(?:第[一二三四五六七八九十\d]+章|第[一二三四五六七八九十\d]+部分)(?:项目)?(?:采购需求|服务内容|项目需求|招标需求|服务要求|技术要求|用户需求|技术规格|采购内容)',clean)
        if begin and not re.search(r'目录|\.{4,}',clean[:begin.start()]):
            clean=clean[begin.end():];demand=True
        if not demand:continue
        if re.search(r'第[一二三四五六七八九十\d]+(?:章|部分)(?:评标|合同|投标|响应|磋商|采购文件格式)|统计上大中小微型企业划分',clean):break
        if len(names)>1:
            markers=list(re.finditer(r'(?<![A-Za-z0-9])(?:第)?([A-Z]|\d{1,2})(?:包|标段)(?=[:、。]|采购需求|服务范围)',clean))
            pos=0
            for mark in markers:
                if active and clean[pos:mark.start()]:chunks.append((i,clean[pos:mark.start()]))
                active=normalize(mark.group(1))==re.sub(r'第|包|标段','',name)
                pos=mark.end()
            clean=clean[pos:]
        if active and clean:chunks.append((i,clean))
    text='\n'.join(f'P{n} {x}' for n,x in chunks if len(x)>5)
    if not text and len(names)==1:
        text='\n'.join('P%d '%i+normalize(line) for i,p in enumerate(pages[:12],1) for line in p.splitlines() if re.search('服务内容|采购内容|采购范围|项目概况|招标范围',line))
    return text[:14000]

def read_pdf(b):
    pdf=pypdf.PdfReader(io.BytesIO(b))
    pages=[p.extract_text() or '' for p in pdf.pages]
    if len(normalize(''.join(pages)))<300:raise ValueError('缺可提取正文')
    info=basics(pages)
    info.update(id=hashlib.sha256(b).hexdigest(),pages=len(pages),outline=outline(pages))
    found=analyze(pages)
    packs=found['packs']
    names=[g['name'] for g in packs]
    if not packs:raise ValueError('未识别到可选标包')
    for pack in packs:
        pack['scope']=attach_scope(pages,pack,names)
        pack.setdefault('issues',[])
        pack.setdefault('total',100)
        if not pack['scope']:pack['issues'].append('未定位到独立采购需求，请核对服务范围')
        if not info['outline']:pack['issues'].append('未定位投标格式目录')
        if len({v for _,v in info['dates']})>1:pack['issues'].append('截止或开标时间有多个日期，需回原文核实')
        if not pack['sections']:pack['issues'].append('未取得对应包段评分条款')
    info.update(packs=packs,packNames=names)
    return info,pages
