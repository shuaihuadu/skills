# Init 模式：从零初始化 .NET 服务端项目

> 在用户确认目录架构图和输出路径之前，**不得**提前写入目标项目文件；生成后必须通过 `dotnet build`（0 Error）才允许交付。

## 第 1 步：收集并确认基本信息

先向用户收集以下基本信息（若用户首轮已提供部分信息，仅补充询问缺失项，不必重复追问）：

| 信息项 | 是否必填 | 说明 | 默认值 |
| --- | --- | --- | --- |
| 英文项目名（`--name`） | **必填** | 用作根命名空间与程序集前缀，如 `Acme.OrderCenter` 或 `OrderCenter`（须符合 C# 标识符规范） | 无 |
| 中文名 / 展示名（`--display-name`） | 可选 | 用于 `README.md` 标题与顶层说明，如「订单中心」 | 回退为英文产品名 |
| 项目描述（`--description`） | 可选 | 用于 `README.md` 简介 | 自动生成通用描述 |
| 是否需要多租户（`--with-tenant` / `--no-tenant`） | 建议确认 | 控制是否包含 `ITenant`、`TenantAuditMetaEntityBase`、`IQueryFilterProvider`、全局租户查询过滤器及拦截器 `TenantId` 逻辑 | 默认启用（`--with-tenant`） |
| 是否包含示例模块（`--with-sample` / `--no-sample`） | 建议确认 | 控制是否生成一套完整的 `Sample` 垂直分层示例（`SamplesController` → `SampleService` → `SampleRepository` / `SampleEntity`） | 默认不包含（`--no-sample`） |
| 是否包含消费 Worker（`--with-worker` / `--no-worker`） | 建议确认 | 完整消息、Handler、消费服务、独立宿主、健康检查与部署；与另两个开关独立 | 默认关闭（`--no-worker`） |
| 组织前缀（`--company`） | 可选 | 当 `--name` 为单段名且希望补前缀（如 `Acme`）时指定 | 若 `--name` 带点号则取第一段 |
| 默认 API 版本日期（`--api-version`） | 可选 | 格式 `YYYY-MM-DD`，用于 `Program.cs` 默认 API 版本 | 当天日期 |

校验英文项目名合法性并汇总上述基本信息，与用户确认无误后进入第 2 步。

## 第 2 步：输出项目目录架构图并等待确认

根据第 1 步确认的基本信息，向用户展示即将生成的**命名映射摘要**与**完整项目目录架构图**（把 `<FullName>`、`<Product>` 等替换为真实推导值），并明确标注多租户模块和 `Sample` 示例模块的包含/省略状态：

```text
<Product>.slnx
├── Directory.Build.props / Directory.Packages.props / global.json / README.md
├── .github/instructions/                    # C# 编码规范、单元测试规范、PowerShell 规范
├── docker/                                  # PostgreSQL / Redis / Migrator / WebApi / Nginx / Grafana 编排
├── src/
│   ├── core/
│   │   ├── <FullName>.Abstractions/         # BuildingBlocks、Provider 契约、领域模型、按能力归档的服务与请求/响应
│   │   └── <FullName>/                      # 核心业务层、标准密码哈希注册与 <Product>BuilderExtensions 组装入口
│   ├── providers/
│   │   ├── cache/<FullName>.Cache.Redis/
│   │   ├── queue/<FullName>.Queue.Redis/
│   │   ├── security/
│   │   │   ├── <FullName>.Encryption/       # AES-GCM 与加密密钥管理
│   │   │   ├── <FullName>.DataIntegrity/    # HMAC-SHA256 完整性校验
│   │   │   └── Shared/                     # 内部密钥配置解析源码，链接到上述两个工程
│   │   └── persistence/
│   │       ├── <FullName>.Persistence.EntityFramework/  # DbContext、审计拦截器、[可选多租户过滤器]、Upsert、动态查询
│   │       ├── <FullName>.Persistence.PostgreSql/       # PostgreSQL 上下文、Schema 隔离、设计时迁移
│   │       └── <FullName>.Migrator/                     # 独立迁移与种子数据宿主进程
│   └── app/
│       ├── worker/<FullName>.QueueConsumer.Worker/ # [可选] 可靠消费、故障重启、排空、HTTP 探针
│       ├── webapi/<FullName>.WebApi/        # HTTP 宿主、日期 API 版本控制、Swagger、统一 RFC 9457 错误处理、Trace 中间件
│       └── aspire/
│           ├── <FullName>.AppHost/          # Aspire 本地开发编排
│           └── <FullName>.ServiceDefaults/  # OpenTelemetry / 健康检查 / 弹性策略默认配置
└── tests/
    ├── <FullName>.Abstractions.UnitTests/
    ├── <FullName>.Security.Tests/
    ├── <FullName>.Persistence.EntityFramework.Tests/
    ├── <FullName>.WebApi.Tests/
    ├── <FullName>.Cache.Redis.Tests/
    └── <FullName>.Queue.Redis.Tests/
```

