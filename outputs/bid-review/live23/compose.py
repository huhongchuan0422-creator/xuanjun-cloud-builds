"""Compose an unsigned response from the current solicitation, never from a previous bid."""
import re
from collections import Counter
from pathlib import Path

from docx import Document
from docx.shared import Cm, Pt, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn


_CN = '零一二三四五六七八九十'
_DIGIT = r'[一二三四五六七八九十百\d]{1,3}'
_FORMAT = re.compile(r'(?:第' + _DIGIT + r'[章篇部分节]{1,2})?(?:投标|响应|报价|应答|磋商|谈判|采购响应)文件(?:组成及|编制|的|参考|及)?格式')
_NEXT = re.compile(r'^第' + _DIGIT + r'(?:章|篇|部分)(?:采购|评审|评标|招标|服务|合同|技术|拟签|项目需求|用户需求|政府采购|图纸|工程量)')
_TITLE = re.compile(r'^(?P<kind>附件|附表|格式|附录|第|表|[（(])?(?P<num>' + _DIGIT + r')(?:[、.．:：)）]|部分|章|篇|节|号|表|[ \t])+\s*(?P<label>.+)$')
_TOPIC = re.compile(r'投标|报价|响应|承诺|声明|证明|代表人|负责人|授权|委托|资格|资质|商务|技术|合同|方案|实力|资料|服务|偏[差离]|开标|业绩|项目|人员|供货|政策|清单|附件|廉洁|保证|能力|其他|其它|情况|函|表|保障|售后|中小|节能|产品|企业|价格|货物|履约|培训|售后|需求|设备|组织|计划')
_BODY = re.compile(r'投标函|响应函|报价函|开标一览|投标书|承诺函|承诺书|身份证明|委托书|授权书|声明函|资格审查|资格证明|服务方案|技术方案|技术部分|商务部分|综合实力|反商业贿赂|业绩汇总|其他资料|其他材料|其他所需|偏离表|偏差表|报价表|技术响应|商务响应|分项报价|融资政策')
_BARE = re.compile(r'^(?:投标函(?:及投标函附录)?|响应函|报价函|投标书|开标一览表|报价一览表|分项报价表|法定代表人身份证明(?:书)?|授权委托书|法人授权书|投标承诺函|技术部分|商务部分|技术方案|服务方案|综合实力|其他资料|资格审查资料|投标人资格文件|中小企业声明函|反商业贿赂承诺书)$')


def _s(value):
    return re.sub(r'[\x00-\x08\x0b\x0c\x0e-\x1f]', '', str(value if value is not None else '')).strip()


def _flat(value):
    return re.sub(r'\s+', '', _s(value))


def _num(s):
    if s.isdecimal():
        return int(s)
    if '十' in s:
        a, b = s.split('十', 1)
        return (_CN.find(a) if a else 1) * 10 + (_CN.find(b) if b else 0)
    return _CN.find(s)


def _lines(pages):
    """Strip repeating page furniture, preserving sign-off lines and original page numbers."""
    blocks = [[x.strip() for x in _s(p).splitlines() if x.strip()] for p in pages]
    headings = Counter(_flat(b[0]) for b in blocks if b)
    result = []
    for page, lines in enumerate(blocks, 1):
        for pos, line in enumerate(lines):
            compact = _flat(line)
            if re.fullmatch(r'[-—]*第?\d{1,4}页?[/／]?共?\d*页?[-—]*', compact):
                continue
            if not pos and headings[compact] >= 3 and re.search('采购文件|招标文件|磋商文件|采购项目|竞争性谈判文件', compact):
                continue
            line = re.sub(r'^[-—]\s*\d+\s*[-—]\s*', '', line)
            if line:
                result.append((page, line))
    return result


