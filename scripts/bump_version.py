#!/usr/bin/env python3
"""
TimeHover Unified Version Synchronizer (Single Source of Truth)
Reads the root VERSION file (e.g. 2.0.0) and synchronizes or verifies ALL version
references across Windows C#, Linux Python, Landing Page, Build.bat, CI/CD, README, and CHANGELOG.
Also audits all src/*.cs files to prevent hardcoded version strings outside AppVersion.cs / AssemblyInfo.cs.

Usage:
  python3 scripts/bump_version.py --check            # Verify 100% consistency & zero-hardcode audit (exit 1 on mismatch)
  python3 scripts/bump_version.py --sync             # Sync all files to root VERSION
  python3 scripts/bump_version.py --set 2.0.0        # Update root VERSION and sync all files
  python3 scripts/bump_version.py --bump patch       # Increment major | minor | patch and sync all files
"""
import argparse
import datetime
import glob
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VERSION_FILE = os.path.join(ROOT, "VERSION")

TARGETS = [
    ("src/AppVersion.cs", [
        (r'public const string Current = "[^"]+";', 'public const string Current = "{ver}";'),
        (r'public const string Tag = "v[^"]+";', 'public const string Tag = "v{ver}";'),
        (r'public const string AssemblyQuad = "[^"]+";', 'public const string AssemblyQuad = "{ver}.0";'),
    ]),
    ("src/AssemblyInfo.cs", [
        (r'\[assembly: AssemblyVersion\("[^"]+"\)\]', '[assembly: AssemblyVersion("{ver}.0")]'),
        (r'\[assembly: AssemblyFileVersion\("[^"]+"\)\]', '[assembly: AssemblyFileVersion("{ver}.0")]'),
        (r'\[assembly: AssemblyInformationalVersion\("[^"]+"\)\]', '[assembly: AssemblyInformationalVersion("{ver}")]'),
        (r'TimeHover v\d+\.\d+\.\d+', 'TimeHover v{ver}'),
    ]),
    ("src/Build.bat", [
        (r'set "APP_VER=\d+\.\d+\.\d+"', 'set "APP_VER={ver}"'),
    ]),
    ("linux/timehover.py", [
        (r'_FALLBACK_VERSION = "v\d+\.\d+\.\d+"', '_FALLBACK_VERSION = "v{ver}"'),
        (r'TimeHover Linux Edition \(v\d+\.\d+\.\d+\)', 'TimeHover Linux Edition (v{ver})'),
    ]),
    (".github/workflows/release.yml", [
        (r"default: 'v\d+\.\d+\.\d+'", "default: 'v{ver}'"),
        (r"\(e\.g\. v\d+\.\d+\.\d+\)", "(e.g. v{ver})"),
    ]),
    ("docs/index.html", [
        (r'id="nav-ver"[^>]*>v\d+\.\d+\.\d+<', 'id="nav-ver" class="ltr block text-[10px] font-medium text-emerald-400">v{ver}<'),
        (r'id="hero-meta-ver"[^>]*>v\d+\.\d+\.\d+<', 'id="hero-meta-ver" class="ltr text-slate-300">v{ver}<'),
        (r'نسخه فعلی: v\d+\.\d+\.\d+', 'نسخه فعلی: v{ver}'),
        (r'id="about-ver-pill"[^>]*>v\d+\.\d+\.\d+<', 'id="about-ver-pill" class="ltr rounded-lg border border-emerald-500/40 bg-emerald-500/15 px-3 py-1 text-xs font-semibold text-emerald-300">v{ver}<'),
    ]),
    ("src/app.manifest", [
        (r'<assemblyIdentity version="[^"]+" name="TimeHover\.app"/>', '<assemblyIdentity version="{ver}.0" name="TimeHover.app"/>'),
    ]),
    ("README.md", [
        (r'Version-v\d+\.\d+\.\d+-10B981', 'Version-v{ver}-10B981'),
    ]),
]


def read_version():
    with open(VERSION_FILE, "r", encoding="utf-8") as f:
        v = f.read().strip()
    if not re.match(r"^\d+\.\d+\.\d+$", v):
        raise ValueError(f"Invalid semantic version in VERSION: {v!r}")
    return v


def bump_semver(ver, part):
    major, minor, patch = [int(x) for x in ver.split(".")]
    if part == "major":
        return f"{major + 1}.0.0"
    if part == "minor":
        return f"{major}.{minor + 1}.0"
    if part == "patch":
        return f"{major}.{minor}.{patch + 1}"
    raise ValueError(f"Unknown bump part: {part}")


