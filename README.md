# AI 搜索助理 — 为测试站点做的检索增强搜索

> 给 `test-site.141154.cd-web.org`（英文中药材/植物提取物外贸站）做的一个 AI 搜索：
> 抓取真实站点数据 → 自建 Elasticsearch 索引 → 关键词检索 + 分面 + 高亮 →
> 结果上方一段**带引用**的 AI 概览，可追问。

- **在线 Demo**：<https://search.kkynet.site>（部署在上海 CVM，与 ES 同 VPC；Let's Encrypt 证书）
- **参考交互**：`https://www.ptglab.com/results?q=cd`（搜索即对话、结果上方 AI 概览、左栏分面）
- **源码**：本仓库；`docs/` 下有任务拆解、实施计划与 3 篇 ADR

![首页](assets/screenshots/live-home.png)

![英文检索结果：AI 概览 + 引用 + 分面 + 高亮](assets/screenshots/live-results-en.png)

![中文提问：自动改写成英文关键词后检索](assets/screenshots/live-results-zh.png)

---

## 3 分钟体验动线

1. 打开 Demo → 直接输入 `ginseng`（英文）或 `人参 检测`（中文）→ 回车。
2. 看结果左栏分面：按「内容类型 / 产品品类 / 详情分类 / 特性」收窄。
3. 看结果上方的 **AI 概览**：逐字生成，每句话后面有 `[1]` `[2]`，点一下会跳到对应结果并高亮。
4. 在概览下方点「追问」，问一句 `这些有检测服务吗？`，最多 3 轮。
5. 结果顶部会分开显示 **核心词**（主色胶囊）与 **扩展词**（浅色胶囊）——前者决定召回，后者只加分，
   这就是"为什么召回这些"的答案。
6. 结果区上方有 **严格 / 标准 / 宽松** 三档切换：严格=核心词全部命中，宽松=扩展词也参与召回。
   搜 `ginseng` 时三档的条数差异最能说明问题（严格几条 vs 宽松几十条）。

---

## 架构

```
                  ┌──────────────────────── 上海 CVM（与 ES 同 VPC）────────────────────────┐
 浏览器 ──443──▶  │ caddy ─▶ web(Nginx: 静态 + /api 反代) ─▶ api(.NET 10, 只读 ES)            │
                  │                                   │            │                        │
                  │                                   │            ├─▶ DeepSeek API（查询理解/摘要）
                  │                                   │            └─▶ ES Serverless（内网地址）
                  │                                   └─ logstash（profile=ingest，一次性灌数）│
                  └──────────────────────────────────────────────────────────────────────────┘
```

数据链路（离线）：

```
测试站点 ──低频抓取──▶ data/*.jsonl ──merge──▶ data/items.jsonl ──Logstash 或 ingest.py──▶ ES
```

---

## 技术栈与选型

| 层 | 选型 | 为什么 |
|---|---|---|
| 抓取 | Python 3.12（requests + BeautifulSoup） | 单线程 + 1.2–2s 间隔，对 PHP 站最温和 |
| 检索 | 腾讯云 Elasticsearch Serverless 7.10.1 | Serverless 免运维、按量计费 |
| 管道 | Logstash 7.10.1（file → json → ES） | ELK 的 L 段，可重放；不可用时降级为 `ingest.py` |
| 后端 | ASP.NET Core .NET 10 + Elasticsearch.Net 7.17 | 与岗位技术栈一致；7.x 客户端对接 7.10 集群 |
| LLM | `deepseek-flash`（关 thinking） | 便宜、中文好；两次调用：查询理解 + 流式摘要 |
| 前端 | Vue 3 + Vite + TypeScript | 原生 CSS 变量，不引 UI 库 |
| 部署 | Docker Compose（caddy / web / api / logstash） | 单机、四个容器、演示期够用 |

取舍细节见 [ADR-0001](docs/adr/0001-用云上ES-Serverless而非自建ELK.md)、[ADR-0002](docs/adr/0002-检索走BM25加LLM查询理解而非向量.md)。

---

## 目录结构

