# AI Search frontend

Vue 3 + Vite + TypeScript frontend for the AI search demo. It implements the search API
described in [`../docs/01-设计思路.md`](../docs/01-设计思路.md): result cards, live facets,
a streamed AI overview with clickable citations, and a three-round inline follow-up panel.

## Screenshots (mock mode, generated locally)

![Home](docs/screenshots/home.png)
![Search results with AI overview](docs/screenshots/results.png)
![Follow-up panel](docs/screenshots/followup.png)

More: [result cards](docs/screenshots/results-cards.png) ·
[mobile facets](docs/screenshots/mobile-facets.png) ·
[zero results](docs/screenshots/zero-result.png) ·
[AI fallback](docs/screenshots/ai-fallback.png) ·
[widget overlay](docs/screenshots/widget.png)

## Quick start

```bash
npm install

# Mock mode: local data + simulated SSE, no backend needed
VITE_USE_MOCK=1 npm run dev

# Real backend (Vite proxies /api to the local API on port 18080)
npm run dev

# Production build (TypeScript check included)
npm run build
```

The default dev URL is `http://localhost:5173`. In production the app calls relative
`/api/...` URLs; no API origin is hard-coded. `VITE_API_BASE` optionally prefixes `/api`
when the frontend and API live on different origins.

> The dev proxy is pinned to `http://127.0.0.1:18080`. Production builds always call
> relative `/api/...` URLs, which nginx reverse-proxies to the API container.

### Environment

| Variable | Default | Purpose |
|---|---|---|
| `VITE_USE_MOCK` | `0` | `1` serves local mock data and mock SSE streams |
| `VITE_API_BASE` | empty | Optional API origin prefix, e.g. `https://search.example.com` |

## Routes

| Route | Description |
|---|---|
| `/` | Search home: hero, search box, three example queries, collections |
| `/search?q=...` | Results: facets, AI overview, cards, load more, follow-up panel |
| `/embed` | Header-free search + results for iframes |

Search state lives in the URL: `q`, `mode`, `content_type`, `product_category`,
`detail_category`, and `characteristic` are all shareable. Selecting a facet or changing
the strictness issues a new SPA request and rewrites the URL without a page reload.

## Retrieval modes

Results show a 严格 / 标准 / 宽松 segmented control next to the 核心词 / 扩展词 chips.
`mode` is synced with the URL; a missing `mode` means 标准 (`balanced`), never 严格.

| Mode | Label | Toggle hint |
|---|---|---|
| `strict` | 严格 | 只返回同时命中全部核心词的结果 |
| `balanced` | 标准 | 命中任一核心词即可，允许拼写容错 |
| `broad` | 宽松 | 核心词与扩展词任意命中，召回最多 |

Core and expansion terms come from `query.core` / `query.expansions` in the search
response. If an older response only has `keywords`, the UI falls back to showing that list.
Zero-result searches do not open the AI overview stream; the empty state offers
「用宽松模式再试一次」, which changes only `mode` and keeps `q` and facet filters intact.

## Mock mode

`VITE_USE_MOCK=1` uses `src/api/mock/`:

- ~58 curated records (products, services, knowledge) with category/characteristic facets
- a small query rewrite dictionary (Chinese → English) so “人参 检测” returns English records
- per-mode retrieval (`strict` ANDs all core terms, `balanced` needs any core term,
  `broad` also allows expansion terms) and core/expansion fields in the response
- streamed overview and follow-up answers chunk by chunk over a simulated SSE connection
- `?mockAi=error` on `/search` or `/embed` forces the AI fallback (“AI 概览暂不可用”) to
  verify that the result list stays available

Useful queries: `Panax ginseng`, `pesticide residue testing`, `cinnamon`, `人参 检测`,
`SHB-001`. Follow-up limits reset when a new search starts (“开启新会话”).

Mock mode demonstration of the three tiers (totals from the same query):

| Query | 严格 | 标准 | 宽松 |
|---|---|---|---|
| `ginseng testing` | 1 | 23 | 33 |
| `pesticide residue testing` | 4 | 20 | 32 |
| `人参 检测` | 1 | 23 | 29 |

Open `/search?q=ginseng%20cinnamon&mode=strict` to see the zero-result state and its
「用宽松模式再试一次」 action.

## API layer

| File | Responsibility |
|---|---|
| `src/api/types.ts` | Wire types mirroring the contract exactly (camelCase response fields) |
| `src/api/client.ts` | `search`, `suggest`, `overview`, `followUp`; mock switch; abort support |
| `src/api/sse.ts` | GET `EventSource` client + POST `fetch`/`ReadableStream` SSE parser |
| `src/api/mock*.ts` | Deterministic mock search, facets, SSE chunks |

The overview SSE stream is consumed with `EventSource`; follow-up is a POST whose
`ReadableStream` is parsed frame by frame. A stream `error` followed by
`done{fallback:true}` only marks the AI panel as unavailable — the result list remains.

## Embedding

### Script widget (button + full-screen search layer)

```html
<div id="ai-search"></div>
<script src="https://search.example.com/widget.js" data-target="#ai-search"></script>
<!-- Clicking "Ask AI Search" opens a full-screen layer pointing at /search. -->
```

The script is a self-contained IIFE (`public/widget.js`). Optional attributes:
`data-label="Ask AI Search"`, `data-target="#ai-search"`. It also exposes
`window.AiSearchWidget.open()` / `close()`.

### Direct iframe

```html
<iframe src="https://search.example.com/embed" style="width:100%;height:720px;border:0"
        title="AI Search"></iframe>
```

`/embed` has no site navigation or footer; it renders only the search bar, AI overview and
results, all synced to the iframe URL (`/embed?q=...&mode=...`).

## Project structure

```text
frontend/
├── public/widget.js              # IIFE embed button + full-screen layer
├── src/
│   ├── api/                      # contract types, client, SSE transports, mock backend
│   ├── components/               # SearchBar, AiOverview, QueryTerms, ModeSwitch, ResultCard…
│   ├── composables/              # AI overview SSE state, follow-up turns, URL sync
│   ├── router/index.ts
│   ├── stores/search.ts          # Pinia search state (pagination, aborts, stale guards)
│   ├── styles/                   # brand tokens (sampled from the test site) + reset
│   ├── utils/                    # safe Markdown, highlight sanitizer, scroll lock
│   └── views/                    # HomeView, SearchView, EmbedView
├── index.html
├── vite.config.ts                # /api proxy → 127.0.0.1:18080
└── tsconfig.json
```

No UI component library is used. All styling is scoped CSS on top of a small token layer.
The Chinese UI strings use a tiny bundled Noto Sans SC subset (`src/assets/fonts/`, SIL OFL
1.1) so they render even on machines without a CJK system font.

## Notes / not verified here

- Real backend integration is not exercised in this repository snapshot; mock mode covers
  the search → overview → follow-up flow. SSE framing follows the documented contract.
- Production deployment (nginx upstream routing) is out of scope for this frontend.
