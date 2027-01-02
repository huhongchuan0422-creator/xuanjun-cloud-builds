"""Discover and stage Windows tool candidates. Never write to a running installation."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import tempfile
import urllib.request
import zipfile
from contextlib import contextmanager

import context_windows as ctx

GH = "https://api.github.com/repos/"
NPM = "https://registry.npmjs.org/context-mode/"
REPOS = {"context": "mksglu/context-mode", "freefall": "walidboulanouar/freefall"}
BASE_FF = "0.3.2"
PIN_FF = "96be7da7a9ab3643c61a21a8507a58efcf0744543b7721156e44366e8d649037"
PAYLOAD = ("server.mjs", "package.json", "LICENSE")
NODE = ("node.exe", "node-LICENSE.txt")
LIMIT = 64 * 1024 * 1024


def file_digest(path):
    with Path(path).open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def semver(version):
    require(re.fullmatch(r"(?:0|[1-9]\d*)(?:\.(?:0|[1-9]\d*)){2}", version), "stable release required")
    return tuple(map(int, version.split(".")))


def fetch(url, limit=LIMIT):
    request = urllib.request.Request(url, headers={"User-Agent": "Xuanjun-Windows-tool-stager"})
    with urllib.request.urlopen(request, timeout=30) as response:
        require(response.geturl().startswith("https://"), "insecure redirect")
        data = response.read(limit + 1)
    require(0 < len(data) <= limit, "download size")
    return data


def metadata(url):
    return json.loads(fetch(url, 4 * 1024 * 1024))


def atomic(path, content):
    with tempfile.TemporaryDirectory(dir=path.parent) as tmp:
        part = Path(tmp) / "part"
        part.write_bytes(content)
        part.replace(path)


def cached(root, names, url, expected, algo="sha256"):
    def valid(path):
        if path.is_file() and not path.is_symlink() and path.stat().st_size <= LIMIT:
            with path.open("rb") as stream:
                return hashlib.file_digest(stream, algo).hexdigest() == expected
        return False
    for name in names:
        if valid(root / name):
            return root / name
    data = fetch(url)
    require(hashlib.new(algo, data).hexdigest() == expected, "archive digest mismatch")
    target = root / names[0]
    atomic(target, data)
    return target


def unpack(path, prefix):
    found = {}
    with tarfile.open(path, "r|gz") as archive:
        for i, member in enumerate(archive):
            require(i < 3000 and member.offset_data + member.size <= LIMIT * 3, "oversized package")
            if member.name not in (prefix + name for name in PAYLOAD):
                continue
            name = member.name[len(prefix):]
            require(name not in found and member.isfile() and 0 < member.size <= 16 * 1024 * 1024,
                    "duplicate or invalid package entry")
            found[name] = archive.extractfile(member).read()
    require(set(found) == set(PAYLOAD), "incomplete package")
    return found


def probe(folder):
    with tempfile.TemporaryDirectory() as tmp:
        tmp = str(Path(tmp).resolve())
        env = {k: os.environ[k] for k in ("SystemRoot", "WINDIR", "ComSpec")}
        env.update({k: tmp for k in ("TEMP", "TMP", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA")})
        env.update(PATH=str(Path(env["WINDIR"]) / "System32"), XJ_CONTEXT_ROUNDTRIP="1", DO_NOT_TRACK="1")
        node = folder / "node.exe"
        run = subprocess.run([node, ctx.PROBE,
                              node, "--no-addons", "--permission", "--allow-worker",
                              "--allow-fs-read=" + str(folder), "--allow-fs-read=" + tmp, "--allow-fs-write=" + tmp,
                              folder / "server.mjs", "--agent", "codex"], cwd=tmp, env=env,
                             capture_output=True, text=True, timeout=25)
        if run.returncode:
            raise RuntimeError("Context Mode isolated probe failed: " + run.stderr[-1600:].strip())
        report = json.loads(run.stdout)
        require(report["contextTools"] > 0 and report["modelCalls"] == 0, "probe failed")
        return dict(report, indexSearch=True)


def stage_context(root, version, release, previous, reviewed=None):
    asset, = [x for x in release["assets"] if x["name"] == "context-mode.tar.gz"]
    digest = asset["digest"]
    require(re.fullmatch("sha256:[0-9a-f]{64}", digest), "GitHub digest missing")
    sha = digest[7:]
    if reviewed is not None:
        require(version == reviewed["version"] and sha == reviewed["sourceSha256"],
                "Context Mode archive differs from the reviewed U1 input")
    if version == ctx.VERSION:
        require(sha == ctx.ARCHIVE_SHA, "pinned GitHub release changed")
    if previous and version == previous["version"]:
        require(previous["sourceSha256"] == sha, "same tag changed")
    url = "https://github.com/mksglu/context-mode/releases/download/v" + version + "/context-mode.tar.gz"
    require(asset["browser_download_url"] == url, "unexpected asset URL")
    registry = metadata(NPM + version)
    dist = registry["dist"]
    npm_url = NPM + "-/context-mode-" + version + ".tgz"
    require(registry["name"] == "context-mode" and registry["version"] == version and
            dist["tarball"] == npm_url and dist["integrity"].startswith("sha512-"), "unexpected npm metadata")
    integrity = base64.b64decode(dist["integrity"][7:], validate=True)
    require(len(integrity) == 64, "npm SHA512 missing")
    gh = cached(root, ["context-" + sha + ".tgz", "ctx-gh.tgz"], url, sha)
    npm = cached(root, ["npm-" + integrity.hex() + ".tgz", "ctx225.tgz"], npm_url, integrity.hex(), "sha512")
    files = unpack(gh, "./")
    require(files == unpack(npm, "package/"), "npm and GitHub runtime payload differ")
    package = json.loads(files["package.json"])
    require(package["name"] == "context-mode" and package["version"] == version and
            package["license"] == "Elastic-2.0", "incompatible package or license")
    hashes = {name: hashlib.sha256(raw).hexdigest() for name, raw in files.items()}
    hashes.update({name: ctx.DIGESTS[name] for name in NODE})
    if reviewed is not None:
        require(hashes == reviewed["digests"], "Context Mode payload differs from the reviewed U1 input")
    require(hashes["LICENSE"] == ctx.DIGESTS["LICENSE"], "license changed")
    if version == ctx.VERSION:
        require(hashes == ctx.DIGESTS, "pinned payload changed")
    dest = root / ("ctx-stage-" + version + "-" + sha[:16])
    for candidate in (dest, root / "ctx225-check"):
        if candidate.is_dir() and valid_folder(candidate, hashes):
            dest = candidate
            break
    else:
        with tempfile.TemporaryDirectory(dir=root) as tmp:
            work = Path(tmp) / "stage"
            work.mkdir()
            for name, data in files.items():
                (work / name).write_bytes(data)
            node = Path(os.environ.get("XJ_NODE_SOURCE", Path(os.environ["ProgramFiles"]) / "nodejs/node.exe"))
            node_license = Path(os.environ.get("XJ_NODE_LICENSE_SOURCE", ctx.HERE / "node-v24.19.0-LICENSE.txt"))
            for name, source in zip(NODE, (node, node_license)):
                require(file_digest(source) == hashes[name], "node or notices mismatch")
                shutil.copyfile(source, work / name)
            require(valid_folder(work, hashes), "incomplete staged package")
            work.rename(dest)
    report = probe(dest)
    return dict(version=version, folder=str(dest), digests=hashes, sourceSha256=sha,
                npmIntegrity=dist["integrity"], probe=report, candidateOnly=True)


def valid_folder(folder, digests):
    return (set(digests) == set(PAYLOAD + NODE) == {p.name for p in folder.iterdir()} and
            not folder.is_symlink() and all(not (folder / name).is_symlink() and
            file_digest(folder / name) == value for name, value in digests.items()))


def stage_freefall(root, version, previous, build, reviewed=None):
    import freefall_candidate as ff

    commit = metadata(GH + REPOS["freefall"] + "/commits/v" + version)["sha"]
    require(re.fullmatch("[0-9a-f]{40}", commit), "invalid commit")
    if previous and previous["version"] == version:
        require(commit == previous["commit"], "Freefall tag changed")
    archive = root / ("ff-" + commit + ".zip")
    if version == BASE_FF:
        archive = cached(root, ["ff-" + commit + ".zip", "ff032.zip"],
                         "https://codeload.github.com/walidboulanouar/freefall/zip/refs/tags/v" + version, PIN_FF)
    if not archive.exists():
        data = fetch("https://codeload.github.com/walidboulanouar/freefall/zip/refs/tags/v" + version)
        with tempfile.TemporaryDirectory(dir=root) as tmp:
            partial = Path(tmp) / "source.zip"
            partial.write_bytes(data)
            verify_zip(partial, version, commit)
            partial.rename(archive)
    verify_zip(archive, version, commit)
    digest = ff.digest(archive)
    if reviewed is not None:
        require(version == reviewed["version"] and digest == reviewed["sourceSha256"],
                "Freefall archive differs from the reviewed U1 input")
    if previous and previous["version"] == version:
        require(previous["sourceSha256"] == digest, "Freefall source changed")
    source = dict(version=version, sourceSha256=digest, archive=str(archive), commit=commit)
    if not build:
        return source
    result = ff.build(archive, digest, version, cache=root)
    require(result["version"] == version and result["sourceSha256"] == digest and
            ff.digest(Path(result["exe"])) == result["sha256"], "Freefall build mismatch")
    return dict(result, commit=commit, archive=str(archive), licenseSha256=ff.digest(Path(result["license"])))


def verify_zip(path, version, commit):
    require(path.is_file() and not path.is_symlink() and path.stat().st_size <= LIMIT, "invalid zip")
    with zipfile.ZipFile(path) as archive:
        require(archive.comment == commit.encode("ascii"), "tag and zip commit mismatch")
        base = "freefall-" + version + "/"
        names = set()
        size = 0
        for info in archive.infolist():
            name = info.filename
            size += info.file_size
            require(size <= 512 * 1024 * 1024 and name.startswith(base) and
                    not any(c in name for c in ("\\", ":", "\0")) and ".." not in name.split("/") and
                    name.casefold() not in names and (info.external_attr >> 16) & 0o170000 != 0o120000,
                    "unsafe source archive")
            names.add(name.casefold())
        require(base + "clients/cargo.toml" in names and base + "license" in names, "missing build files")


def previous_candidate(root, key):
    path = root / ("verified-" + key + ".json")
    if not path.exists():
        return None
    item = json.loads(path.read_text("utf8"))
    semver(item["version"])
    require(item["candidateOnly"] is True, "unexpected candidate metadata")
    if key == "context":
        folder = Path(item["folder"]).resolve()
        require(folder.parent == root and valid_folder(folder, item["digests"]), "invalid Context fallback")
    else:
        for name, field in (("exe", "sha256"), ("license", "licenseSha256"), ("archive", "sourceSha256")):
            file = Path(item[name]).resolve()
            require(file.is_relative_to(root) and file_digest(file) == item[field], "invalid Freefall fallback")
    return item


@contextmanager
def locked(root):
    with (root / "desktop-tools.lock").open("a+b") as stream:
        if os.name == "nt":
            import msvcrt
            stream.seek(0)
            msvcrt.locking(stream.fileno(), msvcrt.LK_NBLCK, 1)
        else:
            import fcntl
            fcntl.flock(stream, fcntl.LOCK_EX | fcntl.LOCK_NB)
        yield


def refresh(cache=None, *, build_freefall=True, pinned=None, diagnostics=False, reviewed=None):
    """Release builds call once; use returned candidates only, retain bundled tools for None."""
    root = Path(cache or Path(os.environ["LOCALAPPDATA"]) / "Xuanjun-UI-QA-cache/tool-upstream").resolve()
    root.mkdir(parents=True, exist_ok=True)
    report = dict(candidateOnly=True, context=None, freefall=None, errors={}, refreshed=[])
    for key in REPOS:
        try:
            report[key] = previous_candidate(root, key)
        except Exception as exc:
            report["errors"][key] = type(exc).__name__
    try:
        with locked(root):
            for key, repo in REPOS.items():
                try:
                    previous = previous_candidate(root, key)
                    report[key] = previous
                    release_path = "/releases/tags/v" + pinned[key] if pinned else "/releases/latest"
                    release = metadata(GH + repo + release_path)
                    tag = release["tag_name"]
                    require(tag.startswith("v") and not release["draft"] and not release["prerelease"], "unstable release")
                    version = tag[1:]
                    baseline = ctx.VERSION if key == "context" else BASE_FF
                    require(semver(version) >= semver(baseline) and
                            (not previous or semver(version) >= semver(previous["version"])), "rollback refused")
                    expected = reviewed[key] if reviewed is not None else None
                    if key == "context":
                        result = stage_context(root, version, release, previous, expected)
                    else:
                        result = stage_freefall(root, version, previous, build_freefall, expected)
                        if not build_freefall:
                            report["freefallSource"] = result
                            continue
                    atomic(root / ("verified-" + key + ".json"), json.dumps(result, indent=2).encode())
                    report[key] = result
                    report["errors"].pop(key, None)
                    report["refreshed"].append(key)
                except Exception as exc:
                    report["errors"][key] = type(exc).__name__
                    if diagnostics:
                        print(key, type(exc).__name__, str(exc), flush=True)
    except OSError as exc:
        report["errors"]["lock"] = type(exc).__name__
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache")
    parser.add_argument("--skip-freefall-build", action="store_true")
    args = parser.parse_args()
    result = refresh(args.cache, build_freefall=not args.skip_freefall_build)
    if result["freefall"]:
        result["freefall"].pop("notices", None)
    print(json.dumps(result, ensure_ascii=False))
    raise SystemExit(int(bool(result["errors"])))



