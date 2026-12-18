# Docker Compose 开发

顶层 [Compose 文件](docker-compose.yml) 定义项目名。[基础设施](infra/docker-compose.yml)、[Migrator](migrator/docker-compose.yml) 和 [WebApi](webapi/docker-compose.yml) 各自定义服务。两个应用镜像分别使用各自项目目录中的 Dockerfile。

参考 [环境变量模板](../.env.example) 在本目录配置 `.env`，不要提交密钥。启动顺序为 PostgreSQL 健康、一次性 Migrator 应用迁移并初始化已注册的种子数据后成功退出、WebApi 启动。种子贡献者按需注册，基座不预设账号或管理员密码。

安全配置使用 `{{Product}}__Security__Encryption__...` 和 `{{Product}}__Security__Integrity__...`。模板清单仅注入首次部署的 `v1`；轮换不能只改 `.env` 中的 `ActiveVersion`。先在 WebApi 和需要该能力的 Migrator 清单中显式增加相应的 `Keys__<version>` 环境映射，再配置新活动密钥和全部保留的历史密钥。加密的 `MasterKey` 绑定活动版本，旧密钥转入历史 `Keys`；完整性校验的活动版本也必须出现在 `Keys` 中。保留原密钥值与版本，不把密钥写入镜像，配置在进程重新启动时加载。

## 本地基础设施

{{ProductDisplayName}} 本地开发使用 `320xx` 端口段。以下入口仅监听 `127.0.0.1`；如有冲突，可在本目录的 `.env` 中覆盖 Compose 端口。

- WebApi：`http://127.0.0.1:32001`，覆盖变量 `{{ProductUpper}}_WEBAPI_PORT`。
- Nginx：`http://127.0.0.1:32002`，覆盖变量 `{{ProductUpper}}_NGINX_PORT`。
- Grafana：`http://127.0.0.1:32011`，覆盖变量 `{{ProductUpper}}_GRAFANA_PORT`。

- PostgreSQL 和 Redis 默认仅在容器网络中可访问，地址分别为 `postgres:5432` 和 `redis:6379`。当前 WebApi 尚未接入 Redis 共享准入、租约和熔断状态。
- Nginx 默认启动，将请求转发到 WebApi，并关闭响应缓冲，保留流式响应。WebApi 未就绪时，反代入口可能返回 `502`。
- Grafana 默认不启动。在 `.env` 中启用 `COMPOSE_PROFILES=local-grafana` 和 `OTEL_EXPORTER_OTLP_ENDPOINT=http://grafana:4318` 后启动。账号为 `admin`，密码默认仅供本地调试，也可在首次启动前设置 `GRAFANA_ADMIN_PASSWORD`。

本地 Grafana 使用 `grafana/otel-lgtm` 一体镜像，WebApi 通过现有 ServiceDefaults 导出 OTLP。此配置不替代生产观测部署，也不实现租户日志查询。

## Visual Studio

安装 Visual Studio 容器工具（依赖感知启动需要 Visual Studio 17.13 或更新版本），在 [解决方案](../{{Product}}.slnx) 中把 [Docker Compose 项目](docker-compose.dcproj) 设为启动项目，选用 `Docker Compose` profile。F5 只对 WebApi 挂载调试器，其余默认服务不挂载调试器。

## VS Code 与命令行

在本目录执行以下命令，文件顺序与 Visual Studio 一致；如需 VS Code 任务，可按实际工作区配置：

```sh
docker compose -f docker-compose.yml -f docker-compose.override.yml -f webapi/docker-compose.yml -f webapi/docker-compose.override.yml -f migrator/docker-compose.yml -f infra/docker-compose.yml<!-- {{#IF_WORKER}} --> -f worker/docker-compose.yml -f worker/docker-compose.override.yml<!-- {{#ENDIF_WORKER}} --> up -d --build
```

停止时将 `up -d --build` 换成 `down`，保留 PostgreSQL、Redis 和 Grafana 的数据卷。启用 Grafana 后，停止时也保留 `.env` 中的 `COMPOSE_PROFILES`，以便 Compose 一并停止该服务。
<!-- {{#IF_WORKER}} -->

## 消费 Worker

Worker 使用独立 Dockerfile 和 `worker/` Compose 清单；仅等待 Redis 8.4 健康，启用 Sample 时另等待 Migrator 完成。默认本机 `32003` 端口，可用 `{{ProductUpper}}_WORKER_PORT` 覆盖。容器内端口固定为 8080，内置 `--health-check` 调用 `/health/ready`，无需安装 curl。

`/health/live` 表示进程存活；`/health/ready` 表示消费者 Running，Sample 模式另检查数据库。Compose 停机宽限 30 秒须长于默认 15 秒排空时间。不要将 API 配置成等待 Worker 健康才可入队；生产者与消费者生命周期相互独立。
<!-- {{#ENDIF_WORKER}} -->
