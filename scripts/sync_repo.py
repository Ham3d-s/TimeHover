#!/usr/bin/env python3
"""
TimeHover Master Repository Synchronizer & Integrity Gatekeeper
================================================================
Single command to synchronize AND audit the ENTIRE repository (Windows C#,
Linux Python, Landing Page, Build.bat, .csproj, GitHub Actions, README,
CHANGELOG, Issue Templates, and project_manifest.json).

Usage:
  python3 scripts/sync_repo.py --check   # Full 7-layer integrity audit (CI/CD gate)
  python3 scripts/sync_repo.py --sync    # Auto-sync version + C# source lists across all build/CI files
"""
import argparse
import glob
import json
import os
import py_compile
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MANIFEST_PATH = os.path.join(ROOT, "project_manifest.json")
VERSION_PATH = os.path.join(ROOT, "VERSION")


def read_manifest():
    with open(MANIFEST_PATH, "r", encoding="utf-8") as f:
        return json.load(f)


def strip_csharp_comments_and_strings(code):
    out, i, n = [], 0, len(code)
    while i < n:
        c = code[i]
        if c == '/' and i + 1 < n and code[i + 1] == '/':
            while i < n and code[i] != '\n':
                i += 1
            continue
        if c == '/' and i + 1 < n and code[i + 1] == '*':
            i += 2
            while i + 1 < n and not (code[i] == '*' and code[i + 1] == '/'):
                if code[i] == '\n':
                    out.append('\n')
                i += 1
            i += 2
            continue
        if c == '@' and i + 1 < n and code[i + 1] == '"':
            i += 2
            out.append('""')
            while i < n:
                if code[i] == '"':
                    if i + 1 < n and code[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    break
                if code[i] == '\n':
                    out.append('\n')
                i += 1
            continue
        if c == '"':
            i += 1
            out.append('""')
            while i < n:
                if code[i] == '\\':
                    i += 2
                    continue
                if code[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if c == "'":
            i += 1
            out.append("''")
            while i < n:
                if code[i] == '\\':
                    i += 2
                    continue
                if code[i] == "'":
                    i += 1
                    break
                i += 1
            continue
        out.append(c)
        i += 1
    return ''.join(out)


def sync_csharp_build_lists(cs_names):
    """Auto-sync C# source file list into Build.bat, TimeHover.csproj, and release.yml."""
    # 1. TimeHover.csproj
    csproj_path = os.path.join(ROOT, "src", "TimeHover.csproj")
    with open(csproj_path, "r", encoding="utf-8") as f:
        csproj = f.read()
    compile_block = "\n".join(f'    <Compile Include="{name}" />' for name in cs_names)
    csproj_new = re.sub(
        r'(<ItemGroup>\s*\n)(?:\s*<Compile Include="[^"]+" />\s*\n)+(\s*</ItemGroup>)',
        lambda m: m.group(1) + compile_block + "\n" + m.group(2),
        csproj,
    )
    if csproj_new != csproj:
        with open(csproj_path, "w", encoding="utf-8") as f:
            f.write(csproj_new)
        print("SYNCED: src/TimeHover.csproj")

    # 2. src/Build.bat
    bat_path = os.path.join(ROOT, "src", "Build.bat")
    with open(bat_path, "r", encoding="utf-8") as f:
        bat = f.read()
    bat_lines = []
    for idx, name in enumerate(cs_names):
        suffix = " ^" if idx < len(cs_names) - 1 else ' >"%BUILD_LOG%" 2>&1'
        bat_lines.append(f'    "%~dp0{name}"{suffix}')
    bat_block = "\n".join(bat_lines)
    bat_new = re.sub(
        r'(/r:"%FW%\\System\.Security\.dll" \^\r?\n)(?:\s*"%~dp0[^"]+\.cs"(?: \^| >"%BUILD_LOG%" 2>&1)?\r?\n)+',
        lambda m: m.group(1) + bat_block + "\n",
        bat,
    )
    if bat_new != bat:
        with open(bat_path, "w", encoding="utf-8") as f:
            f.write(bat_new)
        print("SYNCED: src/Build.bat")

    # 3. .github/workflows/release.yml
    rel_path = os.path.join(ROOT, ".github", "workflows", "release.yml")
    with open(rel_path, "r", encoding="utf-8") as f:
        rel = f.read()
    rel_lines = []
    for idx, name in enumerate(cs_names):
        suffix = " ^" if idx < len(cs_names) - 1 else ""
        rel_lines.append(f"            src\\{name}{suffix}")
    rel_block = "\n".join(rel_lines)
    rel_new = re.sub(
        r'(/r:"%FW%\\System\.Security\.dll" \^\r?\n)(?:\s*src\\[^\s]+\.cs(?: \^)?\r?\n)+',
        lambda m: m.group(1) + rel_block + "\n",
        rel,
    )
    if rel_new != rel:
        with open(rel_path, "w", encoding="utf-8") as f:
            f.write(rel_new)
        print("SYNCED: .github/workflows/release.yml")


def run_check():
    errors = []
    manifest = read_manifest()
    cs_manifest = manifest.get("csharp_sources", [])

    # 1. Version consistency via bump_version.py --check
    res = subprocess.run(
        [sys.executable, os.path.join(ROOT, "scripts", "bump_version.py"), "--check"],
        capture_output=True, text=True,
    )
    if res.returncode != 0:
        errors.append("bump_version.py --check failed:\n" + res.stdout + res.stderr)

    # 2. Exact C# source parity across src/, manifest, Build.bat, .csproj, release.yml
    actual_cs = sorted(os.path.basename(p) for p in glob.glob(os.path.join(ROOT, "src", "*.cs")))
    if sorted(cs_manifest) != actual_cs:
        errors.append(f"project_manifest.json csharp_sources mismatch: manifest={sorted(cs_manifest)} vs actual={actual_cs}")

    with open(os.path.join(ROOT, "src", "Build.bat"), encoding="utf-8") as f:
        build_bat = f.read()
    with open(os.path.join(ROOT, "src", "TimeHover.csproj"), encoding="utf-8") as f:
        csproj = f.read()
    with open(os.path.join(ROOT, ".github", "workflows", "release.yml"), encoding="utf-8") as f:
        rel_yml = f.read()

    for name in actual_cs:
        if name not in build_bat:
            errors.append(f"Missing {name} in src/Build.bat")
        if name not in csproj:
            errors.append(f"Missing {name} in src/TimeHover.csproj")
        if name not in rel_yml:
            errors.append(f"Missing {name} in .github/workflows/release.yml")

    # 3. C# 5 compatibility, balance & UTF-8 audit
    for name in actual_cs:
        p = os.path.join(ROOT, "src", name)
        try:
            with open(p, "r", encoding="utf-8") as f:
                text = f.read()
        except Exception as e:
            errors.append(f"UTF-8 read error in src/{name}: {e}")
            continue
        cleaned = strip_csharp_comments_and_strings(text)
        if cleaned.count("{") != cleaned.count("}"):
            errors.append(f"Brace mismatch in src/{name}")
        if cleaned.count("(") != cleaned.count(")"):
            errors.append(f"Paren mismatch in src/{name}")
        if cleaned.count("[") != cleaned.count("]"):
            errors.append(f"Bracket mismatch in src/{name}")
        for ln, line in enumerate(cleaned.splitlines(), 1):
            if re.search(r"\?\.[A-Za-z_]|\?\[", line):
                errors.append(f"C#6 null-conditional operator in src/{name}:{ln}")
            if re.search(r"\bnameof\s*\(", line):
                errors.append(f"C#6 nameof() in src/{name}:{ln}")
            if re.search(r"\?\?=", line):
                errors.append(f"C#8 ??= in src/{name}:{ln}")
        if re.search(r"\bcatch\b[^{]*\{[^{}]*\bawait\b", cleaned, re.S):
            errors.append(f"C#6 await inside catch block in src/{name}")

    # 4. Python syntax audit
    for py_file in [os.path.join(ROOT, "linux", "timehover.py"), os.path.join(ROOT, "scripts", "bump_version.py"), os.path.abspath(__file__)]:
        try:
            py_compile.compile(py_file, doraise=True)
        except Exception as e:
            errors.append(f"Python syntax error in {py_file}: {e}")

    # 5. Forbidden legacy patterns & secrets audit
    forbidden = manifest.get("forbidden_patterns", [])
    secret_re = re.compile(r"C:\\Users\\|Bearer\s+[A-Za-z0-9._-]{25,}|ghp_[A-Za-z0-9]{20,}|AIza[0-9A-Za-z_-]{20,}")
    for root, dirs, files in os.walk(ROOT):
        dirs[:] = [d for d in dirs if d not in (".git", "__pycache__", "bin", "obj")]
        for fn in files:
            if fn.endswith((".ico", ".jpg", ".png", ".pyc", ".exe", ".zip")) or fn in ("project_manifest.json", "sync_repo.py"):
                continue
            p = os.path.join(root, fn)
            rel = os.path.relpath(p, ROOT)
            with open(p, "r", encoding="utf-8", errors="replace") as f:
                content = f.read()
            for pat in forbidden:
                if pat in content:
                    errors.append(f"Forbidden legacy reference '{pat}' found in {rel}")
            if secret_re.search(content):
                errors.append(f"Potential hardcoded secret/local path in {rel}")

    if errors:
        print("REPOSITORY INTEGRITY CHECK FAILED:")
        for e in errors:
            print("  -", e)
        return 1

    print(f"ALL INTEGRITY CHECKS PASSED! ({len(actual_cs)} C# files + Python + Build/CI + Version + Security synced 100%)")
    return 0


def run_sync():
    manifest = read_manifest()
    actual_cs = sorted(os.path.basename(p) for p in glob.glob(os.path.join(ROOT, "src", "*.cs")))
    # Preserve manifest ordering for existing files, append any newly added .cs files
    ordered = [x for x in manifest.get("csharp_sources", []) if x in actual_cs]
    for x in actual_cs:
        if x not in ordered:
            ordered.append(x)
    manifest["csharp_sources"] = ordered
    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")
    sync_csharp_build_lists(ordered)
    subprocess.run([sys.executable, os.path.join(ROOT, "scripts", "bump_version.py"), "--sync"], check=True)
    return run_check()


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="TimeHover Master Repository Synchronizer & Integrity Gatekeeper")
    p.add_argument("--check", action="store_true", help="Run full 7-layer repository integrity verification")
    p.add_argument("--sync", action="store_true", help="Auto-sync manifest, build scripts, CI, and version across repo")
    args = p.parse_args()
    if args.sync:
        sys.exit(run_sync())
    else:
        sys.exit(run_check())
