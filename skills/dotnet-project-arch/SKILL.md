---
name: dotnet-project-arch
description: 标准 .NET 服务端分层与可插拔 Provider 架构（Abstractions / Core / Persistence.EF & PostgreSQL / Migrator / Cache.Redis / 可靠 Queue.Redis / Encryption / DataIntegrity / WebApi / 可选 QueueConsumer Worker / Aspire / Docker / MSTest，不含前端 WebApp）的双模式工程 Skill，支持 init（从零初始化新项目，多租户、Sample 与 Worker 独立可选）和 align（扫描现有 .NET 项目、输出架构差异报告并增量对齐标准架构）。当用户说「初始化一个 .NET 项目」「按我们的架构新建项目」「用这套架构开新项目」「把现有项目对齐到这套架构」「检查现有 .NET 项目的架构差异」「align / scaffold dotnet project」时，务必使用本 Skill。
---

# .NET 服务端项目架构 Skill（dotnet-project-arch）

本 Skill 共用同一份纯净标准架构基座（`assets/template/`），提供 **两种运行模式**：

| 模式 | 适用场景 | 详细流程文档 |
| --- | --- | --- |
| **`init` 模式** | 从零新建一套全新的 .NET 服务端项目（空目录或新仓库） | 读取 `references/init-workflow.md` |
| **`align` 模式** | 审计并增量改造**已有 .NET 项目**，使其对齐标准架构（不破坏既有业务） | 读取 `references/align-workflow.md` |

## 模式判断与路由

1. 如果用户明确指定了「新建 / 初始化 / 开新项目」或目标为空目录 → **进入 `init` 模式**，立即读取 `references/init-workflow.md` 并严格按其 4 步执行：
   `收集基本信息 → 输出目录架构图确认 → 选择输出路径 → 生成、首次迁移、构建与基座单测、实际运行验收`。
2. 如果用户明确指定了「对齐 / 改造 / 迁移 / 审计现有项目」或目标目录已存在 `.sln` / `.slnx` / `.csproj` → **进入 `align` 模式**，立即读取 `references/align-workflow.md` 并严格按其 5 步执行：
   `只读扫描现有项目 → 输出差异报告（Gap Report）→ 勾选本次改造范围 → 增量对齐 → dotnet build 与既有测试回归`。
3. 如果用户意图不明确（未说明新建还是改造现有项目），先用一句话确认选择 `init` 还是 `align` 模式，再加载对应 workflow 文档。

维护本 Skill 时，必须先读取并遵守 [Skill 同步原则协议](README.md)，不进入目标项目的 init / align 流程。先核对参考项目的提交差异，区分通用架构改进与业务专属设计；同步规则、工作流、模板及其引用后，在临时目录验证生成结果，不修改参考项目。

## 架构边界

