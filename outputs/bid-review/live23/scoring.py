"""Extract independent scoring trees and ceilings from PDF text in reading order."""
import re
import unicodedata
from bisect import bisect_right
from collections import Counter
from decimal import Decimal

_ID = r'(?:[A-Z]|\d{1,3}|[一二三四五六七八九十]{1,3})'
_LOT = r'(?:标段|标包|合同包|采购包|分包|包段|包)'
_LIST = rf'第?{_ID}(?:{_LOT})?(?:(?:、|,|和|及|与|至|到|-|~|/|—)第?{_ID}(?:{_LOT})?)*'
_HEADER = r'(?:综合)?(?:评分|评标|评审)(?:办法|标准|细则|方法|因素|表)(?:前附表|一览表|明细表|附表)?'
_GROUP = re.compile(
    rf'(?<![A-Z\d.])(?P<before>{_LIST})[:)]?(?:的|适用)?{_HEADER}'
    rf'|{_HEADER}[(：:]?(?:适用于)?(?P<after>{_LIST})\)?')
_NUM = r'\d+(?:\.\d+)?'
_PTS = re.compile(rf'\((?:满分|共计|共|最高|计)?(?:{_NUM}(?:分)?[-—–~至])?({_NUM})(分)?\)')
_LABEL = re.compile(r'[\u4e00-\u9fffA-Za-z、及与和]+$')
_STOP = re.compile(r'(?m)^(?:第[一二三四五六七八九十\d]+(?:章|部分)(?:项目需求|采购需求|招标需求|服务内容|合同|投标文件|响应文件|采购合同)|'
                   r'1[、.]评标方法|附件[:：]?废标条件|[一二三四五六七八九十]、.{0,10}考核评分表)')
_AGGREGATE = re.compile(r'^(?:技术|商务|综合|价格|报价|经济|服务)(?:标|部分|评分|分|方案|实力)?$')


def _number(value):
    return int(value) if value == int(value) else float(value)


def _lines(pages):
    raw = [[re.sub(r'\s+', '', unicodedata.normalize('NFKC', line))
            for line in page.splitlines() if line.strip()] for page in pages]
    recurring = Counter(page[0] for page in raw if page)
    for page in raw:
        if page and recurring[page[0]] >= 3 and re.search('文件|项目|采购|招标', page[0]):
            page = page[1:]
        # Keep the boundaries of table cells. A naked page number should not
        # become the first digit of the next score.
        yield '\n'.join(line for i, line in enumerate(page)
                        if not (i in (0, len(page)-1) and re.fullmatch(r'-?\d{1,4}-?', line)))


def _ids(group):
    group = re.sub(_LOT + '|第', '', group)
    parts = re.split(r'(至|到|-|~|—|、|,|和|及|与|/)', group)
    keys = [parts[0]]
    for sep, key in zip(parts[1::2], parts[2::2]):
        a = keys[-1]
        if sep in ('至', '到', '-', '~', '—'):
            if a.isdigit() and key.isdigit() and 0 < int(key)-int(a) <= 100:
                keys.extend(str(i).zfill(len(a)) for i in range(int(a)+1, int(key)))
            elif a.isascii() and key.isascii() and a.isalpha() and key.isalpha():
                keys.extend(chr(i) for i in range(ord(a)+1, ord(key)))
        keys.append(key)
    return list(dict.fromkeys(keys))


def _headings(pages):
    marks = []
    for page, text in enumerate(pages, 1):
        clean = text.replace('\n','')
        offsets = [i for i,c in enumerate(text) if c != '\n']
        for m in _GROUP.finditer(clean):
            group = m['before'] or m['after']
            # A chapter number, clause number or page index is not a lot.
            if not re.search(_LOT + r'|[A-Z]|、', group):
                continue
            if re.match(r'[.·…]{2,}', clean[m.end():]):
                continue
            names = _ids(group)
            if names and all(re.fullmatch(_ID, k) for k in names):
                marks.append((page, offsets[m.start()], names))
    return marks