def _heading(line):
    line = re.sub(r'[.．…·]{2,}\s*\d*\s*$', '', line).strip()
    cells = _flat(line)
    m = _TITLE.match(cells) or _TITLE.match(line)
    if not m:
        m = re.match(r'^(?P<kind>附件|格式|附录|附表)(?P<num>' + _DIGIT + r')(?P<label>[\u4e00-\u9fff].*)$', cells)
    if not m:
        return None
    title = re.sub(r'[（(](?:按.*?提供|内容.*?自拟|格式自拟|如有|详见.*?|自拟)[）)]$', '', _flat(m['label']))
    if not (1 < len(title) <= 56 and _TOPIC.search(title)):
        return None
    if re.search(r'[。；;]|^(?:我方|我司|本公司|本单位|若|如我|根据|招标人应|供应商须|投标人须|投标人应|本项目|有下列|不接受|投标人不得|法定代表人应)', title):
        return None
    kind = m['kind'] or ('number' if m['num'].isdecimal() else 'cn')
    return kind, _num(m['num']), title


def outline(pages: list[str]):
    """Return ordered form titles and their source bodies, with one-based PDF pages."""
    lines = _lines(pages)
    marks = []
    for i, (_, line) in enumerate(lines):
        key = _flat(line)
        if len(key) <= 34 and _FORMAT.fullmatch(key.rstrip('：:')):
            marks.append(i)
    if marks:
        begin = marks[-1] + 1
    else:
        begin = 0
    stop = next((i for i in range(begin, len(lines)) if begin and _NEXT.match(_flat(lines[i][1]))), len(lines))
    found = []
    for i in range(begin, stop):
        page, line = lines[i]
        h = _heading(line)
        if h:
            found.append((i, page, *h))
    # A directory lists the forms once and the body normally repeats them. Follow the
    # numbering hierarchy with the most distinct forms, then bind each to its body.
    series = []
    for style in {f[2] for f in found}:
        seq = []
        for f in (v for v in found if v[2] == style):
            if f[3] == 1 and (not seq or _BODY.search(f[4])):
                if seq:
                    series.append(seq)
                seq = [f]
            elif seq and f[3] == seq[-1][3] + 1:
                seq.append(f)
        if seq:
            series.append(seq)
    def weight(seq):
        return (sum(1 + 3 * bool(_BODY.search(f[4])) for f in seq), seq[-1][1] - seq[0][1], seq[0][0])
    best = max(series, key=weight, default=[])
    if len(best) < 2 or not any(_BODY.search(f[4]) for f in best):
        best = []
        for i in range(begin, stop):
            page, line = lines[i]
            if _BARE.fullmatch(_flat(line)):
                best.append((i, page, '', len(best)+1, _flat(line)))
    if not best:
        return []
    bound = []
    previous = begin - 1
    for pos, f in enumerate(best):
        i, pg, kind, num, label = f
        matches = [k for k in found if k[0] > previous and k[3] == num and k[2] == kind and
                   (k[4].startswith(label) or label.startswith(k[4]))]
        if matches:
            i, pg = matches[-1][:2]
        if i <= previous or (pos and not kind and any(x[0] == label for x in bound)):
            continue
        previous = i
        bound.append((label, i, pg))
    result = []
    for j, (title, start, pg) in enumerate(bound):
        end = bound[j+1][1] if j+1 < len(bound) else stop
        body = '\n'.join(line for _, line in lines[start+1:end] if not _NEXT.match(_flat(line)))
        result.append(dict(title=title, page=pg, text=body))
    return result


def _document():
    doc = Document()
    sec = doc.sections[0]
    sec.page_width, sec.page_height = Cm(21), Cm(29.7)
    sec.left_margin = sec.right_margin = Cm(2.4)
    sec.top_margin = sec.bottom_margin = Cm(2.3)
    for key, size in [('Normal', 11), ('Heading 1', 17), ('Heading 2', 14), ('Heading 3', 12), ('Title', 21)]:
        st = doc.styles[key]
        st.font.name = 'Arial'
        st._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'), '微软雅黑')
        st.font.size = Pt(size)
        st.font.color.rgb = RGBColor.from_string('162D48' if key == 'Normal' else '134998')
        st.paragraph_format.line_spacing = 1.35
        st.paragraph_format.space_after = Pt(6)
    footer = sec.footer.paragraphs[0]
    footer.add_run('投标工作稿　·　未签署　　').font.size = Pt(9)
    fld = OxmlElement('w:fldSimple')
    fld.set(qn('w:instr'), 'PAGE')
    footer._p.append(fld)
    return doc


