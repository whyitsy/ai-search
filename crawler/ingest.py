"""Load the crawled JSONL snapshots into Elasticsearch Serverless.

The platform only allows `_bulk` with `create` actions, so this script is
idempotent in the "already there" sense: duplicate `_id`s come back as HTTP 409
and are counted, not retried.

Usage:
    python ingest.py --index herb-products-v1-hx73jinw
    python ingest.py --index ... --dry-run
"""

from __future__ import annotations

import argparse
import base64
import json
import os
import ssl
import sys
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

DATA = Path(__file__).resolve().parent.parent / "data"
BATCH = 400

FIELDS = (
    "title",
    "body",
    "cat_no",
    "slug",
    "url",
    "content_type",
    "product_category",
    "detail_category",
    "characteristic",
    "synonyms",
    "usage",
    "how_to_prepare",
    "weight",
)


def load_records() -> list[dict]:
    merged = DATA / "items.jsonl"
    if merged.exists():
        with merged.open(encoding="utf-8") as handle:
            return [json.loads(line) for line in handle if line.strip()]

    records: dict[str, dict] = {}
    for name in ("products.jsonl", "details.jsonl", "pages.jsonl"):
        path = DATA / name
        if not path.exists():
            continue
        with path.open(encoding="utf-8") as handle:
            for line in handle:
                if not line.strip():
                    continue
                row = json.loads(line)
                # details.jsonl is richer than products.jsonl: same id wins.
                records[row["id"]] = row
    return list(records.values())


def to_document(row: dict) -> dict:
    stamp = row.get("fetched_at") or datetime.now(timezone.utc).replace(microsecond=0).isoformat()
    doc = {"@timestamp": row.get("@timestamp") or stamp}
    for field in FIELDS:
        value = row.get(field)
        if value:
            doc[field] = value
    # A product without a detail page still needs searchable text.
    if "body" not in doc:
        doc["body"] = " ".join(filter(None, [doc.get("title"), doc.get("cat_no")]))
    return doc


def bulk(url: str, auth: str, index: str, rows: list[dict]) -> tuple[int, int, int]:
    lines: list[str] = []
    for row in rows:
        lines.append(json.dumps({"create": {"_index": index, "_id": row["id"]}}))
        lines.append(json.dumps(to_document(row), ensure_ascii=False))
    payload = ("\n".join(lines) + "\n").encode("utf-8")

    request = urllib.request.Request(
        f"{url}/_bulk?refresh=false",
        data=payload,
        method="PUT",
        headers={
            "Content-Type": "application/x-ndjson",
            "Authorization": auth,
        },
    )
    context = ssl.create_default_context()
    context.check_hostname = False
    context.verify_mode = ssl.CERT_NONE
    try:
        with urllib.request.urlopen(request, context=context, timeout=120) as response:
            body = json.loads(response.read().decode())
    except urllib.error.HTTPError as exc:
        raise SystemExit(f"bulk failed: {exc.code} {exc.read().decode()[:500]}") from exc

    ok = failed = conflicts = 0
    for item in body.get("items", []):
        meta = item.get("create", {})
        status = meta.get("status")
        if status in (200, 201):
            ok += 1
        elif status == 409:
            conflicts += 1
        else:
            failed += 1
            if failed <= 3:
                print("  !", meta.get("error"), file=sys.stderr)
    return ok, conflicts, failed


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--url", default=os.environ.get("ES_URL", ""))
    parser.add_argument("--index", default=os.environ.get("ES_INDEX", ""))
    parser.add_argument("--user", default=os.environ.get("ES_USER", "elastic"))
    parser.add_argument("--password", default=os.environ.get("ES_PASSWORD", ""))
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--limit", type=int, default=0)
    args = parser.parse_args()

    if not args.index:
        sys.exit("需要 --index")
    rows = load_records()
    if args.limit:
        rows = rows[: args.limit]
    if not rows:
        sys.exit("data/ 下没有可导入的记录，先跑 crawler")

    counts: dict[str, int] = {}
    for row in rows:
        counts[row["content_type"]] = counts.get(row["content_type"], 0) + 1
    print(f"[info] records={len(rows)} types={counts}")
    print(f"[info] sample={json.dumps(to_document(rows[0]), ensure_ascii=False)[:200]}")

    if args.dry_run:
        return
    if not args.url or not args.password:
        sys.exit("需要 --url 与 --password（或用环境变量 ES_URL / ES_PASSWORD）")

    auth = "Basic " + base64.b64encode(f"{args.user}:{args.password}".encode()).decode()
    ok = conflicts = failed = 0
    for start in range(0, len(rows), BATCH):
        chunk = rows[start : start + BATCH]
        batch_ok, batch_conflicts, batch_failed = bulk(args.url, auth, args.index, chunk)
        ok += batch_ok
        conflicts += batch_conflicts
        failed += batch_failed
        print(f"[batch] {start + len(chunk)}/{len(rows)} ok={ok} conflicts={conflicts} failed={failed}")
    print(f"[done] ok={ok} conflicts={conflicts} failed={failed}")


if __name__ == "__main__":
    main()
