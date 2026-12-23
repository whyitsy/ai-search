# AiSearch.Api（搜索 API）

.NET 10 Minimal API，为「中药材/提取物/检测服务」检索站提供 HTTP 与 SSE 接口。
接口设计见 `docs/01-设计思路.md`（第 6 节），字段定义见 `AiSearch.Api/Models/`；
本项目只读 Elasticsearch 的 `_search`。

## 结构

```
backend/
  AiSearch.sln
  Dockerfile
  AiSearch.Api/
    Program.cs                 # 组合根：DI / CORS / JSON / 路由
    Endpoints/                 # health / search / ai 三组端点 + 查询参数校验
    Services/                  # 查询理解、ES DSL 与映射、缓存、提示词、SSE 编排
    Clients/                   # DeepSeek HTTP/SSE 客户端、ES 低层客户端工厂
    Models/                    # 全部 record DTO（camelCase 输出）
    Options/                   # Elastic / DeepSeek / Cors 配置绑定
    Middleware/                # 统一 {"code","message"} 错误处理
    appsettings.json           # 本地默认值（无密钥）
    appsettings.Example.json   # 配置样例（占位符，不含真实密码）
  AiSearch.Api.Tests/          # xUnit，49 个用例，不依赖网络
```

## 本地开发（端口约定）

- 本地 `dotnet run` 监听 **18080**（见 `AiSearch.Api/Properties/launchSettings.json`），
  因为本机 8080 已被环境里的博客 nginx 占用；
- 容器内 API 固定监听 **8080**（`ASPNETCORE_URLS=http://+:8080`、`EXPOSE 8080`、
  `HEALTHCHECK` 打容器内 8080）；
- 生产由 Nginx 反向代理到容器 8080；前端 Vite dev proxy 指向本地 18080。

## 运行

需要 .NET SDK 10.0.x（本机：`export PATH="/home/kky/.dotnet:$PATH"`）。

```bash
dotnet build -warnaserror
dotnet test
dotnet run --project AiSearch.Api      # http://0.0.0.0:18080
curl -s http://localhost:18080/api/health
```

Docker：

```bash
docker build -t ai-search-api .
docker run --rm -p 18080:8080 \
  -e Elastic__Url=http://<es-host>:9200 -e Elastic__Username=elastic \
  -e Elastic__Password=<password> -e Elastic__Index=<index> \
  -e DeepSeek__ApiKey=<key> \
  ai-search-api
```

容器内监听 8080，映射到宿主 18080 只是本地演示；生产由 Nginx 反代容器 8080。
镜像多阶段构建，以非 root `appuser` 运行，`EXPOSE 8080`，`HEALTHCHECK` 轮询容器内
`http://127.0.0.1:8080/api/health`。
密码与 API Key 只通过环境变量注入，不写入镜像。

## 配置

| 配置键 | 环境变量 | 默认值 | 说明 |
|---|---|---|---|
| `Elastic:Url` | `Elastic__Url` | 空 | ES 内网地址，不含尾部斜杠；为空时检索返回 503，健康检查 `es:"unknown"` |
| `Elastic:Username` | `Elastic__Username` | `elastic` | |
| `Elastic:Password` | `Elastic__Password` | 空 | |
| `Elastic:Index` | `Elastic__Index` | 空 | 索引全名，不硬编码 |
| `DeepSeek:ApiKey` | `DeepSeek__ApiKey` | 空 | 为空时全部 AI/查询改写走降级 |
| `DeepSeek:BaseUrl` | `DeepSeek__BaseUrl` | `https://api.deepseek.com` | |
| `DeepSeek:Model` | `DeepSeek__Model` | `deepseek-flash` | |
| `DeepSeek:QueryTimeoutMs` | `DeepSeek__QueryTimeoutMs` | `3000` | 查询理解超时（检索不得被 LLM 拖住） |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins` | `http://localhost:5173` | 逗号分隔；Vite 来源始终允许 |

`appsettings.Example.json` 只是样例，真实密码/Key 请用环境变量或本地 `.env.local`（已被 `.gitignore` 忽略），
**不要提交或写进任何代码**。

