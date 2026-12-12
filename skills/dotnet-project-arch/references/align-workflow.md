# Align 模式：对齐现有 .NET 项目的架构

> **安全红线**：
>
> 1. **严禁**对已有项目直接执行 `init_project.py --force` 覆盖整个目录。
> 2. **严禁**破坏已有业务逻辑、现有数据库历史迁移（`Migrations/`）或对外已发布的 HTTP 契约（除非用户明确要求重构）。
> 3. 先输出差异报告（Gap Report）并由用户勾选本次对齐项，再执行增量改造；每次改造后必须通过 `dotnet build` 与既有测试回归。

## 第 1 步：只读扫描现有项目

在目标工作区执行只读盘点，识别当前项目状态：

1. **工程与解决方案结构**：`.sln` / `.slnx`、所有 `.csproj`、是否使用 `Directory.Build.props` / `Directory.Packages.props`（CPM）、`global.json`、目标框架（TFM）。
2. **命名空间与分层边界**：
   - 是否存在 `Abstractions` / `Core` / `Providers` / `App` 分层。
   - 检查 `Controller` 是否直接注入 `DbContext` / `IRepository` 或堆砌业务逻辑。
   - 检查 `Repository` 是否包含业务规则判断或跨仓储编排。
   - 检查业务服务接口及请求/响应是否按能力放在 `Abstractions/Core/Services/<Capability>/`，每个公开类型独立文件；领域模型、仓储契约与 HTTP 专用模型各归其层。不要仅因类型名含 `Request` / `Response` 就认定必须属于 WebApi。
   - 检查 Provider 注册是否满足「组装层定义 `public Use...`（单键读取配置）、具体 Provider 只定义 `internal Add...` + `<InternalsVisibleTo>`、组装工程引用 Provider 标记 `PrivateAssets="compile"` 防止宿主编译期穿透访问具体实现」原则。
3. **基础设施能力现状**：
   - 错误处理（是否采用 RFC 9457 `ProblemDetails` + 统一 `ErrorDescriptor` + Resx 多语言）。
   - HTTP 管线（日期 API 版本控制、小写路由转换、Swagger 版本分组、`RequestTraceMiddleware`、隐藏 Kestrel `Server` 头、DI 启动校验 `ValidateScopes` / `ValidateOnBuild`）。
   - 持久化（EF Core 默认 `NoTracking`、审计拦截器、可选多租户全局过滤器、Schema 隔离、`DbContextExtensions` Upsert、动态 `QueryFilter`、枚举 `.HasConversion<string>()`、独立 `Migrator` 宿主）。
   - 缓存 / 队列 / 安全（Redis Cache/Queue；独立 `Encryption` / `DataIntegrity` Provider；Core 按需注册标准 Identity V3 密码哈希）。核对各能力的配置读取与失败边界，不能要求只使用完整性校验的调用方也提供加密密钥。
   - 安全配置使用 `<Product>:Security:Encryption` / `Integrity` 分组；盘点旧环境变量、配置文件、User Secrets、Docker 和 Aspire 的注入路径。既有项目先列迁移映射与回滚方式，不改密钥值/版本，不自动回退旧配置或重写既有密文、签名、数据库迁移。
   - 工程规范（`.editorconfig`、`.github/instructions/`、Aspire / Docker 编排、MSTest 规范）。
4. **识别项目命名与开关**：推导现有项目的 `<FullName>`、`<Company>`、`<Product>`，以及当前项目是否使用多租户。

## 第 2 步：输出架构差异报告（Gap Report）

对照本 Skill 的 `assets/template/` 标准蓝图，向用户输出结构化差异表，按影响面分为 3 档：

| 级别 | 类别 | 示例对齐项 | 风险 |
| --- | --- | --- | --- |
| **L1 低风险（即插即用）** | 规范与辅助能力 | `.github/instructions/`、`.editorconfig`、`GuidExtensions`、`PagedResult` / `CursorPagedResult`、`QueryFilter` / `QueryableExtensions`、`DbContextExtensions` | 不影响现有运行逻辑 |
| **L2 中风险（局部接入）** | 宿主管线与基础设施 | `Directory.Packages.props`（CPM）、`RequestTraceMiddleware`、RFC 9457 统一错误处理（`ApiExceptionHandler` + `CommonErrors` + Resx）、日期 API 版本控制、Swagger 多版本配置、DI `ValidateScopes`/`ValidateOnBuild` | 需核对现有客户端响应格式兼容性 |
| **L3 高风险（结构重构）** | 分层与工程拆分 | 拆分 `Abstractions` / `Core` / `Providers`、归档业务服务契约、将业务逻辑从 Controller / Repository 迁回 Service、Provider 注册改为 `Use...` / `Add...` 分离、安全能力拆分及配置迁移、迁移至独立 `Migrator` 宿主、引入/改造多租户过滤器 | 涉及命名空间、工程引用或部署配置兼容，建议分批提交 |

每一项明确列出：**现状 → 标准架构要求 → 建议改动文件范围**。

## 第 3 步：确认对齐范围与顺序

让用户勾选本次要对齐的项目（例如「先对齐 L1 + 错误处理，暂不动工程拆分」）。

- 如涉及 L3 改造，建议拆成多个可独立编译、独立提交的小批次。
- 未经用户确认的项目一律不改动。

## 第 4 步：生成临时参考基线并执行增量对齐

1. **生成只读参考基线（推荐）**：
   用 `scripts/init_project.py` 在临时目录（如 `/tmp/<Product>-arch-ref`）以相同 `<FullName>` 与多租户开关渲染一份标准基座，作为精准对照参考（**切勿写入目标项目目录**）：

   ```bash
   python3 <skill-dir>/scripts/init_project.py \
     --name "<现有项目 FullName>" \
     --output "/tmp/<Product>-arch-ref" \
     --with-tenant   # 或 --no-tenant
   ```

2. **按用户勾选的范围增量改造**：
   - 新增缺失的基座文件时，保持目标项目现有的 TFM、包版本与命名约定兼容。
   - 改造已有文件（如 `Program.cs`、`DbContext`、`.csproj`）时，仅做最小必要增量编辑，完整保留现有业务注册、路由、实体和历史迁移。
   - 重构 Controller / Repository 越界逻辑时，确保业务规则完整迁入 Service 层，不丢失边界校验和事务语义。
   - 安全 Provider 拆分时同步消费者、编译隔离、解决方案与部署注入；沿用原算法、密文布局、AAD/签名输入和历史版本。配置路径变化属于部署契约变更，须与部署切换配套，不能作为纯命名清理静默实施。
3. **清理临时参考目录**：改造完成后删除 `/tmp/<Product>-arch-ref`。

## 第 5 步：编译、测试与回归验收（强制门禁）

1. 在现有项目根目录执行完整编译：

   ```bash
   dotnet build <现有解决方案>
   ```

   出现任何编译错误必须定位并持续修正，直到 **0 Error（`Build succeeded`）**。
2. 运行现有项目的全部可本地执行单元测试（以及本次新引入基座模块对应的单元测试），确保既有测试与新增测试全部通过。
   - 涉及安全组装时覆盖独立注册、无关配置缺失、非法/未实现选择项、密钥校验失败不留下部分注册、轮换后历史数据读取、密码哈希无密钥运行。
   - 涉及服务模型移动时覆盖调用方编译、请求校验、响应字段与序列化形状；不得因归档到 Abstractions 就改变既有 HTTP 契约。
3. 向用户汇报：
   - 本次已对齐项清单与改动文件摘要
   - 编译与测试回归结果
   - 剩余未对齐项（如后续计划推进）
