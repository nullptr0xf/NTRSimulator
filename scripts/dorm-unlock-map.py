#!/usr/bin/env python3
"""Export the dorm/bedroom unlock chain as CSV.

Chain (all client-side, verified 2026-12-11):

    DormFormationData   per-gun slots  <gunId*100 + 1..6>
        unlock_type == 0        -> always available
        unlock_type != 0        -> AchievementDetailData.id
    AchievementDetailData
        f1 = id, f2 = class, f5 = name langId, f6 = desc langId, f7 = num (target)

`class == 1` looks like "that gun reaches level N", which is why the client shows
"OTs-14升级至20解锁" even though Gun.level is 60: the progress value never arrives,
because SC_PlayerCounterSync never carries these achievement ids.

Usage:
    python scripts/dorm-unlock-map.py                 # all guns
    python scripts/dorm-unlock-map.py --gun 1074,1017 # specific guns
    python scripts/dorm-unlock-map.py --out path.csv
"""
import argparse
import csv
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pbdump as P  # noqa: E402

DEFAULT_TABLES = os.path.join(
    os.environ.get("LOCALAPPDATA", ""), "NTRSimulator", "app", "Resources", "Tables"
)


def load_rows(path):
    out = []
    if not os.path.exists(path):
        return out
    for raw in P.rows(path):
        out.append(P.decode(raw))
    return out


def varint_map(fields):
    """field number -> first varint value"""
    m = {}
    for f, w, v in fields:
        if w == 0 and f not in m:
            m[f] = v
    return m


def nested_langid(fields, field_no):
    """f5/f6 are messages {1: langId}; dig out the inner varint."""
    for f, w, v in fields:
        if f == field_no and w == 2:
            inner = varint_map(P.decode(v))
            if 1 in inner:
                return inner[1]
    return ""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tables", default=DEFAULT_TABLES)
    ap.add_argument("--gun", default="", help="comma separated gun ids")
    ap.add_argument("--out", default="")
    args = ap.parse_args()

    formation = load_rows(os.path.join(args.tables, "DormFormationData.bytes"))
    details = load_rows(os.path.join(args.tables, "AchievementDetailData.bytes"))

    ach = {}
    for fields in details:
        m = varint_map(fields)
        if 1 in m:
            ach[m[1]] = (m, fields)

    wanted = {int(x) for x in args.gun.split(",") if x.strip().isdigit()}

    rows = []
    for fields in formation:
        m = varint_map(fields)
        slot = m.get(1)
        if not slot:
            continue
        gun = m.get(3) or slot // 100
        if wanted and gun not in wanted:
            continue
        # f14/f16 carry unlock types; collect every non-zero varint that maps to an achievement
        unlock_types = sorted({v for f, v in m.items() if f >= 4 and v in ach})
        if not unlock_types:
            unlock_types = [0]
        for ut in unlock_types:
            a, fields_a = ach.get(ut, ({}, []))
            rows.append(
                {
                    "gunId": gun,
                    "slotId": slot,
                    "unlockType": ut,
                    "achClass": a.get(2, ""),
                    "achTarget": a.get(7, ""),
                    "nameLangId": nested_langid(fields_a, 5),
                    "descLangId": nested_langid(fields_a, 6),
                }
            )

    rows.sort(key=lambda r: (r["gunId"], r["slotId"]))
    header = ["gunId", "slotId", "unlockType", "achClass", "achTarget", "nameLangId", "descLangId"]

    if args.out:
        with open(args.out, "w", newline="", encoding="utf-8") as fh:
            w = csv.DictWriter(fh, fieldnames=header)
            w.writeheader()
            w.writerows(rows)
        print("wrote %d rows -> %s" % (len(rows), args.out))
    else:
        w = csv.DictWriter(sys.stdout, fieldnames=header)
        w.writeheader()
        w.writerows(rows)
        print("# %d rows" % len(rows), file=sys.stderr)


if __name__ == "__main__":
    main()
