#!/usr/bin/env python3
"""Read-only local config cross-check for ISSUE-0006. Prints only aggregate JSON."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import struct

from pbdump import decode, read_varint


def read_rows(path):
    # Same framing as TableService.LoadTable: the header/index is not a row.
    data = path.read_bytes()
    if len(data) < 4:
        raise ValueError(f"{path.name}: missing header length")
    offset = 4 + struct.unpack_from("<I", data)[0]
    if offset > len(data):
        raise ValueError(f"{path.name}: header exceeds file size")
    rows = []
    while offset < len(data):
        key, offset = read_varint(data, offset)
        wire = key & 7
        if key == 0:
            raise ValueError(f"{path.name}: invalid field key")
        if wire == 0:
            _, offset = read_varint(data, offset)
            continue
        if wire == 2:
            size, offset = read_varint(data, offset)
        elif wire in (1, 5):
            size = 8 if wire == 1 else 4
        else:
            raise ValueError(f"{path.name}: unexpected wrapper wire type {wire}")
        end = offset + size
        if end > len(data):
            raise ValueError(f"{path.name}: truncated row or wrapper field")
        if key == 10:
            rows.append(decode(data[offset:end]))
        offset = end
    return rows


def number(row, field):
    return next((value for f, wire, value in row if f == field and wire == 0), 0)


def ids_from_index(row):
    for field, wire, value in row:
        if field == 2 and wire == 0:
            yield value
        elif field == 2 and wire == 2:
            offset = 0
            while offset < len(value):
                item, offset = read_varint(value, offset)
                yield item


def report(tables, stage_handler):
    def table(name):
        return read_rows(tables / f"{name}.bytes")

    tags = {number(row, 1) for row in table("AchievementChallengeTagData")}
    challenges = table("AchievementChallengeData")
    stage_ids = {number(row, 1) for row in table("StageData")}
    by_tag = defaultdict(set)
    visibility = defaultdict(Counter)
    for row in challenges:
        # AchievementChallengeData: id=1, tag_id=3, is_show=10.
        tag = number(row, 3)
        by_tag[tag].add(number(row, 1))
        visibility[tag][number(row, 10)] += 1
    index = None
    if (tables / "AchievementChallengeByTagIdData.bytes").is_file():
        index = defaultdict(set)
        for row in table("AchievementChallengeByTagIdData"):
            index[number(row, 1)].update(ids_from_index(row))

    # Observe the current hard-coded sample only; do not derive live request
    # semantics from matching numeric IDs or from this file's shape.
    samples = {}
    parts = re.split(r"^\s*case\s+(-?\d+)\s*:", stage_handler, flags=re.MULTILINE)
    for stage_type, body in zip(parts[1::2], parts[2::2]):
        samples[int(stage_type)] = {int(n) for n in re.findall(r"\bStageId\s*=\s*(\d+)", body)}
    all_tags = tags | by_tag.keys() | (index.keys() if index is not None else set())
    groups = []
    for tag in sorted(all_tags):
        items = by_tag[tag]
        hits = {typ: len(items & keys) for typ, keys in sorted(samples.items()) if items & keys}
        groups.append({
            "tag": tag,
            "has_tag_row": tag in tags,
            "unique_challenge_ids": len(items),
            "is_show_counts": dict(sorted(visibility[tag].items())),
            "challenge_ids_also_in_stage_data": len(items & stage_ids),
            "challenge_id_overlap_with_stage_handler_samples": hits,
            "index_ids": None if index is None else len(index[tag]),
            "index_only": None if index is None else len(index[tag] - items),
            "rows_only": None if index is None else len(items - index[tag]),
        })

    version_path = tables / "version.txt"
    return {
        "table_version": version_path.read_text(encoding="utf-8-sig").strip() if version_path.is_file() else None,
        "challenge_tag_rows": len(tags),
        "challenge_rows": len(challenges),
        "stage_ids": len(stage_ids),
        "groups": groups,
        "legacy_sample_types": {
            typ: {"ids": len(keys), "ids_in_stage_data": len(keys & stage_ids)}
            for typ, keys in sorted(samples.items())
        },
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tables", type=Path, required=True)
    parser.add_argument("--stage-handler", type=Path, default=Path(__file__).resolve().parent.parent
                        / "NTRSimulator.GameServer/Handlers/StageHandler.cs")
    args = parser.parse_args()
    try:
        result = report(args.tables, args.stage_handler.read_text(encoding="utf-8-sig"))
    except (ValueError, OSError, IndexError, struct.error) as exc:
        parser.exit(1, f"Table audit failed: {exc}\n")
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