```
ai-search/
├── crawler/          # 抓取、解析、合并、灌数（Python）
├── backend/          # ASP.NET Core API（搜索、SSE 概览、追问）
├── frontend/         # Vue 3 前端（搜索页、facet、AI 概览、嵌入页）
├── deploy/           # docker-compose / nginx / caddy / logstash / 运维手册
├── data/             # 抓取快照（不入库，可重放）
└── docs/             # 接口契约、任务拆解、ADR
```

## 文档索引

| 文档 | 内容 |
|---|---|
| [05-设计思路](docs/05-设计思路.md) | 需求分析（must/nice）、两个站点分析、内容建模、产品与技术架构、检索编排、代码组织、部署、复盘 |
| [06-AI工具使用情况](docs/06-AI工具使用情况.md) | AI 在各环节的利用、三个"帮倒忙"案例、人的判断、协作方法 |
| [07-问题与解决方案](docs/07-问题与解决方案.md) | 35 个问题按阶段归类：现象 / 根因 / 处理 / 证据 |
| [02-任务理解与拆解](docs/02-任务理解与拆解.md) | 任务书逐条映射、验收拆解、范围边界、风险登记 |
| [03-实施计划](docs/03-实施计划.md) | M0–M6 阶段、验收命令、依赖与阻塞 |
| [04-接口契约](docs/04-接口契约.md) | 前后端字段、SSE 事件、错误码、ES 查询骨架 |
| [ADR-0001~0003](docs/adr/) | 为什么用云上 ES / 为什么不做向量 / 为什么独立站+嵌入 |

---

## 本地开发

```bash
# 1) 数据（只需一次）
cd crawler && python3 -m venv .venv && . .venv/bin/activate && pip install -r requirements.txt
python crawl.py all --max-pages 24 --categories single-herb,high-purity-extract
python merge.py

# 2) 后端（需要 .NET 10 SDK）
cd ../backend && dotnet run --project AiSearch.Api

# 3) 前端（没有后端时用 mock）
cd ../frontend && npm install
VITE_USE_MOCK=1 npm run dev     # mock 模式，全链路可点
npm run dev                     # 联调模式，/api 代理到 127.0.0.1:8080
```

配置项见 `deploy/.env.example`；**任何凭据都不入仓库**。

---

## AI 工具使用说明

「用 AI 写代码」这件事本身没有说服力，有说服力的是**怎么控制 AI 的输出质量**。这个项目把 AI 放在四个位置，每个位置都有对应的验证手段：

| 位置 | AI 做什么 | 人做什么 | 证据 |
|---|---|---|---|
| 事实调研 | 查官方文档、列限制、给链接 | 要求每条带 URL 并标注 `[已实测]`/`[未查到]` | `docs/01-外部依赖事实.md` |
| 代码实现 | 按接口契约写前后端 | 先定死契约与写作用域，再并行开工 | `docs/04-接口契约.md`、29 个后端单测 |
| 验证 | 跑 build/test/curl，贴原始输出 | 自己再复跑一遍，不采信"已完成" | `dotnet test` 29/29、线上 curl 记录 |
| 文档 | 把决策与踩坑即时落盘 | 判断哪条值得写、怎么写才不失真 | 3 篇 ADR + 下方坑表 |

### 三个「AI 反而帮倒忙」的时刻

1. **建索引**：AI 让在控制台 JSON 框里贴 mapping，结果那个框要的是「数据样例」，字段被动态映射成 `text`，聚合直接报错。
   → 教训：**表单语义必须实测**，不能拿文档推断代替验证。
2. **Logstash 写入**：生成的 pipeline 没写端口，Logstash 默认补 `:9200`，而腾讯云端点走 443，一直连接超时。
   → 教训：**默认值是最容易埋雷的地方**，必须在真实端点上跑通。
3. **镜像构建**：AI 给的多阶段 Dockerfile 没问题，但国内拉 `mcr.microsoft.com` 的 SDK 镜像 10 分钟只到 30MB。
   → 教训：把**网络环境**当成一等设计约束，准备离线路径（`deploy/*.prebuilt.Dockerfile`）。

