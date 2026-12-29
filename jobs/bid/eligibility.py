"""Clause-level comparisons, never an overall qualification decision."""
from datetime import date, datetime, timedelta, timezone
import re
from unicodedata import normalize


_GRADE = re.compile(r"(?:特|[一二三四五六七八九甲乙丙丁1-9壹贰叁肆])级")
_NUMBER = str.maketrans("123456789壹贰叁肆", "一二三四五六七八九一二三四")
_PERSON = re.compile(r"负责人|项目经理|人员|建造师|工程师|职称|社保|养老保险|参保|注册单位|劳动合同")
_CONTEXT = re.compile(
    r"或(?!以上)|任选|之一|可选|不要求|无需|不作|不强制|不限|不接受|不得|除外|免于|"
    r"联合体|动态核查|业绩|预审|后审|信用|近[一二三四五\d]|连续|签章|盖章|"
    r"评分|加分|分值|补遗|变更|出具|开标日|公告日|履约期|有效期至|截至|以下|不高于"
)


def _clean(s):
    return re.sub(r"\s+", "", normalize("NFKC", s)) if isinstance(s, str) else ""


def _day(s, *, deadline=False):
    if not isinstance(s, str):
        return None
    try:
        if deadline and len(s) > 10:
            dt = datetime.fromisoformat(s)
            if dt.tzinfo:
                dt = dt.astimezone(timezone(timedelta(hours=8)))
            return dt.date()
        if re.fullmatch(r"\d{4}-\d\d-\d\d", s):
            return date.fromisoformat(s)
    except (ValueError, OverflowError):
        pass
    return None


def _identity(text):
    return re.sub(r"(?:资质证书|资质|证书)$", "", _GRADE.sub("", text)).strip("()")


def _rank(grade):
    if not _GRADE.fullmatch(grade):
        return None
    letter = grade[0].translate(_NUMBER)
    for group in ("特一二三四五六七八九", "甲乙丙丁"):
        if letter in group:
            return group, group.index(letter)
    return None


def _check(text, records, cutoff):
    pending = "待核实"
    if _PERSON.search(text):
        return pending, "请补核人员姓名、执业专业与等级、注册单位及规定期间的社保原件。"
    if _CONTEXT.search(text):
        return pending, "请按原文区分必备条件、可选项和证明时段，不能仅按证照名称判断。"
    grades = _GRADE.findall(text)
    if len(grades) > 1:
        return pending, "存在多项等级或多个条件，请分项比对原件。"
    required = _rank(grades[0]) if grades else None
    minimum = bool(re.search(r"及以上|及其以上|或以上|不低于|含以上", text))
    name = re.sub(r"^(?:投标人|供应商|企业(?=应|须|需|必须)|公司(?=应|须|需|必须)|资格要求|资质要求|资格条件|[:、]|"
                  r"应当|应|须|必须|需|具有|具备|取得|持有|有效的|有效|不低于)+", "", text)
    name = re.sub(r"及其以上|及以上|或以上|含以上|不低于|\(含\)|[()]", "", name)
    name = _identity(name)
    if len(name) < 3 or name in {"资格条件", "资质要求", "投标资格"}:
        return pending, "未能确定证照全称，请定位资格条款。"
    candidates = [r for r in records if _identity(_clean(r.get("name"))) == name]
    if not candidates:
        return pending, "未找到同名证明，请补充证照或核实原文中的专业、名称与适用条件。"
    if not cutoff:
        return pending, "缺少可靠的核对日期，请先核实本包最新递交截止时间。"
    failures, unclear = [], []
    for record in candidates:
        expiry = _day(record.get("date"))
        if expiry and expiry < cutoff:
            failures.append(f"证照有效期至 {expiry}，早于递交截止日 {cutoff}。")
            continue
        if required:
            actual = _rank(_clean(record.get("grade")))
            embedded = _GRADE.findall(_clean(record.get("name")))
            if not actual and not _clean(record.get("grade")) and len(embedded) == 1:
                actual = _rank(embedded[0])
            if (not actual or actual[0] != required[0]
                    or any(_rank(g) != actual for g in embedded)):
                unclear.append("等级缺失、类别不同或记录矛盾，请核对认可规则。")
                continue
            if actual != required:
                if not minimum:
                    unclear.append("等级不同，原文未明确是否可替代，请核实认可规则。")
                    continue
                if actual[1] > required[1]:
                    failures.append(f"登记等级低于原文要求的最低等级 {grades[0]}。")
                    continue
        if not expiry:
            unclear.append("未确认有效期，请补充有效期或长期有效证明。")
            continue
        return "匹配", f"同名证照覆盖 {cutoff}，有效期至 {expiry}。仅比对登记字段，仍须核验原件。"
    if unclear:
        return pending, unclear[0]
    return "不符合", failures[0]


def assess(body, profile) -> list[dict]:
    """Use the already authorized profile snapshot for this pack and revision."""
    rows = (profile or {}).get("records")
    records = [r for r in rows if isinstance(r, dict)] if isinstance(rows, list) else []
    cutoff = _day(body.get("deadline"), deadline=True)
    sources = []
    dates = set()
    findings = body.get("findings")
    for f in findings if isinstance(findings, list) else ():
        if not isinstance(f, dict):
            continue
        if f.get("kind") == "deadline":
            dates.add(_day(f.get("value"), deadline=True))
        if f.get("kind") == "qualification":
            page = f.get("page")
            sources.append((f.get("excerpt") or f.get("quote") or f.get("value"), page if type(page) is int and page > 0 else None))
    if dates and dates != {cutoff}:
        cutoff = None
    sources.append((body.get("qualification"), None))
    results, seen = [], set()
    for raw, page in sources:
        if not isinstance(raw, str):
            continue
        for part in re.split(r"[。；;\r\n]+", raw):
            text = _clean(part)
            if not text or (text, page) in seen or (page is None and text in seen):
                continue
            seen.update((text, (text, page)))
            status, reason = _check(text, records, cutoff)
            results.append(dict(status=status, label=part.strip(), reason=reason, page=page))
    return results or [dict(status="待核实", label="资格要求", reason="请补充本包资格原文，未提取到条款不能认定无要求。", page=None)]
