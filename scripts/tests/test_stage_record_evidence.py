import struct
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
audit = __import__("stage-record-evidence")


def varint(n):
    encoded = bytearray()
    while n >= 128:
        encoded.append((n & 127) | 128)
        n >>= 7
    encoded.append(n)
    return bytes(encoded)


def num(field, value):
    return varint(field << 3) + varint(value)


def blob(field, value):
    return varint((field << 3) | 2) + varint(len(value)) + value


def table(root, name, rows):
    # Deliberately add a fake field 1 row inside the header/index.
    header = blob(1, num(1, 666))
    (root / (name + ".bytes")).write_bytes(
        struct.pack("<I", len(header)) + header + b"".join(blob(1, row) for row in rows)
    )


class StageRecordEvidenceTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        table(self.root, "AchievementChallengeTagData", [num(1, 7)])
        table(self.root, "AchievementChallengeData", [
            num(1, 101) + num(3, 7),
            num(1, 902) + num(3, 7) + num(10, 1),
            num(1, 903) + num(3, 8),
        ])
        table(self.root, "StageData", [num(1, 101), num(1, 102)])
        self.handler = "case 12:\n StageId = 101,\n StageId = 102,\ncase 61:\n"

    def test_separate_tag_and_type_and_skip_header(self):
        data = audit.report(self.root, self.handler)
        self.assertEqual(data["challenge_rows"], 3)
        self.assertEqual(data["challenge_tag_rows"], 1)
        g, orphan = data["groups"]
        self.assertEqual(g["tag"], 7)
        self.assertEqual(g["unique_challenge_ids"], 2)
        self.assertEqual(g["is_show_counts"], {0: 1, 1: 1})
        self.assertEqual(g["challenge_id_overlap_with_stage_handler_samples"], {12: 1})
        self.assertEqual(g["challenge_ids_also_in_stage_data"], 1)
        self.assertFalse(orphan["has_tag_row"])
        self.assertIsNone(g["index_ids"])
        self.assertEqual(data["legacy_sample_types"][61]["ids"], 0)

    def test_packed_and_unpacked_index(self):
        table(self.root, "AchievementChallengeByTagIdData", [
            num(1, 7) + blob(2, varint(101) + varint(1234)),
            num(1, 9) + num(2, 112),
        ])
        g, _, indexed_only = audit.report(self.root, self.handler)["groups"]
        self.assertEqual((g["index_ids"], g["index_only"], g["rows_only"]), (2, 1, 1))
        self.assertEqual((indexed_only["tag"], indexed_only["index_ids"]), (9, 1))

    def test_rejects_invalid_header_and_truncated_row(self):
        path = self.root / "bad.bytes"
        for data in (b"\x00", struct.pack("<I", 17), struct.pack("<I", 0) + b"\x0a\x03\x08"):
            path.write_bytes(data)
            with self.assertRaises(ValueError):
                audit.read_rows(path)


if __name__ == "__main__":
    unittest.main()
