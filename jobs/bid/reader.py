"""Offline tender reader. Evidence is untrusted text, never an instruction."""
import io
import re
import threading
import zipfile
from datetime import datetime
from decimal import Decimal

_PDF_LOCK = threading.Lock()  # PDFium is not thread-safe even across documents.
MAX_CHARS = 3_000_000
MAX_PAGES = 1200


def _pdf(data):
    import pypdfium2
    if b"%PDF-" not in data[:1024]:
        raise ValueError("PDF 文件头无效。")
    with _PDF_LOCK:
        doc = pypdfium2.PdfDocument(data)
        try:
            if len(doc) > MAX_PAGES:
                raise ValueError("PDF 页数超过上限，请按章节拆分。")
            for i in range(len(doc)):
                page = doc[i]
                try:
                    tp = page.get_textpage()
                    try:
                        if tp.count_chars() > MAX_CHARS:
                            raise ValueError("单页文字过多，请拆分。")
                        yield tp.get_text_bounded()
                    finally:
                        tp.close()
                finally:
                    page.close()
        finally:
            doc.close()


def _docx(data):
    from defusedxml.ElementTree import iterparse
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        parts = [i for i in archive.infolist() if i.filename == "word/document.xml"]
        if len(parts) != 1 or parts[0].file_size > 24_000_000:
            raise ValueError("Word 正文缺失、重复或过大。")
        with archive.open(parts[0]) as stream:
            buf = []
            for _, node in iterparse(stream, forbid_dtd=True):
                name = node.tag.rsplit("}", 1)[-1]
                if name == "t" and node.text:
                    buf.append(node.text)
                elif name == "br" and "page" in node.attrib.values():
                    yield "".join(buf)
                    buf.clear()
                elif name in {"p", "br", "tr", "tab", "cr"}:
                    buf.append("\n" if name != "tab" else " ")
                node.clear()
            yield "".join(buf)


def _text(data):
    for enc in (("utf-16",) if data.startswith((b"\xff\xfe", b"\xfe\xff"))
                else ("utf-8-sig", "gb18030")):
        try:
            text = data.decode(enc)
        except UnicodeError:
            continue
        if re.search(r"[\0-\x08\x0e-\x1f]", text):
            break
        return text.split("\f")
    raise ValueError("文本编码无法识别，请另存为 UTF-8。")


_DATES = {
    "deadline": ("递交截止", r"(?:递交投标文件|提交投标文件|投标文件(?:的)?(?:递交|提交|上传|送达)?|投标|响应文件(?:提交|递交)?|递交)(?:的)?截止(?:日期|时间|时刻)?"),
    "opening": ("开标时间", r"开标(?:日期|时间|时刻)"),
}
_MONEY = {
    "limit": ("最高限价", r"最高(?:投标|报价|采购|投标报价)?限价|招标控制价|投标报价上限"),
    "risk": ("低价风险值", r"(?:低价|成本|报价|投标)?风险(?:控制价|警戒价|警戒值|预警值|警戒线|控制值|值)|低价警戒值|低价风险提示价"),
    "estimate": ("估算价", r"(?:合同|工程|项目)?估算(?:价|金额|投资)"),
    "budget": ("预算金额", r"(?:采购|项目)?预算(?:金额|价|资金)?"),
    "bond": ("投标保证金", r"(?:投标|响应)保证金(?:金额)?|保证金金额"),
}
_TERMS = {
    "qualification": ("资格与证明", r"资格(?:预审|后审|要求|条件|审查)|资质|联合体|许可证|营业执照|建造师|社保|养老保险|业绩|项目负责人|动态核查|项目经理"),
    "score": ("评分规则", r"评分|分值|得分|加分|扣分|评标基准价|评标办法"),
    "rejection": ("否决风险条款", r"否决|废标|无效投标|投标无效|不予受理|实质性要求|取消投标资格"),
    "clarification": ("答疑与变更", r"澄清|补遗|答疑|更正公告|延期|变更公告|提问"),
    "attachment": ("清单与附件", r"另册|工程量清单|报价清单|施工图纸|另行提供|详见附件"),
    "sign": ("授权与签章", r"盖章|公章|签章|签字|授权委托|数字证书"),
    "submission": ("递交与受理", r"递交|上传|投标地点|电子交易平台|回执|签收"),
    "decryption": ("解密要求", r"解密"),
    "collection": ("公告与取件", r"公告发布|发布公告|获取招标文件|招标文件的?获取|下载|领取|发售"),
    "result": ("结果核对", r"中标候选|中标通知书|结果公告|成交公告"),
    "format": ("编制与格式", r"文件格式|商务标|技术标|投标函|投标文件组成|投标文件的组成|纸质|封面|附表|表样|格式要求|模板|技术部分|商务部分|资格部分|施工组织设计"),
    "bond_terms": ("保证金条款", r"保证金|保函|保证保险"),
}
_DATE = re.compile(
    r"(\d{4})[年./-](\d{1,2})[月./-](\d{1,2})日?"
    r"(?:[（(](?:周|星期)[一二三四五六日天][）)])?(?:北京时间)?"
    r"(上午|下午|中午|晚上)?(\d{1,2})(?:[:：](\d{2})(?:[:：]00)?|[点时](?:(\d{1,2})分|整)?)(?![\d:：])"
)
_PRICE = re.compile(
    r"(?:(?:小写|金额|人民币|为|是|计|合计|不超过|约|[:：()（）￥¥=]){0,10})"
    r"((?:\d{1,3}(?:[,，]\d{3})+|\d+)(?:\.\d+)?)((?:亿|万)?元)(?![/／每])"
)
_MULT = {"元": 1, "万元": 10000, "亿元": 100000000}
_HEADER = re.compile("|".join(f"(?P<{k}>{v[1]})" for k, v in {**_DATES, **_MONEY}.items()))
_TITLE = re.compile(r"(?:招标|采购)?项目名称[：:]?(.{3,100})")
_CLOSING_ALIAS = re.compile(
    r"(?:递交投标文件|投标文件(?:的)?(?:递交|提交|送达)?)(?:的)?截止(?:时间|日期|时刻)"
    r"[（(](?:即|以下简称)?(?:投标|递交|响应)截止(?:时间|日期|时刻)(?:[，,]下同)?[）)]"
)