def _amount(fragment, unit=False, two_columns=False):
    """Use a separate money view. Keep numeric cell separators and precision."""
    start = re.match(r'[\s:为()元万人民币￥¥]*', fragment).end()
    value = fragment[start:]
    money = r'(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d+)?'
    if two_columns:
        # Only skip a budget column if the two cells are distinguishable.
        pair = re.match(rf'({money})[ \t]+({money})(?![\d.])', value)
        if pair:
            value = value[pair.start(2):]
        elif re.match(r'\d+\.\d{3,}\.', value):
            # A flattened two-cell string with two decimal points is ambiguous.
            return None
    m = re.match(rf'({money})(万元?|元)?(?![\d.%])', value)
    if not m or (not m[2] and not unit and '.' not in m[1] and len(m[1]) < 4):
        return None
    raw = m[1].replace(',', '')
    amount = Decimal(raw) * (10000 if (m[2] or '').startswith('万') or (not m[2] and unit) else 1)
    if len(raw.split('.')[0]) > 13 or amount <= 0 or amount != amount.quantize(Decimal('0.01')):
        return None
    return _number(amount)


def _limits(pages):
    """Prefer explicit ceilings to budgets. Never assign a whole-project sum to a lot."""
    name = re.compile(rf'(?<![\dA-Z])第?({_ID}){_LOT}')
    cap = re.compile(r'(?:最高(?:投标)?限价|招标控制价|最高投标报价|最高采购限价|采购限价)')
    lots, total = {}, set()
    for text in pages:
        # In a price table adjacent columns must not become a single number
        # when stripping spacing from Chinese labels.
        flat = unicodedata.normalize('NFKC', text)
        flat = re.sub(r'(?<=\d)[ \t]+(?=\d)', '\t', flat)
        flat = re.sub(r'[^\S\t\n]', '', flat)
        for m in cap.finditer(flat):
            segment = flat[m.end():m.end()+1200]
            unit = bool(re.match(r'[\s:(]*万元', segment))
            anchor = re.search(rf'第?({_ID}){_LOT}[:\s]*$', flat[max(0,m.start()-12):m.start()])
            paired = re.search(r'预算(?:金额|价)?(?:\(万元?\)|\(元\))?\s*(?:包)?$',flat[max(0,m.start()-24):m.start()])
            val = _amount(segment,unit)
            if val is not None:
                target = lots.setdefault(anchor[1], set()) if anchor else total
                target.add(val)
            segment = re.split(r'第[一二三四五六七八九十]+章|预算金额[:为]|合同履行期限|[。；]',segment,1)[0]
            for lot in name.finditer(segment):
                rest = segment[lot.end():]
                n = _amount(rest,unit,bool(paired))
                if n is not None:
                    lots.setdefault(lot[1], set()).add(n)
    return lots, total


def _title(before):
    # PDF cells are often broken across multiple lines, even within one word.
    chunks = before.split('\n')
    title = ''
    for row in reversed(chunks):
        if not row:
            continue
        if re.search(r'分值区间|(?:因素|项目)分值|评分标准$|评审标准$|评分办法$',row):
            break
        if len(row) > 24 or not _LABEL.fullmatch(row) or row in ('分', '得分', '不得分', '作为得分依据','为得分依据'):
            if row == '分' and not title:
                title = row
                continue
            if not title:
                tail = _LABEL.search(row)
                if tail and len(tail[0]) <= 24:
                    title = tail[0]
            break
        if len(title + row) > 26:
            break
        title = row + title
        if len(row) >= 12:
            break
    title = re.sub(r'^(?:作?为得分依据|得分依据|评分因素|评审因素|分(?=[^值数]))', '', title)
    if len(title) < 2 or re.search(r'总分|合计|标包|共计|本项最高|每项|未提供|(?:得|满|扣|附加|加|最高|计)$', title):
        return ''
    return title


_COL_HEADER = re.compile(r'(?:评审|评标|评分|评议)(?:内容|项目|因素|指标|细项|项|标准)\s*(?:分值|权重|分数)(?:区间)?')
_COL_RANGE = re.compile(rf'(?m)^([\u4e00-\u9fff]{{0,20}})({_NUM})[-—–~至]({_NUM})分?(?=[^\d.]|$)')
_GRADE = re.compile(r'(?m)^(?:\(\d+\))?([\u4e00-\u9fff、\n]{2,45})\((\d+(?:[、,]\d+){2,})分?\)')


def _score_start(pages):
    """Crucially, performance deductions are not supplier selection factors."""
    choices = []
    for i,page in enumerate(pages,1):
        flat=page.replace('\n','')
        if re.search(r'考核评分表|考核细则|考核结果应用|月度考核|考核项目考核得分|考核说明得分',flat) and not _COL_HEADER.search(page):
            continue
        if _COL_HEADER.search(page) or re.search(r'分值(?:组成|构成).{0,75}(?:商务|报价|价格|技术).{0,8}\d+分',flat):
            choices.append((3,i))
        elif re.search(r'评分细则|评标办法前附表|评审办法前附表|打分细则|分值设置',flat) and len(_PTS.findall(flat))>2:
            choices.append((2,i))
        elif re.search(r'(?:评分|评审|投标|评标).{0,12}(?:总分|满分)[:为]?\d+分', flat):
            choices.append((1,i))
    return min(choices,key=lambda x:(-x[0],x[1]))[1] if choices else 1


