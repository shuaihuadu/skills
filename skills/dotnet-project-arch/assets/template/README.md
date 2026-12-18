# {{ProductDisplayName}}

> {{FullName}} — {{Description}}

## 架构概览

本项目采用分层与 Provider 可插拔的 .NET 服务端架构：

- **Core（核心与抽象）**
  - `src/core/{{FullName}}.Abstractions`：能力契约（Cache / Persistence / Queue / Security）、通用 BuildingBlocks（错误码与本地化、业务 ID 扩展、分页/游标模型<!-- {{#IF_TENANT}} -->、多租户标识 `ITenant`<!-- {{#ENDIF_TENANT}} -->）及领域模型/仓储/服务接口。
  - `src/core/{{FullName}}`：核心业务服务与宿主组装扩展（`Add{{Product}}()`、`UsePersistence()`、`UseCache()`、`UseQueue()`、`UseSymmetricEncryption()`、`UseDataIntegrity()`）；标准 `IPasswordHasher<T>` 通过 `AddPasswordHashing()` 独立注册，不读取加密或完整性密钥。
- **Providers（基础设施实现）**
  - `src/providers/persistence/{{FullName}}.Persistence.EntityFramework`：EF Core 通用持久化基座（`{{Product}}DbContext`、审计拦截器<!-- {{#IF_TENANT}} -->、多租户全局查询过滤器<!-- {{#ENDIF_TENANT}} -->、动态过滤、Upsert 同步、值转换与迁移执行器）。
  - `src/providers/persistence/{{FullName}}.Persistence.PostgreSql`：PostgreSQL 专属上下文、Schema 隔离与设计时迁移支持。
  - `src/providers/persistence/{{FullName}}.Migrator`：独立数据库迁移与种子数据宿主进程。
  - `src/providers/cache/{{FullName}}.Cache.Redis`：Redis 缓存提供程序。
  - `src/providers/queue/{{FullName}}.Queue.Redis`：Redis 8.4+ Streams 可靠队列，租约领取、续租、凭据确认与原子转移；至少一次交付。
  - `src/providers/security/{{FullName}}.Encryption`：AES-GCM 对称加密与版本化加密密钥管理。
  - `src/providers/security/{{FullName}}.DataIntegrity`：HMAC-SHA256 完整性校验。与加密工程仅链接共享内部密钥解析源码，独立注册和校验配置。
- **App（运行宿主）**
  - `src/app/webapi/{{FullName}}.WebApi`：ASP.NET Core HTTP 宿主（日期 API 版本控制、Swagger、统一 RFC 9457 错误处理、Trace 关联中间件）。
  - `src/app/aspire/{{FullName}}.AppHost` & `{{FullName}}.ServiceDefaults`：.NET Aspire 本地开发编排与 OpenTelemetry / 健康检查 / 弹性策略默认配置。
- **Docker**
  - `docker/`：PostgreSQL、Redis、Migrator、WebApi、Nginx 与可选 Grafana LGTM 的多文件 Compose 编排。
- **Tests**
  - `tests/`：基于 MSTest（Microsoft.Testing.Platform）的单元与集成测试套件。

## 多租户支持

<!-- {{#IF_TENANT}} -->
本项目已启用多租户基础设施：

- 领域实体或持久化实体实现 `ITenant`（或继承 `TenantAuditMetaEntityBase`）即可自动获得 `TenantId` 写入补齐、更新防篡改与 EF Core 具名查询过滤器（`IQueryFilterProvider.TenantFilterName`）。
<!-- {{#ELSE_TENANT}} -->
本项目未启用多租户基础设施（单租户模式）。持久化实体请继承 `AuditMetaEntityBase`。
<!-- {{#ENDIF_TENANT}} -->

<!-- {{#IF_SAMPLE}} -->
## 示例模块（Sample）

本项目包含一套完整的 `Sample` 垂直分层示例，演示严格的 **WebApi → Service → Repository** 职责边界：

- `src/core/{{FullName}}.Abstractions/Core/`：领域模型 `Sample` / `SampleStatus`、仓储契约 `ISampleRepository`；`Services/Sample/` 按文件定义 `ISampleService` 与业务请求/响应。
- `src/core/{{FullName}}/Sample/SampleService.cs`：统一承接字段校验、编码唯一性冲突校验与业务规则
- `src/providers/persistence/{{FullName}}.Persistence.EntityFramework/`：`SampleEntity`、`SampleEntityConfiguration`、`SampleExtensions`、`SampleRepository`（纯 CRUD 与映射，无业务判断）
- `src/app/webapi/{{FullName}}.WebApi/Controllers/{{ApiVersionNs}}/`：`SamplesController` 复用业务请求/响应；仅 HTTP 分页包装 `PagedResponse<T>` 留在 WebApi。
<!-- {{#ENDIF_SAMPLE}} -->

<!-- {{#IF_WORKER}} -->

## 异步消费

`src/app/worker/{{FullName}}.QueueConsumer.Worker` 提供独立消费者；Core 的 `QueueConsumerService` 按消息类型创建作用域调用 `IQueueMessageHandler`。处理器返回失败子集，成功后确认，失败原子转回源队列重试或转入死信。未知类型直接死信，不注册空成功处理器。业务必须幂等，数据库提交与队列确认不是同一事务。

API 的 `QueueProviderHostedService` 只启动本进程的生产者实例，不消费消息；Worker 单独管理自身实例。使用其他泛型队列类型时，也须由其宿主调用 `StartAsync` / `StopAsync`。Worker 运行不代表 API 进程的队列实例已经启动。

配置节 `{{Product}}:QueueConsumer` 控制队列、批次数并发、批量、重试和排空。`MaxConcurrentProcessing` 是并发批次数，不是消息条数。停机先停止领取，再排空在途任务，最后停止 Provider；排空默认 15 秒，宿主与容器宽限须更长。部分结算、失权或结果未知时不把未确认消息算成功，也不通过普通入队补偿。

Aspire 与 Compose 默认 Worker 地址 `http://127.0.0.1:32003`；`/health/live` 检查进程，`/health/ready` 检查消费者 Running。Redis 故障达到消费循环阈值后才反映为 Faulted，不是每次 HTTP 探针直接检查 Redis。
<!-- {{#IF_SAMPLE}} -->

额外提供 `POST /api/{{ApiVersionDate}}/samples/{id}/update-tasks`。202 仅表示已入队；`SampleUpdateMessageHandler` 调用真实 Sample 服务，重复相同更新不重复修改记录。原同步 CRUD 保留，示例不提供跨消息排序、任务状态查询或事务性 Outbox。生产者固定投递 `application-tasks`，消费者 `QueueNames` 须包含该队列。就绪检查另验证 Sample 数据库可读。
<!-- {{#ENDIF_SAMPLE}} -->
<!-- {{#ENDIF_WORKER}} -->

## 快速开始

### 1. 构建与运行单元测试

```bash
dotnet build {{Product}}.slnx
dotnet test --solution {{Product}}.slnx --filter 'TestCategory!=Integration'
```

### 2. 首次生成数据库迁移

新项目尚无迁移文件时，先按当前生成模型创建首次迁移，再启动 Migrator。schema 使用本项目的 `{{ProductSnake}}`；如果调整了部署 schema，命令参数也需同步。已有迁移时不要重复执行或重建历史迁移。

```bash
dotnet restore {{Product}}.slnx
dotnet ef migrations add InitialCreate --project src/providers/persistence/{{FullName}}.Persistence.PostgreSql/{{FullName}}.Persistence.PostgreSql.csproj --startup-project src/providers/persistence/{{FullName}}.Persistence.PostgreSql/{{FullName}}.Persistence.PostgreSql.csproj --context PostgreSqlDesignTimeDbContext --output-dir Migrations --namespace {{FullName}}.Persistence.PostgreSql -- --{{Product}}:Persistence:PostgreSql:Schema {{ProductSnake}}
dotnet build {{Product}}.slnx
```

需要可用的 `dotnet-ef` 工具。迁移使用本项目的设计时工厂，不包含参考项目的业务迁移。

### 3. 使用 Aspire 本地运行

安全配置按能力分组为 `{{Product}}:Security:Encryption`（`MasterKey`、`ActiveVersion`、历史 `Keys`）和 `{{Product}}:Security:Integrity`（`ActiveVersion`、`Keys`）。环境变量将冒号替换为双下划线。两类密钥独立配置，必须是 Base64 编码的 32 字节密钥；保留历史版本用于解密或验签，不应在进程每次启动时重新生成。

先为 `AppHost` 配置本机 User Secrets（`Parameters:postgres-password`、`Parameters:encryption-key`、`Parameters:integrity-key`），然后运行：

```bash
dotnet run --project src/app/aspire/{{FullName}}.AppHost/{{FullName}}.AppHost.csproj
```

### 4. 使用 Docker Compose 运行

复制根目录 `.env.example` 为 `docker/.env` 并填好密钥后，在 `docker/` 目录执行：

```bash
docker compose -f docker-compose.yml -f docker-compose.override.yml -f webapi/docker-compose.yml -f webapi/docker-compose.override.yml -f migrator/docker-compose.yml -f infra/docker-compose.yml<!-- {{#IF_WORKER}} --> -f worker/docker-compose.yml -f worker/docker-compose.override.yml<!-- {{#ENDIF_WORKER}} --> up -d --build
```
