# 读取 crawler 产出的快照，合并成一条条可灌入的记录。
#
#   python merge.py
#
# details.jsonl 比 products.jsonl 多正文，同一个 id 以 details 为准。
# 输出 data/items.jsonl，字段名直接对齐 ES 映射。

from __future__ import annotations

import json
from datetime import datetime, timezone
from pathlib import Path

DATA = Path(__file__).resolve().parent.parent / "data"


def load(name: str) -> list[dict]:
    path = DATA / name
    if not path.exists():
        return []
    with path.open(encoding="utf-8") as handle:
        return [json.loads(line) for line in handle if line.strip()]


def main() -> None:
    records: dict[str, dict] = {}
    for name in ("products.jsonl", "details.jsonl", "pages.jsonl"):
        for row in load(name):
            records[row["id"]] = row

    stamp = datetime.now(timezone.utc).replace(microsecond=0).isoformat()
    out = DATA / "items.jsonl"
    counts: dict[str, int] = {}
    with out.open("w", encoding="utf-8") as handle:
        for row in records.values():
            doc = {k: v for k, v in row.items() if v not in (None, "")}
            doc["@timestamp"] = doc.pop("fetched_at", stamp)
            if "body" not in doc:
                doc["body"] = " ".join(filter(None, [doc.get("title"), doc.get("cat_no")]))
            counts[doc.get("content_type", "?")] = counts.get(doc.get("content_type", "?"), 0) + 1
            handle.write(json.dumps(doc, ensure_ascii=False) + "\n")
    print(f"[done] {out} rows={len(records)} types={counts}")


if __name__ == "__main__":
    main()