## 接口

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/api/health` | `{"status":"ok","version":"0.1.0","es":"green\|unknown"}`，ES 探活失败不影响启动 |
| GET | `/api/search` | `q`（1–200 字）、`size`（默认 10，上限 50）、`page`、`mode`（`strict\|balanced\|broad`，默认 `balanced`）、四个逗号分隔过滤参数 |
| GET | `/api/search/suggest` | 标题前缀匹配，最多 5 条；失败返回空数组 |
| GET | `/api/ai/overview?searchId=` | SSE：`meta` → `delta`* → `done`；失败时 `error` + `done{fallback:true}` |
| POST | `/api/ai/followup` | SSE，回答带与 overview 同源的 `[n]` 引用；超过 3 轮返回 400 `too_many_turns` |

`/api/search` 响应包含 `searchId`（内存缓存 10 分钟、最多 12 条命中，引用取前 8 条）、
改写后的 `keywords`（前端需展示）与四个 facet。`query` 还包含 `core`（1–3 个实义关键词）、
`expansions`（0–5 个同义词/别名）和本次 `mode`；`keywords` 保留为 `core + expansions` 的并集
以兼容前端。

### 检索严格度（`mode`）

| mode | `must`（core） | `should`（加分项，非必需） |
|---|---|---|
| `strict` | `operator:"and"` + `fuzziness:"AUTO"` | expansions 的 `multi_match`，`boost:0.3` |
| `balanced`（默认） | `operator:"or"` + `minimum_should_match:"1"` + `fuzziness:"AUTO"` | core 整句的 `match_phrase`（`title`，`boost:2.0`）+ expansions 的 `multi_match`（`boost:0.4`） |
| `broad` | core + expansions 合并为一个 OR + `fuzziness:"AUTO"`（旧行为，可选） | — |

strict 仍要求所有核心词命中（`operator:"and"`），但保留 `fuzziness:"AUTO"`：索引没有词干
分析器，`residue` 必须能命中标题里的 `Residues`，否则最相关的检测服务页会被 AND 条件漏掉。
balanced 额外用标题 `match_phrase`（完整 core 短语，`boost:2.0`）把整句命中排得更靠前。
例如 `pesticide residue` 在 strict 下要求两个词都命中（允许词形容错），balanced 允许任一词
命中，broad 则把同义扩展也并入 OR，因此三种 mode 的召回/排序差异明确。

### SSE 事件

```
event: meta
data: {"citations":[{"n":1,"id":"product-...","title":"Panax Ginseng","url":"..."}]}

event: delta
data: {"text":"根据检索结果，"}

event: done
data: {"usage":{"prompt":1234,"completion":256},"fallback":false}
```

失败：`event: error`（`{"code","message"}`）后紧跟 `event: done` 且 `fallback:true`。

## 关键实现

- **查询理解**（3s 超时）：DeepSeek JSON Output 返回 `{language, core, expansions}`。
  `core` 是 1–3 个实义词（中文翻译成英文、不加通用词）；`expansions` 只能是同义词/别名/词形变化
  （索引没有 stemming analyzer，所以补复数/词干）。解析层兜底过滤
  `testing/analysis/extract/root/powder/product/quality/service/catalogue` 等通用词
  （用户原句里就有则保留），`core` 为空时回退「原查询 + 空格切分」。
  查询理解结果用 `IMemoryCache` 缓存 **10 分钟**，key 为归一化查询且与 `mode` 无关，
  同一查询不会重复调用 LLM，连续搜索的总数与排序保持稳定。
- **ES 检索**：`Elasticsearch.Net` 7.17 低层客户端 + 手写 DSL（`multi_match` 权重
  `title^3,synonyms^2,usage^1.5,body`、`best_fields`、`terms` 过滤、`highlight` `<em>`、
  四个 `terms` 聚合各 10 桶）；按 `mode` 组装 strict/balanced/broad 三种 bool（见上表）。
  ES 不可用返回 503 `es_unavailable`。
- **AI 概述/追问**：top 8 命中（title/cat_no/body 截 500 字符）喂给模型，要求 Markdown +
  `[1]..[n]` 引用；SSE 逐块转发；首字节 8s、总时长 30s；失败先 `error` 再 `done{fallback:true}`。
- **DeepSeek 客户端**：`POST {BaseUrl}/chat/completions`，模型 `deepseek-flash`，
  请求体显式 `"thinking":{"type":"disabled"}`；服务端 400 时去掉该字段重试一次并记日志；
  解析 SSE 时忽略 `: keep-alive` 注释行，从最后一个 chunk 读取 token usage。
- **可观测**：ILogger 记录查询词、改写词、ES `took`、LLM 首字节/总耗时与 token 用量；不记录 API Key。

## 测试

`dotnet test` 覆盖（不需要 ES / DeepSeek / 网络）：

1. ES DSL 构造：三种 mode 的 `must`/`should`/`operator`/`fuzziness`/`minimum_should_match`、
   balanced 的 `match_phrase`、多字段权重、filters、分页、highlight、4 个聚合；
2. `[n]` 引用解析与越界过滤；
3. LLM 缺失 / 抛错 / 超时 / 返回非 JSON 时的降级，以及查询理解缓存命中与失败不入缓存；
4. followup 轮次上限（策略 + 端点 400）；
5. 查询理解结构化解析、通用词过滤、英文 prompt 约束；
6. DeepSeek 请求体（thinking disabled、JSON mode）、SSE 解析；
7. SSE 概览成功与失败事件序列（meta/delta/done、error/done fallback）；
8. 健康检查、参数校验（含非法 mode）、404 等端点行为（`WebApplicationFactory`）。

## 已验证 / 已知限制

- 线上已与腾讯云 ES、DeepSeek 全链路联调：检索、分面、高亮、查询理解、SSE 概览/追问均可用。
- `usage` 依赖服务端最后一个 chunk，拿不到时为 0。
- 检索与查询理解缓存都是单实例内存缓存：进程重启后 `searchId` 失效，多副本部署需要改为共享缓存（Redis）。
- 追问 3 轮上限由客户端传入的 `history` 计数，服务端不保存会话，绕过前端可以多发。
- 健康检查用 `_search {size:0}` 探活（Serverless 只放行查询 URI），不是集群健康状态。
- 无鉴权、无限流；对外提供前需要网关层限流与 AI 用量配额。
