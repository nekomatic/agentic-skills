# /// script
# requires-python = ">=3.11"
# dependencies = []
# ///
"""Static gate scanner for cross-stack relational ORMs and non-relational DBs.

Checks XDB001-XDB008:
  XDB001: SQL/Cypher string interpolation or MongoDB $where JS execution
  XDB002: Post-.NET 10 preview TFM (major >= 11) in .NET project/props files
  XDB003: Marten optimistic concurrency omission (UseOptimisticConcurrency)
  XDB004: Deep/variable OFFSET pagination without keyset/seek cursor
  XDB005: Qdrant query_points missing query_filter or durable data in allkeys-lru
  XDB006: AsyncSession missing raiseload/selectinload or EF reads missing AsNoTracking
  XDB007: Unbounded sqlx PoolOptions or per-request MongoClient/Neo4j Driver
  XDB008: Prod startup Database.Migrate(), single-row ClickHouse insert, or jOOQ Pro DB

Read-only: never connects to databases or executes inspected code.
Exit codes: 0 = pass, 1 = findings reported, 2 = usage/input error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

SKIP_DIRS = {".git", "bin", "obj", "build", "target", "node_modules", ".temp", "__pycache__", ".venv", "venv"}
SOURCE_SUFFIXES = {".cs", ".fs", ".py", ".rs", ".java", ".kt", ".sql", ".conf", ".csproj", ".fsproj", ".props", ".gradle", ".kts", ".xml"}

SQL_INTERP = re.compile(
    r"""(?:f["'][^"']*\b(?:SELECT|INSERT|UPDATE|DELETE|MATCH)\b[^"']*\{|\$["'][^"']*\b(?:SELECT|INSERT|UPDATE|DELETE)\b[^"']*\{|\b(?:SELECT|DELETE|MATCH)\b[^;\n"']*["']\s*\+\s*[A-Za-z_])""",
    re.IGNORECASE,
)
MONGO_WHERE = re.compile(r"""["']\$where["']\s*:""")
POST_NET10 = re.compile(r"\bnet(?:1[1-9]|[2-9]\d)\.0\b", re.IGNORECASE)
MARTEN_STORE = re.compile(r"\b(?:AddMarten|DocumentStore\.For|mt_version)\b")
MARTEN_OPT_CONC = re.compile(r"\bUseOptimisticConcurrency\s*=\s*true\b")
OFFSET_PAG = re.compile(r"\bOFFSET\s+(?:\d{3,}|\$\d+|@\w+|\?|:\w+)|\.(?:offset)\s*\(\s*(?:\d{3,}|[A-Za-z_])", re.IGNORECASE)
KEYSET_HINT = re.compile(r"\b(?:seek|keyset|cursor)\b", re.IGNORECASE)
QDRANT_QUERY = re.compile(r"\bquery_points\s*\(")
VALKEY_LRU_DURABLE = re.compile(r"\bmaxmemory-policy\s+allkeys-lr[uf]\b", re.IGNORECASE)
DURABLE_HINT = re.compile(r"\b(?:queue|durable|authoritative|rate[-_]?limit|ledger)\b", re.IGNORECASE)
ASYNCSESSION_HINT = re.compile(r"\bAsyncSession\b")
EAGER_GUARD = re.compile(r"\b(?:selectinload|joinedload|raiseload)\b")
EF_READ = re.compile(r"\.ToListAsync\s*\(")
EF_NOTRACK = re.compile(r"\b(?:AsNoTracking|NoTracking)\b")
SQLX_POOL = re.compile(r"\bPgPoolOptions::new\s*\(|\bPoolOptions::new\s*\(")
POOL_BOUNDS = re.compile(r"\bmax_connections\b")
PER_REQ_CLIENT = re.compile(r"\b(?:new\s+MongoClient\s*\(|GraphDatabase\.driver\s*\()")
SINGLETON_CTX = re.compile(r"\b(?:AddSingleton|@Singleton|lifespan|singleton)\b", re.IGNORECASE)
STARTUP_MIGRATE = re.compile(r"\.Database\.Migrate\s*\(\s*\)|\.MigrateAsync\s*\(\s*\)")
CLICKHOUSE_LOOP = re.compile(r"for\s+\w+\s+in\s+\w+.*?(?:\n[^\n]*){0,3}\.command\s*\(\s*[\"']INSERT\b", re.IGNORECASE | re.DOTALL)
JOOQ_PRO_DB = re.compile(r"\bSQLDialect\.(?:ORACLE|SQLSERVER|DB2)\b")


def _line_no(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


def _load_disabled(config_path: Path | None) -> set[str]:
    if config_path is None:
        return set()
    if not config_path.is_file():
        print(f"ERROR: config file not found: {config_path}", file=sys.stderr)
        raise SystemExit(2)
    try:
        data = json.loads(config_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: failed to parse config {config_path}: {exc}", file=sys.stderr)
        raise SystemExit(2) from exc
    if not isinstance(data, dict):
        return set()
    return {str(r) for r in data.get("disabledRules", [])}


def scan_dir(target: Path, disabled: set[str]) -> list[dict[str, object]]:
    findings: list[dict[str, object]] = []

    def emit(rule: str, severity: str, rel: str, line: int, message: str) -> None:
        if rule not in disabled:
            findings.append({"rule": rule, "severity": severity, "file": rel, "line": line, "message": message})

    for path in sorted(target.rglob("*")):
        rel_path = path.relative_to(target)
        if any(part in SKIP_DIRS for part in rel_path.parts) or not path.is_file():
            continue
        suffix = path.suffix.lower()
        if suffix not in SOURCE_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8-sig", errors="replace")
        except OSError as exc:
            print(f"WARN: failed to read {path}: {exc}", file=sys.stderr)
            continue

        rel = rel_path.as_posix()
        lines = text.splitlines()

        if suffix in (".csproj", ".fsproj", ".props"):
            for idx, line in enumerate(lines, start=1):
                if POST_NET10.search(line):
                    emit("XDB002", "ERROR", rel, idx, "Post-.NET 10 preview TFM violates `.NET 8/9/10` policy.")
            continue

        has_marten_opt = bool(MARTEN_OPT_CONC.search(text))
        has_keyset = bool(KEYSET_HINT.search(text))
        has_singleton = bool(SINGLETON_CTX.search(text))
        has_ef_notrack = bool(EF_NOTRACK.search(text))

        for idx, line in enumerate(lines, start=1):
            stripped = line.lstrip()
            if stripped.startswith(("//", "#", "--")) and suffix != ".conf":
                continue
            if SQL_INTERP.search(line) or MONGO_WHERE.search(line):
                emit("XDB001", "ERROR", rel, idx, "Interpolated SQL/Cypher or MongoDB `$where` JS execution detected; use bound parameters.")
            if MARTEN_STORE.search(line) and not has_marten_opt:
                emit("XDB003", "ERROR", rel, idx, "`Marten` store lacks `UseOptimisticConcurrency = true`; version column alone will not block lost updates.")
            if OFFSET_PAG.search(line) and not has_keyset:
                emit("XDB004", "ERROR", rel, idx, "Deep/dynamic `OFFSET` pagination degrades to O(N); use composite-indexed keyset/`.seek(...)` cursors.")
            if VALKEY_LRU_DURABLE.search(line) and DURABLE_HINT.search(text):
                emit("XDB005", "ERROR", rel, idx, "`allkeys-lru`/`allkeys-lfu` configured alongside durable/queue hint; isolate durable keys on `noeviction`.")
            if EF_READ.search(line) and not has_ef_notrack and suffix == ".cs":
                emit("XDB006", "WARN", rel, idx, "EF Core read query `ToListAsync()` lacks `AsNoTracking()`; adds unnecessary snapshot overhead.")
            if PER_REQ_CLIENT.search(line) and not has_singleton and ("handler" in rel.lower() or "controller" in rel.lower() or "def " in text or "async Task" in text):
                emit("XDB007", "WARN", rel, idx, "`MongoClient`/Neo4j `Driver` created outside singleton/lifespan scope; risks socket/pool exhaustion.")
            if STARTUP_MIGRATE.search(line):
                emit("XDB008", "WARN", rel, idx, "App startup `Database.Migrate()` risks rolling-deploy DDL races; run locked pre-deploy Expand-Contract migrations.")
            if JOOQ_PRO_DB.search(line) and "pro" not in text.lower():
                emit("XDB008", "WARN", rel, idx, "`jOOQ` targets commercial DB dialect (Oracle/SQLServer/DB2); verify `jOOQ Pro` license.")

        for m in QDRANT_QUERY.finditer(text):
            window = text[m.start() : m.start() + 500]
            if "query_filter" not in window and "tenant" in text.lower():
                emit("XDB005", "ERROR", rel, _line_no(text, m.start()), "`Qdrant` `query_points()` in tenant context omits `query_filter=`; push indexed ACL filters into search.")

        if suffix == ".py" and ASYNCSESSION_HINT.search(text) and not EAGER_GUARD.search(text):
            emit("XDB006", "WARN", rel, _line_no(text, ASYNCSESSION_HINT.search(text).start()), "SQLAlchemy `AsyncSession` lacks explicit `selectinload`/`joinedload`/`raiseload` guard (`MissingGreenlet` risk).")

        for m in SQLX_POOL.finditer(text):
            window = text[m.start() : m.start() + 500]
            if not POOL_BOUNDS.search(window):
                emit("XDB007", "WARN", rel, _line_no(text, m.start()), "`sqlx` pool builder omits explicit `max_connections` bound and acquire timeout.")

        cm = CLICKHOUSE_LOOP.search(text)
        if cm and "clickhouse" in text.lower():
            emit("XDB008", "WARN", rel, _line_no(text, cm.start()), "Single-row `INSERT` loop into `ClickHouse` risks 'too many parts' failures; micro-batch columnar blocks.")

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description="Static scanner for cross-stack relational ORMs and non-relational DBs.")
    parser.add_argument("target_dir", help="Path to target repository or source directory.")
    parser.add_argument("--config", type=Path, default=None, help="Optional JSON policy config file.")
    parser.add_argument("--fail-on", choices=("ERROR", "WARN"), default="ERROR")
    args = parser.parse_args()

    target = Path(args.target_dir)
    if not target.is_dir():
        print(f"ERROR: target directory not found: {target}", file=sys.stderr)
        return 2

    disabled = _load_disabled(args.config)
    findings = scan_dir(target, disabled)
    errors = sum(1 for f in findings if f["severity"] == "ERROR")
    warns = sum(1 for f in findings if f["severity"] == "WARN")
    print(json.dumps({"tool": "audit_xstack_databases", "target": target.as_posix(), "summary": {"total": len(findings), "errors": errors, "warnings": warns}, "findings": findings}, indent=2))
    return 1 if (findings if args.fail_on == "WARN" else errors > 0) else 0


if __name__ == "__main__":
    raise SystemExit(main())
