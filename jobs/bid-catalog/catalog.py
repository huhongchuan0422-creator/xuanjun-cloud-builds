"""Offline operator import. Worksheet links are evidence only, never feed settings."""
import argparse
from io import BytesIO
import json
from pathlib import Path
import re
import unicodedata
from zipfile import ZipFile

from openpyxl import load_workbook


def key(text):
    return ''.join(unicodedata.normalize('NFKC', text).casefold().split())


def rows(data):
    with ZipFile(BytesIO(data)) as archive:
        if sum(item.file_size for item in archive.infolist()) > 64 << 20:
            raise ValueError('登记表过大，请按地区分表')
    book = load_workbook(BytesIO(data), keep_links=False)
    try:
        for sheet in book.worksheets:
            if sheet.max_row * sheet.max_column > 1000000:
                raise ValueError('登记表范围过大，请清除多余空行和空列')
            header = next((cell for row in sheet.iter_rows(max_row=min(sheet.max_row, 30))
                           for cell in row if key(str(cell.value)) in ('网址名称', '网站名称', '平台名称')), None)
            if header is None:
                continue
            for row in sheet.iter_rows(min_row=header.row + 1):
                cell = row[header.column - 1]
                original = [str(c.value) if c.value is not None else '' for c in row]
                links = []
                for c, value in zip(row, original):
                    if c.hyperlink and c.hyperlink.target:
                        links.append(c.hyperlink.target)
                    if c.data_type != 'f':
                        links.extend(re.findall(r'(?i)(?:https?://|www\.)[^\s，；、。<>"]+', value))
                name = original[header.column - 1].strip() if cell.data_type != 'f' else ''
                if not name and not links and not any(original):
                    continue
                yield dict(sheet=sheet.title, row=cell.row, original=original, name=name,
                           links=list(dict.fromkeys(links)))
    finally:
        book.close()


def catalog(data, *, aliases=None, configured=(), restricted=(), statuses=()):
    names = {}
    for name in [*configured, *restricted, *(aliases or {})]:
        for spelling in [name, *(aliases or {}).get(name, [])]:
            token = key(spelling)
            if not token or names.setdefault(token, name) != name:
                raise ValueError('名称归属冲突，请核对别名')
    latest = {}
    for result in statuses:
        site = result['site']
        if site not in latest or result['lastAttempt'] > latest[site]['lastAttempt']:
            latest[site] = result
    groups = {}
    for record in rows(data):
        token = key(record['name'])
        name = names.setdefault(token, record['name']) if token else ''
        group = ('name', name) if name else ('row', record['sheet'], record['row'])
        groups.setdefault(group, dict(name=name, rows=[]))['rows'].append(record)
    if not groups:
        raise ValueError('未找到含网站名称的登记记录')
    for item in groups.values():
        name = item['name']
        state = latest.get(name) if name and name in configured else None
        if name in restricted:
            status = '需授权'
        elif state and state.get('error'):
            status = '异常'
        elif state and state.get('lastSuccess') and state['lastSuccess'] >= state['lastAttempt']:
            status = '正常'
        elif name not in configured and not any(r['links'] for r in item['rows']):
            status = '缺网址'
        else:
            status = '待核实'
        item['status'] = status
    return list(groups.values())


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('workbook', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--registry', type=Path)
    args = parser.parse_args()
    policy = json.loads(args.registry.read_text(encoding='utf-8-sig')) if args.registry else {}
    items = catalog(args.workbook.read_bytes(), **policy)
    with args.output.open('x', encoding='utf-8') as stream:
        json.dump(items, stream, ensure_ascii=False, indent=2)
