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

# 详情页的 Category 是自由文本（有 212 条"Naturally dried herbs"，也有整段句子）。
# 直接当 facet 会得到一堆一次性取值，所以在合并阶段收敛成固定词表。
DETAIL_CATEGORY_RULES = (
    ("mushroom", "Dried mushrooms"),
    ("cinnamon", "Spices"),
    ("spice", "Spices"),
    ("pepper", "Spices"),
    ("herb", "Dried herbs"),
    ("extract", "Extracts"),
)

# Characteristic 同样是自由文本："100% Natural. No Additives." 与
# "100% natural and sugar-free" 应该落到同一组标签上。
CHARACTERISTIC_RULES = (
    ("sulfur", "Sulfur-free"),
    ("sulphur", "Sulfur-free"),
    ("sugar-free", "Sugar-free"),
    ("sugar free", "Sugar-free"),
    ("grade aaa", "Grade AAA"),
    ("100% natural", "100% Natural"),
    ("natural", "100% Natural"),
    ("high quality", "High quality"),
    ("high-quality", "High quality"),
    ("no additives", "No additives"),
)


def normalize_detail_category(value: str | None) -> str | None:
    if not value:
        return None
    lowered = value.lower()
    for needle, label in DETAIL_CATEGORY_RULES:
        if needle in lowered:
            return label
    return None


def normalize_characteristic(value: str | None) -> str | None:
    if not value:
        return None
    lowered = value.lower()
    labels: list[str] = []
    for needle, label in CHARACTERISTIC_RULES:
        if needle in lowered and label not in labels:
            labels.append(label)
    return " · ".join(labels) if labels else None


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
            if "detail_category" in doc:
                normalized = normalize_detail_category(doc["detail_category"])
                if normalized:
                    doc["detail_category"] = normalized
                else:
                    doc.pop("detail_category")
            if "characteristic" in doc:
                normalized = normalize_characteristic(doc["characteristic"])
                if normalized:
                    doc["characteristic"] = normalized
                else:
                    doc.pop("characteristic")
            if "body" not in doc:
                doc["body"] = " ".join(filter(None, [doc.get("title"), doc.get("cat_no")]))
            counts[doc.get("content_type", "?")] = counts.get(doc.get("content_type", "?"), 0) + 1
            handle.write(json.dumps(doc, ensure_ascii=False) + "\n")
    print(f"[done] {out} rows={len(records)} types={counts}")


if __name__ == "__main__":
    main()
