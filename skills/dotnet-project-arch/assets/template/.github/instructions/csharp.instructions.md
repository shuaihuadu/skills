---
description: 项目 C# 15 编码规则（现代语言特性优先 + 硬约束 + Service 关键注释与日志 + XML 文档模板）。每次编辑 .cs 文件都会被强制注入。
applyTo: "src/**/*.cs,tests/**/*.cs"
---

# C# 编码规则

下面分三部分：

1. **硬约束**（违反必须打回重写）— 参考源码不覆盖本项目约定。
2. **通用规范** — 其它应遵守的 C# 约定。
3. **XML 文档注释** — 模板与约定。

官方 SDK 示例仅作为 API 用法参考，不自动引入其命名或编码风格。

## 语言版本与现代写法

- **当前项目基线为 .NET 11 / C# 15。新增或修改 C# 代码时，必须主动检查是否有更清晰、简洁且行为等价的现代写法，符合条件时优先采用，不默认沿用旧版本模板。** 实际可用能力以项目目标框架、SDK 和解析后的 `LangVersion` 为准，不擅自启用 `preview`、修改语言版本或升级依赖。
- 优先使用适合当前场景的主构造函数、目标类型推断的 `new(...)`、集合表达式 `[]` / `[a, b]` / `[.. source]`、模式匹配、`switch` 表达式、原始字符串，以及 `record` 的 `with` 表达式。这些包含 C# 15 之前已引入的特性，不应全部称为 C# 15 新特性。
- 遇到不熟悉的 C# 15 特性，先核对官方文档或当前编译器支持，再选择实现；不得凭记忆编造语法、可用版本或行为，也不得因不熟悉就直接退回冗长的旧写法。
- **现代写法不能覆盖本文件的硬约束。** 本地变量仍使用显式类型；成员访问、主构造函数、`ConfigureAwait(false)`、参数顺序及业务 ID 等规则保持不变。目标类型推断的 `new(...)` 不等于允许使用 `var`。
- 只在减少样板代码、改善表达或消除实际问题时使用新特性，不为展示语法而增加抽象、改变业务语义或批量改写无关代码。集合表达式、模式匹配等改写须保持集合类型、求值顺序、空值、分配及延迟执行语义；EF 查询还须确认表达式树支持和数据库翻译能力。
- **语言特性与 .NET API 分开核对。** 例如 `JsonElement.Parse` 是框架 API，不是 C# 15 语法；存在更合适的当前框架 API 时，应优先评估其类型、资源释放、异常及兼容性约束。
- 交付前自检本次代码是否仍有可合理消除的旧式样板；采用新特性后必须编译，并按影响范围运行相关测试。不要求每次使用全部特性，也不为已由编译器验证的语法单独编写测试。

## 命名空间约定

- `{{FullName}}.Abstractions` 与 `{{FullName}}` 类库中的类型默认统一使用 `namespace {{FullName}};`，不分别使用 `{{FullName}}.Abstractions` 或 `{{FullName}}.Core` 作为命名空间。
- 具体 Provider 类库中的类型使用与类库项目文件名完全相同的命名空间，即 `.csproj` 文件名去掉扩展名。例如 `{{FullName}}.Persistence.PostgreSql.csproj` 使用 `namespace {{FullName}}.Persistence.PostgreSql;`，`{{FullName}}.Cache.Redis.csproj` 使用 `namespace {{FullName}}.Cache.Redis;`。
- 程序集名称与命名空间是两项独立约定；Abstractions、Core 保留各自的类库项目名称，不因共享命名空间而合并项目或改变依赖边界。
- 目录不机械进入命名空间：业务模块目录、`_BuildingBlocks`、`_ServiceContracts`、`_Providers` 及 Provider 内部目录均不自动追加为命名空间段。
- 新增类型时核对所属类库；项目的默认 `RootNamespace` 应与上述约定一致，不仅依靠手工改写类型声明。

## 一、硬约束（违反必须打回重写）

### 1. 时间字段一律 `XXXTime`

- 正确：`CreatedTime` / `ModifiedTime` / `PublishedTime` / `LastActivityTime` / `BeginTime` / `EndTime` / `ExpirationTime` / `LastUsedTime` / `LastRefreshTime` / `UploadedTime`
- 错误：`CreatedAt` / `UpdatedAt` / `PublishedAt` / `LastActivityAt`
- **写完任何 `DateTime` / `DateTimeOffset` 属性后，必须 grep 自己刚写的代码，确认无 `At` 结尾**
- 外部示例使用 `XXXAt` 时不要抄其内部字段命名；外部协议字段通过序列化映射保留原名

