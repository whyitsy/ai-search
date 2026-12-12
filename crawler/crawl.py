"""Crawl the test site into JSONL snapshots.

Usage
-----
    python crawl.py products --max-pages 24
    python crawl.py details --categories single-herb --detail-limit 20
    python crawl.py pages --pages-limit 5
    python crawl.py all --max-pages 24

Design notes
------------
* One request at a time with a 1.2-2.0s gap.  The site is plain PHP with
  `Cache-Control: no-store`, so every request is real work for it.
* Output is newline-delimited JSON, one record per line, so an interrupted run
  can be inspected with `wc -l` and resumed.
* `--limit` style flags exist mainly for shallow test runs before the full one.
"""

from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

from fetch import Fetcher
from parsers import (
    clean,
    detect_category,
    discover_links,
    parse_content_page,
    parse_detail_page,
    parse_list_page,
    slug_from_url,
)

BASE_URL = "https://test-site.141154.cd-web.org"
DATA_DIR = Path(__file__).resolve().parent.parent / "data"

# The seven product families advertised in the site navigation.
CATEGORIES = {
    "single-herb": "Single Herb",
    "herbal-powder": "Herbal Powder",
    "high-purity-extract": "High Purity Extract",
    "standardized-extract": "Standardized Extract",
    "fruit-and-vegetable-powder": "Fruit and Vegetable Powder",
    "premium-spices": "Premium Spices",
    "herbs-standards": "Herbs Standards",
    "homology-of-medicine-and-food": "Homology of Medicine and Food",
    "chinese-herbal-medicine": "Chinese Herbal Medicine",
}

# Pages we never want as "content": item detail pages and the home page.
SKIP_PATH_MARKERS = ("-item-", "/inquiry.html", "/thanksgiving")

# Global-navigation pages that are not "content" for the search demo.
IGNORE_SLUGS = {
    "",
    "index",
    "home",
    "about-us",
    "services",
    "knowledge-center",
    "contact-us",
    "careers",
    "news",
    "faq",
    "privacy-policy",
    "terms-and-conditions",
    "sitemap",
    "search",
}


def now() -> str:
    return datetime.now(timezone.utc).replace(microsecond=0).isoformat()