### AI 用得最值的三处

- **平台约束调研**：半小时摸清 ES Serverless 的 URI 白名单、data stream 只能追加、`@timestamp` 强制，
  避免了「代码写完才发现索引建不了」的返工。
- **提示词硬约束**：实测发现模型会把「人参 检测」抽成中文词，而索引是英文语料；
  在 system prompt 里硬性要求英文 + 词形变化后，一次修复。
- **并行实现**：前后端两个执行者按同一份契约同时开工，写作用域不重叠，合并时零冲突。

### 人的判断（AI 不替你做决定的部分）

选 Serverless 而不是自建 ELK、放弃向量检索、做独立站而不改客户 WordPress、
索引版本化重建——这四个决定都在 ADR 里，理由与代价都写明了。

---

## 遇到的问题与解决（摘要）

| 现象 | 原因 | 解决 |
|---|---|---|
| `PUT /索引` 返回 `Serverless index does not support uri` | 数据面是 URI 白名单，只放行写/查 | 索引改由控制台创建，代码只负责写与查 |
| 写入 400 `data stream timestamp field [@timestamp] is missing` | 索引是 data stream，时间字段被固定 | 所有文档强制补 `@timestamp` |
| 聚合报 `Text fields are not optimised ...` | 建索引时贴了 mapping，被当成"数据样例"，字段被动态映射成 text | 控制台关「动态生成」按表格手填类型；facet 用 keyword |
| bulk 写入 403 `indices:admin/auto_create` | 空间用户的权限范围不含新索引 | 用户管理里把新索引加入权限范围 |
| 外部 Kibana 调 `/api/console/proxy` 全 403 | 平台只给浏览权限 | 所有验证改在 VPC 内用 curl/脚本做 |
| `extract` 查不到 `extracts` | 索引没有词干分析器（`ik_max_word`） | LLM 查询理解层补词形变化与同义词 |
| 中文查询 0 命中 | 语料是英文 | LLM 查询理解做中→英翻译，界面回显改写词 |
| AI 概览卡住不出字 | 中间层缓冲了 SSE | Nginx `proxy_buffering off` + 后端 `flush` |
| 搜 `ginseng` 混进 Ginger/Maca Root Extract | 通用词被当成同义词扩展 + 查询用 `or` 铺开 | `core`/`expansions` 分离（core 进 must）、通用词黑名单、三档严格度 |
| 同一查询两次结果条数不同 | 查询理解每次都重新调模型 | 按归一化查询缓存 10 分钟 |
| API 容器启动即 `No usable version of libssl was found` | 自包含发布仍依赖 OpenSSL/ICU，`debian:slim` 没带 | 镜像里装 `libssl3 libicu72` |
| 容器健康但 compose 判 unhealthy | compose 的 healthcheck 用了 curl，离线镜像里没有 | 改成 `bash -c 'exec 3<>/dev/tcp/...'` |
| `widget.js` 返回 403、首页正常 | 构建产物文件权限 600，Nginx worker 读不到 | 构建前 `chmod -R a+rX dist` |
| `docker compose build` 卡在 MCR 拉 SDK | 国内直连 `mcr.microsoft.com` 极慢 | 用 `deploy/*.prebuilt.Dockerfile`（本地 publish/build 后打包） |
| Logstash 连 ES 超时 | 默认给 host 补 `:9200`，Serverless 端点走 443 | `hosts => ["https://...:443"]` |
| rsync 同步后服务器 `.env` 消失 | `--delete` 删掉了源里被 exclude 的文件 | 同步时额外 `--exclude .env`，或改用 scp |

---

## 已知限制

- 数据是**抓取快照**，不跟随源站更新；重灌即可刷新。
- 索引结构不可原地修改，字段变更走 `v2` 重建（见 `deploy/README.md` runbook）。
- 中文检索依赖 LLM 翻译，LLM 不可用时降级为英文原词检索。
- 只支持 3 轮追问；不做价格/购物车等交易功能。
