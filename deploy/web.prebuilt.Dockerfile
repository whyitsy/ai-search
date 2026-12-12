# 国内网络下的前端镜像：用本地 `npm run build` 的 dist，不拉 node 镜像、不跑 npm。
#
#   cd frontend && npm run build
#   docker build -f deploy/web.prebuilt.Dockerfile -t ai-search-web:local .
#
# 规范化构建请用 deploy/web.Dockerfile（多阶段 + node 镜像），本文件是等价的离线路径。
FROM nginx:1.27-alpine
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY frontend/dist /usr/share/nginx/html
EXPOSE 80
