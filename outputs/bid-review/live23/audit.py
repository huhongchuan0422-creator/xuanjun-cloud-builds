"""Check the assembled bid against the selected lot, not the generation prompt."""
import re
import unicodedata
from collections import Counter
from decimal import Decimal, InvalidOperation


def _text(value):
    return re.sub(r'\s+', '', unicodedata.normalize('NFKC', str(value or '')))


def _key(value):
    s = re.sub(r'^(?:第[一二三四五六七八九十百\d]+[章节部分篇卷]+|[(]?[一二三四五六七八九十百\d]+[、.)]|\d+(?=[\u4e00-\u9fff]))+', '', _text(value))
    return re.sub(r'[^\w]', '', re.sub(r'\((?:\d+[-~至])?\d+(?:\.\d+)?分\)', '', s))


def _number(value):
    try:
        n = Decimal(str(value).replace(',', '').replace('，', '').strip())
        return n if n.is_finite() else None
    except InvalidOperation:
        return None


def _blocks(doc):
    for part in doc.iter_inner_content():
        if hasattr(part, 'rows'):
            yield '\n'.join('|'.join(_text(c.text) for c in row.cells) for row in part.rows), True
        elif part.text.strip():
            yield _text(part.text), False


def _grams(s):
    return {s[i:i+3] for i in range(len(s)-2)}


def _lots(text):
    return set(re.findall(r'(?<!国家)(?<!全国)(?<!门前)(?<!责任)(?<!售后)(?<![A-Z0-9每同任唯统逐])(?:第?[一二三四五六七八九十\d]+|[A-Z])(?:标包|包|标段)(?!括|含|装|干|区|责任|服务期|政策)', _text(text).upper()))


def _amounts(text):
    # Only amounts explicitly labelled as offered totals. A budget is not an offer.
    found = set()
    for s in text.splitlines():
        if re.search(r'限价|预算|基准价|价格分|投标报价得分', s):
            continue
        m = re.search(r'(?:投标总报价|投标总价|投标报价|报价合计|报价小写|小写)[|:人民币￥¥()元]*([+-]?\d[\d,]*(?:\.\d+)?)(万?元)?(?![\d,.%])', s)
        if m:
            n = _number(m[1])
            if n is not None:
                found.add(n * (10000 if m[2] == '万元' else 1))
    return found


_MISSING = re.compile(r'【[^】]*】|_{3,}|未通过原文核对|待补充|待企业|待提供|尚未提供|待签署')
_PRICE = re.compile(r'报价|价格分|价格评分|评标价|投标价|折扣率|下浮率|投标费率')
_EVIDENCE = re.compile(r'业绩|同类合同|类似合同|证书|资质|职称|学历|资格证|资格证明|从业经历|任职经验|财务状况|软件著作权|专利|获奖|荣誉|社保证明|复印件|扫描件|原件备查|照片|证明材料|加盖.*?公章|合同附件')