### 2. 本地变量用显式类型，不要 `var`

- 正确：`DateTimeOffset now = timeProvider.GetUtcNow();`
- 正确：`List<string> names = [];`
- 错误：`var now = SystemTime.UtcNow;`
- **硬性要求，不接受「临时变量」「类型名太长」「能推断」之类的借口**
- **唯一豁免**：匿名类型（`var x = new { Foo = 1 };`）：C# 语法上无显式类型可写，只能 `var`
- `foreach (var x in ...)` 与 `out var x` 不受本约束严格限制，但是也尽量使用显式类型
- 外部示例使用 `var` 不构成本项目豁免
- 自检：grep `^\s+var \w+ =` 应为 0（匿名类型除外）

### 3. 访问类成员一律加 `this.` 前缀

- 实例字段 / 实例属性 / 实例方法都加；static 成员不加
- 正确：`this._service.DoWork()` / `return this.PageSize > 0 ? ... : ...;`
- 错误：`_service.DoWork()` / `return PageSize > 0 ? ...`
- **例外：主构造函数参数**——C# 编译器把它自动捕获成一个不可在源码里具名引用的私有字段，**语法上不支持 `this.` 访问**（写 `this.foo` 会报 `CS1061`），只能用裸参数名（`foo.DoWork()`）。这是唯一不受本条约束的场景，不是"忘了加"。

### 4. 有构造参数的类强制主构造函数；无参类不写空 `()`

- **适用范围**：class 确实需要构造参数（依赖、配置、初始数据等）时，强制使用主构造函数；真正不需要任何构造参数的 class 使用普通声明 `public sealed class Foo`，**不要**为了形式统一写空主构造 `public sealed class Foo()`
- **有参默认写法**：依赖直接通过主构造函数参数注入，方法体用裸参数名访问（`connectionRepository.GetAsync(...)`）；不要仅为套用 `this.` 前缀再声明同值字段。本条优先于 #3
- 正确：

  ```csharp
    public sealed class ConnectionService(
      IConnectionRepository connectionRepository,
      ILogger<ConnectionService> logger)
  {
      // 方法体直接用 connectionRepository / logger，不重新声明字段
  }

  public sealed class StatelessRequest
  {
      public string Name { get; set; } = string.Empty;
  }
  ```

- 错误：
  - 有构造参数时在类体里手写构造函数 + `_field = field;` 赋值
  - 无构造参数时写空主构造 `public sealed class StatelessRequest()`
  - 无实际初始化逻辑时额外声明手写无参构造函数
- **什么时候才需要显式声明 `private readonly IFoo _foo;`**（下面这几种场景之外，一律走默认写法）：
  1. **字段值不是参数原样存储，而是加工/派生结果**——如防御性拷贝（`_items = items.ToList();`）、组合值（`_cacheKeyPrefix = $"app:{key}";`）、`Lazy<T>` 包装等
  2. **需要编译器强制的真正 `readonly` 保证**——主构造函数参数捕获出来的字段本身**不带 `readonly`**（class 场景下，跟 record 不同），如果这个依赖极其关键、想让"手滑重新赋值"在编译期就报错，才值得多声明一个真正的 `readonly` 字段
  3. **需要 `protected`/更宽可见性给子类用**——主构造函数捕获的字段永远是 `private`，基类要暴露给派生类必须显式声明字段
  4. **与实例生命周期相关的可变状态**——不是构造函数传入的依赖，而是类自己在运行过程中要维护、修改的状态（计数器、缓存、buffer 等），本来就该是显式字段，不属于本条讨论范围
  5. **静态字段 / 常量**——与主构造函数无关，正常声明
- 参数顺序：核心参数 → 配置/选项 → 数据 → 依赖服务 → 回调 → 可选参数 → 日志 → `CancellationToken`（永远最后）
- 自检：
  - class 有构造参数时，应直接在类型名后声明主构造参数列表
  - class 没有构造参数时，类型名后不应出现空 `()`

### 5. 实现接口 / 重写一律 `/// <inheritdoc />`

- 接口里写完整 summary
- 实现类、override 方法**只写** `/// <inheritdoc />`，不重复 summary
- 不要在两边各写一份，否则后期改接口注释就忘了同步实现类

### 6. 库代码的 `await` 一律 `.ConfigureAwait(false)`

- 适用：`src/core/**` / `src/providers/**` / `src/extensions/**` / `src/app/workers/**`
- 豁免：`src/app/webapi/**`（Controller / Middleware / Endpoint，ASP.NET Core 默认无同步上下文）
- 正确：`await this._service.RunAsync(ct).ConfigureAwait(false);`