def _column_rows(src, start, boundaries, target):
    """Read numeric ranges as their own column, not scores awarded for individual grades."""
    header = _COL_HEADER.search(src)
    if not header:
        return []
    cells = [m for m in _COL_RANGE.finditer(src,header.end())
             if Decimal(m[2]) < Decimal(m[3]) <= target]
    result = []
    for j,cell in enumerate(cells):
        end=cells[j+1].start() if j+1<len(cells) else len(src)
        body=src[cell.end():end].strip()
        title=_title(src[max(0,cell.start()-90):cell.start(2)])
        # Some tables have a merged category on the left and the specific
        # factor on the right of the weight column.
        right=re.match(r'\((?:主观|客观)(?:评审|评分)?因素\)([^\n:]{2,40})',body)
        if right:
            title=right[1]
        if not title:
            continue
        weight=Decimal(cell[3])
        grades=[]
        for g in _GRADE.finditer(body):
            marks=[Decimal(x) for x in re.split('[、,]',g[2])]
            if marks==sorted(marks) and marks[-1]>0:
                grades.append((g,g[1].replace('\n',''),marks[-1]))
        if grades and sum(g[2] for g in grades)==weight:
            for i,(m,label,points) in enumerate(grades):
                where=src.find(body,cell.end())+m.start()
                finish=grades[i+1][0].start() if i+1<len(grades) else len(body)
                result.append(dict(title=label,points=_number(points),
                    page=start+bisect_right(boundaries,where)-1,
                    requirement=body[m.start():finish].replace('\n','')))
        else:
            result.append(dict(title=title,points=_number(weight),
                page=start+bisect_right(boundaries,cell.start())-1,requirement=body.replace('\n','')))
    return result


