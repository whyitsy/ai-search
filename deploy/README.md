# 部署与运维手册

> 目标读者：接手这个仓库的人。按顺序执行即可从零到可访问。
> 环境：腾讯云 CVM（上海，与 ES Serverless 空间同 VPC），TencentOS 3.3 / 2C2G。
> 关键前提：**ES 数据面只有内网地址**，所以 API 必须和 ES 在同一个 VPC 里。

---

## 1. 前置条件

| 项 | 要求 |
|---|---|
| 机器 | 2C2G 起，磁盘 40G，已装 Docker 26 + Compose v2 |
| 网络 | 与 ES 空间同 VPC 同子网；安全组放行 22 / 80 / 443 |
| DNS | `search.kkynet.site` 的 A 记录指向本机公网 IP（Caddy 才能签证书） |
| 凭据 | ES 空间用户名/密码、DeepSeek Key，均写入 `deploy/.env`，不入库 |

首次装 Docker（TencentOS）：

```bash
yum -y module disable container-tools
yum -y install yum-utils
yum-config-manager --add-repo https://mirrors.cloud.tencent.com/docker-ce/linux/centos/docker-ce.repo
sed -i 's+download.docker.com+mirrors.cloud.tencent.com/docker-ce+' /etc/yum.repos.d/docker-ce.repo
yum -y install docker-ce docker-ce-cli containerd.io docker-compose-plugin --allowerasing
systemctl enable --now docker
```

配置镜像加速（国内拉镜像必需）：

```bash
mkdir -p /etc/docker
cat > /etc/docker/daemon.json <<'JSON'
{"registry-mirrors":["https://mirror.ccs.tencentyun.com"],"log-driver":"json-file","log-opts":{"max-size":"20m","max-file":"3"}}
JSON
systemctl restart docker
```

---

## 2. 首次部署

```bash
# 本地：构建产物与数据一起上传
rsync -az --exclude node_modules --exclude bin --exclude obj \
  ./crawler ./backend ./frontend ./deploy ./data root@<cvm>:/opt/ai-search/

# 服务器
cd /opt/ai-search/deploy
cp .env.example .env && chmod 600 .env && vi .env      # 填 ES 与 DeepSeek
cd /opt/ai-search/deploy && docker compose up -d --build
docker compose ps
curl -i http://127.0.0.1/api/health
```

首次起 Caddy 后约 10–30 秒签发证书，`journalctl` 或 `docker compose logs -f caddy` 可见。

---

## 3. 灌数据

先合并快照（在仓库根目录执行）：

```bash
python3 crawler/merge.py      # 产出 data/items.jsonl
```

**方式 A：Logstash（ELK 全链路）**

```bash
cd deploy
docker compose --profile ingest run --rm logstash
```

**方式 B：Python 直写（Logstash 不可用时的降级路径）**

```bash
cd crawler
pip3 install -r requirements.txt
set -a; . ../deploy/.env; set +a
python3 ingest.py --url "$ES_URL" --index "$ES_INDEX" --password "$ES_PASSWORD"
```

两种方式都是 `action=create`：重复 `_id` 返回 409，属于正常（已灌过）。

验证：

```bash
curl -sk -u "$ES_USER:$ES_PASSWORD" -X POST "$ES_URL/$ES_INDEX/_count" -d '{"query":{"match_all":{}}}'
```

---

## 4. 索引重建（runbook）

**索引结构一旦创建不可修改**，所以任何字段变更都走版本化重建：

1. 控制台 → 空间 → 索引列表 → 新建索引 `herb-products-vN`；
   - **关掉「动态生成」**，按字段表格手动添加（text / keyword 要选对）；
   - 时间字段 `@timestamp`（平台固定）；
   - 存储时长选**永久保存**（默认 30 天会过期）；
   - 「包含中文」对英文语料无收益，保持关闭。
2. 控制台 → 用户管理 → `elastic` → 修改权限 → **权限范围勾上新索引**（镜像范围不会自动扩）。
3. 改 `deploy/.env` 的 `Elastic__Index` 与 `ES_INDEX`，重启 api：`docker compose up -d api`。
4. 重灌：`python3 crawler/merge.py && docker compose --profile ingest run --rm logstash`。
5. 旧索引确认无流量后，控制台删除回收额度。

---

## 5. 排障对照表

| 现象 | 原因 | 处理 |
|---|---|---|
| `Serverless index does not support uri [...] and method [PUT]` | 数据面只放行 `_bulk/_doc/_create/_search/_msearch` | 建索引去控制台；不要在代码里建表 |
| `data stream timestamp field [@timestamp] is missing` | 文档缺 `@timestamp` | 检查 merge.py / 数据源 |
| `action [indices:admin/auto_create] is unauthorized` | 用户权限范围不含该索引 | 用户管理里扩范围 |
| `security_exception ... on indices [xxx]` | 同上 | 同上 |
| Logstash 写入 409 | `action=create` + 已存在的 `_id` | 正常；重建要换索引名 |
| AI 概述不出现 | DeepSeek key 缺失/超时 | 看 `docker compose logs api`；接口应有 `fallback:true` |
| 证书签不下来 | DNS 未解析或 80 端口被占 | `dig search.kkynet.site`、`ss -lntp` |

---

## 6. 回滚

```bash
docker compose down
git checkout <上一个 commit>
docker compose up -d --build
```

索引回滚：把 `.env` 的索引名指回旧版本并重启 api（旧索引在新索引验证通过前不要删）。

---

## 7. 本机实测记录（2026-12-12）

| 步骤 | 结果 |
|---|---|
| ES 内网连通 | `GET /` 返回 7.10.1；`_search`/`_agg`/`highlight` 全部可用 |
| 灌数据 | Logstash 7.10.1 → v2 索引，685 条，无失败 |
| 镜像构建 | 官方镜像走 MCR 太慢（10 分钟 30MB），改用 `api.prebuilt` / `web.prebuilt` 两条离线路径 |
| API 容器 | 首次启动报 `No usable version of libssl was found`，补 `libssl3 libicu72` 后正常 |
| 健康检查 | compose 里用 curl 会误判，改成 bash `/dev/tcp` |
| 站点 | `https://search.kkynet.site` 200，证书 Let's Encrypt（2027-03 到期） |
| 中文查询 | `人参 检测` → 77 条，关键词被改写成英文 |
| AI 概览 | 真实 SSE：meta(citations) → delta → done |
