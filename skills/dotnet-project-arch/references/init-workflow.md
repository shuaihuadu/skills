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
  --with-tenant \   # 或 --no-tenant
  --with-sample     # 或 --no-sample（默认）
```

脚本会自动完成：

1. 路径、文件名、命名空间、配置节、环境变量、Docker 编排、Aspire AppHost 的全套参数化替换，并生成新的 Docker Project GUID。
2. 按 `--with-tenant` / `--no-tenant` 与 `--with-sample` / `--no-sample` 条件裁剪多租户及 `Sample` 示例文件与代码块。
3. 全部以 UTF-8 NoBOM + LF 输出，并执行占位符残留自检。

安全能力分别通过 `UseSymmetricEncryption()` / `UseDataIntegrity()` 组装，密码哈希按需调用 Core 的 `AddPasswordHashing()`。新项目配置使用 `<Product>:Security:Encryption` 和 `<Product>:Security:Integrity`；生产密钥留空，由外部部署配置提供，不生成运行密钥，也不默认加入账号、JWT、OIDC 或 RBAC 模块。启用 Sample 时，业务请求/响应随服务接口放入 `Abstractions/Core/Services/Sample/`，HTTP 专用包装留在 WebApi。

### 4.2 编译验证与自动修正闭环（强制门禁）

生成完成后，**必须**在目标输出目录执行完整编译：

```bash
dotnet build <Product>.slnx
```

- **出现任何编译错误（`error CS...` / `error MSB...` / Restore 失败等）时，不得直接结束交付**：
  1. 读取具体报错文件与行号，定位根因。
  2. 直接在生成项目中修正代码，并重新运行 `dotnet build <Product>.slnx`。
  3. 重复排查与修正，直到确认 **0 Error（`Build succeeded`）**。
- 若本机缺少对应 .NET SDK 等环境阻塞问题导致无法在本机编译，须明确告知用户具体环境原因与修复命令，不得宣称已通过编译。

### 4.3 运行无外部容器依赖的基座单元测试

编译 0 Error 后，运行不依赖 Docker/外部服务的基座测试：

```bash
dotnet test --no-build --project tests/<FullName>.Abstractions.UnitTests/<FullName>.Abstractions.UnitTests.csproj
dotnet test --no-build --project tests/<FullName>.Security.Tests/<FullName>.Security.Tests.csproj
dotnet test --no-build --project tests/<FullName>.Persistence.EntityFramework.Tests/<FullName>.Persistence.EntityFramework.Tests.csproj
dotnet test --no-build --project tests/<FullName>.WebApi.Tests/<FullName>.WebApi.Tests.csproj
```

若单测失败，先排查修复并重新编译测试，确保全绿。（`Cache.Redis.Tests` 与 `Queue.Redis.Tests` 包含 Testcontainers 集成测试，可在本机 Docker 可用时按需运行。）

### 4.4 向用户交付摘要

全部门禁通过后，汇报：

- 输出目录、解决方案文件名、完整命名空间、多租户及示例模块状态
- `dotnet build` 结果（0 Error）与单元测试通过数（如有中途自动修正的问题一并简述）
- 下一步业务开发指引（Abstractions → Core Service → EF Entity/Repository → WebApi Controller）
