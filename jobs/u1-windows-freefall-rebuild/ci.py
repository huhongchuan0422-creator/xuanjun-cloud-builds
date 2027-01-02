"""Produce a review-only Freefall identity from two independent hosted builds."""

import json
import os
from pathlib import Path
import shutil
import sys
from zipfile import ZipFile, ZipInfo


ROOT = Path(__file__).resolve().parents[2]
INTEGRATION = ROOT / "work/acp-integration"
NATIVE = INTEGRATION / "family/shared-modules/xj3/windows"
CARGO_LOCK = "4329afe7938e885a48bb7ea16a1b32df0fa5b2bb741668a59cfd67fe2311896a"
FILES = ("freefall-view.exe", "LICENSE", "Freefall-notices.zip")
RECEIPT = "freefall-hosted-candidate.json"


def stage_build(ff, source, expected, cache, staged):
    result = ff.build(source["archive"], source["sourceSha256"], source["version"],
                      cache=cache, hosted_identity=True)
    if result["lockSha256"] != CARGO_LOCK or result["toolchain"] != ff.TOOL_VERSION:
        raise ValueError("Freefall dependency lock or toolchain changed")
    if ff.digest(result["license"]) != expected["licenseSha256"]:
        raise ValueError("Freefall license differs from the recorded installer license")
    staged.mkdir()
    shutil.copyfile(result["exe"], staged / FILES[0])
    shutil.copyfile(result["license"], staged / FILES[1])
    with ZipFile(staged / FILES[2], "x") as package:
        for value in result["notices"]:
            path = Path(value)
            if not path.name.upper().startswith(("LICENSE", "COPYING", "NOTICE")) or not path.is_relative_to(cache):
                raise ValueError("Unexpected Freefall dependency notice path")
            package.writestr(ZipInfo("notices/" + path.parent.name + "/" + path.name), path.read_bytes())
        if not package.namelist() or len(set(package.namelist())) != len(package.namelist()):
            raise ValueError("Expected a complete unique Freefall notices archive")
    return {name: ff.digest(staged / name) for name in FILES}


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    sys.path.insert(0, str(INTEGRATION))
    import desktop_tool_updates as updates
    import freefall_candidate as ff

    work = Path(os.environ["XJ_WORK"]).resolve()
    first_dir = work / "first-build"
    second_dir = work / "independent-second-build"
    first_stage = work / "first-stage"
    second_stage = work / "second-stage"
    receipt = work / RECEIPT
    if stage == "build":
        expected = json.loads((NATIVE / "local-tools.json").read_bytes())["freefall"]
        runtime = json.loads((NATIVE / "local-model.json").read_bytes())
        upstream = work / "upstream"
        upstream.mkdir()
        source = updates.stage_freefall(upstream, expected["version"], None, False, expected)
        first = stage_build(ff, source, expected, first_dir, first_stage)
        second = stage_build(ff, source, expected, second_dir, second_stage)
        if first != second:
            detail = {name: [first[name], second[name]] for name in FILES if first[name] != second[name]}
            raise ValueError("Independent hosted Freefall builds differ: " + json.dumps(detail, sort_keys=True))
        result = {
            "scope": "Candidate for review; the installer lock has not changed.",
            "revision": os.environ["GITHUB_SHA"],
            "version": expected["version"],
            "sourceSha256": expected["sourceSha256"],
            "sourceCommit": source["commit"],
            "cargoLockSha256": CARGO_LOCK,
            "toolchain": ff.TOOL_VERSION,
            "recipeChecks": ["zero PE timestamp", "build directory remapped", "two independent builds",
                             "no arguments", "zero binding", "invalid creation time"],
            "previousInstallerPins": {name: runtime["freefall/" + name] for name in FILES},
            "candidateSha256": first,
        }
        receipt.write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
    elif stage in {"unpack", "test"}:
        expected = json.loads(receipt.read_bytes())["candidateSha256"]
        for directory, build_dir in ((first_stage, first_dir), (second_stage, second_dir)):
            if {name: ff.digest(directory / name) for name in FILES} != expected:
                raise ValueError("Freefall review candidate changed before artifact handoff")
            ff.check_hosted_identity(directory / FILES[0], build_dir)
        if stage == "test":
            ff.previous.check(first_stage / FILES[0])
            output = Path(os.environ["XJ_OUT"])
            with ZipFile(output / "freefall-hosted-candidate.zip", "x") as bundle:
                for name in FILES:
                    bundle.write(first_stage / name, "freefall/" + name)
            shutil.copyfile(receipt, output / RECEIPT)
    else:
        raise ValueError("Unexpected build stage")


if __name__ == "__main__":
    main(sys.argv[1])