def _extract(pages, start, end, first=0, last=None):
    # Compact only for recognition. Keep offsets into original (line-preserving)
    # source so that wraps, page references and clause boundaries stay intact.
    subset = list(pages[start-1:end])
    if last is not None:
        subset[-1] = subset[-1][:last]
    subset[0] = subset[0][first:]
    src = '\n'.join(subset)
    stop = _STOP.search(src)
    if stop:
        src = src[:stop.start()]
    compact = src.replace('\n', '')
    offsets = [i for i, c in enumerate(src) if c != '\n'] + [len(src)]
    boundaries, pos = [], 0
    for page in subset:
        boundaries.append(pos)
        pos += len(page) + 1
    total = re.search(rf'(?:总分(?:值)?|(?:综合评分|综合打分|项目评审|评分表)[,:]?(?:的)?满分)[:为]?({_NUM})分', compact[:2400])
    target = Decimal(total[1]) if total else Decimal(100)
    rows = []
    for token in _PTS.finditer(compact):
        points = Decimal(token[1])
        if not 0 < points <= target:
            continue
        begin = offsets[token.start()]
        label = _title(src[max(0,begin-90):begin])
        if not label:
            continue
        if not token[2]:
            # Bare "(n)" is usually enumeration. Require an independently
            # printed supporting mark before the next factor.
            following = compact[token.end():token.end()+320]
            nxt = _PTS.search(following)
            if not re.search(rf'(?<![\d.]){re.escape(token[1])}分', following[:nxt.start() if nxt else None]):
                continue
        idx = max(0, token.start()-len(label))
        if compact[idx:token.start()] != label:
            idx = token.start()
        rows.append((idx, token.end(), label, points, start+bisect_right(boundaries, begin)-1))
    # Other tables put the factor and weight in adjacent columns, with no
    # parentheses. Standalone digits also require a corroborating grade.
    for field in re.finditer(rf'(?m)^(?:\d+[.、]?)?([\u4e00-\u9fff]{{2,17}})[:\n]?(?:{_NUM}[~至—-])?({_NUM})(分?)(?=\n|$)',src):
        label, weight = field[1], Decimal(field[2])
        if not 0 < weight <= target or re.search(r'分值|总分|满分|小计|合计|得分为|评分标准|最高|未提供|得$|加$|扣$|部分$',label):
            continue
        tail = src[field.end():field.end()+350].replace('\n','')
        if not re.search(rf'(?:得|满分|最高|计|上限|加|为){re.escape(field[2])}分',tail):
            continue
        idx,after = bisect_right(offsets,field.start())-1,bisect_right(offsets,field.end()-1)
        if any(abs(r[1]-after)<3 or (r[2]==label and r[3]==weight and r[4]==start+bisect_right(boundaries,field.start())-1) for r in rows):
            continue
        rows.append((idx,after,label,weight,start+bisect_right(boundaries,field.start())-1))
    rows.sort()
    leaves, issues = [], []
    for i,(idx,after,title,weight,page) in enumerate(rows):
        next_start = rows[i+1][0] if i+1 < len(rows) else len(compact)
        clause = compact[after:next_start].strip('：:、;。')
        # In a hierarchy the parent is immediately followed by a heading,
        # without an intervening rule. Keep only terminal factors.
        if not clause and i+1 < len(rows):
            continue
        if _AGGREGATE.fullmatch(title) and i+1 < len(rows) and len(clause)<12 and rows[i+1][3] <= weight and not re.search(r'得|公式|每|满分',clause):
            continue
        if leaves and title == leaves[-1]['title'] and _number(weight)==leaves[-1]['points']:
            if clause == leaves[-1]['requirement']:
                continue
        clause = re.sub(r'\d+(?:\.\d+){2,}\(\d+\)$','',clause)
        clause = re.split(r'注:1[.、]评标过程中|(?:^|。)1[.、]评标方法',clause)[0]
        # Where the label is truncated, only use a longer name if the
        # immediately following rule spells out the same word.
        full = re.search(re.escape(title)+r'([\u4e00-\u9fff]{1,3}?)(?=方案|情况|制度|能力|计划|的|要求)',clause[:80])
        if full and full[1] in ('制','备','置','理','施','作','训','证','位','格'):
            title=full[0]
        leaves.append(dict(title=title, points=_number(weight), page=page,
                           requirement=clause or title))
    column_rows = _column_rows(src,start,boundaries,target)
    if column_rows and sum(Decimal(str(r['points'])) for r in leaves)!=target:
        leaves = column_rows
    actual = sum((Decimal(str(row['points'])) for row in leaves),Decimal())
    if not leaves:
        issues.append('没有识别到独立评分项，请核对评分原表。')
    elif actual != target:
        issues.append(f'评分项合计 {_number(actual)} 分，与总分 {_number(target)} 分不符，请核对评分原表。')
    return leaves, issues, _number(target)


def analyze(pages: list[str]) -> dict:
    """Return one-based evidence ranges and isolated scoring records for each lot."""
    if not pages:
        return dict(packs=[], issues=['文件没有可读取的页面。'])
    text = list(_lines(pages))
    marks = _headings(text)
    limits, total = _limits(pages)
    if not marks:
        start = _score_start(text)
        marks=[(start,0,list(limits) or [''])]
    packs = {}
    for i,(start,offset,ids) in enumerate(marks):
        end, last = len(text), None
        if i+1<len(marks):
            end,last,_=marks[i+1]
            if not last:
                end-=1
                last=None
        rows,issues,full=_extract(text,start,end,offset,last)
        for key in ids:
            amounts=limits.get(key,set()) if key else total
            warnings=list(issues)
            if len(amounts)!=1:
                warnings.append('最高限价未识别，须核对原文。' if not amounts else '最高限价有冲突，须核对更正公告。')
            name=key+'包' if key else '整份文件'
            record=dict(name=name,start=start,end=max((r["page"] for r in rows),default=end),total=full,sections=[r.copy() for r in rows],
                        scores=[[r['title'],r['points'],r['page']] for r in rows],
                        limit=next(iter(amounts)) if len(amounts)==1 else None,issues=warnings)
            if key in packs and packs[key]['sections']:
                if rows and packs[key]['scores']!=record['scores']:
                    packs[key]['issues'].append('存在多张不同的评分表，请确认适用版本。')
                continue
            packs[key]=record
    for key,amounts in limits.items():
        if key not in packs:
            packs[key]=dict(name=key+'包',start=1,end=len(text),sections=[],scores=[],total=100,
                            limit=next(iter(amounts)) if len(amounts)==1 else None,
                            issues=['有独立限价，但尚未定位该标包评分表，请按原件复核。'])
    return dict(packs=list(packs.values()))