### 7. 业务 ID 的生成与格式化

- 自动生成新业务 ID：`string id = Guid.NewBusinessId();`。已有 `Guid` 值转字符串：`guid.ToBusinessId()`。扩展内部统一使用 `ToString("D")`，输出 36 字符的带连字符小写 ID；业务代码及测试不直接调用 `ToString("D")` 或依赖默认 `.ToString()`。
- 业务 ID 是 `string`，GUID 仅用于生成。已有 ID（包括签名输入）保留原值，不解析为 GUID，也不转换大小写；空值、长度等限制仍由对应的数据契约决定。
- 生成约定适用于内部实体及请求追踪等业务唯一标识，业务代码与测试代码一致；上游返回的协议 ID 原样保留。
- **仅以下场景**才允许保留 `"N"`（语义需要无横线的紧凑段）：
  - **截取短 Id**：`Guid.NewGuid().ToString("N")[..8]` / `.Substring(0, 8)`——默认格式截取后会包含 `-`，破坏短 Id 语义
  - **字符串插值嵌入唯一段**：测试库名（SQL Server 库名不能含 `-`）、`provider_user_{Guid.NewGuid():N}`、`hash_{Guid.NewGuid():N}` 等——拼接在自然语言或受限字符集字符串里
- 不因外部示例使用紧凑格式而更改内部 ID 约定
- 自检：生成使用 `Guid.NewBusinessId()`，格式化已有 GUID 使用 `ToBusinessId()`；使用 `"N"` 的位置必须能说明为什么需要无连字符的紧凑格式。

### 8. 领域模型与边界 DTO 命名严格遵守统一规则

`{Concept}` 表示业务概念名，不表示 EF Entity。不同边界使用以下命名：

| 类型 | 命名格式 | 示例 |
| --- | --- | --- |
| 领域模型 | `{Concept}` | `UpstreamConnection` |
| 持久化实体 | `{Concept}Entity` | `UpstreamConnectionEntity` |
| API 输入 | `{Concept}{Action}Request` | `UpstreamConnectionCreateRequest` |
| API 通用输出 | `{Concept}Response` | `UpstreamConnectionResponse` |
| API 列表裁剪项 | `{Concept}ListItemResponse` | `ModelDeploymentListItemResponse` |
| API 详情输出 | `{Concept}DetailResponse` | `ModelDeploymentDetailResponse` |
| API 分页输出 | `PagedResponse<{ItemResponse}>` | `PagedResponse<UpstreamConnectionResponse>` |
| 应用服务操作结果 | `{Concept}{Action}Result` | `ConfigurationPublishResult` |

- 管理 API 输入强制「主语在前、动作在后」：正确为 `ConfigurationPublishRequest`，错误为 `PublishConfigurationRequest`；推理协议 DTO 必须保持对应外部协议语义
- 领域模型使用纯业务语义名称；不要因为对象会跨层传递就机械增加 `Dto`、`Model` 或 `Record` 后缀
- `Entity` 后缀只表示持久化实体，不得把 API DTO 或领域模型命名为 `XxxEntity`
- `Response` 表示对外 API 输出契约；后端公共契约不使用 `ViewModel` 后缀。`ViewModel` 只属于真正的 UI 页面状态，并应定义在对应前端 / 客户端项目内
- 列表与详情结构相同时直接复用 `{Concept}Response`，不要预先创建两套类型；只有列表项确实裁剪字段时才新增 `{Concept}ListItemResponse`
- 只有详情响应相对通用输出确实包含额外字段时才新增 `{Concept}DetailResponse`，不要为了命名对称制造空壳类型
- 分页协议能够统一时优先使用 `PagedResponse<TItemResponse>`；游标类型或分页语义无法统一时允许定义语义明确的专用分页 Response，不得为了套泛型丢失强类型信息
- `{Concept}ReadModel` 仅限项目明确采用 CQRS 且确有查询侧内部投影时使用，不属于常规 API DTO 命名；没有独立查询模型就不要创建
- 反直觉警告：英语口语顺序通常是「动作 + 宾语」（`RenameSession`），Agent 默认会按口语顺序生成；API 输入和应用服务操作结果在这里强制按 `{Concept}{Action}` 写
- 自检：新增任何 `*Request` / `*Response` / `*Result` / `*Entity` 类型后，grep 同级目录的兄弟类型，确认业务概念前缀、边界后缀和实际职责一致