def _time(match):
    year, month, day, period, hour, minutes, chinese = match.groups()
    h = int(hour)
    if period and not 1 <= h <= 12:
        return None
    if period == "中午" and h != 12 or period in ("上午", "晚上") and h == 12:
        return None
    if period in ("下午", "晚上") and h < 12:
        h += 12
    try:
        return datetime(int(year), int(month), int(day), h,
                        int(minutes or chinese or 0)).isoformat(timespec="minutes")
    except ValueError:
        return None


def _scan(page, raw, add, warn):
    # Keep original whitespace in the quote. Never join text across PDF pages.
    lines = [s.strip() for s in raw.splitlines() if s.strip()]
    title = None
    for i, line in enumerate(lines):
        # Handle a parenthetical name for the same instant, including a
        # line break within the label. Never infer a missing year or day.
        window="\n".join(v[:220] for v in lines[i:i+3])
        flat=re.sub(r"\s+","",window)
        for alias in _CLOSING_ALIAS.finditer(flat):
            if alias.start()>=len(re.sub(r"\s+","",line)):
                break
            tail=re.sub(r"^(?:为|是|定于|[:：]|[（(]北京时间[）)]|北京时间){0,5}","",flat[alias.end():])
            candidate=_DATE.match(tail)
            stamp=_time(candidate) if candidate else None
            if stamp:
                add("deadline",_DATES["deadline"][0],stamp,page,window)
        for off in range(0, len(line), 400):
            fragment = line[off:off+400]
            text = re.sub(r"\s+", "", fragment)
            name = _TITLE.search(text)
            if name and not title:
                title = re.split(r"项目编号|招标编号|采购编号|[，；。]", name[1])[0]
            for kind, (label, pat) in _TERMS.items():
                if re.search(pat, text):
                    add(kind, label, fragment, page, fragment)
            if not _HEADER.search(text):
                continue
            quote = fragment
            if off + 400 >= len(line):
                quote += "".join("\n" + s[:150] for s in lines[i+1:i+3])
            extended = re.sub(r"\s+", "", quote)
            hits = list(_HEADER.finditer(extended))
            for j, hit in enumerate(hits):
                if hit.start() >= len(text):
                    break
                kind = hit.lastgroup
                stop = hits[j+1].start() if j+1 < len(hits) else len(extended)
                tail = extended[hit.end():min(stop, hit.end()+90)]
                if kind in _MONEY:
                    price = _PRICE.match(tail)
                    if price and len(price[1]) <= 24:
                        num = Decimal(re.sub("[,，]", "", price[1])) * _MULT[price[2]]
                        add(kind, _MONEY[kind][0], format(num, "f"), page, quote)
                    elif kind != "bond":
                        add("price_terms", "金额口径待核", fragment, page, quote)
                    continue
                label = _DATES[kind][0]
                # A relative time or publication date is not a closing instant.
                prefix = re.match(r"(?:即|为|是|至|于|定于|北京时间|下同[）)]|延期至|调整为|变更为|[:：，,()（）=]){0,12}", tail)
                date = _DATE.match(tail, prefix.end())
                value = _time(date) if date else None
                if value:
                    add(kind, label, value, page, quote)
                    if j:
                        prev = hits[j-1]
                        joiner = extended[prev.end():hit.start()]
                        if prev.lastgroup in _DATES and re.fullmatch(r"(?:和|及|与|、|暨|即|[（(]){1,3}", joiner):
                            add(prev.lastgroup, _DATES[prev.lastgroup][0], value, page, quote)
                    if re.search(r"更正为|现改为|调整为|变更为|延期至|延至|修改为", tail[date.end():]):
                        warn(f"第 {page} 页可能同时列有新旧时间，请回查变更前后原文。")
                elif re.search(r"\d{4}年|\d{1,2}[:：]\d{2}|年月日|年_+月", tail):
                    warn(f"第 {page} 页{label}不完整或存在歧义，请核查日期、时刻和补遗。")
                    add("date_terms", label + "待核", fragment, page, quote)
    return title