def audit_csharp_hardcoded_versions():
    """Ensure no C# source file outside AppVersion.cs / AssemblyInfo.cs hardcodes 'TimeHover vX.Y'."""
    violations = []
    skip = {"AppVersion.cs", "AssemblyInfo.cs"}
    for path in sorted(glob.glob(os.path.join(ROOT, "src", "*.cs"))):
        base = os.path.basename(path)
        if base in skip:
            continue
        with open(path, "r", encoding="utf-8") as f:
            for lineno, line in enumerate(f, 1):
                stripped = line.strip()
                if stripped.startswith("//"):
                    continue
                if re.search(r'"[^"]*TimeHover\s+v\d+\.\d+', line):
                    violations.append(f"src/{base}:{lineno}: hardcoded TimeHover version literal (use AppVersion.Tag instead)")
    return violations


def run(mode, new_ver=None, update_date=False):
    if mode == "set":
        if not new_ver or not re.match(r"^\d+\.\d+\.\d+$", new_ver):
            print("ERROR: --set requires a semantic version like 2.0.0")
            return 1
        with open(VERSION_FILE, "w", encoding="utf-8") as f:
            f.write(new_ver + "\n")
        ver = new_ver
    else:
        ver = read_version()

    mismatches = []
    updated = 0
    for rel_path, rules in TARGETS:
        full = os.path.join(ROOT, rel_path)
        if not os.path.exists(full):
            mismatches.append(f"Missing file: {rel_path}")
            continue
        with open(full, "r", encoding="utf-8") as f:
            orig = f.read()
        cur = orig
        for pattern, repl in rules:
            expected = repl.format(ver=ver)
            if not re.search(pattern, cur):
                mismatches.append(f"{rel_path}: pattern not found -> {pattern}")
                continue
            cur = re.sub(pattern, expected, cur)
        if update_date and rel_path == "src/AppVersion.cs":
            today = datetime.date.today().isoformat()
            cur = re.sub(
                r'public const string ReleaseDate = "[^"]+";',
                f'public const string ReleaseDate = "{today}";',
                cur,
            )
        if cur != orig:
            if mode == "check":
                mismatches.append(f"{rel_path}: version out of sync with VERSION ({ver})")
            else:
                with open(full, "w", encoding="utf-8") as f:
                    f.write(cur)
                updated += 1

    # Check CHANGELOG.md has an entry for the current VERSION
    changelog_path = os.path.join(ROOT, "CHANGELOG.md")
    if os.path.exists(changelog_path):
        with open(changelog_path, "r", encoding="utf-8") as f:
            cl = f.read()
        if f"## [{ver}]" not in cl:
            mismatches.append(f"CHANGELOG.md: missing heading '## [{ver}]'")

    # Audit C# files for hardcoded version strings
    mismatches.extend(audit_csharp_hardcoded_versions())

    if mode == "check":
        if mismatches:
            print("VERSION CHECK FAILED:")
            for m in mismatches:
                print("  -", m)
            return 1
        print(f"VERSION CHECK PASSED: All {len(TARGETS)} targets + CHANGELOG + C# audit cleanly synchronized to v{ver}!")
        return 0
    else:
        print(f"Synced {updated} file(s) to v{ver} (source: VERSION).")
        if mismatches:
            print("WARNINGS:")
            for m in mismatches:
                print("  -", m)
            return 1
        return 0


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="TimeHover Unified Version Synchronizer")
    p.add_argument("--check", action="store_true", help="Verify 100% version consistency across repository")
    p.add_argument("--sync", action="store_true", help="Sync all files to root VERSION")
    p.add_argument("--set", dest="set_ver", default=None, help="Set new semantic version (e.g. 2.0.0) and sync")
    p.add_argument("--bump", choices=["major", "minor", "patch"], default=None, help="Bump semver part and sync")
    p.add_argument("--update-date", action="store_true", help="Also update AppVersion.ReleaseDate to today")
    args = p.parse_args()

    if args.bump:
        next_ver = bump_semver(read_version(), args.bump)
        sys.exit(run("set", next_ver, update_date=True))
    elif args.set_ver:
        sys.exit(run("set", args.set_ver, update_date=args.update_date))
    elif args.check:
        sys.exit(run("check"))
    else:
        sys.exit(run("sync", update_date=args.update_date))