### 9. 实体枚举属性一律 `.HasConversion<string>()`，按名称落 `nvarchar`

- 适用范围：本项目持久化实现中的所有 EF 配置；不约束外部推理协议的枚举表示
- 实体上凡是类型为 `enum` 的属性，对应 `EntityTypeConfiguration` 里的 `Property(...)` 配置**必须**链 `.HasConversion<string>()`，落库列必须是 `nvarchar(N)` 而不是 `int`
- 正确：

  ```csharp
  builder.Property(x => x.Feedback)
      .IsRequired()
      .HasMaxLength(16)
      .HasConversion<string>();
  ```

- 错误：`builder.Property(x => x.Feedback).IsRequired();`（EF Core 默认把 enum 转 `int`，DBA `SELECT` 只看到 `0/1/2` 完全不知道含义）
- `HasMaxLength` 按「枚举最长成员名 + 余量」取，常见档位：短枚举（`Up/Down/None`、`Running/Stopped`）`HasMaxLength(16)` / 中（`Processing/Completed/Failed`）`HasMaxLength(32)` / 长（业务标识枚举）`HasMaxLength(64)`
- 不要再用 `[Column(TypeName = "int")]` 或 `.HasColumnType("int")` 覆盖回 int——一旦写了 `HasConversion<string>()` 列类型由它决定
- 实体上 `[Comment(...)]` 描述持久化值时**写字符串名称，不写数字**：
  - 正确：`[Comment("用户反馈（None / Up / Down）")]`
  - 错误：`[Comment("用户反馈（0=None / 1=Up / 2=Down）")]`
- 理由：存储可读、便于跨语言管理客户端使用，枚举按名称匹配比依赖成员序号稳定
- 字符串列的具体数据库类型由 Provider 决定，不把 SQL Server 的 `nvarchar` 写法套到其他数据库
- 自检：写完 EF 配置后 grep 自己刚写的 `Property\(x => x\.\w+Status\)` / `\.\w+Type\)` / `\.\w+Mode\)` 等枚举属性配置，必须紧跟 `.HasConversion<string>()`；新增 enum 列后跑出来的 migration `.cs` 文件 grep `table\.Column<int>(name: "<列名>"` 必须为空——命中即说明 `HasConversion<string>()` 漏写
- 示例概念：连接状态、配置发布状态、路由模式；这些是设计示例，不表示已有实现

### 10. JSON 持久化列使用数据库原生 JSON 类型，名称不带 `Json` 后缀

- 适用范围：实体中保存合法 JSON 文档的属性，以及对应的 EF Core mapping / migration / 数据库列；不约束局部变量、测试常量、文件名或明确描述序列化操作的方法名
- 实体属性和数据库列名表达**业务语义**，不要重复表达存储格式：正确为 `RuntimeSpec` / `RequestContext` / `InputSchema`，错误为 `RuntimeSpecJson` / `RequestContextJson` / `InputSchemaJson`
- 原始请求 / 响应载荷使用 `RawRequest` / `RawResponse`，但默认不持久化敏感推理正文
- JSON mapping 必须匹配已选数据库及版本：PostgreSQL 可用 `jsonb`；SQLite 使用文本及 JSON 合法性约束；支持原生 JSON 的 SQL Server 版本才可使用 `json`
- 不把某个数据库的列类型硬编码到领域模型；具体数据库选型以批准的设计为准
- 只有内容保证是合法 JSON 文档时才能映射为 JSON 类型；可能保存任意文本、非 JSON 原始响应或混合格式的字段必须使用普通文本类型，并按其真实语义命名
- 将现有文本列改为 JSON 类型前，必须先验证存量数据全部是合法 JSON；不合法数据需要迁移、清理或显式拒绝，禁止直接改列类型赌转换成功
- JSON 是存储实现，不应泄漏到领域命名；序列化 / 反序列化由映射层或明确的转换边界负责，业务代码不通过属性后缀判断内容格式
- 自检：确认 mapping 和 migration 符合目标数据库的 JSON 存储策略，属性名和列名不得以 `Json` 结尾

### 11. `CancellationToken` 参数必须写为 `CancellationToken cancellationToken = default`

