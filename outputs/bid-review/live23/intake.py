"""Read the supplied tender. Page numbers are physical PDF pages, starting at one."""
import hashlib,io,re,unicodedata
from decimal import Decimal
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

def _rows(page):
    """Collapse a duplicated PDF text layer, preserving numeric cell boundaries."""
    rows=[]
    for line in page.splitlines():
        line=normalize(line)
        if line and (not rows or rows[-1]!=line or line.isdecimal()):
            rows.append(line)
    return rows


def _budget(lines):
    explicit=set()
    tables=set()
    for i,line in enumerate(lines):
        m=re.search(r'(?:项目|采购)?预算(?:金额|价|总额)?(?:\((万?元)\))?[:为]*(?:人民币|¥)?([\d,]+(?:\.\d+)?)(万?元)(?![\d.])',line)
        if m:
            explicit.add(Decimal(m[2].replace(',',''))*(10000 if m[3]=='万元' else 1))
        elif re.fullmatch(r'(?:项目|采购)?预算(?:金额|价|总额)?(?:\((万?元)\))?[:为]?',line):
            for row in lines[i+1:i+14]:
                if re.search('最高限价|控制价|资格要求',row):break
                v=re.fullmatch(r'(?:人民币|¥)?(\d[\d,]*(?:\.\d+)?)(万?元)?',row)
                if not v or (not v[2] and not re.search(r'[,.]',row) and len(row)<5):continue
                unit=v[2] or ('万元' if '万元' in line else '元')
                tables.add(Decimal(v[1].replace(',',''))*(10000 if unit=='万元' else 1))
                break
    found=explicit or tables
    if len(found)==1:
        value=next(iter(found))
        return int(value) if value==int(value) else float(value)
    return None


def _identity(lines):
    for i,line in enumerate(lines):
        field=re.search(r'(?:(?:采购|招标)?项目|招标|采购)编号[:】]+',line)
        if not field:continue
        value=line[field.end():] or (lines[i+1] if i+1<len(lines) else '')
        value=re.split(r'[\s;。，、]|采购计划|代理机构|采购人|招标人|采购单位|日期|项目名称|(?:政府)?采购方式|\((?:服务|工程|货物)类',value)[0]
        if re.search('[A-Za-z0-9]',value) and len(value)<=65:
            return value
    return ''


_PACK_FIELD = r'(?:(?:采购包|合同包|标包|包件|标段|包)(?:编号|号|名称))'


def _cover_pack(page):
    """Read an explicit single identifier, never infer it from a project ID."""
    rows=_rows(page)
    codes=set()
    for i,row in enumerate(rows):
        m=re.search(_PACK_FIELD+r'(?<!名称)[:【\[]',row)
        if not m:
            continue
        value=row[m.end():] or (rows[i+1] if i+1<len(rows) else '')
        value=re.split(_PACK_FIELD+r'|采购人|招标人|采购代理机构',value,1)[0]
        code=re.fullmatch(r'[【\[(]?第?([A-Za-z\d][A-Za-z\d._/-]{0,63}|[一二三四五六七八九十]+)(?:包|标段)?[】\])]?',value)
        if code:
            codes.add(code[1])
    return codes.pop() if len(codes)==1 else ''


def _notice_pack(pages):
    """Use an unambiguous pack reference in a notice, not a count or subcontract clause."""
    front='\n'.join(normalize(page) for page in pages[:12])
    refs=re.findall(r'(?<!分)(?:采购包|合同包|标包|包件|包|标段)(?:号|编号)?[:【(]*'
                    r'([A-Z]|\d{1,3})[】)]?(?=[:、]?(?:(?:专门|非专门)?面向|预留|采购内容|采购需求|最高限价|预算金额|服务范围))',front)
    return refs[0] if len(set(refs))==1 else ''