def write_jsonl(path: Path, rows: list[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("a", encoding="utf-8") as handle:
        for row in rows:
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")


def read_jsonl(path: Path) -> list[dict]:
    if not path.exists():
        return []
    with path.open(encoding="utf-8") as handle:
        return [json.loads(line) for line in handle if line.strip()]


def cmd_products(fetcher: Fetcher, args: argparse.Namespace) -> None:
    out = DATA_DIR / "products.jsonl"
    only = {slug.strip() for slug in args.only.split(",") if slug.strip()}
    if only:
        # 增量补抓：保留已有记录，只追加指定品类
        existing = read_jsonl(out)
        seen = {row["id"] for row in existing}
    else:
        out.unlink(missing_ok=True)
        existing, seen = [], set()

    total = 0
    for slug, display in CATEGORIES.items():
        if only and slug not in only:
            continue
        first_url = f"{BASE_URL}/{slug}.html"
        try:
            html = fetcher.get(first_url)
        except RuntimeError as exc:
            print(f"[skip] {slug}: {exc}", file=sys.stderr)
            continue
        if not detect_category(html):
            print(f"[skip] {slug}: 不是产品分类页（无 pro-list）", file=sys.stderr)
            continue
        title, items, last_page = parse_list_page(html, BASE_URL)
        last_page = min(last_page, args.max_pages)
        rows = [item_row(item, title, slug) for item in items]
        for page in range(2, last_page + 1):
            html = fetcher.get(f"{first_url}?&page={page}")
            _, page_items, _ = parse_list_page(html, BASE_URL)
            rows.extend(item_row(item, title, slug) for item in page_items)
        rows = [row for row in rows if row["id"] not in seen]
        seen.update(row["id"] for row in rows)
        write_jsonl(out, rows)
        total += len(rows)
        print(f"[ok] {slug}: +{len(rows)} 条 / {last_page} 页")
    print(f"[done] products={total} → {out}")


def item_row(item: dict, category_title: str, category_slug: str) -> dict:
    return {
        "id": f"product-{slug_from_url(item['url'])}",
        "content_type": "product",
        "title": item["title"],
        "url": item["url"],
        "cat_no": item["cat_no"],
        "slug": slug_from_url(item["url"]),
        "product_category": category_title,
        "product_category_slug": category_slug,
        "fetched_at": now(),
    }


def cmd_details(fetcher: Fetcher, args: argparse.Namespace) -> None:
    products = read_jsonl(DATA_DIR / "products.jsonl")
    if not products:
        sys.exit("先跑 products 再跑 details")
    wanted = {c.strip() for c in args.categories.split(",") if c.strip()}
    targets = [p for p in products if not wanted or p["product_category_slug"] in wanted]
    if args.detail_limit:
        targets = targets[: args.detail_limit]

    out = DATA_DIR / "details.jsonl"
    done = {row["id"] for row in read_jsonl(out)}
    targets = [t for t in targets if t["id"] not in done]
    print(f"[info] 待抓详情 {len(targets)} 条")

    for index, product in enumerate(targets, 1):
        try:
            html = fetcher.get(product["url"])
        except RuntimeError as exc:
            print(f"[fail] {product['url']}: {exc}", file=sys.stderr)
            continue
        parsed = parse_detail_page(html, product["url"])
        fields = parsed["fields"]
        row = {
            "id": product["id"],
            "content_type": "product",
            "title": parsed["title"] or product["title"],
            "url": product["url"],
            "slug": product["slug"],
            "cat_no": product["cat_no"],
            "product_category": product["product_category"],
            "product_category_slug": product["product_category_slug"],
            "detail_category": fields.get("Category"),
            "characteristic": fields.get("Characteristic"),
            "synonyms": fields.get("Synonym"),
            "usage": fields.get("Use"),
            "how_to_prepare": fields.get("How to Prepare"),
            "weight": fields.get("Weight"),
            "description": fields.get("Description"),
            "body": parsed["body"],
            "fetched_at": now(),
        }
        write_jsonl(out, [row])
        if index % 20 == 0:
            print(f"[progress] {index}/{len(targets)}")
    print(f"[done] details → {out}")


def cmd_pages(fetcher: Fetcher, args: argparse.Namespace) -> None:
    # Two menus decide the content type: the services page and the knowledge
    # centre.  Anything else reached from the global nav is skipped.
    service_html = fetcher.get(f"{BASE_URL}/services.html")
    knowledge_html = fetcher.get(f"{BASE_URL}/knowledge-center.html")

    def keep(link: str, pool: set[str]) -> bool:
        slug = slug_from_url(link)
        if slug in IGNORE_SLUGS or slug in CATEGORIES:
            return False
        if any(marker in link for marker in SKIP_PATH_MARKERS):
            return False
        return link in pool

    service_pool = set(discover_links(service_html, BASE_URL))
    knowledge_pool = set(discover_links(knowledge_html, BASE_URL))

    links: list[tuple[str, str]] = []
    seen: set[str] = set()
    # 知识页优先：服务页的全局导航里也挂着物种页，先按知识归类，
    # 否则它们会被误标成 service，facet 上就分不出来了。
    for link in discover_links(knowledge_html, BASE_URL):
        if keep(link, knowledge_pool) and link not in seen:
            seen.add(link)
            links.append((link, "knowledge"))
    for link in discover_links(service_html, BASE_URL):
        if link in knowledge_pool:
            continue
        if keep(link, service_pool) and link not in seen:
            seen.add(link)
            links.append((link, "service"))

    if args.pages_limit:
        links = links[: args.pages_limit]
    print(f"[info] 待抓内容页 {len(links)} 个")

    out = DATA_DIR / "pages.jsonl"
    done = {row["id"] for row in read_jsonl(out)}
    for index, (link, content_type) in enumerate(links, 1):
        page_id = f"page-{slug_from_url(link)}"
        if page_id in done:
            continue
        html = fetcher.get(link)
        if detect_category(html):
            continue
        parsed = parse_content_page(html, link)
        row = {
            "id": page_id,
            "content_type": content_type,
            "title": parsed["title"],
            "url": link,
            "slug": slug_from_url(link),
            "body": parsed["body"],
            "fetched_at": now(),
        }
        write_jsonl(out, [row])
        if index % 20 == 0:
            print(f"[progress] {index}/{len(links)}")
    print(f"[done] pages → {out}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["products", "details", "pages", "all"])
    parser.add_argument("--max-pages", type=int, default=24, help="每个品类最多抓几页")
    parser.add_argument("--categories", default="", help="只抓这些品类的详情，逗号分隔")
    parser.add_argument("--detail-limit", type=int, default=0, help="详情最多抓几条（0=不限）")
    parser.add_argument("--pages-limit", type=int, default=0, help="内容页最多抓几个（0=不限）")
    parser.add_argument("--only", default="", help="products 模式只抓这些品类（逗号分隔，增量追加）")
    parser.add_argument("--min-delay", type=float, default=1.2)
    parser.add_argument("--max-delay", type=float, default=2.0)
    args = parser.parse_args()

    fetcher = Fetcher(min_delay=args.min_delay, max_delay=args.max_delay)
    if args.mode in ("products", "all"):
        cmd_products(fetcher, args)
    if args.mode in ("details", "all"):
        cmd_details(fetcher, args)
    if args.mode in ("pages", "all"):
        cmd_pages(fetcher, args)
    print(f"[summary] {fetcher.summary()}")


if __name__ == "__main__":
    main()
