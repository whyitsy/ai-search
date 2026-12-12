"""HTML -> structured records for the test site.

Three page shapes exist:
  * category listing  (`div.pro-list` cards + pagination)
  * product detail    (`div.proinfo` label/value rows)
  * content page      (services / knowledge articles, free text)

Every parser is total: it returns whatever it can and never raises on a
missing optional block, because a half-broken page must not abort a crawl.
"""

from __future__ import annotations

import re
from urllib.parse import urljoin, urlparse

from bs4 import BeautifulSoup

_WS = re.compile(r"\s+")


def clean(text: str | None) -> str:
    return _WS.sub(" ", (text or "")).strip()


def slug_from_url(url: str) -> str:
    path = urlparse(url).path
    return path.rsplit("/", 1)[-1].replace(".html", "")


def parse_list_page(html: str, base_url: str) -> tuple[str, list[dict], int]:
    """Return (category title, items, last page number)."""
    soup = BeautifulSoup(html, "lxml")
    title = clean(soup.h1.get_text(" ")) if soup.h1 else clean(soup.title.get_text(" ") if soup.title else "")

    items: list[dict] = []
    for block in soup.select("div.pro-list"):
        link = block.select_one("a.pro-name")
        if not link or not link.get("href"):
            continue
        cat_no = None
        bold = block.find("b")
        if bold:
            # The value is a sibling text node, not a child of <b>:
            #   <b>Cat.No.: </b>SHB-001
            holder_text = clean(bold.parent.get_text(" ")) if bold.parent else ""
            cat_no = holder_text.split(":", 1)[-1].strip() or None
        items.append(
            {
                "title": clean(link.get_text(" ")),
                "url": urljoin(base_url, link["href"]),
                "cat_no": cat_no,
            }
        )

    last_page = 1
    for anchor in soup.select("div.pagenav a[href*='page=']"):
        text = clean(anchor.get_text(" "))
        match = re.search(r"page=(\d+)", anchor["href"])
        if text.isdigit():
            last_page = max(last_page, int(text))
        elif match:
            last_page = max(last_page, int(match.group(1)))
    return title, items, last_page


def parse_detail_page(html: str, base_url: str) -> dict:
    """Map `div.proinfo` label/value rows into a dict of attribute -> value."""
    soup = BeautifulSoup(html, "lxml")
    fields: dict[str, str] = {}
    for row in soup.select("div.proinfo div.row"):
        label_tag = row.find("b")
        if not label_tag:
            continue
        label = clean(label_tag.get_text(" ")).rstrip(":").strip()
        columns = row.find_all("div", recursive=False)
        value = clean(columns[-1].get_text(" ")) if len(columns) >= 2 else ""
        if label and value:
            fields[label] = value
    title = clean(soup.h1.get_text(" ")) if soup.h1 else ""

    # Fallback description: the last proinfo row is usually "Description".
    body_parts = [title] + [f"{k}: {v}" for k, v in fields.items()]
    return {
        "title": title,
        "fields": fields,
        "body": clean(" ".join(body_parts)),
        "source_url": base_url,
    }


def parse_content_page(html: str, base_url: str) -> dict:
    """Extract the densest paragraph block from a service / knowledge article."""
    soup = BeautifulSoup(html, "lxml")
    for tag in soup.select(
        "script, style, nav, header, footer, .header, .foot, .footer, .nav, "
        ".menu, .breadcrumb, .top, .foot-one, .foot-two, .copy"
    ):
        tag.decompose()

    title = ""
    if soup.h1:
        title = clean(soup.h1.get_text(" "))
    elif soup.title:
        title = clean(soup.title.get_text(" "))

    headings = [clean(h.get_text(" ")) for h in soup.select("h2, h3")][:8]

    best_text = ""
    for container in soup.find_all(["div", "section", "article"]):
        paragraphs = container.find_all("p", recursive=False)
        if len(paragraphs) < 2:
            paragraphs = container.find_all("p")
        if len(paragraphs) < 2:
            continue
        text = clean(" ".join(p.get_text(" ") for p in paragraphs))
        if len(text) > len(best_text):
            best_text = text

    if not best_text:
        best_text = clean(soup.get_text(" "))

    body = clean(" ".join([title] + headings + [best_text]))
    return {"title": title, "headings": headings, "body": body, "source_url": base_url}


def discover_links(html: str, base_url: str, same_host_only: bool = True) -> list[str]:
    """All distinct in-site .html links, in document order."""
    soup = BeautifulSoup(html, "lxml")
    host = urlparse(base_url).netloc
    seen: set[str] = set()
    out: list[str] = []
    for anchor in soup.find_all("a", href=True):
        href = anchor["href"].strip()
        if not href or href.startswith(("#", "javascript:", "mailto:")):
            continue
        absolute = urljoin(base_url, href)
        parsed = urlparse(absolute)
        if same_host_only and parsed.netloc != host:
            continue
        if not parsed.path.endswith(".html") and parsed.path not in ("", "/"):
            continue
        absolute = absolute.split("#")[0]
        if absolute in seen:
            continue
        seen.add(absolute)
        out.append(absolute)
    return out


def detect_category(html: str) -> bool:
    """A page is a product category page iff it renders product cards."""
    return 'class="pro-list"' in html
