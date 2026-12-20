"""Stdlib helpers for NTFS-safe path containment and bounded ASCII box rendering."""
import os
import pathlib
import textwrap

MAX_BOX_TEXT_WIDTH = 100
MAX_BOX_ROWS = 1000
_RESERVED_WINDOWS_NAMES = frozenset(
    {"CON", "PRN", "AUX", "NUL"}
    | {f"COM{i}" for i in range(1, 10)}
    | {f"LPT{i}" for i in range(1, 10)}
)


def resolve_contained_path(root: str, raw_target: str, *, is_windows: bool = os.name == "nt") -> pathlib.Path:
    if "\x00" in raw_target:
        raise ValueError("Null byte rejected in path.")
    if is_windows and raw_target.startswith("\\\\"):
        raise ValueError("Unapproved UNC path rejected.")
    if raw_target.startswith("~/"):
        raw_target = os.path.expanduser(raw_target)
    elif is_windows and raw_target.startswith("~\\"):
        raw_target = os.path.expanduser(raw_target)

    if is_windows:
        tail = raw_target[2:] if len(raw_target) >= 2 and raw_target[1] == ":" else raw_target
        if ":" in tail:
            raise ValueError("NTFS alternate data stream rejected.")
        for seg in raw_target.replace("/", "\\").split("\\"):
            if not seg or seg in (".", ".."):
                continue
            if seg.endswith(".") or seg.endswith(" "):
                raise ValueError("Trailing dot or space rejected on Windows segment.")
            stem = seg.split(".", 1)[0].upper()
            if stem in _RESERVED_WINDOWS_NAMES:
                raise ValueError(f"Reserved Windows device name rejected: {stem}")

    root_real = os.path.realpath(root)
    candidate_real = os.path.realpath(os.path.join(root_real, raw_target))
    if candidate_real != root_real and not candidate_real.startswith(root_real + os.sep):
        raise ValueError("Path escapes allowed root directory.")
    return pathlib.Path(candidate_real)


def render_bounded_box(lines: list[str]) -> str:
    clipped = lines[:MAX_BOX_ROWS]
    wrapped: list[str] = []
    for line in clipped:
        chunks = textwrap.wrap(line, width=MAX_BOX_TEXT_WIDTH) or [""]
        wrapped.extend(chunks)
    if len(lines) > MAX_BOX_ROWS:
        wrapped.append("[truncated]")
    wrapped = wrapped[:MAX_BOX_ROWS]
    width = min(max((len(item) for item in wrapped), default=0), MAX_BOX_TEXT_WIDTH)
    border = "+" + "-" * (width + 2) + "+"
    body = [f"| {item.ljust(width)} |" for item in wrapped]
    return "\n".join([border, *body, border])
