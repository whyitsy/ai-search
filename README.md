# AI 搜索助理

给一个英文中药材外贸站（测试站点）做的检索增强搜索：**抓取真实数据 → 自建 Elasticsearch 索引 →
关键词检索 + 分面 + 高亮 → 结果上方带引用的 AI 概览，可追问。**

- **在线 Demo**：<https://search.kkynet.site>
- **技术栈**：Python 抓取 / 腾讯云 ES Serverless / ASP.NET Core .NET 10 / Vue 3 + Vite / Docker Compose
- **参考交互**：<https://www.ptglab.com/results?q=cd>（借鉴体验，不照搬字段）

![首页](assets/screenshots/live-home.png)

![英文检索：AI 概览 + 引用 + 分面 + 高亮](assets/screenshots/live-results-en.png)

![中文提问：自动翻译成英文关键词后检索](assets/screenshots/live-results-zh.png)

---

## 3 分钟体验

1. 输入 `ginseng`：结果上方先出 **AI 概览**，每句带 `[1][2]`，点编号跳到对应卡片并高亮。
2. 左栏 **分面**：按内容类型 / 产品品类 / 详情分类 / 特性收窄。
3. 结果上方的 **核心词 / 扩展词**：核心词决定召回，扩展词只加分——这就是"为什么召回这些"。
4. **严格 / 标准 / 宽松** 三档：搜 `ginseng` 时严格 5 条、宽松 50+ 条，差异一眼可见。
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

## 技术选型

| 层 | 选型 | 理由 | 代价 |
|---|---|---|---|
| 抓取 | Python（requests + BeautifulSoup） | 单线程 + 1.2–2s 间隔，对 PHP 站最温和 | 全量约 25 分钟 |
| 检索 | 腾讯云 ES Serverless 7.10.1 | 免运维、按量计费 | 数据面仅内网、URI 白名单、索引不能代码建 |
| 管道 | Logstash 7.10.1 | ELK 的 L 段，可重放 | 必须放在同 VPC 的机器上 |
| 后端 | ASP.NET Core .NET 10 + Elasticsearch.Net 7.17 | 与岗位技术栈一致 | SSE 与 7.x 客户端需自己处理 |
| LLM | `deepseek-flash`（关 thinking） | 便宜、中文好 | 无官方 .NET SDK |
| 前端 | Vue 3 + Vite + TS | 与岗位技术栈一致 | 不引 UI 库，样式自己写 |
| 部署 | Docker Compose + Caddy | 单机四容器、自动 HTTPS | 国内拉镜像慢，准备了离线路径 |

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
| [设计思路](docs/05-设计思路.md) | 需求分析、站点与内容建模、产品与技术架构、检索编排、代码组织、复盘 |
| [AI 工具使用情况](docs/06-AI工具使用情况.md) | AI 在各环节的产出与人的验证、三个反例、人的判断 |
| [问题与解决方案](docs/07-问题与解决方案.md) | 15 个代表性问题（现象/根因/处理）与共性教训 |
| [ADR-0001](docs/adr/0001-用云上ES-Serverless而非自建ELK.md) | 为什么用云上 ES 而不是自建 ELK |
| [ADR-0002](docs/adr/0002-检索走BM25加LLM查询理解而非向量.md) | 为什么不做向量检索 |

---

## 踩过的坑（摘要，完整版见 docs/07）

| 现象 | 原因 | 处理 |
|---|---|---|
| 搜 `ginseng` 混进 Ginger/Maca Root Extract | 通用词被当同义词 + `operator: or` 铺开 | 核心词/扩展词分离、通用词黑名单、三档严格度 |
| 同一查询两次结果条数不同 | 查询理解每次都重新调模型 | 按归一化查询缓存 10 分钟 |
| 搜货号 `hbp-010` 找不到产品 | `cat_no` 没进检索字段，且 keyword 大小写敏感 | 识别货号形态 → `term cat_no`（case-insensitive）+ 严格文本兜底 |
| 搜 `ginseng` 只出 4 个产品（实际 7 个） | 导航有 9 个品类，第一版只抓了 7 个 | 补抓漏掉的两个品类并增量灌入 |
| `PUT /索引` 报 not supported | 数据面只放行写/查 URI | 索引由控制台创建，代码只写不建 |
| 聚合报 text field 不支持 | 控制台 JSON 框是"数据样例"不是 mapping | 按字段表手填 text/keyword |
| 写入 400 缺 `@timestamp` | 索引是 data stream，时间字段强制 | 文档统一补 `@timestamp` |
| 重复导入 409 | `_bulk` 只能 `create` | 版本化索引 + 全量重灌 |
| Logstash 连不上 | 默认补 `:9200`，端点走 443 | `hosts => ["https://...:443"]` |
| 容器健康但 compose 判 unhealthy | healthcheck 用了 curl，离线镜像没有 | 改 `bash /dev/tcp` 探活 |

---

## 已知限制

- 数据是抓取快照，不跟随源站更新；重灌即可刷新（索引版本化 runbook 见 `deploy/README.md`）。
- 索引结构不可原地修改，字段变更走新版本索引。
- 中文检索依赖 LLM 翻译/扩词；LLM 不可用时降级为英文原词检索。
- 只支持 3 轮追问；不含价格、购物车等交易功能。
