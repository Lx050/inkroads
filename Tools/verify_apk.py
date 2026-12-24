#!/usr/bin/env python3
import argparse
import hashlib
import json
import os
import re
import struct
import subprocess
import zipfile
from pathlib import Path


def run(command, env):
    result = subprocess.run(command, text=True, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, env=env, check=False)
    return result.returncode, result.stdout


def field(badging, name):
    match = re.search(r"(?:^|\s)" + re.escape(name) + r"[:=]'([^']*)'", badging, re.M)
    return match.group(1) if match else None


def main():
    parser = argparse.ArgumentParser(description="Validate an Ink Roads Unity Android APK")
    parser.add_argument("--apk", required=True)
    parser.add_argument("--build-tools", required=True)
    parser.add_argument("--report", required=True)
    parser.add_argument("--expect-version-name", default="0.1.2")
    parser.add_argument("--expect-version-code", default="3")
    args = parser.parse_args()
    apk = Path(args.apk).resolve()
    tools = Path(args.build_tools).resolve()
    report_path = Path(args.report).resolve()
    checks = []

    def check(name, passed, evidence):
        checks.append({"name": name, "passed": bool(passed), "evidence": evidence})

    check("APK exists and is nonempty", apk.is_file() and apk.stat().st_size > 0,
          str(apk) if apk.exists() else "missing")
    if not apk.is_file():
        raise SystemExit(json.dumps(checks, ensure_ascii=False, indent=2))

    sha256 = hashlib.sha256()
    with apk.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            sha256.update(chunk)

    with zipfile.ZipFile(apk) as archive:
        names = archive.namelist()
        bad_entry = archive.testzip()
        check("ZIP full CRC integrity", bad_entry is None,
              "all entries passed" if bad_entry is None else bad_entry)
        check("No duplicate ZIP entries", len(names) == len(set(names)),
              {"entries": len(names), "unique": len(set(names))})
        dex_files = sorted(n for n in names if re.fullmatch(r"classes\d*\.dex", n))
        dex_magic = {n: archive.read(n)[:8].hex() for n in dex_files}
        check("DEX files and magic", bool(dex_files) and all(
            archive.read(n).startswith(b"dex\n") for n in dex_files), dex_magic)
        native_names = sorted(n for n in names if n.startswith("lib/") and n.endswith(".so"))
        native = {}
        for name in native_names:
            data = archive.read(name)[:20]
            elf64_arm64 = len(data) == 20 and data[:5] == b"\x7fELF\x02" and struct.unpack_from("<H", data, 18)[0] == 183
            native[name] = {"bytes": archive.getinfo(name).file_size, "elf64_aarch64": elf64_arm64}
        required = ["lib/arm64-v8a/libmain.so", "lib/arm64-v8a/libunity.so",
                    "lib/arm64-v8a/libil2cpp.so"]
        check("Unity ARM64 native libraries", all(native.get(n, {}).get("elf64_aarch64") for n in required), native)
        check("ARM64 is the only packaged ABI", bool(native_names) and all(
            n.startswith("lib/arm64-v8a/") for n in native_names), native_names)
        unity_data = sorted(n for n in names if n.startswith("assets/bin/Data/") and not n.endswith("/"))
        check("Unity serialized data", bool(unity_data), unity_data[:30])
        check("Android resources", "resources.arsc" in names and "AndroidManifest.xml" in names,
              {"resources.arsc": "resources.arsc" in names,
               "AndroidManifest.xml": "AndroidManifest.xml" in names})

    env = os.environ.copy()
    env.setdefault("LANG", "C.UTF-8")
    apksigner = tools / "apksigner"
    aapt = tools / "aapt"
    sign_code, sign_output = run([str(apksigner), "verify", "--verbose", "--print-certs",
                                  "--min-sdk-version", "26", str(apk)], env)
    v2 = re.search(r"Verified using v2 scheme \(APK Signature Scheme v2\): true", sign_output) is not None
    v1 = re.search(r"Verified using v1 scheme \(JAR signing\): true", sign_output) is not None
    check("APK signature verification", sign_code == 0 and (v1 or v2),
          {"exitCode": sign_code, "v1": v1, "v2": v2, "output": sign_output.strip()})

    badge_code, badging = run([str(aapt), "dump", "badging", str(apk)], env)
    package = field(badging, "name")
    version_code = field(badging, "versionCode")
    version_name = field(badging, "versionName")
    min_sdk = field(badging, "sdkVersion")
    target_sdk = field(badging, "targetSdkVersion")
    check("aapt badging", badge_code == 0, {"exitCode": badge_code})
    check("Package identity", package == "com.maniforld.inkroads"
          and version_code == args.expect_version_code
          and version_name == args.expect_version_name, {"package": package, "versionCode": version_code,
                                      "versionName": version_name})
    check("SDK levels", min_sdk == "26" and target_sdk is not None and int(target_sdk) >= 26,
          {"minSdk": min_sdk, "targetSdk": target_sdk})
    native_match = re.search(r"native-code:\s*'([^']*)'", badging)
    native_code = native_match.group(1) if native_match else None
    check("aapt native ABI", native_code == "arm64-v8a", native_code)

    xml_code, xml = run([str(aapt), "dump", "xmltree", str(apk), "AndroidManifest.xml"], env)
    orientation_lines = [line.strip() for line in xml.splitlines() if "screenOrientation" in line]
    activity_lines = [line.strip() for line in xml.splitlines() if "UnityPlayerActivity" in line]
    landscape = any(re.search(r"screenOrientation.*\)0x[06](?:\s|$)", line) for line in orientation_lines)
    check("Unity activity and landscape orientation", xml_code == 0 and bool(activity_lines)
          and landscape, {"activity": activity_lines, "orientation": orientation_lines})

    result = {
        "apk": str(apk), "sizeBytes": apk.stat().st_size,
        "sha256": sha256.hexdigest(), "passed": all(c["passed"] for c in checks),
        "checks": checks,
        "badgingSummary": {"package": package, "versionCode": version_code,
                           "versionName": version_name, "minSdk": min_sdk,
                           "targetSdk": target_sdk, "nativeCode": native_code}
    }
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, ensure_ascii=False, indent=2))
    raise SystemExit(0 if result["passed"] else 1)


if __name__ == "__main__":
    main()
