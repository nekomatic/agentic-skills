# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Deterministic validator for Agent Skills directories (agentskills.io + package rules).

Checks: 6-key frontmatter, name==dir, description<=1024, USE FOR/DO NOT USE FOR,
zero <...> XML tags in YAML frontmatter, SKILL.md<=300L, ToC on references/*.md>150L,
zero ../ escapes, zero broken local links, UTF-8 BOM, printable ASCII, balanced fences,
<50% same-(scope, role) & cross-scope description keyword overlap, and <= .NET 10 cap.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ALLOWED_KEYS = {"name", "description", "license", "allowed-tools", "metadata", "compatibility"}
STOP_WORDS = {
    "the", "and", "for", "with", "use", "not", "this", "that", "from", "into",
    "are", "when", "using", "net", "dotnet", "skill", "code", "file", "files",
    "run", "runs", "your", "only", "also", "all", "via", "without", "more",
}
LINK_RE = re.compile(r"\]\(([^)]+)\)")
KEY_RE = re.compile(r"^([a-zA-Z0-9_-]+):(.*)$")


def parse_frontmatter(text: str) -> tuple[dict[str, str] | None, str, str]:
    if not text.startswith("---\n") and not text.startswith("---\r\n"):
        return None, "", text
    lines = text.splitlines()
    end_idx = None
    for i in range(1, len(lines)):
        if lines[i].strip() == "---":
            end_idx = i
            break
    if end_idx is None:
        return None, "", text
    raw_fm = "\n".join(lines[1:end_idx])
    data: dict[str, str] = {}
    current_key: str | None = None
    for line in lines[1:end_idx]:
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        if line.startswith((" ", "\t")):
            if current_key == "description":
                data[current_key] = (data[current_key] + " " + line.strip()).strip()
            continue
        m = KEY_RE.match(line)
        if m:
            current_key = m.group(1)
            val = m.group(2).strip()
            if val in (">", ">-", "|", "|-"):
                val = ""
            data[current_key] = val.strip('"').strip("'")
    body = "\n".join(lines[end_idx + 1:])
    return data, raw_fm, body


def check_encoding_and_fences(path: Path, rel: str, findings: list[dict[str, object]]) -> str:
    raw = path.read_bytes()
    has_bom = len(raw) >= 3 and raw[0] == 0xEF and raw[1] == 0xBB and raw[2] == 0xBF
    if path.name == "SKILL.md":
        if has_bom:
            findings.append({"rule": "SKL009", "severity": "ERROR", "file": rel, "line": 1, "message": "SKILL.md must be UTF-8 without BOM (leading BOM breaks strict frontmatter parsers such as JetBrains IDE)."})
    else:
        if not has_bom:
            findings.append({"rule": "SKL009", "severity": "ERROR", "file": rel, "line": 1, "message": "Missing UTF-8 BOM."})
    start = 3 if has_bom else 0
    non_ascii = sum(1 for b in raw[start:] if b > 0x7F)
    bad_ctrl = sum(1 for b in raw[start:] if b < 0x20 and b not in (0x09, 0x0A, 0x0D))
    if non_ascii:
        findings.append({"rule": "SKL010", "severity": "ERROR", "file": rel, "line": 1, "message": f"Found {non_ascii} non-ASCII byte(s)."})
    if bad_ctrl:
        findings.append({"rule": "SKL010", "severity": "ERROR", "file": rel, "line": 1, "message": f"Found {bad_ctrl} bad control byte(s)."})
    text = raw[start:].decode("ascii", errors="replace")
    fences = sum(1 for ln in text.splitlines() if ln.startswith("```"))
    if fences % 2 != 0:
        findings.append({"rule": "SKL011", "severity": "ERROR", "file": rel, "line": 1, "message": f"Unbalanced column-0 fences ({fences})."})
    return text


def tokenize(desc: str) -> set[str]:
    use_part = desc.split("DO NOT USE FOR:")[0]
    words = re.findall(r"[a-z0-9]{3,}", use_part.lower())
    return {w for w in words if w not in STOP_WORDS}


KNOWN_SCOPES = (
    "embedded-re", "audio-dsp", "c-cpp", "dotnet", "fsharp", "kotlin",
    "jvm", "java", "agentic", "editorial", "pl", "xstack", "python", "rust", "utilities",
)
ROLE_SUFFIXES = ("ref", "review", "gates", "architect", "pipeline", "style", "knowledge")


def classify_flat_skill(skill_name: str, style_meta: str | None) -> tuple[str, str]:
    scope = skill_name.split("-", 1)[0]
    for candidate in KNOWN_SCOPES:
        if skill_name == candidate or skill_name.startswith(candidate + "-"):
            scope = candidate
            break
    role = style_meta if style_meta in (*ROLE_SUFFIXES, "tech") else ""
    if not role:
        for suf in ROLE_SUFFIXES:
            if skill_name.endswith("-" + suf):
                role = suf
                break
        if not role:
            role = "tech"
    return scope, role


def parse_metadata_style(raw_fm: str) -> str | None:
    m = re.search(r"(?m)^\s+style:\s*['\"]?([a-z0-9-]+)['\"]?\s*$", raw_fm)
    return m.group(1) if m else None


def validate_tree(root: Path) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []
    skill_files = sorted(root.rglob("SKILL.md"))
    descriptions: dict[str, dict[str, set[str]]] = {}
    flat_skills: dict[str, tuple[str, str, set[str]]] = {}
    for skill_md in skill_files:
        skill_dir = skill_md.parent
        skill_name = skill_dir.name
        rel_md = skill_md.relative_to(root).as_posix()
        text = check_encoding_and_fences(skill_md, rel_md, findings)
        line_count = len(text.splitlines())
        if line_count > 300:
            findings.append({"rule": "SKL005", "severity": "ERROR", "file": rel_md, "line": 1, "message": f"SKILL.md has {line_count} lines (max 300)."})
        fm, raw_fm, _ = parse_frontmatter(text)
        if fm is None:
            findings.append({"rule": "SKL001", "severity": "ERROR", "file": rel_md, "line": 1, "message": "Missing or malformed YAML frontmatter."})
            continue
        extra_keys = sorted(set(fm.keys()) - ALLOWED_KEYS)
        if extra_keys:
            findings.append({"rule": "SKL001", "severity": "ERROR", "file": rel_md, "line": 1, "message": f"Non-canonical frontmatter keys: {extra_keys}."})
        if "<" in raw_fm or ">" in raw_fm.replace(">-", "").replace(">", ""):
            if re.search(r"<[^>]+>", raw_fm):
                findings.append({"rule": "SKL004", "severity": "ERROR", "file": rel_md, "line": 1, "message": "XML-like <...> tag found inside YAML frontmatter."})
        name = fm.get("name", "")
        if name != skill_name or not re.fullmatch(r"[a-z0-9](?:[a-z0-9-]{0,62}[a-z0-9])?", name) or "--" in name:
            findings.append({"rule": "SKL002", "severity": "ERROR", "file": rel_md, "line": 1, "message": f"name '{name}' invalid or does not match dir '{skill_name}'."})
        desc = fm.get("description", "")
        if not desc or len(desc) > 1024:
            findings.append({"rule": "SKL003", "severity": "ERROR", "file": rel_md, "line": 1, "message": f"description length {len(desc)} outside 1..1024."})
        if "USE FOR:" not in desc or "DO NOT USE FOR:" not in desc:
            findings.append({"rule": "SKL003", "severity": "ERROR", "file": rel_md, "line": 1, "message": "description must contain both 'USE FOR:' and 'DO NOT USE FOR:'."})
        kw = tokenize(desc)
        if skill_dir.parent == root:
            sc, rl = classify_flat_skill(skill_name, parse_metadata_style(raw_fm))
            flat_skills[skill_name] = (sc, rl, kw)
        else:
            parent_key = skill_dir.parent.as_posix()
            descriptions.setdefault(parent_key, {})[skill_name] = kw

        for md in sorted(skill_dir.rglob("*.md")):
            if md != skill_md:
                mrel = md.relative_to(root).as_posix()
                mtext = check_encoding_and_fences(md, mrel, findings)
                mlines = len(mtext.splitlines())
                if "references" in md.parts and mlines > 150 and "## Contents" not in mtext:
                    findings.append({"rule": "SKL006", "severity": "ERROR", "file": mrel, "line": 1, "message": f"Reference file has {mlines} lines (>150) without '## Contents' ToC."})
            else:
                mtext = text
                mrel = rel_md
            for m in LINK_RE.finditer(mtext):
                tgt = m.group(1).strip()
                if tgt.startswith(("http://", "https://", "mailto:", "#")):
                    continue
                if ".." in tgt:
                    findings.append({"rule": "SKL007", "severity": "ERROR", "file": mrel, "line": 1, "message": f"Forbidden '../' link escape: {tgt}"})
                    continue
                clean = tgt.split("#")[0]
                if clean and not (md.parent / clean).exists():
                    findings.append({"rule": "SKL008", "severity": "ERROR", "file": mrel, "line": 1, "message": f"Broken relative link: {tgt}"})
            if re.search(r"\bnet11\.0\b", mtext):
                findings.append({"rule": "SKL012", "severity": "ERROR", "file": mrel, "line": 1, "message": "Found .NET 11 target moniker (violates <= .NET 10 cap)."})

        ex_dir = skill_dir / "examples"
        if ex_dir.is_dir() and not (ex_dir / "README.md").is_file():
            findings.append({"rule": "SKL008", "severity": "ERROR", "file": (ex_dir / "README.md").relative_to(root).as_posix(), "line": 1, "message": "Missing examples/README.md index for bundled examples."})

        for f in sorted(skill_dir.rglob("*")):
            if not f.is_file():
                continue
            frel = f.relative_to(root).as_posix()
            if any(part in ("bin", "obj", "__pycache__") for part in f.relative_to(skill_dir).parts) or f.suffix.lower() in (".exe", ".dll", ".pdb", ".nupkg"):
                findings.append({"rule": "SKL014", "severity": "ERROR", "file": frel, "line": 1, "message": "Forbidden build or binary artifact inside skill directory."})
                continue
            if "examples" in f.parts and f.suffix.lower() in (".cs", ".fs", ".kt", ".java", ".csproj", ".fsproj", ".props", ".targets", ".json", ".yaml", ".yml", ".xml"):
                ftxt = f.read_text(encoding="utf-8-sig", errors="replace")
                if re.search(r"\bnet11\.0\b", ftxt):
                    findings.append({"rule": "SKL012", "severity": "ERROR", "file": frel, "line": 1, "message": "Found .NET 11 target moniker inside examples/ (violates <= .NET 10 cap)."})

    for group in descriptions.values():
        names = sorted(group.keys())
        for i in range(len(names)):
            for j in range(i + 1, len(names)):
                a, b = group[names[i]], group[names[j]]
                if not a or not b:
                    continue
                overlap = len(a & b) / min(len(a), len(b))
                if overlap >= 0.50:
                    findings.append({"rule": "SKL013", "severity": "WARN", "file": f"{names[i]} <-> {names[j]}", "line": 1, "message": f"Sibling description keyword overlap {overlap:.0%} (>=50%)."})

    flat_names = sorted(flat_skills.keys())
    for i in range(len(flat_names)):
        sc_a, rl_a, tok_a = flat_skills[flat_names[i]]
        if not tok_a:
            continue
        for j in range(i + 1, len(flat_names)):
            sc_b, rl_b, tok_b = flat_skills[flat_names[j]]
            if not tok_b:
                continue
            if sc_a == sc_b and rl_a != rl_b:
                continue
            overlap = len(tok_a & tok_b) / min(len(tok_a), len(tok_b))
            if overlap >= 0.50:
                findings.append({"rule": "SKL013", "severity": "WARN", "file": f"{flat_names[i]} <-> {flat_names[j]}", "line": 1, "message": f"Sibling description keyword overlap {overlap:.0%} (>=50%)."})
    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Validate Agent Skills packages (agentskills.io + <= .NET 10).")
    parser.add_argument("target_dir", help="Path to skills root or single skill directory.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.exists() or not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    findings = validate_tree(target)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "validate_skills", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