- `src/` 和 `tests/` 中的方法一旦声明 `CancellationToken` 参数，必须放在参数列表最后，并且必须使用 `CancellationToken cancellationToken = default`。接口声明、实现方法、重写方法、私有方法、局部函数和测试辅助方法均须遵守；不能只在接口或实现的一侧写默认值。
- 不得省略 `= default`，不得改用 `default(CancellationToken)` 等等效写法，也不得将参数命名为 `ct` 或 `token`。
- 仅当 C# 不允许设置默认值，或该声明上的默认值不参与调用绑定时（如显式接口实现、分部方法的实现声明），才可省略 `= default`；本项目控制的接口或分部方法定义仍必须声明默认值。
- 调用下游支持取消的方法时，必须传递当前已有的取消令牌，不得以参数可选为由省略，也不得用 `default` 或 `CancellationToken.None` 替代。
- 交付前逐一检查本次新增或修改的方法签名及其对应的接口或实现声明；除上述 C# 例外外，缺少 `= default`、命名不符或顺序不符均须修正。

### 12. 严格分层职责边界：WebApi / Service / Repository

- **Repository 层**：只负责 CRUD、查询投影、条件过滤、排序分页及实体与领域模型映射等纯数据仓储操作；**严禁**包含任何非数据仓储层的业务逻辑判断、业务规则校验、状态流转决策或跨模块编排。
- **Web API 层（Controller / Endpoint）**：只负责 HTTP 协议解析、参数绑定、调用 Service 与返回响应（及依赖 HTTP 上下文的中间件/过滤器适配）；**严禁**在 Controller 中编写业务逻辑判断，**严禁**直接注入或调用 Persistence Provider / Repository。
- **Service 层**：所有业务逻辑（领域规则校验、状态判断、权限与归属检查、多仓储协调、事务边界与领域计算）统一在 Service 层处理，不得下沉到 Repository，也不得上浮到 Web API 层。

### 13. Repository 关联关系、外键与关联查询

- 编写关联查询前，先核对设计文档、Entity、EntityTypeConfiguration 和迁移中的关系：一对一 / 一对多 / 多对多、主外键、可空性、唯一性及删除行为必须一致。发现冲突先确认，不借查询优化擅自改变删除语义或数据库结构。
- 数据库中的真实引用关系必须显式配置外键；跨租户资源沿用包含 `TenantId` 的复合外键及对应主键 / 候选键，不得退化为只按资源 ID 关联。导航属性不能替代 Service 授权或 Repository 的租户过滤。
- 需要读取关联对象或集合时，优先定义语义明确的引用 / 集合导航属性，并显式绑定到已有外键；集合初始化为空集合，可选引用标注可空。禁止因新增导航而产生影子外键、重复关系或无意的迁移差异；不为未使用的关系机械补齐双向导航。
- 优先使用可翻译的 `Select` 关联投影；确需实体映射时使用显式 `Include` / `ThenInclude`，只加载返回结果所需数据。禁止依赖懒加载，禁止在列表循环或逐项映射中查询数据库形成 N+1 查询。
- 对同一结果所需的关联数据，不得在可正确使用关联投影或显式加载时，默认采用先查父对象、再提取 ID 查子表、最后手工分组拼接的实现。确有大集合、笛卡尔积或 Provider 翻译限制时，可采用分批 / 拆分查询，但必须说明依据并验证查询次数有界、关联完整及一致性要求。
- 区分数据库投影与内存映射：表达式树 `Expression<Func<...>>` 才能参与 EF 查询翻译；普通 `Func<...>` 或实体映射扩展在物化后执行，不得宣称其已裁剪数据库字段或合并 SQL。
- 一对多列表先按父对象筛选、稳定排序并分页，再关联子集合；禁止对平铺连接结果直接分页，造成父对象重复、丢失或子集合截断。子集合按契约稳定排序，正确保留无关联数据的父对象。
- 不以“一个方法只能执行一条 SQL”为目标：分页总数与当前页数据分开查询、必要的存在性检查及有依据的拆分查询可以保留。减少的是不必要往返和重复读取，不得为合并查询破坏分页、租户隔离、敏感字段裁剪或一致性。
- 验证必须包含真实 EF 关系数据库查询及命令计数，不能只用 InMemory 或编译代替：覆盖多子项 / 无子项、筛选分页、空页、租户隔离、可选关联、外键拒绝非法引用及删除行为。核对 EF 模型与迁移；生产数据库专属行为使用 PostgreSQL 验证，不将 SQLite 结果描述为生产验证。

## 二、通用规范

### 文件与命名

- 所有 C# 文件使用文件作用域命名空间（file-scoped namespaces），不要带花括号的旧式 namespace
- **一型一件**：每个 `class` / `interface` / `record` / `struct` / `enum` / `delegate` 单独占一个文件——**禁止**一个文件里塞多个公共类型
  - 唯一豁免：紧密关联的私有内部类型（如 `Options`、`Builder`、私有 record 元组），且总行数 ≤ 80
