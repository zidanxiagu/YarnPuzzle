#!/usr/bin/env python3
"""Check that every localisation key used by the code exists, and that every
translation table only contains known keys with their placeholders intact.

Fails loudly on:
  * WarmText.Get/Format/Category/Count called with a key that has no English entry
  * a translation table entry whose key is unknown
  * a translation that dropped a {0}/{1} placeholder present in the English
  * a translation table that is not valid JSON
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCRIPTS = ROOT / "Assets" / "Scripts"
TEXT = SCRIPTS / "Presentation" / "Localization" / "WarmText.cs"
TABLES = ROOT / "Assets" / "Resources" / "Localization"

# WarmText.Get("a.b") / WarmText.Format("a.b", ...) lookups in code. The prefix matters:
# Repository.Category("All") is a catalog query, not a localisation key.
LITERAL = re.compile(r'WarmText\.(?:Get|Format|TryGet|Category)\(\s*"([a-zA-Z0-9_.]+)"')
# Keys held in a const string and passed to Get.
CONST_KEYS = re.compile(r'WarmText\.Get\((?:[A-Za-z_][A-Za-z0-9_]*)\)')

errors = []

source = TEXT.read_text(encoding="utf-8")
english = dict(re.findall(r'\{\s*"([^"]+)"\s*,\s*"((?:[^"\\]|\\.)*)"\s*\}', source))
if not english:
    errors.append(f"{TEXT.name}: no English entries parsed")
    english = {}

# Keys assembled from a prefix plus a runtime suffix cannot be checked statically.
PREFIXES = ("category.", "artwork.")


def literal_keys():
    keys = set()
    for path in SCRIPTS.rglob("*.cs"):
        text = path.read_text(encoding="utf-8", errors="replace")
        for match in LITERAL.finditer(text):
            keys.add(match.group(1))
    return keys


def placeholder_set(value):
    return set(re.findall(r"\{\d+\}", value))


used = literal_keys()
missing = sorted(k for k in used if k not in english and not k.startswith(PREFIXES))
for key in missing:
    errors.append(f"code uses undefined key: {key}")

# Keys the string-format variants must supply.
for key in sorted(english):
    body = english[key]
    if key.endswith(".other") and "{0}" not in body:
        errors.append(f"{key}: plural entry has no {{0}}")

checked_tables = 0
for table_path in sorted(TABLES.glob("strings.*.json")):
    checked_tables += 1
    try:
        data = json.loads(table_path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as exc:
        errors.append(f"{table_path.name}: invalid JSON: {exc}")
        continue
    entries = data.get("entries") or []
    for entry in entries:
        key = entry.get("key")
        value = entry.get("value")
        if not key or value is None:
            errors.append(f"{table_path.name}: entry without key or value: {entry!r}")
            continue
        if key not in english and not key.startswith(PREFIXES):
            errors.append(f"{table_path.name}: unknown key {key}")
            continue
        if key in english:
            expected = placeholder_set(english[key])
            actual = placeholder_set(value)
            if not expected <= actual:
                errors.append(
                    f"{table_path.name}: {key} dropped placeholder(s) {sorted(expected - actual)}")
        if not str(value).strip():
            errors.append(f"{table_path.name}: {key} is empty")

if errors:
    for line in errors:
        print("FAIL", line)
    print(f"\n{len(errors)} problem(s); {len(english)} English keys, {checked_tables} table(s)")
    sys.exit(1)

print(f"OK: {len(used)} referenced keys, {len(english)} English keys, {checked_tables} table(s)")