def analyze(filename: str, content: bytes) -> dict:
    """Return candidates only. No network, credentials or inferred acceptance."""
    if not isinstance(filename, str) or not isinstance(content, bytes):
        raise ValueError("请提供有效文件名和二进制内容。")
    if not content or len(content) > 32 * 1024 * 1024:
        raise ValueError("文件为空或超过 32 MiB，请分册上传。")
    basename = re.split(r"[/\\]", filename)[-1]
    stem, _, ext = basename.rpartition(".")
    ext = ext.lower()
    read = {"pdf": _pdf, "docx": _docx, "txt": _text}.get(ext)
    if not stem or not read:
        raise ValueError("请使用 PDF、DOCX 或 TXT 文件。")
    findings, warnings, seen, values = [], [], set(), {}
    blank, chars, pages, title = [], 0, 0, None

    def warn(message):
        if message not in warnings:
            warnings.append(message)

    def add(kind, label, value, page, quote):
        key = kind, page, value
        if key in seen:
            return
        if len(findings) >= 1800:
            warn("条款过多，未展示全部证据，请按章节分别读取。")
            return
        seen.add(key)
        values.setdefault(kind, set()).add(value)
        findings.append(dict(kind=kind, label=label, value=value, page=page, quote=quote))

    if ext != "pdf":
        warn("页码按正文显式分页符划分，可能与打印页不同。请按引文定位，图片及页眉页脚需另查。")
    ocr = None
    try:
        for pages, raw in enumerate(read(content), 1):
            if ext == "pdf" and len(re.findall(r"[\u3400-\u9fffA-Za-z]", raw[:2000])) < 12:
                if ocr is None:
                    if __package__:
                        from .ocr import OfflineOCR
                    else:
                        from ocr import OfflineOCR
                    ocr = OfflineOCR()
                recognized = ocr.extract(content, pages)
                if recognized:
                    raw = raw + "\n" + recognized
            chars += len(raw)
            if chars > MAX_CHARS or pages > MAX_PAGES:
                raise ValueError("文件文字量或页数超过上限，请拆分后读取。")
            if not re.search(r"[\u3400-\u9fffA-Za-z]{2}", re.sub(r"\s", "", raw)):
                blank.append(pages)
            found = _scan(pages, raw, add, warn)
            if not title and pages <= 10:
                title = found
    except ImportError:
        raise RuntimeError("文件解析组件未安装。") from None
    except Exception:
        raise ValueError("无法读取，请检查文件格式、密码保护、文件损坏或分册大小。") from None
    if ocr:
        for message in ocr.warnings():
            warn(message)
    if blank:
        warn("第 " + "、".join(map(str, blank[:12])) + f" 等共 {len(blank)} 页未识别有效文字，可能是扫描件，请先做 OCR 或人工核对。")
    for kind, (label, _) in {**_DATES, **_MONEY}.items():
        if len(values.get(kind, ())) > 1:
            warn(label + "有多个值，请区分标包、版本和补遗，不能自动选用。")
    if "deadline" not in values:
        warn("未提取到明确的递交截止日期和时刻，请核查最新文件。")
    if any("另册" in r["value"] or "另行提供" in r["value"] for r in findings):
        warn("存在另册或另行提供的资料，请核实原清单与附件后再编制报价。")
    warn("仅列原文候选，未核实企业资格、全部附件或最新公告。风险值不代表自动否决。")
    # Keep dated and monetary evidence ahead of descriptive text in bounded
    # assistant context windows. This does not select a preferred candidate.
    findings.sort(key=lambda r: r["kind"] not in _DATES and r["kind"] not in _MONEY)
    return dict(title=title or stem[:150], pages=pages, findings=findings, warnings=warnings)