- **文件名 = 顶级类型名**：`UserService.cs` 里必须只有 `UserService`；接口 `IUserService` → `IUserService.cs`
- **命名约定**：
  - 类 / 结构 / 记录：`PascalCase`，名词或名词短语（`RoutingPlanner`）
  - 接口：`I` 前缀 + PascalCase（`IUserService`）
  - 抽象基类：`Base` 后缀（`ProviderAdapterBase`、`ServiceBase`）；仅在确有共享实现时创建
  - 枚举：单数 PascalCase（`ConnectionStatus`，不写 `ConnectionStatuses`）；成员也 PascalCase
  - 静态工具类：`XxxHelper` / `XxxUtility` / `XxxExtensions`；扩展方法类一律 `XxxExtensions`
  - 异步方法名以 `Async` 结尾
  - 私有字段：`_camelCase`（已被 `.editorconfig` 强制）
  - 常量：`PascalCase`（不用 `UPPER_CASE`）
- **目录组织**：按业务子域分目录（`Services/Auth/`、`Services/Routing/`），避免所有 Service 平铺
- **文件长度软上限 ~500 行**：超过就该考虑「这个类是不是承担了多重职责」拆出 partial class 或抽离子类型；硬上限 1000 行——超过必须在 PR 说明里解释为什么不拆
- **相邻属性之间留一个空行**：空行放在上一个属性声明结束后、下一个属性的 XML 注释（无注释时为特性或声明）之前；不在同一属性的注释、特性和声明之间插入空行
- 文件一律 UTF-8 NoBOM，行尾符与缩进遵循 `.editorconfig`
- 自有文件的既有版权头使用 `// Copyright (c) {{Company}}. All rights reserved.`，不得保留参考项目的公司名；不为无版权头文件机械补齐。第三方代码的版权和许可声明保持原样，不以项目参数化为由替换。

### 语言特性与类型系统

- 成员能 `static` 就 `static`
- 实现了 `System.IDisposable` 的类型用 `using` 语句 / `using` 声明接管生命周期
- 引用类型默认不可空；可能为 `null` 的参数 / 返回值显式标 `?`，并在 XML doc 里写明「可为 null」语义

### 序列化与依赖

- JSON 只用 `System.Text.Json`，禁止 `Newtonsoft.Json`
- 错误消息 / `throw` 抛出的字符串当前中英文均可（未来会专门做多语言优化，现阶段不追究）
- 避免使用 emoji，无论是在日志还是注释中

### 交付验证

- 写完 `.cs` 改动必须跑 `dotnet build`，看到 `Build succeeded` 才算完
- 不要只跑 `dotnet build` 就报「完成」，要判断输出里是否有 `error CS`

### 注释内容规范

注释只写当前业务逻辑 / 算法本身的描述，不要写"为什么改成这样""历史上是从 A 改成 B"这类决策叙事或自我辩解

### 方法设计与内联注释

- **单一职责（短小聚焦）**：一个方法只做一件清楚、可命名的事；明显跨越多个职责的步骤应拆成私有方法。这里的「原子」不是并发意义的事务原子，是指「概念上不可再分的一步」
- **长度参考**：超过 ~30 行、或含两层以上嵌套 + 复杂分支时，先想能不能拆；不是硬性上限，但越过这个量级请有意识地审视
- **确实无法拆分**的（典型场景：事务边界内必须一次性完成的写入、必须按序执行的初始化流程、性能敏感的热路径），在方法顶部 XML doc 的 `<remarks>` 或方法首行 `//` 注释里**说明为何不拆**，避免读者以为是图省事
- **核心方法的复杂逻辑必须配行内注释**，解释业务规则、处理结果和必要的原因，不逐行翻译代码：
  - 反例（复述代码、没有信息量）：`// i 加 1` / `// 调用 service` / `// 创建对象`
  - 正例（说明动机）：`// 必须用 UTC：跨时区时 ExpirationTime 才不会偏移`
  - 正例（说明取舍）：`// 此处吞掉异常：下游 Provider 偶发 5xx 不影响主流程，已由定时任务兜底`
- **注释必须与代码同步**——改逻辑时一并改注释。过时 / 描述「曾经的逻辑」的注释比没注释更糟，会误导后续修改者
- **严禁编造性注释**：注释里描述的行为必须能在当前代码里找到对应；不允许写「期望中的逻辑」或「应该是这样」式的揣测——确认不了就不写

### Service 方法的关键注释与日志