询问用户是否确认此目录架构（如需要调整名称、开关或前缀，先调整再继续）。

## 第 3 步：选择并确认输出路径

架构图确认后，询问或确认目标输出目录路径（`--output`）：

- 默认建议为当前工作区空目录或 `./<FullName>`。
- 若目标目录已存在且非空，先提醒用户并确认是否更换空目录或明确同意覆盖（覆盖时才传 `--force`）。

## 第 4 步：生成项目、执行 `dotnet build` 并修正至无错交付

### 4.1 运行初始化脚本

执行本 Skill 目录下的 `scripts/init_project.py`（仅依赖 Python 3.8+ 标准库，跨平台兼容 macOS / Windows / Linux）：

```bash
python3 <skill-dir>/scripts/init_project.py \
  --name "<英文项目名>" \
  --output "<目标输出目录>" \
  --display-name "<中文名（可选）>" \
  --description "<项目描述（可选）>" \
  --with-tenant \
  --with-sample \
  --with-worker
```

不需要对应能力时改用 `--no-tenant`、`--no-sample`、`--no-worker`；多租户默认启用，后两项默认关闭。

脚本会自动完成：

1. 路径、文件名、命名空间、配置节、环境变量、Docker 编排、Aspire AppHost 的全套参数化替换，并生成新的 Docker Project GUID。
2. 按 TENANT、SAMPLE、WORKER 三个独立开关裁剪文件与代码块，同时关闭对应工程、部署、文档和测试引用。
3. 全部以 UTF-8 NoBOM + LF 输出，并执行占位符残留自检。

安全能力分别通过 `UseSymmetricEncryption()` / `UseDataIntegrity()` 组装，密码哈希按需调用 Core 的 `AddPasswordHashing()`。新项目配置使用 `<Product>:Security:Encryption` 和 `<Product>:Security:Integrity`；生产密钥留空，由外部部署配置提供，不生成运行密钥，也不默认加入账号、JWT、OIDC 或 RBAC 模块。启用 Sample 时，业务请求/响应随服务接口放入 `Abstractions/Core/Services/Sample/`，HTTP 专用包装留在 WebApi。

可靠队列使用 Redis 8.4+。启用 Worker 后，Core 注册并验证 `<Product>:QueueConsumer`，API 自己启动生产者 Provider，独立 Worker 管理消费 Provider。没有 Sample 时不注册占位 Handler，未知消息进入死信；同时启用 Sample 时，新增 `POST /api/<version>/samples/{id}/update-tasks`，经业务服务投递更新任务，202 只表示入队。处理器只返回失败子集；重复相同更新不重复修改记录，但不承诺跨消息顺序、分布式事务或数据库与队列 exactly-once。

Worker 的 `/health/live` 只检查进程存活，`/health/ready` 检查消费者 Running；Sample 模式另做真实数据库查询。队列故障经消费循环达到连续错误阈值才使状态转 Faulted，不声称每次就绪检查都会探测 Redis。Compose 停机宽限 30 秒，须大于默认 15 秒排空时间；调整排空配置时同步宿主及容器超时。

### 4.2 编译验证与自动修正闭环（强制门禁）

新项目尚无数据库迁移时，先使用生成项目的设计时工厂，按实际租户 / Sample 模型生成首次迁移，不复制参考项目的业务迁移。将下列 `<schema>` 替换为本次项目配置的 schema；显式指定命名空间，避免 EF 默认按目录生成的命名空间遮蔽 `DbContext` 类型：

