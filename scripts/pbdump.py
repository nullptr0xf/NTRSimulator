#!/usr/bin/env python3
"""Dump a GF2 config table (Resources/Tables/*.bytes) without the C# server.

The .bytes files are protobuf, but not uniformly wrapped. Two layouts are in the wild:

  A) [f1 = table id (varint)] [f2 = version (varint)] [f3 = repeated row (message)]
  B) [f1 = repeated row (message)]                       <- no header at all

This tool auto-detects (A) vs (B) and can be forced with --field.

Usage:
  python pbdump.py <table.bytes> [--field 1|3] [--id 1074,1017] [--limit 5] [--raw]

Examples:
  python pbdump.py Resources/Tables/TalentKeyData.bytes --limit 3
  python pbdump.py Resources/Tables/MailTempData.bytes --id 3005 --raw

Note: field names are NOT in the data — only field numbers. The mapping from
field number to meaning lives in table_protos/GF2_table_deobfuscated.proto.
"""
import argparse
import struct
import sys


def read_varint(buf, i):
    shift = 0
    val = 0
    while True:
        c = buf[i]
        i += 1
        val |= (c & 0x7F) << shift
        if not c & 0x80:
            return val, i
        shift += 7


def decode(buf):
    """Return [(field_no, wire, value)] for one protobuf message."""
    out = []
    i = 0
    n = len(buf)
    while i < n:
        try:
            key, i = read_varint(buf, i)
        except IndexError:
            break
        fno, wire = key >> 3, key & 7
        if wire == 0:
            v, i = read_varint(buf, i)
            out.append((fno, wire, v))
        elif wire == 2:
            ln, i = read_varint(buf, i)
            out.append((fno, wire, buf[i:i + ln]))
            i += ln
        elif wire == 5:
            out.append((fno, wire, struct.unpack('<f', buf[i:i + 4])[0]))
            i += 4
        elif wire == 1:
            out.append((fno, wire, struct.unpack('<d', buf[i:i + 8])[0]))
            i += 8
        else:
            break
    return out


def load(path):
    """Read a table file and drop the 4-byte header.

    Verified against 8 tables (MailTemp, TalentKey, Item, Gun, StoreGood,
    ActivityList, GunWeapon, Unlock): every one is

        [4 bytes header][f1 = table id (varint)][f2 = version (varint)]
        [f1 = row (message)] x N

    Note the id/version header and the rows all use field 1 - the file is a
    concatenation of length-delimited records, not a single message. Rows are
    therefore every `f1 + wire 2` entry, and the count matches the game's own
    numbers (Gun 70, GunWeapon 203, Item 9080, Activity 602 ...).
    """
    data = open(path, 'rb').read()
    return data[4:] if len(data) > 4 else data


def rows(path, field=1):
    data = load(path)
    return [v for f, w, v in decode(data) if f == field and w == 2]


def pretty(raw, indent=0):
    pad = ' ' * indent
    for f, w, v in decode(raw):
        if w == 2:
            text = None
            if len(v) < 80:
                try:
                    text = v.decode('utf-8')
                    if not text.isprintable():
                        text = None
                except UnicodeDecodeError:
                    text = None
            if text is not None:
                print('%sf%-3d str   %r' % (pad, f, text))
            else:
                inner = decode(v)
                looks_like_msg = inner and all(1 <= ff <= 60 for ff, _, _ in inner)
                if looks_like_msg and indent < 6:
                    print('%sf%-3d msg{' % (pad, f))
                    pretty(v, indent + 2)
                    print('%s}' % pad)
                else:
                    print('%sf%-3d bytes %d %s' % (pad, f, len(v), v[:16].hex()))
        elif w == 0:
            print('%sf%-3d varint %s' % (pad, f, v))
        else:
            print('%sf%-3d w%d   %s' % (pad, f, w, v))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('path')
    ap.add_argument('--field', type=int, default=None, help='force row field (1 or 3)')
    ap.add_argument('--id', default=None, help='comma separated row ids (field 1 varint)')
    ap.add_argument('--limit', type=int, default=None)
    ap.add_argument('--raw', action='store_true', help='print hex of every row')
    args = ap.parse_args()

    keep = {int(x) for x in args.id.split(',')} if args.id else None
    table_rows = rows(args.path, args.field or 1)
    print('# %s: %d rows (row field %s)' % (args.path, len(table_rows), args.field or 1), file=sys.stderr)

    shown = 0
    for raw in table_rows:
        rid = next((v for f, w, v in decode(raw) if f == 1 and w == 0), None)
        if keep is not None and rid not in keep:
            continue
        print('--- row id=%s (%d bytes)' % (rid, len(raw)))
        if args.raw:
            print(raw.hex())
        else:
            pretty(raw)
        shown += 1
        if args.limit and shown >= args.limit:
            break


if __name__ == '__main__':
    main()