- **抽象按职责与能力归档**：领域模型放 `Core/Models/`，仓储契约放 `Core/Repositories/`；业务服务接口、业务请求/响应、该能力的错误与稳定代码放 `Core/Services/<Capability>/`，每个公开类型独立文件。服务负责领域模型到业务响应的映射，仓储仍操作领域模型；不要把业务契约塞进 Controller，也不要把 EF、ASP.NET Core 或具体 Provider 类型放进 Abstractions。仅依赖 HTTP 的绑定、令牌、Cookie、协议包装仍属于 WebApi。
- **注册与组装分离**：Core 的组装入口提供 `Use...`，读取选择项并拒绝未知/未实现的类型；具体 Provider 的 `internal Add...` 只注册和校验自身，通过 `InternalsVisibleTo` 供组装工程调用。组装工程引用 Provider 使用 `PrivateAssets="compile"`，防止宿主通过传递编译引用直接使用实现；不阻断运行时依赖交付。
- **上下文工厂分层**：共享 EF 工程只定义 `I{Product}DbContextFactory` 契约和消费该契约的通用仓储；具体数据库 Provider 实现并注册运行时上下文工厂。不要在共享 EF 工程新增包装 `IDbContextFactory<TContext>` 的通用工厂实现，也不要让共享注册方法通过具体上下文类型选择工厂。设计时工厂同样放在对应数据库 Provider 中。对齐时检查实现位置和 DI 注册位置，不能只检查接口位置。
- **安全能力独立组装**：加密与数据完整性分别由 `Encryption`、`DataIntegrity` Provider 实现和注册，组装工程分别提供 `UseSymmetricEncryption`、`UseDataIntegrity`；不要用一个 `UseSecurity` 将独立能力及其必需配置捆绑。两者只共享内部密钥解析源码，不为小型工具新增通用安全框架。密码哈希在 Core 按需注册标准 `IPasswordHasher<T>`，不读取加密/完整性密钥，不为其预建 Provider 工程或无消费者的包装接口。业务授权、登录流程与 RBAC 不随安全基础设施默认生成。
- **配置归属与兼容性**：新项目使用 `{Product}:Security:Encryption`（`MasterKey`、`ActiveVersion`、历史 `Keys`）和 `{Product}:Security:Integrity`（`ActiveVersion`、`Keys`），环境变量使用双下划线。配置缺失/非法在本能力注册时失败，不回退旧路径、不生成临时密钥。已有项目先确认配置迁移映射，保留原密钥值、版本、密文布局、签名输入和历史版本查找语义；不要顺手重建历史数据库迁移、改认证路由或持久化业务代码。
- **可靠队列与消费者分离**：Redis 8.4+ Streams Provider 始终提供入队、租约领取、续租、凭据确认与原子转移；`--with-worker` 才生成 `QueueMessage`、`IQueueMessageHandler`、`QueueConsumerService` 和独立 HTTP 探针宿主，默认 `--no-worker`。API 只启动自身生产者实例，Worker 启动自身消费者实例；仅注册 `UseQueue()` 不等于已经启动队列。自定义泛型生产者也必须由其宿主管理生命周期。
- **保留可靠交付语义**：至少一次交付而非 exactly-once；Handler 返回失败消息子集，每批创建作用域，业务必须幂等。成功后确认，失败通过原子转移重试或进入死信；只接受 Provider 明确返回的成功凭据，续租失权、部分成功或结果未知时停止本批后续操作，不用普通入队补偿。停机先停止领取、排空在途，再停止 Provider；数据库提交与队列确认不是同一事务。
- **按实际 Handler 组装 Worker**：空业务模式仅组装队列，没有空成功 Handler；未知类型进入死信。`WORKER && SAMPLE` 才包含真实 Sample 更新 Handler、独立异步 HTTP 入口与数据库就绪检查。不得照搬参考项目的审计、Token、模型调用业务，也不默认绑定缓存、加密或全部业务服务。迁移与兼容门禁见 `references/align-workflow.md`。

## 共享资源说明

- `assets/template/`：唯一标准架构基座模板（不含前端 WebApp，支持多租户 `TENANT`、完整示例 `SAMPLE` 与可选消费宿主 `WORKER` 三个独立开关）。
- `scripts/init_project.py`：跨平台确定性渲染脚本（Python 3.8+ 标准库，零外部依赖）：
  - 在 `init` 模式中直接生成目标项目；
  - 在 `align` 模式中仅可用于在 `/tmp/` 生成只读参考基线，**严禁**对已有项目目录使用 `--force` 覆盖。

修改模板后，检查工程/解决方案引用、宿主调用、测试、Docker、Aspire 和文档是否同步。在临时目录渲染 `TENANT × SAMPLE × WORKER` 八种组合，构建生成的解决方案并运行受影响的无外部依赖测试；关闭 Sample 或 Worker 时不得残留对应契约、工程、部署引用或条件标记。队列变更须运行 Redis 8.4 真实交付与消费集成测试，缺少 Docker 时明确披露未验证项。不把构建成功当作外部服务可用或迁移兼容证明。

先运行 `python scripts/test_init_project.py -v` 检查开关默认值与互斥、八组合裁剪、JSON/XML、工程引用和条件标记审计；该检查不替代 .NET 构建、行为测试及容器启动验证。Worker 的 JSON 队列列表必须替换默认列表，不能被配置绑定追加成重复项。

消费基础实现来源于参考项目 `IdeaTech.AIGateway` 提交 `224840b`：先原样复制 34 个文件并逐字节比对，再参数化并剥离业务依赖。保留租约、部分成功、重试、死信、停机算法及对应回归测试；该提交不代表待对齐项目可丢弃历史队列数据。
