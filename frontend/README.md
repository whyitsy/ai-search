# AI Search frontend

Vue 3 + Vite + TypeScript frontend for the AI search demo. It implements the interface in
[`../docs/04-接口契约.md`](../docs/04-接口契约.md): result cards, live facets, a streamed AI
overview with clickable citations, and a three-round follow-up drawer.

## Screenshots (mock mode, generated locally)

![Home](docs/screenshots/home.png)
![Search results with AI overview](docs/screenshots/results.png)
![Follow-up drawer](docs/screenshots/followup.png)

More: [result cards](docs/screenshots/results-cards.png) ·
[mobile facets](docs/screenshots/mobile-facets.png) ·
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
| `/search?q=...` | Results: facets, AI overview, cards, load more, follow-up drawer |
| `/embed` | Header-free search + results for iframes |

Search state lives in the URL: `q`, `content_type`, `product_category`, `detail_category`,
and `characteristic` are all shareable. Selecting a facet issues a new SPA request and
rewrites the URL without a page reload.

## Mock mode

`VITE_USE_MOCK=1` uses `src/api/mock/`:

- ~58 curated records (products, services, knowledge) with category/characteristic facets
- a small query rewrite dictionary (Chinese → English) so “人参 检测” returns English records
- streamed overview and follow-up answers chunk by chunk over a simulated SSE connection
- `?mockAi=error` on `/search` or `/embed` forces the AI fallback (“AI 概览暂不可用”) to
  verify that the result list stays available

Useful queries: `Panax ginseng`, `pesticide residue testing`, `cinnamon`, `人参 检测`,
`SHB-001`. Follow-up limits reset when a new search starts (“开启新会话”).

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
results, all synced to the iframe URL (`/embed?q=...`).

## Project structure

```text
frontend/
├── public/widget.js              # IIFE embed button + full-screen layer
├── src/
│   ├── api/                      # contract types, client, SSE transports, mock backend
│   ├── components/               # SearchBar, AiOverview, FacetPanel, ResultCard, drawers…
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