def _table(doc, headers, rows):
    t = doc.add_table(rows=0, cols=len(headers))
    t.style = 'Table Grid'
    for n, values in enumerate([headers, *rows]):
        r = t.add_row()
        tr = r._tr.get_or_add_trPr()
        if n == 0:
            tr.append(OxmlElement('w:tblHeader'))
        for c, value in zip(r.cells, values):
            p = c.paragraphs[0]
            run = p.add_run(_s(value))
            run.font.size = Pt(10)
            if not n:
                run.bold = True
                shade = OxmlElement('w:shd')
                shade.set(qn('w:fill'), 'E7F0FF')
                c._tc.get_or_add_tcPr().append(shade)
    return t


def _kind(title):
    if re.search('投标函|报价函|响应函|投标书|竞标函', title):
        return 'letter'
    if re.search('身份证明|法定代表人证明|负责人证明', title):
        return 'legal'
    if re.search('委托|授权书', title):
        return 'proxy'
    if re.search('报价|开标|价格清单|明细表|分项价', title):
        return 'price'
    if re.search('业绩|履约情况', title):
        return 'cases'
    if re.search('企业实力|综合实力|商务部分|商务响应|商务文件|人员配备|商务标', title):
        return 'business'
    if re.search('资格|资质|基本情况|资格性', title):
        return 'qualification'
    if re.search('偏离|偏差|响应表', title):
        return 'match'
    if re.search('声明|承诺|廉洁|贿赂|保证金|保证函|政策|告知函', title):
        return 'statement'
    if re.search('方案|技术|服务|实施|组织|培训|团队|保障|交付|设计', title):
        return 'solution'
    return 'other'


def _destination(section, chapters):
    key = _flat(section['title'])
    if re.search(r'报价|价格分|投标价格|下浮率', key):
        options = ('price','letter')
    elif re.search(r'业绩|类似项目|同类合同', key):
        options = ('cases','business','qualification')
    elif re.search(r'资质|人员配备|项目经理|服务人员|企业证|供应商实力|获奖|职称|人员配置|综合实力|团队实力|拟投入人员', key):
        options = ('business','qualification')
    else:
        options = ('solution','match','business')
    for tag in options:
        indices = [i for i,c in enumerate(chapters) if _kind(c['title']) == tag]
        if indices:
            return max(indices, key=lambda i: len(set(chapters[i]['title']) & set(key)))
    return next((i for i,c in enumerate(chapters) if _kind(c['title'])=='other'), len(chapters)-1)


def _sign(doc, name):
    doc.add_paragraph('投标人（盖单位章）　'+name+'\n法定代表人或其委托代理人（签字或盖章）　【待签】\n日期　【年　月　日】')