```bash
dotnet restore <Product>.slnx
dotnet ef migrations add InitialCreate --project src/providers/persistence/<FullName>.Persistence.PostgreSql/<FullName>.Persistence.PostgreSql.csproj --startup-project src/providers/persistence/<FullName>.Persistence.PostgreSql/<FullName>.Persistence.PostgreSql.csproj --context PostgreSqlDesignTimeDbContext --output-dir Migrations --namespace <FullName>.Persistence.PostgreSql -- --<Product>:Persistence:PostgreSql:Schema <schema>
```

需要可用的 `dotnet-ef` 工具；不要为此擅自升级项目依赖。已有迁移时不重复执行，不覆盖或重建已有迁移。

生成完成后，**必须**在目标输出目录执行完整编译：

```bash
dotnet build <Product>.slnx
```

- **出现任何编译错误（`error CS...` / `error MSB...` / Restore 失败等）时，不得直接结束交付**：
  1. 读取具体报错文件与行号，定位根因。
  2. 只修正模板化、条件裁剪或必要组装引入的问题，同步修正 Skill 并重新生成、构建；原始内容自身的问题不在本流程整改，按同步原则说明阻塞，不得擅改原实现。
  3. 重复排查与修正，直到确认 **0 Error（`Build succeeded`）**。
- 若本机缺少对应 .NET SDK 等环境阻塞问题导致无法在本机编译，须明确告知用户具体环境原因与修复命令，不得宣称已通过编译。

### 4.3 运行无外部容器依赖的基座单元测试

编译 0 Error 后，运行不依赖 Docker/外部服务的基座测试：

```bash
dotnet test --no-build --project tests/<FullName>.Abstractions.UnitTests/<FullName>.Abstractions.UnitTests.csproj
dotnet test --no-build --project tests/<FullName>.Security.Tests/<FullName>.Security.Tests.csproj
dotnet test --no-build --project tests/<FullName>.Persistence.EntityFramework.Tests/<FullName>.Persistence.EntityFramework.Tests.csproj
dotnet test --no-build --project tests/<FullName>.WebApi.Tests/<FullName>.WebApi.Tests.csproj --filter 'TestCategory!=Integration'
dotnet test --no-build --project tests/<FullName>.Queue.Redis.Tests/<FullName>.Queue.Redis.Tests.csproj --filter 'TestCategory!=Integration'
```

若单测失败，先区分模板化问题与原始内容问题，按同步原则处理，再重新编译测试；不为通过测试而改动原始逻辑或测试期望。（`Cache.Redis.Tests` 与 `Queue.Redis.Tests` 包含 Testcontainers 集成测试，可在本机 Docker 可用时按需运行。）

修改可靠队列或消费流程时，还须在 Docker 可用环境运行 `Queue.Redis.Tests` 全套测试，以及 Worker 开启组合的 `WebApi.Tests --filter 'TestCategory=Integration'`，覆盖原子转移、租约恢复及处理后确认。

### 4.4 实际运行验收

使用生成项目的配置和真实 PostgreSQL / Redis，先运行 Migrator 并确认成功退出，再启动 WebApi 及已启用的 Worker。迁移器的 Provider 选择、schema、连接串及运行密钥按生成的 Aspire / Compose 清单提供；不要给全部宿主强加与清单不同的环境设置。

- 通过 HTTP 请求确认 WebApi 可访问；启用 Sample 时验证新增、查询、更新和删除。
- 启用 Worker 时确认其就绪检查通过；同时启用 Sample 时，投递异步更新并查询确认数据库确已更新，不能只看到 202 就认定处理成功。
- 只验收生成正确和运行成功，不开展原始内容的代码质量整改。构建或测试通过不能代替运行成功；环境受阻时明确说明，不宣称已运行。

### 4.5 向用户交付摘要

全部门禁通过后，汇报：

- 输出目录、解决方案文件名、完整命名空间、多租户及示例模块状态
- `dotnet build` 结果（0 Error）与单元测试通过数（如有中途自动修正的问题一并简述）
- 实际启动与 HTTP / 数据读写结果；验证专用临时服务结束后清理，不影响已有项目
- 下一步业务开发指引（Abstractions → Core Service → EF Entity/Repository → WebApi Controller）