def review(info, company, answers, doc, chapters):
    """Return checklist rows. Points are ceilings, never an estimate of awarded marks."""
    rows = []

    def add(category, title, page, status, reason, action='', points=0):
        rows.append(dict(category=category, title=str(title), page=page or '', status=status,
                         reason=reason, action=action, points=points))

    blocks = list(_blocks(doc))
    body = '\n'.join(x for x, _ in blocks)
    selected = info.get('pack') or info.get('lot')
    pack = _text(selected.get('name') if isinstance(selected,dict) else selected)
    for problem in info.get('issues') or []:
        add('原件', '需核对的解析结果', '', '待复核', str(problem), '对照原件及补遗确认后再定稿')
    full = _text(body)
    for field, title in [('name', '项目名称'), ('code', '项目编号'), ('pack', '标包')]:
        value = pack if field=='pack' else _text(info.get(field))
        if field=='pack' and value=='整份文件':
            add('归属',title,'','待复核','原文未识别明确包号','确认确为单包且无需单独标明包段')
        elif not value or value.endswith('待核'):
            add('归属', title, '', '待复核', '未提取到'+title, '核对封面和招标公告')
        elif value not in full:
            add('归属', title, '', '不通过', '正文未找到'+title+' '+value, '检查封面及投标函')
    if not _text(company.get('name')):
        add('归属', '投标主体', '', '待企业补件', '未提供投标人全称', '核对营业执照及授权')
    elif _text(company['name']) not in full:
        add('归属', '投标主体', '', '不通过', '标书没有带入当前企业全称', '核对封面、投标函及声明')

    scores = list(info.get('scores') or [])
    sections = list(info.get('sections') or [])
    outline = list(info.get('outline') or [])
    labels = {_key(k) for k in chapters}
    lot_names = {_text(x).upper() for x in info.get('packNames') or []}
    if len(lot_names)>1 and pack.upper() not in lot_names:
        add('归属', '目标标包', '', '不通过', '多包项目未锁定有效标包', '先选包再重新生成')
    if pack:
        lot_text=body
        for fld in ('agencyCode','code'):
            if info.get(fld):lot_text=lot_text.replace(str(info[fld]),' ')
        actual = _lots(lot_text) | {k for k in lot_names if len(k)>1 and re.search(r'(?<![0-9A-Z])'+re.escape(k)+r'(?!括|含|装|干)',body.upper())}
        def number(label):
            match=re.fullmatch(r'(?:第|标包|标段|包)?([一二三四五六七八九十0-9A-Z]+)(?:标包|包|标段)?',label.upper())
            if not match:return label
            value=match[1]
            return str('一二三四五六七八九十'.index(value)+1) if len(value)==1 and value in '一二三四五六七八九十' else value
        others = {x for x in actual - _lots(pack) - {pack.upper()} if number(x)!=number(pack)}
        if others:
            add('归属', '标包混用', '', '不通过', '正文含其他包段标识 '+ '、'.join(sorted(others)), '核对范围、报价和评分依据，移除其他包段')
    if not outline:
        add('格式', '投标目录', '', '不通过', '未识别投标文件格式', '核对原件目录、格式章及其附件')
    # Locate the chapter in the final document; its name in the TOC alone is insufficient.
    headings = {i:_key(b.text) for i,b in enumerate(
        b for b in doc.iter_inner_content() if hasattr(b,'rows') or b.text.strip())
        if not hasattr(b,'rows') and b.style.name=='Heading 1'}
    starts = []
    for spec in outline:
        k = _key(spec['title'])
        matches = [n for n,v in headings.items() if k and v==k]
        if not headings:
            matches = [n for n,(t,table) in enumerate(blocks) if not table and k and _key(t)==k]
        starts.append(matches[-1] if matches else -1)
    for i,spec in enumerate(outline):
        title = spec['title']
        k = _key(title)
        start = starts[i]
        end = next((p for p in starts[i+1:] if p>start), len(blocks))
        content = '\n'.join(x for x,_ in blocks[start+1:end]) if start>=0 else ''
        before = len(rows)
        def chapter(status, why, fix=''):
            add('格式', title, spec.get('page'), status, why, fix)
        if start<0 or k not in labels or not content.strip():
            chapter('不通过', '缺分册、缺正文或仅有目录项', '按原件补齐本章及附表')
            continue
        if any(n>=start for n in starts[:i]):
            chapter('不通过', '正文顺序与原件目录不符', '按原件顺序重新编排')
        template = _text(spec.get('text'))
        for term in ('投标函附录','开标一览表','中小企业声明函','投标承诺函','反商业贿赂承诺书','信用承诺函','授权委托书','法定代表人身份证明'):
            if term in template and term not in _text(title+content):
                chapter('待复核' if '如有' in template else '不通过', '缺少格式项 '+term, '核对该项是否适用并补齐原表')
        if re.search('一览表|明细表|分项报价表|基本情况表|汇总表', title+template) and not any(t for _,t in blocks[start+1:end]):
            chapter('待复核', '未找到原生表格', '核对表头、明细行及签章区')
        if _MISSING.search(content):
            chapter('待企业补件', '正文仍有待填字段', '按企业原件填写，核对签署权限')
        elif len(rows)==before:
            chapter('通过', '已定位本章非空正文，仅核结构')
    if re.search('签字|盖章|公章|签章', body):
        add('签署','签字盖章','','待企业补件','签署栏不代表已签署','授权人核对各函件、附件及电子签章')
    else:
        add('签署','签署位置','','待复核','未找到签署标识','核原件签章要求')

    limit = _number(info.get('limit'))
    if limit is None and info.get('budgetBinding'):
        limit = _number(info.get('budget'))
    amounts = _amounts(body)
    if not amounts:
        add('报价','投标总价','','待企业补件','未识别经确认的唯一金额','由企业核定报价、成本及大小写，不能用限价代替')
    elif len(amounts)>1 or min(amounts)<=0 or (limit is not None and max(amounts)>limit):
        add('报价','投标总价','','不通过','发现多种总价、非正金额或超出限价','核对投标函、附表、币种、期间及金额单位')
    else:
        add('报价','投标总价','','待复核','已识别总价，尚需确认口径及授权','核对分项合计、大小写与最新限价')
    if limit is None:
        add('报价','限价','','待复核','未确认金额限价','核实费率、单价或总价要求和最新补遗')
    expected = _number(info.get('total') or 100)
    values = [_number(x[1]) for x in scores]
    if not scores or any(n is None or n<=0 for n in values) or expected is None or sum(values)!=expected:
        add('评分结构','分值合计','','不通过','评分缺失、分值无效或合计不符','检查标包、父子项重复和分页漏项')
    else:
        add('评分结构','分值合计','','通过',f'已提取 {len(scores)} 项，合计 {expected} 分，仅核算术')
    keys = [_key(s['title']) for s in sections]
    counts = Counter(_key(r[0]) for r in scores)
    used = set()
    previous = []
    for title,points,page in scores:
        key = _key(title)
        def mark(status, why, fix=''):
            add('评分',title,page,status,why,fix,points)
        idx = next((i for i,k in enumerate(keys) if i not in used and k==key),None)
        if counts[key]>1:
            add('评分结构',title,page,'待复核','评分项同名','确认分项是否拆分正确，避免重复计分')
        if idx is None:
            mark('不通过','评分依据与响应章节未关联','定位原文，重新拆分并关联')
            continue
        used.add(idx)
        req = _text(sections[idx].get('requirement'))
        ans = _text(answers[idx]) if idx<len(answers) else ''
        if not ans or ans not in full:
            if _PRICE.search(key) or _EVIDENCE.search(key+req):
                mark('不通过','缺少本项响应正文','补充正文并区分企业证明与文字响应')
            else:
                mark('不通过','缺逐项正文或未写入合册','补写本项并核对合册')
            continue
        if _PRICE.search(key):
            mark('待复核' if amounts else '待企业补件','无有效评审基准不能给出价格得分','核准本企业报价和本包计分公式')
            continue
        if _EVIDENCE.search(key+req) or _MISSING.search(ans):
            mark('待企业补件','资料记录或文字承诺不能证明得分','按本条核实证件、数量、适用时间及证明附件')
            continue
        if len(ans)<36 or re.search(r'我方业务[:：]|工作主题[:：]|原文要点[:：]|谁来|([^。；！？\n]{30,}[。；！？]).*?\1|[，、；：,:]$|(?:进行|根据|以及|如下|针对)[。.]?$',ans):
            mark('不通过','响应过短、含提示残句或重复片段','补具体措施、责任人及验收记录')
            continue
        grams = _grams(ans.replace(key,''))
        repeat = next((other for other,g in previous if grams and len(grams & g)/min(len(grams),len(g))>.74),None)
        if grams:
            previous.append((title,grams))
        if repeat:
            mark('不通过','与“'+str(repeat)+'”高度重复','分别针对不同要求编写措施')
        elif ans in req or (grams and len(grams & _grams(req))/len(grams)>.85):
            mark('不通过','响应复述评分条款','补实施步骤及可交付成果')
        elif not req or len(grams & _grams(req+_text(info.get('scope'))))<2:
            mark('待复核','与本包要求的对应关系不足','核对具体服务对象、参数及限制')
        elif not re.search('记录|台账|交付|报告|复核|验收|核对|签收|反馈|落实|检查|承诺|清单|保障',ans):
            mark('待复核','缺可检查的措施或结果','补验证方式和责任人')
        else:
            mark('通过','已找到本项响应和措施，仅核文本覆盖','复核是否完全满足原件，不代表已得分')
    for i,sec in enumerate(sections):
        if i not in used:
            add('评分结构',sec['title'],sec.get('page'),'待复核','该响应未匹配评分项','确认属于非计分要求还是漏识别')
    return rows
