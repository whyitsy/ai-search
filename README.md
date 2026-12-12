# AI 搜索助理

给一个英文中药材外贸站（测试站点）做的检索增强搜索：**抓取真实数据 → 自建 Elasticsearch 索引 →
关键词检索 + 分面 + 高亮 → 结果上方带引用的 AI 概览，可追问。**

- **在线 Demo**：<https://search.kkynet.site>
- **技术栈**：Python 抓取 / 腾讯云 ES Serverless / ASP.NET Core .NET 10 / Vue 3 + Vite / Docker Compose
- **参考交互**：<https://www.ptglab.com/results?q=cd>（借鉴体验）

![首页](assets/screenshots/live-home.png)

![英文检索：AI 概览 + 引用 + 分面 + 高亮](assets/screenshots/live-results-en.png)

![中文提问：自动翻译成英文关键词后检索](assets/screenshots/live-results-zh.png)

---

## 体验

1. 输入 `ginseng`：结果上方先出 **AI 概览**，每句带 `[1][2]`，点编号跳到对应卡片并高亮。
2. 左栏 **分面**：按内容类型 / 产品品类 / 详情分类 / 特性过滤，对应的AI总结随着变化。
3. 结果上方的 **核心词 / 扩展词**：核心词决定召回，扩展词进行宽松匹配。
4. **严格 / 标准 / 宽松** 三档：搜 `ginseng` 时严格 7 条、宽松 50+ 条。
5. 点 **Ask a follow-up**：在概览下方原地展开对话，最多 3 轮，复用本次结果。
6. 换个中文问法 `人参 检测`：关键词自动翻译成英文再检索。

---

## 架构

```
浏览器 ──443──▶ Caddy ──▶ Nginx（静态 + /api 反代）──▶ ASP.NET Core API
                                                        │
                                        ┌───────────────┴───────────────┐
                                        ▼                               ▼
                                DeepSeek API（理解/摘要）      腾讯云 ES Serverless（VPC 内网）
                                                                        ▲
                                                   Logstash（一次性灌数，同 VPC）
```

数据链路（离线、可重放）：

```
测试站点 ──低频抓取(~860 请求)──▶ data/*.jsonl ──merge──▶ items.jsonl(785) ──Logstash──▶ ES
```

---

## 仓库结构

```
ai-search/
├── crawler/    抓取、解析、合并、灌数（Python）
├── backend/    ASP.NET Core：Endpoints / Services / Clients / Models / Options
├── frontend/   Vue 3：views / components / composables / stores / api
├── deploy/     Compose / Nginx / Caddy / Logstash / 运维手册
├── tools/      quality_check.py（检索质量对比脚本）
└── docs/       设计思路 / AI 使用 / 问题与方案 / ADR
```

---

## 本地运行

```bash
# 数据（只需一次）
cd crawler && pip install -r requirements.txt
python crawl.py all --max-pages 24 --categories single-herb,high-purity-extract
python merge.py

# 后端（.NET 10，本地默认 18080）
cd ../backend && dotnet run --project AiSearch.Api

# 前端（无后端时用 mock）
cd ../frontend && npm install
VITE_USE_MOCK=1 npm run dev    # mock 全链路
npm run dev                    # 联调，/api 代理到 127.0.0.1:18080
```

配置见 `deploy/.env.example`，**任何凭据都不入库**。

---

## 文档

| 文档 | 内容 |
|---|---|
| [设计思路](docs/01-设计思路.md) | 需求分析、站点与内容建模、产品与技术架构、检索编排、代码组织、复盘 |
| [AI 工具使用情况](docs/02-AI工具使用情况.md) | AI 在各环节的产出 |
| [问题与解决方案](docs/03-问题与解决方案.md) | 15 个代表性问题（现象/根因/处理）与共性教训 |
| [ADR-0001](docs/adr/0001-用云上ES-Serverless而非自建ELK.md) | 为什么用云上 ES 而不是自建 ELK |
| [ADR-0002](docs/adr/0002-检索走BM25加LLM查询理解而非向量.md) | 为什么不做向量检索 |
