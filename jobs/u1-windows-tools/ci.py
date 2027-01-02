"""Package the exact current U1 Context Mode and Freefall dependency pair."""

import hashlib
import importlib.util
import json
import os
from pathlib import Path
import shutil
import sys
from zipfile import ZipFile, ZipInfo


ROOT = Path(__file__).resolve().parents[2]
ORIGINAL = ROOT / "jobs/enterprise-windows-tools/ci.py"
NATIVE = ROOT / "work/acp-integration/family/shared-modules/xj3/windows"
NOTICES = "freefall/Freefall-notices.zip"


def package(source, output, expected):
    inventory = json.loads((NATIVE / "local-model.json").read_bytes())
    files = {name: digest for name, digest in inventory.items() if name.startswith(("context-mode/", "freefall/"))}
    with ZipFile(source) as pair:
        if json.loads(pair.read("local-tools.json")) != expected:
            raise ValueError("Hosted tools do not match the reviewed U1 source and output checksums")
        notices = source.with_name("Freefall-notices.zip")
        with ZipFile(notices, "x") as licenses:
            for name in pair.namelist():
                if name.startswith("freefall/notices/"):
                    licenses.writestr(ZipInfo(name.removeprefix("freefall/")), pair.read(name))
            if not licenses.namelist():
                raise ValueError("Expected Freefall license notices")
        with notices.open("rb") as file:
            if hashlib.file_digest(file, "sha256").hexdigest() != files[NOTICES]:
                raise ValueError("Freefall notices do not match the reviewed U1 installer")
        with ZipFile(output, "x") as bundle:
            for name, digest in sorted(files.items()):
                target = "local-ai/" + name
                if name == NOTICES:
                    bundle.write(notices, target)
                    continue
                with pair.open(name) as file:
                    if hashlib.file_digest(file, "sha256").hexdigest() != digest:
                        raise ValueError("Hosted helper differs from reviewed U1 installer: " + name)
                with pair.open(name) as file, bundle.open(target, "w") as dest:
                    shutil.copyfileobj(file, dest)


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    spec = importlib.util.spec_from_file_location("enterprise_windows_tools", ORIGINAL)
    recipe = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(recipe)
    expected = json.loads((NATIVE / "local-tools.json").read_bytes())
    versions = {key: expected[key]["version"] for key in ("context", "freefall")}
    recipe.main("unpack" if stage == "test" else stage, pinned=versions, reviewed=expected)
    if stage == "test":
        work = Path(os.environ["XJ_WORK"])
        output = Path(os.environ["XJ_OUT"])
        package(work / "desktop-tools.zip", output / "u1-tools.zip", expected)
        shutil.copyfile(NATIVE / "local-tools.json", output / "local-tools.json")


if __name__ == "__main__":
    main(sys.argv[1])
