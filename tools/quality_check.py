#!/usr/bin/env python3
"""Retrieval quality probe.

Runs a fixed set of queries against the live API and reports, per mode:
  * total hits
  * how many of the top N are "on topic" (matched by a per-query keyword list)
  * the off-topic titles, so regressions are visible

Usage:
    python3 tools/quality_check.py
    python3 tools/quality_check.py --base https://search.kkynet.site --top 10
"""

from __future__ import annotations

import argparse
import json
import urllib.parse
import urllib.request

# 每个查询配一组"算相关"的关键词（小写、子串匹配标题与品类）。
CASES = [
    {
        "q": "ginseng",
        "related": ["ginseng"],
        "note": "英文单词查询：不应返回 Astragalus / Ginger / Maca 这类只在 root/extract 上相同的产品",
    },
    {
        "q": "人参",
        "related": ["ginseng"],
        "note": "中文单词：应被翻译成 ginseng 后检索",
    },
    {
        "q": "pesticide residue",
        "related": ["pesticide", "residue"],
        "note": "服务类查询：应命中检测服务而不是随机产品",
    },
    {
        "q": "cinnamon",
        "related": ["cinnamon"],
        "note": "具体产品：应命中肉桂相关条目",
    },
    {
        "q": "green tea",
        "related": ["tea"],
        "note": "可能没有对应产品：用于观察零结果/低相关时的表现",
    },
]


def search(base: str, query: str, mode: str | None, top: int) -> dict:
    params = {"q": query, "size": str(top)}
    if mode:
        params["mode"] = mode
    url = f"{base.rstrip('/')}/api/search?{urllib.parse.urlencode(params)}"
    with urllib.request.urlopen(url, timeout=60) as response:
        return json.loads(response.read().decode())


def evaluate(base: str, top: int) -> None:
    print(f"base={base}  top={top}\n")
    for case in CASES:
        print(f"### {case['q']}  —— {case['note']}")
        for mode in ("strict", "balanced", "broad"):
            try:
                payload = search(base, case["q"], mode, top)
            except Exception as exc:  # noqa: BLE001 - probe should keep going
                print(f"  {mode:9s} ERROR {exc}")
                continue
            items = payload.get("items", [])
            related = case["related"]
            def is_on_topic(item: dict) -> bool:
                return any(needle in (item.get("title") or "").lower() for needle in related)

            on_topic = [item for item in items if is_on_topic(item)]
            top1_ok = bool(items) and is_on_topic(items[0])
            top3 = sum(1 for item in items[:3] if is_on_topic(item))
            off = [item.get("title", "")[:38] for item in items if item not in on_topic]
            precision = len(on_topic) / len(items) * 100 if items else 0.0
            print(
                f"  {mode:9s} total={payload.get('total', 0):4d} "
                f"top1={'✓' if top1_ok else '✗'} top3={top3}/3 "
                f"top{len(items)} 相关={len(on_topic):2d} ({precision:5.1f}%) "
                f"queryMode={payload.get('query', {}).get('mode')}"
            )
            if off:
                print(f"            无关: {', '.join(off[:4])}")
        print()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="https://search.kkynet.site")
    parser.add_argument("--top", type=int, default=10)
    args = parser.parse_args()
    evaluate(args.base, args.top)


if __name__ == "__main__":
    main()
