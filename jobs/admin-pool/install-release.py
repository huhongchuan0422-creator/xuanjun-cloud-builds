"""Install a SHA-pinned model intake archive under a root-managed release parent."""
import hashlib, json, os, stat, sys, tempfile, zipfile
from pathlib import Path


def require(value):
    if not value:
        raise ValueError("release refused")


def install(source, digest, parent):
    require(os.geteuid() == 0 and parent.is_absolute() and parent.resolve(strict=True) == parent)
    for p in (parent, *parent.parents):
        require(p.stat().st_uid == 0 and not p.stat().st_mode & 0o022)
    require(stat.S_IMODE(parent.stat().st_mode)==0o750 and parent.stat().st_gid!=0)
    fd = os.open(source, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, 'rb') as f:
        require(stat.S_ISREG(os.fstat(fd).st_mode))
        raw = f.read(4_194_305)
    require(len(raw) <= 4_194_304 and hashlib.sha256(raw).hexdigest() == digest)
    import io
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        names = z.namelist()
        require(len(names) == len(set(names)) <= 100 and 'pins.json' in names)
        require(sum(i.file_size for i in z.infolist()) <= 8_388_608)
        require(all(n.isascii() and n.replace('_','').replace('.','').isalnum()
                    and not n.startswith('.') and n.endswith(('.json','.py','.zip')) for n in names))
        files = {n:z.read(n) for n in names}
    pins = json.loads(files['pins.json'])
    require(set(pins) == set(files)-{'pins.json'} and 'owner_trial_service.py' in pins)
    require(all(hashlib.sha256(files[k]).hexdigest() == v for k,v in pins.items()))
    dest = parent/digest
    if not os.path.lexists(dest):
        with tempfile.TemporaryDirectory(dir=parent) as tmp:
            stage = Path(tmp)/'service'
            stage.mkdir()
            for n,data in files.items():
                (stage/n).write_bytes(data)
                (stage/n).chmod(0o444)
            stage.chmod(0o555)
            os.rename(stage,dest)
    require(dest.is_dir() and not dest.is_symlink() and dest.stat().st_uid == 0
            and stat.S_IMODE(dest.stat().st_mode)==0o555)
    require({p.name for p in dest.iterdir()} == set(files))
    for n,data in files.items():
        p = dest/n
        meta = p.lstat()
        require(stat.S_ISREG(meta.st_mode) and meta.st_uid==0 and meta.st_nlink==1
                and stat.S_IMODE(meta.st_mode)==0o444 and p.read_bytes()==data)
    print('INSTALLED_READ_ONLY',digest,len(files))


if __name__ == '__main__':
    install(Path(sys.argv[1]),sys.argv[2],Path(sys.argv[3]))
