"""Antigravity lifecycle hooks for dev-standards repositories.

Invoked from `.agents/hooks.json` via:
  uv run --no-project python -X utf8 hooks/dev-standards.py <subcommand>

Subcommands:
  session-start  Emit a SessionStart system message listing rule files under
                 docs/rules/ excluding *.rationale.md.
  audit-gate     Deny run_command calls executing `git ... commit` unless
                 `audit.ok=true` is present.
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

_COMMIT_PATTERN = re.compile(
    r"""(^|[^\w.-])git(\s+-\S+(\s+\S+)?)*\s+commit([\s"'\\]|$)"""
)

_SESSION_HEADER = (
    "MANDATORY: Before you answer, plan, or run any other tool this session, "
    "read EVERY file below IN FULL using your file-reading tool. Do not do "
    "anything else until all are read:"
)

_SESSION_FOOTER = (
    "Each rule file above has a paired <name>.rationale.md holding the reasons "
    "for its rules. Do not read those now: read one when its reason is needed, "
    "as docs/rules/standard.md (How to Use These Rules, Required reading) describes."
)

_AUDIT_DENY_REASON = (
    "AUDIT not confirmed. Run the AUDIT procedure in docs/rules and fix issues; "
    "if already complete, re-run with: git -c audit.ok=true commit"
)


def _read_payload() -> dict:
    try:
        raw = sys.stdin.read().lstrip("\ufeff").strip()
        data = json.loads(raw) if raw else {}
        return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def _resolve_workspace_root(data: dict) -> Path:
    workspace_paths = data.get("workspacePaths")
    if isinstance(workspace_paths, list) and workspace_paths and isinstance(workspace_paths[0], str):
        return Path(workspace_paths[0])
    cwd = data.get("cwd")
    if isinstance(cwd, str) and cwd:
        return Path(cwd)
    return Path(__file__).resolve().parents[2]


def _handle_session_start(data: dict) -> dict:
    root = _resolve_workspace_root(data)
    rules_dir = root / "docs" / "rules"
    if not rules_dir.is_dir():
        return {}

    files: list[str] = []
    for path in rules_dir.rglob("*"):
        if path.is_file() and not path.name.endswith(".rationale.md"):
            files.append(path.relative_to(root).as_posix())

    files.sort()
    if not files:
        return {}

    message = f"{_SESSION_HEADER}\n\n" + "\n".join(files) + f"\n\n{_SESSION_FOOTER}"
    return {
        "injectSteps": [
            {
                "systemMessage": {
                    "systemMessage": message,
                }
            }
        ]
    }


def _handle_audit_gate(data: dict) -> dict:
    tool_call = data.get("toolCall") or {}
    args = tool_call.get("args") or {}
    cmd = args.get("CommandLine") or args.get("command") or ""
    if not isinstance(cmd, str):
        cmd = ""

    if _COMMIT_PATTERN.search(cmd) and "audit.ok=true" not in cmd:
        return {
            "decision": "deny",
            "reason": _AUDIT_DENY_REASON,
        }
    return {"decision": "allow"}


def main() -> int:
    if sys.platform == "win32":
        if hasattr(sys.stdin, "reconfigure"):
            sys.stdin.reconfigure(encoding="utf-8")
        if hasattr(sys.stdout, "reconfigure"):
            sys.stdout.reconfigure(encoding="utf-8")

    if len(sys.argv) < 2:
        sys.stdout.write("{}")
        return 0

    subcommand = sys.argv[1]
    data = _read_payload()

    if subcommand == "session-start":
        output = _handle_session_start(data)
    elif subcommand == "audit-gate":
        output = _handle_audit_gate(data)
    else:
        output = {}

    sys.stdout.write(json.dumps(output, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
