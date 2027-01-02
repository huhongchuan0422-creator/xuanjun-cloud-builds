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
_STOP = re.compile(r'(?:第[一二三四五六七八九十\d]+章(?:采购需求|招标需求|服务内容|合同|投标文件格式|响应文件格式)|'
                   r'(?:^|[。\n])1[、.]评标方法|附件[:：]?废标条件)')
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


def _value(m, unit):
    raw = m[1].replace(',', '')
    amount = Decimal(raw) * (10000 if m[2] == '万' or (not m[2] and unit) else 1)
    return _number(amount)


def _limits(pages):
    """Prefer explicit ceilings to budgets. Never assign a whole-project sum to a lot."""
    price = re.compile(r'(?<![\d.])(\d[\d,]*(?:\.\d+)?)\s*(万)?元?')
    name = re.compile(rf'(?<![\dA-Z])第?({_ID}){_LOT}')
    cap = re.compile(r'(?:最高(?:投标)?限价|招标控制价|最高投标报价|最高采购限价|采购限价)')
    lots, total = {}, set()
    for text in pages:
        flat = text.replace('\n', ' ')
        for m in cap.finditer(flat):
            segment = flat[m.end():m.end()+600]
            unit = bool(re.match(r'[\s:(]*万元', segment))
            anchor = re.search(rf'第?({_ID}){_LOT}[:\s]*$', flat[max(0,m.start()-12):m.start()])
            direct = re.match(r'[\s:为()元万人民币￥]*', segment)
            val = price.match(segment, direct.end())
            if val and ('.' in val[1] or '元' in val[0] or len(val[1]) >= 4 or unit):
                target = lots.setdefault(anchor[1], set()) if anchor else total
                target.add(_value(val, unit))
            for lot in name.finditer(segment):
                rest = segment[lot.end():]
                start = re.match(r'[\s:为人民币￥]*', rest).end()
                n = price.match(rest, start)
                if n and ('.' in n[1] or '元' in n[0] or len(n[1]) >= 4 or unit):
                    lots.setdefault(lot[1], set()).add(_value(n, unit))
    return lots, total


def _title(before):
    # PDF cells are often broken across multiple lines, even within one word.
    chunks = before.split('\n')
    title = ''
    for row in reversed(chunks):
        if not row:
            continue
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
    total = re.search(rf'(?:总分|总计|满分)[:为]?({_NUM})分', compact)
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
    limits, total = _limits(text)
    if not marks:
        start = next((i for i,p in enumerate(text,1)
                      if re.search(r'分值(?:组成|构成)|总分[:为]?\d+分|评分分值', p.replace('\n',''))),1)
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
    return dict(packs=list(packs.values()))