def _original(doc, text, vals):
    """Keep declarations, instructions and subordinate forms from the supplied text."""
    body = re.sub(r'(?<=[\u4e00-\u9fff])\n(?=[\u4e00-\u9fff]{1,4}[)）])', '', _s(text))
    if not body:
        return
    for para in re.split(r'\n\s*\n|(?m:(?=^[(（][一二三四五六七八九十]+[)）]))', body):
        para = para.strip()
        if not para or _flat(para) in ('格式自拟','内容自拟','内容及格式由投标人自拟','（格式自拟）'):
            continue
        # Flat PDF extraction has no empty table cells. Preserve visible labels and
        # reconstruct a separate editable response grid instead of guessing its totals.
        # The unit named after “参加” is the purchaser, not the bidding company.
        para = re.sub(r'(参加\s*)[（(]\s*单位名称\s*[)）]', lambda m:m[1]+vals['采购人名称'], para)
        for label, val in vals.items():
            mask = r'\s*'.join(re.escape(ch) for ch in label)
            para = re.sub(r'[（(]\s*'+mask+r'\s*[）)]', lambda _:val, para)
        for label in ('项目名称','项目编号','采购项目编号','投标有效期','合同履行期限','服务质量'):
            mask = r'\s*'.join(label)
            para = re.sub(r'('+mask+r'(?:[：:]|为))[ \t_]*(?=[；;）)。，]|招标的有关活动|\n|$)',
                          lambda m:m[1]+vals[label],para)
        para = re.sub(r'根据贵方为[ \t_]+项目',lambda _:'根据贵方为'+vals['项目名称+包段']+'项目',para)
        if re.match(r'^[(（][一二三四五六七八九十]+[)）]',para):
            line,_,para = para.partition('\n')
            doc.add_heading(line, 3)
        if para.strip():
            doc.add_paragraph(para.strip())


def _price(doc, name, vals, info):
    rows = [('项目名称及包段',vals['项目名称+包段']), ('采购编号',vals['项目编号']),
            ('投标人',name), ('投标报价（大写）','【待核准大写金额】'),
            ('投标报价（小写）','【待核准人民币金额及计价单位】'),
            ('投标范围',vals['投标范围']), ('合同履行期限',vals['合同履行期限']),
            ('服务质量',vals['服务质量']), ('投标有效期',vals['投标有效期'])]
    _table(doc,['核对事项','响应内容'],rows)
    doc.add_paragraph('金额以授权人核准的唯一报价为准。投标函、附录、明细表和电子报价须保持一致。')


def _proof(doc, title, company, name, vals):
    if re.search('证书|资格|资质|基本情况',title):
        _table(doc, ['主体资料','填报内容'],[
            ('企业名称',name),('统一社会信用代码',_s(company.get('creditCode')) or '【待核】'),
            ('经营范围',_s(company.get('scope')) or '【待核营业执照】'),
            ('注册地址、联系方式','【按登记资料填列】'),('法定代表人及职务','【待核】'),
            ('成立日期、经营期限','【待核】'),('人员、资产与营业收入','【待财务和人事核准】')])
    if _kind(title) in ('cases','business'):
        _table(doc,['项目名称与合同范围','合同签订时间','金额','证明文件及页码'],
               [(company.get('cases') or '【据实填报】','【以原合同为准】','【待核】','【合同及要求的附件】')])
    if _kind(title) == 'business':
        _table(doc,['人员及岗位','拟任职责','证书及有效期','任职、用工及社保证明'],
               [('【姓名及岗位】','【按实际分工核实】','【待核】','【编号或页码】')])
    certs = [('【待提供证照】','【等级或专业】','【有效期】','【附件编号】')]
    if company.get('records'):
        certs = [(_s(x.get('name')),_s(x.get('grade')),_s(x.get('date') or ('长期' if x.get('permanent') else '待核')),'【核对原件】')
                 for x in company['records'] if isinstance(x,dict)]
    if _kind(title) in ('qualification','business'):
        _table(doc,['证照','等级或类别','有效期','证明出处'],certs)
    if re.search('中小企业',title):
        _table(doc,['承接企业','行业','上年度人员、营收与资产','规模划型'],
               [(name,'【核对所属行业】','【人、万元、万元】','【按实确认】')])


