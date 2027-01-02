"""Collect the existing U1 Windows sidecars without staging or rebuilding them."""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
from xml.etree import ElementTree


def _sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def model_digests(native):
    model = json.loads((native / 'local-model.json').read_bytes())
    return {name: digest for name, digest in model.items() if not name.startswith('freefall/')}


def tool_pins(native):
    tools = json.loads((native / 'local-tools.json').read_bytes())
    return {'context': tools['context']}


def _component_digests(here, *, legacy_media):
    # Retain component MSI readback for legacy builds. Only the historical
    # audio-only meeting publish needs its Program.cs match.
    if 'XJ_U1_COMPONENT_RECEIPT' in os.environ:
        candidates = [Path(os.environ['XJ_U1_COMPONENT_RECEIPT'])]
    else:
        cache = Path(os.environ['LOCALAPPDATA']) / 'Xuanjun-UI-QA-cache'
        candidates = sorted(cache.glob('enterprise-[0-9][0-9][0-9]/package/verified.json'), reverse=True)
    program = _sha(here / 'native-meeting/Program.cs') if legacy_media else None
    for receipt in candidates:
        directory = receipt.parent.parent
        inputs = directory / 'inputs.json'
        layout = directory / 'readback.wxs'
        if not inputs.is_file() or not layout.is_file():
            continue
        sources = json.loads(inputs.read_bytes())
        if legacy_media and sources.get(r'native-meeting\Program.cs', sources.get('native-meeting/Program.cs')) != program:
            continue
        files = json.loads(receipt.read_bytes())['files']
        return {node.get('Name'): files[node.get('Id')] for node in
                ElementTree.parse(layout).findall('.//{*}File') if node.get('Id') in files}
    raise ValueError('No verified component MSI readback for U1 dependencies')


def _ocr_digests(root, receipt):
    record = json.loads(Path(receipt).read_bytes())
    sources = record['inputs']['sources']
    expected = (root / 'jobs/enterprise-windows-ocr/public-inputs.txt').read_text('utf-8').splitlines()
    if set(sources) != set(expected) or len(expected) != len(sources):
        raise ValueError('OCR build inputs differ from the reviewed source list')
    for name, info in sources.items():
        relative = PurePosixPath(name)
        if relative.is_absolute() or '..' in relative.parts or '\\' in name or relative.as_posix() != name:
            raise ValueError('Unexpected OCR source path: ' + name)
        source = root.joinpath(*relative.parts)
        if not source.resolve().is_relative_to(root) or (
                source.stat().st_size != info['bytes'] or _sha(source) != info['sha256']):
            raise ValueError('OCR build source differs from the current checkout: ' + name)
    return record['files']


def payloads(native, ocr_files):
    """Return install-relative POSIX paths mapped to the original verified files."""
    here = Path(__file__).resolve().parent
    model = model_digests(native)
    tools = tool_pins(native)
    locked = {'context-mode/' + name: digest for name, digest in tools['context']['digests'].items()}
    if locked != {name: digest for name, digest in model.items() if name.startswith('context-mode/')}:
        raise ValueError('local-tools.json and local-model.json disagree on U1 Context Mode')

    media = Path(os.environ.get('XJ_U1_MEDIA',
                 Path(here.anchor) / 'Xuanjun-UI-QA-cache/enterprise-meeting-commercial-mmcss/media-publish'))
    if (media / 'XuanjunMeetingMedia.runtimeconfig.json').exists():
        raise ValueError('Expected the self-contained native meeting publish')
    import u1_media
    source = here / 'native-meeting'
    receipt = (Path(os.environ['XJ_U1_MEDIA_RECEIPT']) if 'XJ_U1_MEDIA_RECEIPT' in os.environ
               else media / u1_media.RECEIPT)
    has_receipt = receipt.is_file()
    if not has_receipt and ('XJ_U1_MEDIA_RECEIPT' in os.environ or
                            set(u1_media.source_files(source)) != {'Program.cs', u1_media.PROJECT, u1_media.NOTICES}):
        raise ValueError('Current native meeting components require a full verified media publish receipt')
    ocr_receipt = os.environ.get('XJ_U1_OCR_RECEIPT')
    component = _component_digests(here, legacy_media=not has_receipt) if not has_receipt or not ocr_receipt else {}
    ocr = _ocr_digests(here.parents[3], ocr_receipt) if ocr_receipt else None
    if ocr is not None and set(ocr) != set(ocr_files):
        raise ValueError('OCR build receipt does not cover the exact installer files')
    media_digests = u1_media.verify(media, receipt, source) if has_receipt else component
    paths = {}
    failed = [name for name in component if name.startswith('XuanjunOcr') and name not in ocr_files]

    def include(name, path, expected):
        if not path.is_file() or _sha(path) != expected:
            failed.append(name)
        else:
            paths[name] = path

    root = (native / 'candidate/local-ai').resolve()
    for name, digest in model.items():
        path = (root / name).resolve()
        if not path.is_relative_to(root) or name != path.relative_to(root).as_posix():
            raise ValueError('Invalid local model path: ' + name)
        include('local-ai/' + name, path, digest)
    for name, path in ocr_files.items():
        if ocr is None:
            include(name, path, component.get(name))
        elif not path.is_file() or path.stat().st_size != ocr[name]['bytes']:
            failed.append(name)
        else:
            include(name, path, ocr[name]['sha256'])
    for name in u1_media.FILES:
        include('native-meeting/' + name, media / name, media_digests.get(name))
    if failed:
        raise ValueError('Missing or mismatched U1 runtime files: ' + ', '.join(failed))
    return paths


def add_files(install, feature, family, registry_key, payload):
    import uuid
    def add(node, tag, **attrs):
        return ElementTree.SubElement(node, '{http://schemas.microsoft.com/wix/2006/wi}'+tag, attrs)
    namespace = uuid.UUID(family)
    folders = {'': install}
    ids = {}
    for relative, path in sorted(payload.items()):
        node, prefix, created = install, '', []
        for name in relative.split('/')[:-1]:
            prefix += '/' + name
            if prefix not in folders:
                directory = 'D' + uuid.uuid5(namespace, prefix).hex
                folders[prefix] = add(node, 'Directory', Id=directory, Name=name)
                created.append(directory)
            node = folders[prefix]
        guid = uuid.uuid5(namespace, relative)
        key = 'R' + guid.hex
        part = add(node, 'Component', Id=key, Guid=str(guid), Win64='yes')
        add(part, 'RegistryValue', Root='HKCU', Key=registry_key, Name=key, Type='integer', Value='1', KeyPath='yes')
        add(part, 'File', Id=key, Source=str(path), Name=relative.split('/')[-1])
        for directory in created:
            add(part, 'RemoveFolder', Id='U'+directory, Directory=directory, On='uninstall')
        add(feature, 'ComponentRef', Id=key)
        ids[key] = relative
    return ids


def verify_files(install, extracted, paths, expected):
    actual = {}
    def read(node, prefix=''):
        for item in node.findall('{*}Component/{*}File'):
            actual[item.get('Id')] = prefix + item.get('Name')
        for child in node.findall('{*}Directory'):
            read(child, prefix + child.get('Name') + '/')
    read(install)
    if actual != paths or {p.name for p in extracted.iterdir()} != set(paths):
        raise ValueError('Unexpected U1 QA installation paths')
    for key, relative in paths.items():
        if _sha(extracted / key) != expected[relative]:
            raise ValueError('Unpacked U1 file differs from build input: ' + relative)