- **新增或修改 Service 方法时，必须保证关键逻辑有注释、关键操作有日志，复杂业务逻辑解释清楚，并使用大白话表达。** 不要求每行代码写注释，也不要求每个方法记录进入和退出日志；简单转发、显而易见的赋值和普通查询不机械添加。
- **注释放在对应判断或操作之前，说明业务规则，而不是翻译代码。** 对权限、租户归属、状态、额度和数值校验，写清楚什么情况下允许、什么情况下拒绝；有范围时注明单位和端点是否包含，有多个条件时说明是任一满足还是全部满足。
- **说明容易遗漏的分支结果。** 参数未传、值为 null、数据不存在、依赖调用失败时，究竟是拒绝、返回空结果、使用默认值还是中止操作，应按当前实现写明；不能用“校验参数”“判断权限”“处理异常”等笼统注释代替规则。
- **复杂逻辑按业务步骤解释清楚。** 涉及多分支、状态流转、跨仓储操作、事务、重试或资源释放时，先用简短注释说明整体规则和执行顺序，再在关键分支解释条件与结果；特别说明为什么必须按此顺序、哪些修改一起提交或回滚，以及失败后哪些操作不会执行。
- **使用普通用户也能理解的简体中文。** 保留必要的字段名和协议名，但解释它们在业务中代表什么；明确区分“账号归属租户”和“当前管理租户”等容易混淆的概念，不用另一组术语解释术语。
- 反例：`// 判断失败次数`、`// 校验权限`、`// 保存数据`。正例：`// 连续密码验证失败达到配置上限后锁定账号；验证成功则清零失败次数。`、`// 不是平台账号、账号归属某个租户或缺少写权限时，任一条件成立都拒绝修改全局设置。` 示例只说明写法，具体规则必须与当前代码一致。
- **关键操作必须有可追踪的日志记录。** 配置变更、重要状态流转、关键业务拒绝、依赖故障及影响结果的异常，应记录操作名称、必要且安全的定位信息、结果和原因；复用现有 `ILogger` 或业务日志封装，不新建通用日志框架。普通查询和高频正常分支不逐次记录 Information 日志。
- **日志必须如实反映结果。** 事务提交成功后才记录操作成功，不把事务中的暂存写入描述为已提交；失败和拒绝按实际原因记录，不用成功日志掩盖错误。按影响选择 Information / Warning / Error，正常取消不当作系统故障；同一异常由合适的负责层记录，避免 Service 与上层重复报错，不为打印日志捕获后吞掉异常。
- **运行日志与审计记录各司其职。** 审计记录用于保存谁进行了什么变更，不能自动替代故障排查所需的运行日志；日志使用结构化消息模板，不记录密码、令牌、密钥、连接凭据或请求与响应正文，不直接序列化整个请求、账号或配置对象。关联标识不得作为高基数指标或 Loki 索引标签。
- **交付前逐项自检。** 本次涉及的关键判断是否说明允许与拒绝规则，复杂流程及失败结果是否清楚，关键操作日志是否具备安全的定位信息和真实结果，是否存在逐行复述、重复日志或过时注释。已有注释与日志满足要求时直接复用，不为形式完整重复添加。

### 方法参数顺序（从左到右）

1. **核心 / 必需参数** — 方法的「主语」和「宾语」，如被操作的对象、ID
2. **配置 / 选项参数** — 枚举、Options 对象等
3. **数据参数** — `string`、`int`、集合、字典等
4. **依赖 / 服务参数** — 接口、工厂等，优先通过构造函数注入而非方法参数传递
5. **回调 / 委托参数** — `Func<>`、`Action<>`
6. **可选参数** — 带默认值，如 `string? name = null`
7. **日志 / 横切关注点** — `ILoggerFactory?`、`IServiceProvider?`
8. **`CancellationToken`** — 永远是最后一个参数；声明方式见硬约束第 11 条。

## 三、XML 文档注释

- 所有公共类型 / 方法 / 属性必须有 XML doc，中文撰写
- **`<summary>` 必须分行**：开始标签、正文和结束标签分别占行，即使正文只有一句
- **`<param>`、`<typeparam>`、`<returns>` 必须单行**：每个参数、类型参数或返回值的开始标签、正文和结束标签写在同一行，不同参数各占一行
- `/// <inheritdoc />` 保留单行写法；正文中的内联标签（如 `<see cref="..." />`、`<c>...</c>`）不需要拆行
- 类、接口、方法写完整 summary；属性按读写类型用「获取…」/「设置…」/「获取或设置…」开头
- 注释不要变成「复述代码」，说的是「为什么」和「调用者需要知道什么」