def build(out: Path, pages, info, company, answers):
    """Write the same extracted sections to both the bound copy and editable parts."""
    out = Path(out)
    out.mkdir(exist_ok=True,parents=True)
    chapters = info.get('outline') or outline(pages)
    if not chapters:
        raise ValueError('未能定位独立投标格式章节，请核对原件目录和正文')
    sections = info.get('sections') or []
    if not sections or len(answers)!=len(sections):
        raise ValueError('评分条款与响应章节未对齐')
    name = _s(company.get('name')) or '【投标人全称】'
    pack = _s(info.get('pack') or info.get('lot'))
    if isinstance(info.get('pack'),dict):
        pack = _s(info['pack'].get('name'))
    project = _s(info.get('name')) or '【项目名称】'
    label = project if not pack or project.endswith(pack) else project+' · '+pack
    def get(key, prompt):
        return _s(info.get(key)) or '【待核'+prompt+'】'
    vals = {'项目名称':project,'项目名称+包段':label,'项目名称及标段':label,
            '项目编号':get('code','项目编号'),'采购项目编号':get('code','项目编号'),
            '采购人名称':get('buyer','采购人名称'),'招标人名称':get('buyer','招标人名称'),
            '招标人':get('buyer','招标人名称'),'投标人名称':name,'供应商名称':name,
            '投标人全称':name,'投标单位全称':name,'企业名称':name,'单位名称':name,'标的名称':label,
            '投标范围':get('scope','投标范围'),
            '合同履行期限':get('duration','合同期限'),'服务质量':get('quality','服务质量'),
            '投标有效期':get('validity','投标有效期')}
    mapping = [[] for _ in chapters]
    for i,s in enumerate(sections):
        mapping[_destination(s,chapters)].append(i)
    def write(doc,idx):
        c=chapters[idx]
        title=_s(c['title'])
        kind=_kind(title)
        body=_s(c.get('text'))
        doc.add_heading(str(idx+1)+'　'+title,1)
        if kind in ('letter','price'):
            _price(doc,name,vals,info)
        if kind=='legal':
            _table(doc,['法定代表人','证明材料'],[('姓名、性别、年龄、职务','【据登记文件核实】'),('身份证件正反面','【由本人授权提供】')])
        if kind=='proxy':
            _table(doc,['委托事项','授权内容'],[('授权人、受托人','【姓名、证件及职务】'),('委托范围、期限','【依法核准并签署】'),('身份证件正反面','【按原件要求附后】')])
        if kind in ('qualification','business','cases') or '中小企业' in title:
            _proof(doc,title,company,name,vals)
        if kind=='solution':
            doc.add_heading('项目范围与交付依据',2)
            doc.add_paragraph(label+'　'+vals['投标范围'])
            _table(doc,['响应事项','履约口径'],[(k,vals[k])for k in ('合同履行期限','服务质量','投标有效期')])
        if kind=='match':
            _table(doc,['原件条款','响应与偏离','证明材料'],[(s['title'],'【逐项核对】','第 '+str(s.get('page','待核'))+' 页') for s in sections])
        _original(doc,body,vals)
        if kind=='other' and '中小企业' in body:
            _proof(doc,'中小企业声明函',company,name,vals)
        for i in mapping[idx]:
            item=sections[i]
            doc.add_heading(_s(item['title']),2)
            doc.add_paragraph('招标文件第 '+str(item.get('page','待核'))+' 页　'+_s(item.get('points',''))+' 分')
            response=_s(answers[i])
            if not response:
                response='【缺少该项响应，须据原件补齐】'
            doc.add_paragraph(response)
        if kind!='statement' or '告知函' not in title:
            _sign(doc,name)
    full=_document()
    full.add_paragraph('\n'+label,'Title')
    full.add_heading('投标文件',1)
    full.add_paragraph('项目编号　'+vals['项目编号']+'\n投标人　'+name+'\n【单位盖章】\n法定代表人或委托代理人　【签字或盖章】\n日期　【年　月　日】')
    full.add_page_break()
    full.add_heading('目录',1)
    for i,c in enumerate(chapters,1):
        full.add_paragraph(str(i)+'　'+c['title'])
    titles=[]
    for i,c in enumerate(chapters):
        titles.append(c['title'])
        full.add_page_break()
        write(full,i)
        part=_document()
        write(part,i)
        part.save(out/f'{i+1:02d}.docx')
    full.save(out/'bid.docx')
    return titles
