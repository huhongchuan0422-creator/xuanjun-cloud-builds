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
    headings = Counter(_flat(x) for b in blocks for x in b[:2])
    furniture = Counter(re.sub(r'^\d+\s+', '', x) for b in blocks for x in b[:2]+b[-2:])
    offsets=Counter(pg-int(x) for pg,b in enumerate(blocks,1)
                    for x in set(b[:3]+b[-3:]) if re.fullmatch(r'\d{1,4}',x))
    printed={k for k,count in offsets.items() if count>=max(3,len(blocks)//5)}
    result = []
    for page, lines in enumerate(blocks, 1):
        for pos, line in enumerate(lines):
            compact = _flat(line)
            if re.fullmatch(r'\d{1,4}',compact) and page-int(compact) in printed and (pos<3 or pos>=len(lines)-3):
                continue
            if (pos<2 or pos>=len(lines)-2) and re.fullmatch(r'\d+\s+.{3,60}(?:公司|中心|事务所)',line) and furniture[re.sub(r'^\d+\s+', '', line)]>=3:
                continue
            if pos in (0,len(lines)-1) and re.fullmatch(r'[-—]*第?\d{1,4}页?[/／]?共?\d*页?[-—]*', compact):
                continue
            if pos<2 and headings[compact] >= 3 and re.search('采购文件|招标文件|磋商文件|采购项目|竞争性谈判文件', compact):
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


_MARKER = re.compile(r'^(?P<tag>(?:附件|附表|附录|格式|表格|样表|表))[\s：:（(]*'
                     r'(?P<no>[一二三四五六七八九十百\dA-Z]+(?:[-—－.]\d+)*)[、.．:：)）\s]*(?P<label>.*)$')
_DIVISION = re.compile(r'^第'+_DIGIT+r'(?:章|篇|部分)(?=合同|项目|需求|资格|符合性|评审|评标|评分|采购|招标|政府采购|技术|用户|图纸|工程量|拟签)')
_ORDER = re.compile(r'^(?:第'+_DIGIT+r'(?:章|节|部分)|[（(]?[一二三四五六七八九十百\dA-Z]+(?:[-－—.]\d+)*[、.．:：)）])\s*')
_FORM = re.compile(r'^(?:第'+_DIGIT+r'(?:章|篇|部分|节))?(?:商务|技术)?'
                   r'(?:投标|响应|报价|应答|磋商|谈判|采购响应)(?:文件|书)(?:组成及|编制|的|有关|相关|参考|及|主要)?格式(?:及附件)?[：:]?$')


def _key(label):
    label = _flat(label)
    label = _MARKER.sub(r'\g<label>', label)
    label = _ORDER.sub('',label)
    label = re.sub(r'[（(](?:格式|按|仅|如有|见|内容|每人|服务|自拟|需|适用|详见|供)[^）)]*[）)]$','',label)
    return re.sub(r'[^\w\u4e00-\u9fff]','',re.sub(r'的?格式$','',label)).replace('査','查')


def _bounds(lines):
    marks = [i for i,(_,s) in enumerate(lines) if _FORM.fullmatch(_flat(s))]
    if not marks:
        return 0,len(lines)
    chapter = [i for i in marks if _flat(lines[i][1]).startswith('第')]
    start = (chapter or marks)[-1]+1
    stop = next((i for i in range(start,len(lines)) if _DIVISION.match(_flat(lines[i][1]))),len(lines))
    return start, stop


def _attachments(lines, start, stop):
    # A form number can be a line on its own. Repeated numbering does not imply
    # that the same form recurs; use the physical order, including subforms.
    entries=[]
    for i in range(start,stop):
        page, line = lines[i]
        marker=_MARKER.fullmatch(_flat(line))
        if not marker or marker['tag'] not in ('格式','附件','附表','附录','表格','样表'):
            continue
        title=marker['label']
        if not title and i+1<stop:
            title=_ORDER.sub('',_flat(lines[i+1][1]))
            if i+2<stop and not _BODY.search(title) and re.fullmatch(r'.{1,12}(?:声明函|情况表|承诺书|明细表|汇总表)',_flat(lines[i+2][1])):
                title+=_flat(lines[i+2][1])
        if not 1<len(title)<=64 or re.search(r'[。；;]|^(?:要求|应|需|提供|为|见|详见|中|和|及|的|所示|本公司)',title):
            continue
        entries.append({'title':title,'page':page})
    if len(entries)>=2:
        first=entries[0]['page']
        for page,s in lines[start:stop]:
            if page>=first:
                break
            if _flat(s).endswith(('索引表','检索表')):
                entries.insert(0,dict(title=_flat(s),page=page))
                break
    return entries


def _clean_page_text(lines):
    result=[]
    for line in lines:
        s=line.strip()
        if not s:continue
        if len(s)==1 and '\u4e00'<=s<='\u9fff' and result:
            # Fix a repeated glyph at a PDF line seam. Do not collapse ordinary
            # duplicate Chinese characters or monetary figures inside sentences.
            if result[-1].endswith(s):
                continue
            result[-1]+=s
        elif result and _flat(s)==_flat(result[-1]) and 2<=len(s)<=45 and _BODY.search(s):
            continue
        else:
            result.append(s)
    return '\n'.join(result)


def hydrate(pages, outline):
    """Ground each supplied title in the original page stream, in reading order.

    Both endpoints are one-based, inclusive PDF pages. Matching uses a monotone
    cursor so several forms on one page never receive one another's declarations.
    """
    lines=_lines(pages)
    start,stop=_bounds(lines)
    if not lines or start>=stop:return []
    positions={}
    for i in range(start,stop):
        positions.setdefault(lines[i][0],[]).append(i)
    def integer(x,default):
        m=re.search(r'\d+',str(x))
        return int(m[0]) if m else default
    anchors=[]
    bounded=False
    cursor=start
    for item in outline:
        if not isinstance(item,dict):continue
        title=_s(item.get('title'))
        first=integer(item.get('page'),0)
        last=integer(item.get('end'),first)
        target=_key(title)
        if not target or not (1<=first<=len(pages)):continue
        matches=[]
        for page in dict.fromkeys((first,first+1,first-1)):
            for i in positions.get(page,[]):
                if i<cursor or i>=stop:continue
                text=_flat(lines[i][1])
                if len(text)>96 or '....' in text or '……' in text:continue
                m=_MARKER.fullmatch(text)
                pieces=''
                for j in range(i,min(i+3,stop)):
                    if lines[j][0]!=page:break
                    pieces+=_flat(lines[j][1])
                    key=_key(pieces)
                    if not key or len(key)>96:continue
                    score=0
                    if key==target:score=100
                    elif min(len(key),len(target))>=4 and (key.startswith(target) or target.startswith(key)):
                        score=70
                    elif len(target)>=5 and target in key and len(key)<=len(target)+16:
                        score=56
                    if score:
                        matches.append((score-abs(page-first)*38-(j-i)*2+(5 if m else 0),-i,j+1))
        if matches:
            _,neg_i,body=max(matches)
            i=-neg_i
            if not bounded:
                stop=next((j for j in range(i+1,stop) if _DIVISION.match(_flat(lines[j][1]))),stop)
                bounded=True
            if body>stop:continue
            if re.match(r'^[（(][一二三四五六七八九十]+[）)]',_flat(lines[i][1])):
                title=_s(lines[i][1])
                body=i+1
        else:
            possible=[x for x in positions.get(first,[]) if cursor<=x<stop]
            if not possible:continue
            i=possible[0]
            if anchors and lines[anchors[-1][0]][0]==first:
                # A descriptive label cannot split two forms without a real heading.
                i=next((x for x in possible if _MARKER.fullmatch(_flat(lines[x][1])) or _heading(lines[x][1])),None)
                if i is None:continue
            body=i
        if anchors and i>cursor and _MARKER.fullmatch(_flat(lines[i-1][1])) and not _key(lines[i-1][1]):
            i-=1
        # When a caption wraps across lines, restore the whole caption only
        # from the adjacent printed source, never from an inferred continuation.
        if body>i:
            caption=''.join(s for _,s in lines[i:body])
            printed=_key(caption)
            if len(printed)>=4 and not printed.endswith('部分') and not re.search('表|书|函|声明|证明|方案|说明|情况|格式|材料|文件|资料|承诺|信息',printed[-2:]):
                for j in range(body,min(body+2,stop)):
                    pg,tail=lines[j]
                    if pg!=lines[body-1][0] or len(_flat(tail))>24 or re.search(r'[：:；。]|^附件|^格式|^第|^[（(]?[一二三四五六七八九十\d]+[）)、.．]',tail):
                        break
                    caption+=tail
                    if re.search(r'(声明函|承诺书|情况表|汇总表|证明书|明细表|一览表|委托书|资格声明|情况说明|服务方案)(?:格式)?$',_flat(tail)):
                        suffix=_flat(''.join(s for _,s in lines[body:j+1]))
                        if not _flat(title).endswith(suffix):
                            title+=suffix
                        body=j+1
                        break
        if body<stop and _key(lines[body][1])==target and body>i:
            body+=1
        anchors.append((i,body,_normalized_title(title),max(first,min(last,len(pages)))))
        cursor=max(i+1,body)
    # A technical outline is often printed as one short, numbered list.
    # Rebuild that group from the actual captions instead of fused model titles.
    if anchors:
        for j in range(anchors[0][0],stop):
            if not re.fullmatch(r'(?:第?[一二三四五六七八九十\d]+[、.．]?)?技术(?:响应)?部分(?:主要内容|编制要求)?[：:]?',_flat(lines[j][1])):continue
            items=[k for k in range(j+1,min(stop,j+24)) if lines[k][0]==lines[j][0]
                   and re.fullmatch(r'[（(][一二三四五六七八九十]+[）)][^：:。；]{2,55}',_flat(lines[k][1]))]
            if len(items)<2:continue
            anchors=[x for x in anchors if not j<=x[0]<=items[-1]]
            for k in [j,*items]:
                anchors.append((k,k+1,_s(lines[k][1]),lines[k][0]))
            anchors.sort()
    result=[]
    for n,(i,body,title,last) in enumerate(anchors):
        end=anchors[n+1][0] if n+1<len(anchors) else stop
        if n+1==len(anchors) and last>lines[i][0]:
            end=next((j for j in range(body,end) if lines[j][0]>last),end)
        values=[s for _,s in lines[body:end] if not _FORM.fullmatch(_flat(s))]
        parts=_title_parts(title)
        for part in parts[:-1]:
            result.append(dict(title=part,page=lines[i][0],text=''))
        result.append(dict(title=parts[-1],page=lines[i][0],end=lines[max(i,end-1)][0],text=_clean_page_text(values)))
    return result


def outline(pages: list[str]):
    """Return ordered form titles and their source bodies, with one-based PDF pages."""
    lines = _lines(pages)
    begin, stop = _bounds(lines)
    entries = _attachments(lines, begin, stop)
    if begin and len(entries)>=3 and len(entries)>=len({p for p,_ in lines[begin:stop]})/3:
        return hydrate(pages,entries)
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


def _title_parts(title):
    if re.match(r'^[一二三四五六七八九十]+、.{1,12}部分\s*\d+[.．]\d+',title):
        return [x.strip() for x in re.split(r'(?<=[\u4e00-\u9fff])\s*(?=\d+[.．]\d+\s*[\u4e00-\u9fff])',title)]
    return [title]


def _normalized_title(title):
    """Keep a single source number; an annex sometimes repeats it in its caption."""
    value = _s(title)
    lead = re.match(r'^(附件|格式|附录|附表|表格|样表)\s*([一二三四五六七八九十百0-9A-Z]+(?:[-－—][0-9]+)*)',value)
    if not lead:
        return value
    prefix, number = lead.groups()
    caption = value[lead.end():].lstrip(' ：:、.．\t')
    caption = re.sub(r'^(?:'+prefix+r'\s*)?'+re.escape(number)+r'[、.．:：]\s*', '', caption)
    return prefix+number+('　'+caption if caption else '')


def _kind(title, body=''):
    title=_flat(_normalized_title(title))
    # Some first sheets are titled only with a project or lot name. A price
    # column and identifying columns in the opening rows are stronger evidence
    # than the project's service type, or incidental prose further down.
    opening=_flat('\n'.join(_s(body).splitlines()[:4]))[:130]
    if '封面' in title:
        return 'cover'
    if re.search('开标一览表|报价一览表|分项报价表|报价明细表|价格清单|价格部分|价格文件|报价部分|报价文件|价格标',title):
        return 'price'
    if re.search(r'投标函|响应函|投标书|竞标函|报价函',title):
        return 'letter'
    if re.search('身份证明|法定代表人(?:资格)?证明|负责人证明',title):
        return 'legal'
    if re.search('委托|授权书',title):
        return 'proxy'
    # A combined implementation plan may explicitly include service commitments.
    # Never treat the whole plan as a signature-only undertaking.
    if re.search('方案|技术部分|技术文件|技术标|技术响应|技术说明|实施计划|组织设计|施工组织',title) and not re.search('偏离|偏差',title):
        return 'solution'
    if re.search('承诺|声明|告知函|保证函|廉洁|贿赂|保证金|政策',title):
        return 'statement'
    if re.search('索引表|汇标表|检索表',title):
        return 'index'
    if re.search('报价|开标|分项价|费用一览|价格表|费用明细',title):
        return 'price'
    if (re.search('报价|总价|单价|含税价',opening)
            and re.search('项目名称|项目编号|序号|包号|包件|服务期限|服务期|货币单位',opening)):
        return 'price'
    if re.search('业绩|履约情况',title):
        return 'cases'
    if re.search('偏离|偏差|响应表',title):
        return 'match'
    if re.search('方案|技术部分|技术文件|技术标|技术响应|技术说明|实施计划|服务计划|组织设计|技术建议|服务保障|售后服务|服务响应|服务部分|应急预案|施工组织', title):
        return 'solution'
    if re.search('项目负责人|项目经理|人员配备|班子成员|人员情况|人员汇总|人员简历|团队配备|人员一览|组成人员|拟派人员|人员配置|人员名单|人员安排',title):
        return 'staff'
    if re.search('企业实力|综合实力|商务部分|商务响应|商务文件|商务标',title):
        return 'business'
    if re.search('资格|资质|基本情况|资格性',title):
        return 'qualification'
    return 'other'


def _target(title,category=''):
    category=_flat(category)
    if '价格' in category or '报价' in category:
        return ('price','letter')
    if '技术' in category:
        return ('solution',)
    if '商务' in category or '综合' in category:
        if re.search('负责人|项目经理|人员|主管|职称|团队|项目组',title):
            return ('staff','business')
        if re.search('业绩|类似项目|同类合同',title):
            return ('cases','business')
        return ('business',)
    if re.search(r'报价|价格分|投标价格|下浮率|价格得分|^价格$',title):
        return ('price','letter')
    if re.search('方案|措施|预案|机制|组织架构|培训|管理制度|质量保障|重难点|难点|分析|建设计划|运维|实施计划',title):
        return ('solution',)
    if re.search('负责人|经理|主管|拟派人员|人员配备|服务人员|职称|人员配置|团队实力|拟投入人员|团队成员|技术人员',title):
        return ('staff','business','solution')
    if re.search('业绩|类似项目|同类合同',title):
        return ('cases','business')
    if re.search('企业资质|企业证|供应商实力|获奖|认证|综合实力|企业实力',title):
        return ('business',)
    return ('solution',)


def _destination(section, chapters):
    title=_flat(section['title'])
    if '技术' in _flat(section.get('category')):
        groups=[(i,_flat(c['title'])) for i,c in enumerate(chapters) if c.get('_technical') and not c.get('_forms')]
        for terms,heading in (
            ('业绩|类似项目|同类合同','经验|业绩'),
            ('人员|团队|负责人|管理措施|管理制度|项目管理','团队|人员|项目管理'),
            ('需求理解|现状|难点|重点分析|合理化建议|总体思路|需求分析','思路|理解|分析'),
            ('应急|安全|保障|故障|风险|质量控制','保障|应急|安全'),
            ('服务|运维|管理|巡检|备份|培训|报告|月报|年报|方案','运维|实施方案|服务方案|工作方案')):
            if re.search(terms,title):
                selected=[(i,key) for i,key in groups if re.search(heading,key)]
                if selected:
                    return max(selected,key=lambda p:(sum(title[k:k+2] in p[1] for k in range(len(title)-1)),'保障' not in p[1] and '思路' not in p[1]))[0]
    def fit(index):
        c=chapters[index]
        key=_key(c['title'])
        body=_flat(c.get('text'))[:1200]
        words=[title[j:j+3] for j in range(len(title)-2)]
        return (int(title in key), sum(w in key for w in words),
                int(title in body),sum(w in body for w in words), -index)
    for tag in _target(title,section.get('category')):
        matches=[i for i,c in enumerate(chapters)
                 if not c.get('_forms') and not c.get('_skip')
                 and not re.search('资格|资质|人员.{0,12}表|负责人情况表|基本情况|实质性要求|评审因素',c['title'])
                 and _kind(c['title'],c.get('text'))==tag]
        if matches:
            return max(matches,key=fit)
    return None


def _chapter_name(c, pages, number):
    """Use the actual source prefix, including repeated form numbers and subforms."""
    title=_normalized_title(c['title'])
    if _ORDER.match(title) or _MARKER.match(title) or title.startswith('附册') or re.match(r'^\d{1,2}(?=\s|[\u4e00-\u9fff])',title):
        return title
    page=c.get('page')
    if isinstance(page,int) and 1<=page<=len(pages):
        lines=[_flat(s) for s in pages[page-1].splitlines() if _flat(s)]
        for k,s in enumerate(lines):
            if _key(s)!=_key(title):
                continue
            if k:
                prev=_MARKER.fullmatch(lines[k-1])
                if prev and not prev['label']:
                    return prev['tag']+prev['no']+'　'+title
            m=_MARKER.fullmatch(s)
            if m:return m['tag']+m['no']+'　'+title
            m=_ORDER.match(s)
            if m:return m[0]+title
    return str(number)+'　'+title


def _sign(doc, name):
    doc.add_paragraph('投标人（盖单位章）　'+name+'\n法定代表人或其委托代理人（签字或盖章）　【待签】\n日期　【年　月　日】')


_COLS = sorted(set('''序号 编号 分项名称 分类名称 项目名称 项目编号 采购编号 服务名称 明细内容 项目概况 项目规模 项目内容 服务内容 工作内容 主要内容 分项报价 报价费用 金额 费用 合同名称 合同金额 合同签订日期 合同签订时间 签订时间 签订日期 服务时间 实施时间 服务期 服务期限 履约期限 服务地点 项目负责人 采购单位 联系人 联系电话 联系方式 服务对象 甲方名称 名称 规格 规格型号 型号 品牌 生产厂家 产地 单位 计量单位 数量 单价 合价 总价 含税单价 含税总价 报价 备注 年份 姓名 性别 年龄 出生年月 文化程度 最高学历 学历 毕业院校 毕业时间 专业 证书名称 证书编号 证书号码 岗位 职务 职称 工龄 工作年限 主要工作经历 拟任职务 拟任岗位 人数 工资 月工资 年工资 采购要求 招标要求 技术要求 响应内容 商务条款 偏离情况 偏离说明 出资方式 出资金额 占全部股份比例 统一社会信用代码'''.split()),key=lambda x:-len(x))
_COLS = sorted(set(_COLS).union('''品目号 包名称 采购项目名称 投标总报价 服务范围 服务要求 服务标准 交货或服务期 交货或服务地点 制造商名称 职称或执业资格 身份证号 身份证号码 本项目拟任职务 拟任岗位 拟任职务 姓名 职业资格 联系电话 执业资格 标的名称 招标技术要求 投标响应内容 偏离程度 使用单位 业绩名称 合同总价 上浮/下浮率'''.split()),key=lambda s:-len(s))
_COLS = sorted(set(_COLS).union('''获得时间 获证时间 取得时间 发证时间 发证日期 有效期 有效期限 有效期至 证书号 证书类型 发证机构 颁发机构 发证单位 签发机构或个人 签发机构 颁证单位 合同号 合同编号 项目概述 项目简介 证明人 证明人电话 案例名称 所在页码 页码 页次 附件页码'''.split()),key=lambda s:-len(s))
_COL = re.compile(r'(?:(?:在)?(?:投标文件|响应文件|标书|文件)(?:中)?(?:的)?(?:页码|页次)|'+
                  '|'.join(map(re.escape,_COLS))+r')(?:[（(][^()（）]{1,12}[)）])?')


def _columns(line):
    plain = _flat(line).strip('｜|')
    tokens = [x for x in re.split(r'[ \t|｜]+',line.strip()) if x]
    # Prefer an uninterrupted field-name parse. Spaces introduced inside a cell
    # by text extraction must not create phantom columns.
    result=[]
    while plain:
        m=_COL.match(plain)
        if not m:
            if (3<=len(tokens)<=12 and all(len(x)<=20 for x in tokens)
                    and sum(bool(_COL.fullmatch(x)) for x in tokens)>=3):
                return tokens
            return []
        result.append(m[0])
        plain=plain[m.end():].lstrip('|｜')
    return result if 3<=len(result)<=10 else []


# Recognise fields, not the text of any individual procurement. Match longest
# labels first because "项目" and "项目名称" are distinct valid column names.
_QUOTE_FIELD = re.compile(
    r'(?P<no>序号|编号|项次)|(?P<label>采购项目名称|项目名称|服务名称|费用名称|'
    r'分项名称|项目内容|费用项目|品目名称|货物名称|项目|品目|名称)|'
    r'(?P<detail>服务内容|工作内容|规格型号|明细内容|服务要求|主要内容|技术要求)|'
    r'(?P<unit>计量单位|单位)|(?P<qty>工程量|工作量|采购数量|数量)|'
    r'(?P<price>含税单价|综合单价|报价单价|单价)|'
    r'(?P<amount>含税合价|含税总价|小计|合价|总价|金额)|(?P<remark>备注[/／]说明|备注|说明)|'
    r'(?P<spec>规格、型号|型号)|(?P<extra>制造商(?:统一社会信用代码|规模|绝对所有权拥有者所属性别)?|'
    r'生产厂家|产地[/／]国别|产地|外商投资类型|品牌)')
_QUOTE_SUFFIX = re.compile(r'[（(][^()（）]{1,16}[)）]')
_ROW_NUM = re.compile(r'^(\d{1,4})(?:[ \t、]+(.*)|$)')
_ROW_END = re.compile(r'^(?:合计|小计|总计|总价|报价合计|投标报价|报价大写|大写|注[：:]|说明[：:]|'
                      r'投标[人方][（(：:]|投标[人方]授权|法定代表人|日期[：:]|[.．…]{2,})')


def _quote_layout(lines, first):
    if not re.match('^(序号|编号|项次)', _flat(lines[first])):
        return None
    last=first+1
    while last<len(lines) and last-first<16:
        line=lines[last]
        if _ROW_NUM.fullmatch(line) or _ROW_END.match(line) and not line.startswith('小计'):
            break
        if re.search('[：:。；]', line):
            break
        last+=1
    for end in range(last,first,-1):
        text=_flat(''.join(lines[first:end])).replace('|','').replace('｜','')
        labels=[]
        roles={}
        pos=0
        while pos<len(text):
            m=_QUOTE_FIELD.match(text,pos)
            if not m or (m.lastgroup!='extra' and m.lastgroup in roles):break
            suffix=_QUOTE_SUFFIX.match(text,m.end())
            after=suffix.end() if suffix else m.end()
            roles[m.lastgroup]=len(labels)
            labels.append(text[pos:after])
            pos=after
        if pos==len(text) and {'no','label','qty','price','amount'}<=roles.keys():
            return labels,roles,end
    return None


def _quote_rows(lines, i, header, roles):
    """Anchor each item at its serial number and each quantity at its unit.
    Values without a source cell stay empty. A wrapped label or remark stays in
    its own row, even when the serial occupies a line by itself.
    """
    rows=[]
    while i<len(lines):
        start=_ROW_NUM.fullmatch(lines[i])
        if not start:break
        fragments=[start[2] or '']
        i+=1
        while i<len(lines) and not _ROW_NUM.fullmatch(lines[i]) and not _ROW_END.match(lines[i]):
            if lines[i].startswith(('备注：','备注:','附件','附表','格式')):break
            fragments.append(lines[i]);i+=1
        item=re.sub(r'(?:^|\s)[…．.]+$', '', ' '.join(fragments).strip())
        cells=['']*len(header)
        cells[roles['no']]=start[1]
        if item:
            quantity=re.search(r'(?:^|\s)([^\s，。、（）()]{1,8})\s+(\d+(?:,\d{3})*(?:\.\d+)?)(?=\s|$)',item)
            name=item[:quantity.start()].strip() if quantity else item
            if 'detail' in roles and ' ' in name:
                name,detail=name.split(None,1)
                cells[roles['detail']]=detail
            cells[roles['label']]=_flat(name)
            if quantity and 'unit' in roles:
                cells[roles['unit']]=quantity[1]
                cells[roles['qty']]=quantity[2]
                rest=item[quantity.end():].strip()
                if rest:
                    if 'remark' in roles:
                        cells[roles['remark']]=_flat(rest)
                    else:
                        cells[roles['label']]+='\n'+rest
            elif quantity:
                cells[roles['label']]=item
        rows.append(cells)
    while i<len(lines) and re.fullmatch(r'[.．…]{2,}',lines[i]):
        i+=1
    if i<len(lines) and re.fullmatch(r'(?:合计|报价合计|总计|总价)(?:[（(].+?[）)])?',lines[i]):
        rows.append([lines[i]]+['']*(len(header)-1))
        i+=1
    return rows or [['']*len(header)],i


def _applicable(text, subject):
    forms=list(re.finditer(r'(?m)^[（(][^()\n（）]{0,20}适用于(服务|设备|货物|工程)[^()\n（）]*[）)]',text))
    if len(forms)<2:return text
    kind=re.search(r'(服务|设备|货物|工程)(?:类)?(?:采购)?(?:项目)?$',_flat(subject))
    if not kind:return text
    def category(s):
        return '货物' if s=='设备' else s
    chosen=[i for i,f in enumerate(forms) if category(f[1])==category(kind[1])]
    if len(chosen)!=1:return text
    n=chosen[0]
    tail=re.search(r'(?m)^(?:注[：:]|投标人名称|投标人[（(])',text[forms[-1].end():])
    end=forms[-1].end()+tail.start() if tail else len(text)
    cut=forms[n+1].start() if n+1<len(forms) else end
    return text[:forms[0].start()]+text[forms[n].end():cut]+text[end:]


def _vertical_quote(doc, lines, vals):
    first=next((i for i,x in enumerate(lines) if re.fullmatch('投标单位名称|投标人名称|供应商名称',x)),None)
    if first is None:return False
    end=next((i for i in range(first+1,len(lines)) if re.match(r'^(?:备注|注[：:]|说明[：:]|投标人[（(])',lines[i])),len(lines))
    fields=lines[first:end]
    if not any(re.match('^(投标总价|总报价|报价总额|投标报价)',x) for x in fields):return False
    if any('序号' in x for x in fields):return False
    rows=[]
    for field in fields:
        if rows and rows[-1][0].endswith(('、','，')):
            rows[-1][0]+=field
            continue
        label,_,note=field.partition('（注：')
        value=vals['投标人名称'] if not rows else vals['合同履行期限'] if field=='服务期' else ''
        if label.strip() in ('付款方式','支付方式','结算方式'): value=vals['付款方式']
        elif label.strip()=='项目内容': value=vals['投标范围']
        elif label.strip()=='服务方案':value='详见服务方案及逐项响应'
        elif re.search('投入.*人|负责人姓名',label):value='【待企业提供人员名单及证明】'
        elif vals.get('_fixed') and label.split('（')[0].strip()==vals['_fixed']:
            value=format(float(vals['_amount'])/(10000 if '万元' in label else 1),'.10f').rstrip('0').rstrip('.')
        elif re.search('金额|报价|总价|费用',label):value='【待企业核价】'
        rows.append([label.strip(),value+('（注：'+note if note else '')])
    _prose(doc,'\n'.join(lines[:first]),vals)
    _table(doc,['项目','投标响应'],rows)
    _prose(doc,'\n'.join(lines[end:]),vals)
    return True


def _original(doc, text, vals):
    """Recover editable columns from source headers instead of an empty run of labels."""
    # Some PDF writers output one label per line, or layer the label twice.
    raw=re.sub(r'(?m)^[-—]\s*第\s*\d+\s*页\s*[-—]\s*$', '', _s(text))
    raw=re.sub(r'(?m)^投标投标人', '投标人',raw)
    raw=re.sub(r'([：:])\s*\n_+(?=\s*\n)',r'\1',raw)
    # PDF table extraction can attach the first half of a header to the last
    # line of the instructions, e.g. a closing bracket followed by 序 then 号.
    raw=re.sub(r'(?<=[）)。：:；;元])\s*(?=序\s*号(?:\s|[|｜]))','\n',raw)
    raw=re.sub(r'(?<=[_＿])\s*(?=(?:项目名称|报价单位|采购编号|项目编号)[：:])','\n',raw)
    raw=re.sub(r'(?m)^[ \t]*序\s*号(?=\s|[|｜])','序号',raw)
    lines=[]
    for line in raw.splitlines():
        stripped=_flat(line)
        if not stripped:continue
        if lines and stripped==_flat(lines[-1]) and not stripped.isdecimal():
            continue
        lines.append(stripped if _COL.fullmatch(stripped) else line.strip())
    if _vertical_quote(doc,lines,vals):return True
    i=0
    pending=[]
    quote_found=False
    while i<len(lines):
        layout=_quote_layout(lines,i)
        if layout:
            _prose(doc,'\n'.join(pending),vals)
            pending=[]
            labels,roles,k=layout
            rows,i=_quote_rows(lines,k,labels,roles)
            _table(doc,labels,rows)
            quote_found=True
            continue
        if re.fullmatch(r'(?:附件|附表|格式)\s*[一二三四五六七八九十\d]+(?:[-－—]\d+)*',lines[i].strip()) and i+1<len(lines):
            _prose(doc,'\n'.join(pending),vals)
            pending=[]
            doc.add_heading(_normalized_title(lines[i]+' '+lines[i+1]),3)
            i+=2
            continue
        head=[]
        # Read the complete stack of column labels, not just the first three.
        j=i
        while j<len(lines) and j-i<12 and _COL.fullmatch(lines[j]):
            j+=1
        if j-i>=3:
            head=lines[i:j]
            j-=1
        else:
            for j in range(i,min(i+5,len(lines))):
                if j>i and re.match('^(序号|编号|项次)',lines[j]):break
                if re.search('[：:]',lines[j]):break
                merged=' '.join(lines[i:j+1])
                candidate=_columns(merged)
                if candidate:
                    head=candidate
                    break
                if not _COL.match(_flat(lines[j])) or len(merged)>90:break
        if not head:
            pending.append(lines[i])
            i+=1
            continue
        _prose(doc,'\n'.join(pending),vals)
        pending=[]
        i=j+1
        rows=[]
        while i<len(lines):
            item=lines[i].strip()
            if _columns(item)==head:
                i+=1
                continue
            if not re.match(r'^(?:\d{1,3}(?:-\d+)?(?:\s|$)|合计|小计|总计|…+|\.{3,}|详见明细|其他费用|利润$|税金$|报价合计)',item):
                break
            if head[:2]==['品目号','序号'] and re.fullmatch(r'\d+-\d+',item) and i+1<len(lines) and lines[i+1].isdigit():
                rows.append([item,lines[i+1]]+['']*(len(head)-2))
                i+=2
                continue
            cells=re.split(r'\t+|\s{2,}|[｜|]',item)
            if len(cells)==1:cells=item.split(maxsplit=len(head)-1)
            if len(cells)>len(head):break
            if head[0]=='序号' and len(cells)<len(head) and not cells[0].isdecimal():
                cells.insert(0,'')
            rows.append(cells+['']*(len(head)-len(cells)))
            i+=1
        if not rows or rows[0][0] in ('合计','总计'):
            rows.insert(0,['【待核】']*len(head))
        _table(doc,head,rows)
    _prose(doc,'\n'.join(pending),vals)
    return quote_found


def _prose(doc, text, vals):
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
        para=re.sub(r'((?:投标人|投标方|供应商)名称[（(][^）)\n]{1,12}[）)][：:])[ _＿]*(?=\n|$)',lambda m:m[1]+vals['投标人名称'],para)
        para=re.sub(r'(采购包编号\s*[：:]\s*)【如有】',lambda m:m[1]+vals['包号'],para)
        para=re.sub(r'((?:所投)?包(?:件)?号\s*(?:【如有】|（如有）)?[：:])\s*【如有】',lambda m:m[1]+vals['包号'],para)
        para=re.sub(r'((?:所投)?包(?:件)?号)\s*【如有】([：:])',r'\1\2',para)
        para=re.sub(r'([：:])[ \t_＿]*(?=(?:项目名称|采购编号|招标编号|项目编号|(?:所投)?包(?:件)?号(?:（如有）)?)[：:])',r'\1\n',para)
        for label, val in vals.items():
            mask = r'\s*'.join(re.escape(ch) for ch in label)
            para = re.sub(r'[（(]\s*'+mask+r'\s*[）)]', lambda _:val, para)
        for label in ('项目名称','采购项目编号','项目编号','采购编号/包号','采购编号','招标编号','代理机构内部编号',
                      '投标人名称','投标方名称','供应商名称','包件号（如有）','包件号','包号',
                      '投标有效期','合同履行期限','服务质量'):
            mask = r'\s*'.join(map(re.escape,label))
            para = re.sub(r'('+mask+r'(?:[：:]|为))[ \t_＿]*(?=[；;）)。，]|招标的有关活动|(?:币种|货币单位|单位)[：:]|\n|$)',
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


def _commitment(doc, title, body, vals, info):
    """Match the requested undertaking fields, without inventing acceptance or concessions."""
    rows=[('项目及包段',vals['项目名称+包段']), ('项目编号',vals['项目编号']),
          ('承诺主体',vals['投标人名称'])]
    source=_flat(body)
    if '商务' in title:
        fields=[
            ('标的提供的时间|服务期|履行期限|履约期限|交货时间','履约时间',vals['合同履行期限']),
            ('标的提供的地点|交货地点|服务地点','履约地点',_s(info.get('location')) or '【据原件核实】'),
            ('投标有效期','投标有效期',vals['投标有效期']),
            ('付款方式|支付方式','付款方式',_s(info.get('payment')) or '【待核合同及前附表】'),
            ('验收','验收要求',_s(info.get('acceptance')) or '【待核验收口径】'),
            ('履约保证','履约保证',_s(info.get('guarantee')) or '【按本包实际要求核实】'),
            ('优于|优惠','优于原件的内容','【仅列企业核准的具体内容，无则填无】')]
        rows.extend((name,value) for test,name,value in fields if re.search(test,source))
    else:
        if '投标有效期' in source:
            rows.append(('投标有效期',vals['投标有效期']))
        if '最终报价' in source or '投标总报价' in source:
            rows.append(('报价对应', '以本包开标一览表经核准的唯一报价为准'))
    rows.append(('签署','【由有权签字人确认并签章】'))
    _table(doc,['承诺事项','对应信息'],rows)


def _proof(doc, title, company, name, vals):
    if re.search('证书|资格|资质|基本情况',title):
        _table(doc, ['主体资料','填报内容'],[
            ('企业名称',name),('统一社会信用代码',_s(company.get('creditCode')) or '【待核】'),
            ('经营范围',_s(company.get('scope')) or '【待核营业执照】'),
            ('注册地址、联系方式','【按登记资料填列】'),('法定代表人及职务','【待核】'),
            ('成立日期、经营期限','【待核】'),('人员、资产与营业收入','【待财务和人事核准】')])
    if _kind(title) in ('cases','business'):
        _table(doc,['项目名称与合同范围','合同签订时间','金额','证明文件及页码'],
               [('【仅填经核对符合本包要求的项目】','【以原合同为准】','【待核】','【合同及要求的附件】')])
    if _kind(title)=='business' or (_kind(title)=='staff' and not vals.get('人员原表')):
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


_POST_AWARD = re.compile(r'(?m)^\s*(?:[一二三四五六七八九十\d]+[、.．]\s*)?(?:各类银行保函|预付款(?:银行)?保函|履约保证金（银行保函）)格式\s*$')
_AGREEMENT = re.compile(r'^(?:[（(]?[一二三四五六七八九十\d]+[、.．）)]?)?(联合体(?:投标)?|分包(?:意向)?)协议')


def _section_body(text, forbidden):
    text=_POST_AWARD.split(_s(text),1)[0]
    if not forbidden:return text
    keep=[]
    skip=False
    for line in text.splitlines():
        key=_flat(line)
        if forbidden(key):
            skip=True
        elif re.match(r'^(?:[（(][一二三四五六七八九十]+[）)]|[一二三四五六七八九十]+、)',key):
            skip=False
        if not skip:keep.append(line)
    return '\n'.join(keep)


def _bind_forms(chapters,info,pages):
    no_joint=info.get('joint') is False or bool(re.match('不接受|不允许|禁止|否',_flat(info.get('joint'))))
    def forbidden(key):
        m=_AGREEMENT.match(key)
        return bool(m and (no_joint if m[1].startswith('联合') else info.get('noSubcontract') is True))
    technical=False
    for c in chapters:
        raw=_s(c.get('text'))
        key=_flat(c['title'])
        if re.search('技术(?:响应)?部分',key):
            technical=True
        elif not re.match(r'^[（(][一二三四五六七八九十]+[）)]',key):
            technical=False
        if technical and re.match('^[（(]',key):c['_technical']=True
        c['text']=_section_body(raw,forbidden)
        if _POST_AWARD.search(raw):c['_award_cut']=True
        if forbidden(key):
            c['_skip']=True
    chapters[:]=[c for c in chapters if not c.get('_skip')]
    if info.get('outline'):
        info['outline']=[dict(c,text=_section_body(c.get('text'),forbidden))
                         for c in info['outline'] if not forbidden(_flat(c['title']))]
    for f in info.get('forms') or []:
        if not isinstance(f,dict) or not isinstance(f.get('columns'),list) or not f['columns']:continue
        if not str(f.get('page')).isdigit():continue
        pg=int(f['page'])
        if not 1<=pg<=len(pages):continue
        title=_key(f.get('title') or '')
        if forbidden(title):continue
        if _POST_AWARD.search(_s(f.get('prefix'))):continue
        candidates=[]
        for i,c in enumerate(chapters):
            if c.get('_skip') or not c.get('page'):continue
            first=int(c['page'])
            if c.get('end') and pg>int(c['end']):continue
            last=next((int(n['page']) for n in chapters[i+1:] if n.get('page')),len(pages)+1)
            if not first<=pg<=last:continue
            text=_flat(c['text'])
            key=_key(c['title'])
            exact=bool(title and (title in key or key and key in title))
            named=bool(title and title in text)
            hits=sum(bool(_flat(col)) and _flat(col) in text for col in f['columns'])
            if c.get('_award_cut') and not (exact or named or hits>=2):continue
            if not (exact or named or hits>=2 or first==pg):continue
            if first<pg and not (named or hits>=2):continue
            candidates.append(((exact,named,first==pg,hits,-i),c))
        if not candidates:continue
        c=max(candidates,key=lambda t:t[0])[1]
        c.setdefault('_forms',[]).append(dict(f,prefix=_section_body(f.get('prefix'),forbidden),
                                             suffix=_section_body(f.get('suffix'),forbidden)))


def _span(text, needle, start=0):
    key=_flat(needle)
    if not key:return None
    return re.compile(r'\s*'.join(map(re.escape,key))).search(text,start)


def _starred(clause):
    return bool(re.match(r'^[（(一二三四五六七八九十0-9.、)）]*★(?!号|标记|的条款)',_flat(clause['requirement'])))

def _mandatory_rows(columns,clauses):
    rows=[]
    for n,clause in enumerate(clauses,1):
        req=_s(clause.get('requirement'))
        if not req:continue
        response=_s(clause.get('response'))
        proof=_s(clause.get('proof')) or '按原件核对证明要求'
        page=_s(clause.get('page'))
        refs=('第'+page+'页　' if page else '')+req
        row=[]
        for col in map(_flat,columns):
            if col in ('序号','编号','项次'):value=str(n)
            elif re.search('偏离|差异|是否满足|响应情况',col):value='待企业核实，未判定偏离'
            elif re.search('证明|佐证|材料|附件',col):value=proof
            elif re.search('招标文件|采购文件|采购需求|技术要求|条款内容|原文',col):value=refs
            elif re.search('响应|投标文件|应答',col):
                value='【待核】'+('建议响应：'+response if response else '待企业提供响应依据')
                if not any(re.search('证明|佐证|材料|附件',_flat(h)) for h in columns):
                    value+='\n证明要求：'+proof
            else:value=''
            row.append(value)
        if refs not in row:return []
        rows.append(row)
    return rows


def _render_forms(doc,c,vals,mandatory):
    """Replace only the table runs. Preserve prose between independent forms."""
    body=c['text']
    cursor=0
    forms=sorted(c['_forms'],key=lambda x:int(x['page']))
    for i,f in enumerate(forms):
        columns=[_s(x) for x in f['columns']]
        rows=[[_s(x) for x in r] for r in f.get('rows') or [] if isinstance(r,list)]
        prefix=_s(f.get('prefix'))
        suffix=_POST_AWARD.split(_s(f.get('suffix')),1)[0]
        lead=_span(body,prefix,cursor)
        start=lead.end() if lead else cursor
        header=_span(body,''.join(columns),start)
        if not header:
            header=next((m for v in columns if len(_flat(v))>=2 and (m:=_span(body,v,start))),None)
        stop=header.start() if header else start
        before=body[cursor:stop]
        if prefix and _flat(prefix) not in _flat(before) and _flat(prefix) not in _flat(body[:cursor]):
            before+='\n'+prefix
        if not before.strip() and _key(f.get('title',''))!=_key(c['title']) and _flat(f.get('title')) not in _flat(body[:cursor]):
            before=_s(f.get('title'))
        _prose(doc,before,vals)
        end=header.end() if header else start
        after=_span(body,suffix,end)
        if after:
            end=after.start()
        else:
            if header:
                for col in columns:
                    part=_span(body,col,end)
                    if part and part.start()-end<8:end=part.end()
            for row in rows:
                for cell in row:
                    part=_span(body,cell,end)
                    if part and part.start()-end<100:end=part.end()
            if i+1<len(forms):
                nxt=forms[i+1]
                marker=_span(body,nxt.get('prefix'),end) or _span(body,nxt.get('title'),end)
                if marker and not header:end=marker.start()
        for row in rows:
            row.extend(['']*(len(columns)-len(row)))
            for j in range(1,len(row)):
                key=_flat(row[j-1]).rstrip('：:')
                if not row[j] and key in ('投标人名称','投标方名称','供应商名称','项目名称','项目编号','包号','采购编号','招标编号'):
                    row[j]=vals[key]
        if mandatory and re.search('★|实质性(?:要求|条款)|强制性条款',_s(f.get('title'))):
            relevant=[x for x in mandatory if _starred(x)] if '★' in f['title'] else mandatory
            rows=_mandatory_rows(columns,relevant) or rows
        _table(doc,columns,rows or [['']*len(columns)])
        cursor=end
        if suffix and not after and _flat(suffix) not in _flat(body):
            _prose(doc,suffix,vals)
    _prose(doc,body[cursor:],vals)


def build(out: Path, pages, info, company, answers):
    """Write the same extracted sections to both the bound copy and editable parts."""
    out = Path(out)
    out.mkdir(exist_ok=True,parents=True)
    chapters = info.get('outline') or outline(pages)
    if chapters and any('text' not in c for c in chapters):
        chapters=hydrate(pages, chapters)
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
            '采购编号':get('code','采购编号'),'招标编号':get('code','招标编号'),
            '采购编号/包号':' / '.join(filter(None,[get('code','采购编号'),_s(info.get('packCode'))])),
            '投标方名称':name,'代理机构内部编号':get('agencyCode','代理机构内部编号'),
            '包号':pack,'包件号':pack,'包件号（如有）':pack,
            '采购人名称':get('buyer','采购人名称'),'招标人名称':get('buyer','招标人名称'),
            '招标人':get('buyer','招标人名称'),'投标人名称':name,'供应商名称':name,
            '投标人全称':name,'投标单位全称':name,'企业名称':name,'单位名称':name,'标的名称':label,
            '投标范围':get('scope','投标范围'),
            '付款方式':get('payment','付款方式'),'合同履行期限':get('duration','合同期限'),'服务质量':get('quality','服务质量'),
            '投标有效期':get('validity','投标有效期')}
    package=_s(info.get('packCode')) or ('不适用' if pack in ('整份文件','不分包','无分包') else pack or '【待核包号】')
    vals.update(dict.fromkeys(('包号','包件号','包件号（如有）'),package))
    if info.get('splitQuote'):
        q=info['splitQuote']
        vals['_fixed']=q['fixed']
        vals['_amount']=str(q['price'])
    normalized=[]
    for c in chapters:
        parts=_title_parts(c['title'])
        normalized.extend(dict(c,title=p,text='') for p in parts[:-1])
        normalized.append(dict(c,title=_normalized_title(parts[-1])))
    chapters=normalized
    _bind_forms(chapters,info,pages)
    mapping = [[] for _ in chapters]
    for i,s in enumerate(sections):
        idx=_destination(s,chapters)
        if idx is None:
            key=s['title']
            role=_target(key,s.get('category'))[0]
            if role=='price':
                appendix='附册　报价响应表'
            elif role in ('staff','cases','business'):
                appendix='附册　商务响应'
            else:
                appendix='附册　技术方案及服务响应'
            idx=next((j for j,c in enumerate(chapters) if c['title']==appendix),None)
            if idx is None:
                idx=len(chapters)
                chapters.append(dict(title=appendix,page=None,text=''))
                mapping.append([])
        mapping[idx].append(i)
    clauses=info.get('mandatory') or []
    assigned=set()
    for chapter in chapters:
        for form in chapter.get('_forms',[]):
            label_text=_s(form.get('title'))
            if not re.search('★|实质性(?:要求|条款)|强制性条款',label_text):continue
            subset=[x for x in clauses if _starred(x)] if '★' in label_text else clauses
            filled=_mandatory_rows(form['columns'],subset)
            for clause,row in zip(subset,filled):
                if clause['response'] and any(clause['response'] in cell for cell in row):assigned.add(id(clause))
    remaining=[x for x in clauses if id(x) not in assigned]
    if remaining:
        chapters.append(dict(title='附册　逐条响应表',text='',page=None,_responses=remaining))
        mapping.append([])
    headings=[_chapter_name(c,pages,i) for i,c in enumerate(chapters,1)]
    def write(doc,idx):
        c=chapters[idx]
        title=_s(c['title'])
        body=_s(c.get('text'))
        kind=_kind(title,body)
        doc.add_heading(headings[idx],1)
        if c.get('_responses'):
            _table(doc,['原件页码','招标要求','拟响应','证明材料'],[(str(x['page']),x['requirement'],x['response'],x['proof'] or '待核') for x in c['_responses']])
            return
        if c.get('_forms'):
            _render_forms(doc,c,vals,info.get('mandatory'))
            return
        if kind=='price':
            body=_applicable(body,pack if re.search('货物|设备|工程|服务',pack) else project)
        if not body and title.endswith(('报告','报告书','审计报表')):
            doc.add_paragraph('【待企业补件】请核对本包适用要求，附企业出具或取得的报告原件。')
            _table(doc,['报告名称','报告期间','出具单位','附件'],[(title,'【待核】','【待核】','【待提供】')])
        if kind=='statement' and '承诺' in title:
            _commitment(doc,title,body,vals,info)
        if kind=='index':
            _table(doc,['评审事项','对应章节','原件页码'],[
                (sections[j]['title'],headings[n],str(sections[j].get('page','待核')))
                for n,ids in enumerate(mapping) for j in ids])
        if kind=='legal':
            _table(doc,['法定代表人','证明材料'],[('姓名、性别、年龄、职务','【据登记文件核实】'),('身份证件正反面','【由本人授权提供】')])
        if kind=='proxy':
            _table(doc,['委托事项','授权内容'],[('授权人、受托人','【姓名、证件及职务】'),('委托范围、期限','【依法核准并签署】'),('身份证件正反面','【按原件要求附后】')])
        if kind in ('qualification','business','cases','staff') or '中小企业' in title:
            _proof(doc,title,company,name,{**vals,'人员原表':bool(re.search('序号姓名.{0,16}职务',_flat(body)))})
        if kind=='solution' and not c.get('_technical'):
            doc.add_heading('项目范围与交付依据',2)
            doc.add_paragraph(label+'　'+vals['投标范围'])
            _table(doc,['响应事项','履约口径'],[(k,vals[k])for k in ('合同履行期限','服务质量','投标有效期')])
        if kind=='match':
            _table(doc,['原件条款','响应与偏离','证明材料'],[(s['title'],'【逐项核对】','第 '+str(s.get('page','待核'))+' 页') for s in sections])
        has_quote_table=_original(doc,body,vals)
        if not has_quote_table and kind in ('letter','price'):
            _price(doc,name,vals,info)
            if kind=='price' and re.search('明细|分项|分类|单价',body+title):
                _table(doc,['项目或费用类别','单位','数量','单价（元）','小计（元）','计价依据'],
                       [('【按本包清单逐项填报】','【待核】','【待核】','【待核】','【待核】','【据实或包干】'),
                        ('合计','','','','【与开标一览表核对】','')])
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
    for heading in headings:
        line=full.add_paragraph(heading)
        if re.match(r'^\d+[.．]\d+',heading):
            line.paragraph_format.left_indent=Pt(18)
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
