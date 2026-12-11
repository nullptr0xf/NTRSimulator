#!/usr/bin/env python3
"""Turn the server console log (applog.txt, UTF-16LE) into compact RPC lines.

The console log has one *very* verbose block per packet: a summary line, full hex
of the raw frame, hex of the payload, then a multi-line protobuf text dump. Feeding
that to a person or a model wastes the context budget. This script extracts only the
signal:

    {"ts":"19:01:08","dir":"in","raw":11096,"msg":"MsgCsGetGunPublicSkillItem",
     "evt":"rpc","body":"{ \"gunId\": 1074 }"}

    evt = rpc | unimpl | error | out

Usage:
    python applog2rpc.py --log applog.txt --out rpc.txt [--tail 3000]
    python applog2rpc.py --log applog.txt --out rpc.jsonl --format jsonl
"""
import argparse
import io
import json
import re
import sys

RECORD_START = re.compile(r'^\[(\d\d:\d\d:\d\d) ([A-Z]{3})\] ')
INBOUND_HEADER = re.compile(
    r'raw msg id (\d+), resolved msg id (\w+) \((\d+)\), proto (\w+)')
MAIN_SEQ = re.compile(r'main message seq (\d+)')
PAYLOAD_LINE = re.compile(r'^([A-Za-z][A-Za-z0-9_]*): (.*)$')
UNIMPL = re.compile(r'was called for (\w+) but is not implemented')
FAILED = re.compile(r'failed for (\w+)')


def read_text(path):
    """applog.txt is UTF-16LE; the tail may also be plain UTF-8 after a re-encode."""
    data = open(path, 'rb').read()
    if data[:2] in (b'\xff\xfe', b'\xfe\xff'):
        return data.decode('utf-16', errors='ignore')
    # Heuristic: UTF-16LE ASCII text has a NUL in every other byte.
    sample = data[:4000]
    if sample.count(b'\x00') > len(sample) // 4:
        return data.decode('utf-16-le', errors='ignore')
    return data.decode('utf-8', errors='ignore')


def split_records(text):
    """Split into (time, level, message) blocks. Continuation lines stay attached."""
    records = []
    cur = None
    for line in text.splitlines():
        m = RECORD_START.match(line)
        if m:
            if cur:
                records.append(cur)
            cur = {'ts': m.group(1), 'lvl': m.group(2), 'lines': [line[m.end():]]}
        elif cur is not None:
            cur['lines'].append(line)
    if cur:
        records.append(cur)
    return records


def parse_payload_block(lines):
    """Yield (msg_name, body) from a 'Receiving/Sending IMessage(s):' block."""
    items = []
    cur_name, cur_body = None, []
    for line in lines:
        m = PAYLOAD_LINE.match(line)
        if m and not line.startswith(' '):
            if cur_name:
                items.append((cur_name, ' '.join(cur_body).strip()))
            cur_name, cur_body = m.group(1), [m.group(2)]
        elif cur_name is not None:
            cur_body.append(line.strip())
    if cur_name:
        items.append((cur_name, ' '.join(cur_body).strip()))
    return items


def convert(records):
    last_raw = {}
    out = []

    for i, rec in enumerate(records):
        text = '\n'.join(rec['lines'])

        m = INBOUND_HEADER.search(text)
        if m:
            last_raw[m.group(2)] = int(m.group(1))

        seq = MAIN_SEQ.search(text)
        seq = int(seq.group(1)) if seq else 0

        if 'IMessage(s):' in text:
            direction = 'in' if 'Receiving' in text else 'out'
            items = parse_payload_block(rec['lines'][1:])
            for name, body in items:
                entry = {
                    'ts': rec['ts'],
                    'dir': direction,
                    'seq': seq,
                    'raw': last_raw.get(name),
                    'msg': name,
                    'evt': 'out' if direction == 'out' else 'rpc',
                    'body': body,
                }
                # Does THIS record already prove the handler was missing/failed?
                unim = UNIMPL.search(text)
                fail = FAILED.search(text)
                if unim and unim.group(1) == name:
                    entry['evt'] = 'unimpl'
                elif fail and fail.group(1) == name:
                    entry['evt'] = 'error'
                out.append(entry)
            continue

        unim = UNIMPL.search(text)
        if unim:
            out.append({
                'ts': rec['ts'], 'dir': 'in', 'seq': seq,
                'raw': last_raw.get(unim.group(1)), 'msg': unim.group(1),
                'evt': 'unimpl',
                'body': next((l.strip() for l in rec['lines'] if 'NotImplemented' in l), ''),
            })
            continue

        fail = FAILED.search(text)
        if fail:
            detail = next((l.strip() for l in rec['lines'] if l.strip() and not l.startswith('at ')), '')
            out.append({
                'ts': rec['ts'], 'dir': 'in', 'seq': seq,
                'raw': last_raw.get(fail.group(1)), 'msg': fail.group(1),
                'evt': 'error', 'body': detail,
            })

    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--log', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--tail', type=int, default=0, help='keep only the last N entries')
    ap.add_argument('--format', choices=['text', 'jsonl'], default='jsonl')
    args = ap.parse_args()

    text = read_text(args.log)
    entries = convert(split_records(text))
    if args.tail:
        entries = entries[-args.tail:]

    with io.open(args.out, 'w', encoding='utf-8', newline='\n') as f:
        for e in entries:
            if args.format == 'jsonl':
                f.write(json.dumps(e, ensure_ascii=False) + '\n')
            else:
                body = e.get('body') or ''
                f.write('%s %-4s %-6s %s %s\n' % (e['ts'], e['dir'], e['evt'], e['msg'], body[:300]))

    kinds = {}
    for e in entries:
        kinds[e['evt']] = kinds.get(e['evt'], 0) + 1
    print('parsed %d rpc entries %s -> %s' % (len(entries), kinds, args.out), file=sys.stderr)


if __name__ == '__main__':
    main()