def basics(pages):
    rows=[_rows(p) for p in pages[:20]]
    lines=[line for page in rows for line in page]
    front='\n'.join(''.join(r) for r in rows)
    cover=''.join(rows[0])
    title=first(front,r'(?:采购)?项目名称[:】]+',r'(?:[一二三四五六七八九\d]+[.、])?(?:代理机构(?:内部)?编号|预算编号|采购计划(?:备案)?号|采购(?:项目)?编号|项目编号|采购方式|采购人|采购预算|预算金额|包号|项目名称|项目地点|招标人|采购机构|服务地点|标段|招标范围|资金来源|项目概况|标的名称)|[;。\n]')
    if not title or len(title)<6:
        title=first(cover,r'^[\d—-]*',r'(?:公开)?招标文件|采购文件|竞争性磋商文件|采购编号|项目编号')
    # Some covers put the procurement category above the title.
    if not title or re.fullmatch(r'(?:服务|货物|工程|采购|通用|政府采购)(?:类|类项目)?',title):
        title=first(cover,r'(?:招标|采购|竞争性磋商)文件(?:采购项目名称|项目名称)?[:】]*',r'(?:采购项目|项目|采购|招标)编号|招标人|采购人|采购单位|招标代理|代理机构')
        if not title or len(title)>75:
            title=first(front,r'现对',r'进行(?:公开招标|竞争性磋商|采购)|[。\n]')
    title=re.split(_PACK_FIELD+r'(?=[:【\[])',title,1)[0].strip('【】[]')
    code=re.split(_PACK_FIELD+r'(?=[:【\[])',_identity(lines),1)[0].strip('【】[]')
    buyer=first(front,r'(?:采购人|招标人|采购单位)(?:名称)?:',r'(?:招标代理|代理机构|集中采购机构|采购代理|地址|时间|日期|联系人|电话|邮编|项目名称)[:、]?|[;。\n]',60)
    buyer=re.sub(r'^(.{4,})\1$',r'\1',buyer)
    title=re.sub(r'^(.{6,})\1$',r'\1',title)
    dates=[];openings=[]
    pat=r'(\d{4})[年./-](\d{1,2})[月./-](\d{1,2})日?(?:上午|下午|北京时间|T)?(\d{1,2})[:时点](\d{1,2})(?::(\d\d)|分(\d\d)秒)?'
    for i,page in enumerate(pages[:20],1):
        line=normalize(page)
        for m in re.finditer(pat,line):
            before=line[max(0,m.start()-28):m.start()]
            after=line[m.end():m.end()+35]
            if re.search(r'(?:开始|起始|发售|领取|获取|报名|澄清|质疑|保证金)(?:文件)?(?:截止)?(?:时间|日期)?[:为(]*$',before):continue
            is_closing=bool(re.search(r'投标截止|递交截止|提交截止|响应文件提交截止|(?:递交|提交)投标文件截止',before) or re.search(r'前(?:递交|提交|上传)(?:加密)?(?:投标|响应)',after))
            if not is_closing and re.search(r'截止时间[:为]*$',before):
                is_closing=bool(re.search(r'提交投标文件截止|投标截止|投标文件递交',line[max(0,m.start()-110):m.start()]))
            if not is_closing and not re.search(r'开标时间|开启时间',before):continue
            try:
                dt=datetime(*(int(n) for n in m.groups()[:5]),int(m[6] or m[7] or 0),tzinfo=timezone(timedelta(hours=8)))
                if '下午' in before[-4:]+m[0] and dt.hour<12:dt=dt.replace(hour=dt.hour+12)
                (dates if is_closing else openings).append((i,dt.isoformat()))
            except ValueError:pass
    if not dates and re.search('(?:投标截止时间|投标文件递交截止时间)(?:与|同)开标时间',front):
        dates=openings
    unique=set(t for _,t in dates)
    def pick(label):
        return first(front,label+r'[:：]?',r'[;。\n]|(?:\d+[.、])+(?=[^\d])|(?:投标保证金|服务质量|服务地点|服务期限|验收标准|本项目|是否接受|投标承诺函|是否允许)',68)
    joint='不接受' if re.search(r'不(?:接受|允许)联合体|(?:接受|允许)?联合体(?:投标|参加)?(?:包\d+)?[:为]?(?:否|不接受|(?:□是)?[☑■√✓]否)',front) else '接受' if re.search(r'接受联合体投标:[☑■√✓]?是|允许联合体投标',front) else '待核实'
    validity=first(front,r'投标有效期:?(?=(?:自|从|不少于|\d|投标截止))',r'[;。\n]|(?<=天)|(?<=日)\d\.',55)
    if not re.search(r'\d+(?:个)?(?:日历)?[天日月]',validity):
        v=re.search(r'投标有效期[^。;\n]{0,32}?(\d{1,3}(?:个)?(?:日历)?[天日月])',front)
        validity=v[1] if v else ''
    duration=pick(r'(?:合同履行期限|服务期限|服务期|合同期限):')
    parts=re.search(r'合同履行期限:\s*(\(\d+\)[^。\n]{1,250})',front)
    if parts:
        duration=parts[1]
    if not duration:
        d=re.search(r'(?:服务期(?:限)?|合同履行期限)[:为]?([一二三四五六七八九十\d]+(?:个)?(?:年|月|日历天|日历日))',front)
        duration=d[1] if d else ''
    agency=re.search(r'代理机构(?:内部)?(?:招标)?编号[:：]([A-Za-z0-9][A-Za-z0-9_./-]{2,60})',front)
    return dict(agencyCode=agency[1] if agency else '',joint=joint,name=title or '项目名称待核',code=code,buyer=buyer,
        budget=_budget(lines),openings=openings,
        deadline=next(iter(unique)) if len(unique)==1 else '',dates=dates,
        duration=duration,
        quality=pick('(?:服务质量|质量要求):'),
        validity=validity)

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
    if len(packs)==1 and packs[0]['name']=='整份文件':
        explicit=_cover_pack(pages[0]) or _notice_pack(pages)
        if explicit:
            packs[0]['name']=explicit+'包' if re.fullmatch(r'[A-Za-z]|\d{1,3}|[一二三四五六七八九十]+',explicit) else explicit
            packs[0]['packCode']=explicit
    if len(packs)==1 and packs[0]['name']=='整份文件' and len(info['code'])>4:
        codes=set(re.findall(r'(?:包号|标包编号|包编号|标段编号).{0,200}?('+re.escape(normalize(info['code']))+r'[-_/][0-9A-Za-z]{1,8})(?![0-9A-Za-z])',normalize(''.join(pages))))
        if len(codes)==1:
            packs[0]['name']=codes.pop()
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
