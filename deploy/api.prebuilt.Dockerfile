# 国内网络下的 API 镜像：用本地 `dotnet publish` 的产物，不再拉 800MB 的 SDK 镜像。
#
#   cd backend && dotnet publish AiSearch.Api/AiSearch.Api.csproj \
#       -c Release -r linux-x64 --self-contained true -o /opt/ai-search/api-publish
#   docker build -f deploy/api.prebuilt.Dockerfile -t ai-search-api:local .
#
# 规范化构建请用 backend/Dockerfile（多阶段 + 官方 SDK 镜像），本文件是等价的离线路径。
FROM debian:bookworm-slim

WORKDIR /app

# 自包含发布不等于「零依赖」：.NET 运行时仍需要 OpenSSL 与 ICU。
# debian slim 默认没有，且直连 deb.debian.org 很慢，换腾讯镜像源。
RUN sed -i 's|deb.debian.org|mirrors.cloud.tencent.com|g' /etc/apt/sources.list.d/debian.sources \
    && apt-get update \
    && apt-get install -y --no-install-recommends libssl3 libicu72 ca-certificates \
    && rm -rf /var/lib/apt/lists/*

COPY api-publish/ ./

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true

RUN groupadd --system appuser \
    && useradd --system --gid appuser --no-create-home appuser \
    && chown -R appuser:appuser /app

USER appuser
EXPOSE 8080

# 不装 curl，用 bash 的 /dev/tcp 做端口探活，省掉 apt（国内 apt 源慢）
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080' || exit 1

ENTRYPOINT ["./AiSearch.Api"]
