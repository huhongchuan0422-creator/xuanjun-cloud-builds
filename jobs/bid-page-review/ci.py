"""Check the restored bid sources against a public tender on GitHub Actions."""
import contextlib
import hashlib
import io
import json
import os
import subprocess
import sys
from decimal import Decimal
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import Request, urlopen
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

if os.environ.get('RUNNER_ENVIRONMENT') != 'github-hosted':
    raise SystemExit('GitHub-hosted runner required')

source_dir = Path('outputs/bid-review/live23')
sources = [source_dir / name for name in (
    'index.source.html', 'requirements.lock', 'engine.py', 'runner.py',
    'serve.py', 'audit.py', 'compose.py', 'intake.py', 'scoring.py',
)]
archive = Path(os.environ['XJ_OUT']) / 'bid-live23-source.zip'
restored = Path(os.environ['XJ_EXTRACT'])
public_path = ('/cmsweb81e27e/nas/webfile2024/luohe/rootfiles/'
               '2025/12/30/38ef444f7837454281dc3e20b4a97d77.pdf')
public_digest = 'a858abc262715e86c119b4a25dcd0fcb03ce8bac29e64614e6e4ac61759a126a'


def fetch_tender():
    for host in ('luohe.zfcg.henan.gov.cn', 'zfcg.henan.gov.cn', 'www.zfcg.henan.gov.cn'):
        request = Request('https://' + host + public_path, headers={'Accept': 'application/pdf'})
        try:
            with urlopen(request, timeout=18) as response:
                final = urlsplit(response.geturl())
                if (final.scheme != 'https' or final.path != public_path
                        or not (final.hostname == 'zfcg.henan.gov.cn'
                                or (final.hostname or '').endswith('.zfcg.henan.gov.cn'))):
                    print('PUBLIC_PDF_UNAVAILABLE', host, 'redirect', flush=True)
                    continue
                data = response.read(32 * 1024 * 1024 + 1)
        except HTTPError as error:
            print('PUBLIC_PDF_UNAVAILABLE', host, 'HTTP', error.code, flush=True)
            continue
        except (URLError, OSError) as error:
            print('PUBLIC_PDF_UNAVAILABLE', host, type(getattr(error, 'reason', error)).__name__, flush=True)
            continue
        if hashlib.sha256(data).hexdigest() != public_digest:
            print('PUBLIC_PDF_UNAVAILABLE', host, 'digest mismatch', flush=True)
            continue
        print('PUBLIC_PDF', final.hostname, len(data), public_digest, flush=True)
        return data
    return None


def extract_summary():
    # Only the restored modules and the locked wheel set enter the import path.
    src = restored / source_dir
    deps = Path(os.environ['XJ_WORK']) / 'deps'
    subprocess.run([sys.executable, '-m', 'pip', 'install', '--target', str(deps),
                    '--ignore-installed', '--require-hashes', '--only-binary=:all:',
                    '--disable-pip-version-check', '-r', str(src / 'requirements.lock')], check=True)
    sys.path[:0] = [str(src), str(deps)]
    import intake
    data = fetch_tender()
    if data is None:
        notice = 'EXTRACTION_NOT_RUN: exact public PDF unavailable; source archive only'
        print('::warning::' + notice, flush=True)
        with open(os.environ['GITHUB_STEP_SUMMARY'], 'a', encoding='utf-8') as summary:
            print('**' + notice + '**', file=summary)
        return
    # Keep PDF text, reader warnings, and raw error messages out of public logs.
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        info, pages = intake.read_pdf(data)
    chapters = [str(x['title']).splitlines()[0][:48] for x in info['outline']]
    rows = []
    for pack in info['packs']:
        scores = pack['scores']
        rows.append(dict(pack=str(pack['name'])[:32], limit=pack.get('limit'),
                         scope_chars=len(pack.get('scope') or ''),
                         factors=len(scores), points=sum(Decimal(str(x[1])) for x in scores),
                         issues=len(pack.get('issues') or [])))
    report = dict(pages=len(pages), chapter_count=len(chapters), chapters=chapters,
                  pack_count=len(rows), packs=rows)
    print('EXTRACTION_SUMMARY', json.dumps(report, ensure_ascii=False, default=str), flush=True)
    if not chapters or not rows or any(not row['factors'] for row in rows):
        raise SystemExit('Empty outline, packs, or score factors in public tender')


phase = sys.argv[1]
if phase == 'build':
    with ZipFile(archive, 'x') as z:
        for source in sources:
            if not source.is_file() or source.resolve() != source.absolute():
                raise SystemExit(f'Expected a regular source file: {source}')
            z.writestr(ZipInfo(source.as_posix()), source.read_bytes(), ZIP_DEFLATED)
elif phase == 'unpack':
    with ZipFile(archive) as z:
        if z.namelist() != [source.as_posix() for source in sources]:
            raise SystemExit('Unexpected contents')
        z.extractall(restored)
elif phase == 'test':
    for source in sources:
        payload = (restored / source).read_bytes()
        if not payload or payload != source.read_bytes():
            raise SystemExit(f'Archive mismatch: {source}')
        if source.suffix == '.py':
            compile(payload, source.as_posix(), 'exec')
        elif source.suffix == '.html':
            page = payload.decode('utf-8-sig')
            if page.count('<script>') != 1 or page.count('</script>') != 1:
                raise SystemExit('Expected a single inline script in the review page')
            script = page.split('<script>', 1)[1].split('</script>', 1)[0]
            if not script.strip():
                raise SystemExit('Empty page script')
            subprocess.run(['node', '--check', '-'], input=script.encode(), check=True)
        print(source.as_posix(), len(payload), hashlib.sha256(payload).hexdigest())
    try:
        extract_summary()
    except Exception as exc:
        raise SystemExit(f'Public tender extraction failed ({type(exc).__name__})') from None
else:
    raise SystemExit('Unknown archive phase')