### 用普通用户能理解的语言说明业务行为

- XML 文档注释优先使用清楚的业务表达，让不了解实现细节的读者也能看懂用途、条件和结果；保留准确的技术名称，必要时补一句白话解释，不用术语解释术语。
- `<summary>` 简短说明「这个类型或方法用来做什么」；参数含义写在 `<param>`，返回内容写在 `<returns>`，不要把所有细节堆在 `<summary>` 中。
- 当方法涉及容易误解的业务规则、权限限制、状态变化、可选参数或不同使用场景时，在 `<remarks>` 中按需补充普通用户能看懂的说明。重点回答「什么情况下允许或拒绝」「不传参数会怎样」「返回字段代表什么」「这次操作会改变什么、不会改变什么」。简单方法不强制添加 `<remarks>`。
- 容易混淆的字段应说明业务差别，例如「账号本来属于哪个租户」与「现在正在管理哪个租户」；必要时给一个简短例子，且例子必须与当前实现一致。
- `<remarks>` 使用 `<para>` 分段，每段围绕一个要点；描述当前行为，不写修改历史、计划中的能力或未经验证的承诺，不重复整段代码流程。
- 实现接口或重写成员仍只写 `/// <inheritdoc />`；需要补充的业务说明写在对应接口或基类成员的文档中，不在实现处重复。

示例（仅展示注释格式与表达方式，实际内容必须根据被注释成员的真实行为编写）：

```csharp
/// <summary>
/// 获取当前账号身份及当前管理范围内的权限。
/// </summary>
/// <remarks>
/// <para>不指定租户时，返回账号自身管理范围内的权限；指定租户时，先检查账号是否有权管理该租户，未通过检查则拒绝请求。</para>
/// <para>账号的归属租户表示「账号本来属于谁」，当前管理租户表示「现在管理谁」；平台账号代管租户时，账号自身的归属不会改变。</para>
/// </remarks>
```

### `<see cref>` 必须指向真实存在、当前可解析的符号

- `<see cref="X"/>` 只用于 **X 是当前项目里真实存在、编译器能解析到的类型/成员**；写完之后如果 `X` 被删除、改名、还没实现，`cref` 会变成悬空引用，编译期触发 `CS1574: XML comment has cref attribute 'X' that could not be resolved`
- **不确定 `X` 是否存在时先搜索确认**，不要引用计划中但尚未实现的 Provider / Service
- **命名空间说明统一用 `<c>...</c>`**，例如 `<c>{{FullName}}.Core</c>`；`cref` 在本项目只用于可解析类型和成员
- 修复悬空 `cref` 的判断顺序：
  1. 符号是**改名/移动**了 → 改成新名字/新命名空间，保持真实可解析的 `cref`
  2. 符号引用的是**别的项目/包的类型**，但当前项目没引用那个包（如 `Microsoft.Extensions.AI.AIContent`）→ 补 `using`/包引用能解析就保留 `cref`；不方便加依赖就降级为 `<c>类型名</c>`
  3. 符号已删除、尚未实现或只是设计占位（如 `ConfigurationSnapshot`）→ 使用 `<c>类型名</c>`，不承诺当前可解析
- 反直觉警告：写文档时很容易照着设计文档/最终形态直接写 `<see cref="未来才有的类型"/>`，这在设计文档（Markdown）里没问题，但在 `.cs` 源码的 XML doc 注释里会立刻编译警告——`.cs` 里只应该引用**此时此刻真实存在**的符号
- 自检：改完 XML doc 后跑 `dotnet build`，确认输出里没有新增 `warning CS1574`；大范围排查用 `dotnet build <解决方案> --no-incremental` 全量重建后 grep `CS1574`（增量构建可能跳过未改动项目，看不到真实告警数）

### 模板：接口方法

```csharp
/// <summary>
/// 将项目加入队列。
/// </summary>
/// <param name="item">要入队的项目。</param>
/// <param name="queueName">队列名称，为 null 时使用默认队列。</param>
/// <param name="cancellationToken">取消令牌。</param>
/// <returns>表示异步操作的任务。</returns>
Task EnqueueAsync(T item, string? queueName = null, CancellationToken cancellationToken = default);
```

### 模板：属性

```csharp
/// <summary>
/// 获取或设置记录创建的时间。
/// </summary>
public DateTimeOffset CreatedTime { get; set; }
```

### 模板：实现类

```csharp
/// <inheritdoc />
public async Task EnqueueAsync(T item, string? queueName = null, CancellationToken cancellationToken = default)
{
    // ...
}
```
