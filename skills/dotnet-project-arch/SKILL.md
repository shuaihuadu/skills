---
name: dotnet-project-arch
description: 标准 .NET 服务端分层与可插拔 Provider 架构（Abstractions / Core / Persistence.EF & PostgreSQL / Migrator / Cache.Redis / Queue.Redis / Security / WebApi / Aspire / Docker / MSTest，不含前端 WebApp）的双模式工程 Skill，支持 init（从零初始化新项目，可选多租户与 Sample 完整示例）和 align（扫描现有 .NET 项目、输出架构差异报告并增量对齐标准架构）。当用户说「初始化一个 .NET 项目」「按我们的架构新建项目」「用这套架构开新项目」「把现有项目对齐到这套架构」「检查现有 .NET 项目的架构差异」「align / scaffold dotnet project」时，务必使用本 Skill。
---

# .NET 服务端项目架构 Skill（dotnet-project-arch）

本 Skill 共用同一份纯净标准架构基座（`assets/template/`），提供 **两种运行模式**：

| 模式 | 适用场景 | 详细流程文档 |
| --- | --- | --- |
| **`init` 模式** | 从零新建一套全新的 .NET 服务端项目（空目录或新仓库） | 读取 `references/init-workflow.md` |
| **`align` 模式** | 审计并增量改造**已有 .NET 项目**，使其对齐标准架构（不破坏既有业务） | 读取 `references/align-workflow.md` |

## 模式判断与路由

1. 如果用户明确指定了「新建 / 初始化 / 开新项目」或目标为空目录 → **进入 `init` 模式**，立即读取 `references/init-workflow.md` 并严格按其 4 步执行：
   `收集基本信息 → 输出目录架构图确认 → 选择输出路径 → 生成、dotnet build 自动修正至 0 Error 并跑基座单测`。
2. 如果用户明确指定了「对齐 / 改造 / 迁移 / 审计现有项目」或目标目录已存在 `.sln` / `.slnx` / `.csproj` → **进入 `align` 模式**，立即读取 `references/align-workflow.md` 并严格按其 5 步执行：
   `只读扫描现有项目 → 输出差异报告（Gap Report）→ 勾选本次改造范围 → 增量对齐 → dotnet build 与既有测试回归`。
3. 如果用户意图不明确（未说明新建还是改造现有项目），先用一句话确认选择 `init` 还是 `align` 模式，再加载对应 workflow 文档。

## 共享资源说明

- `assets/template/`：唯一标准架构基座模板（不含前端 WebApp，支持多租户 `TENANT` 与完整示例 `SAMPLE` 双开关）。
- `scripts/init_project.py`：跨平台确定性渲染脚本（Python 3.8+ 标准库，零外部依赖）：
  - 在 `init` 模式中直接生成目标项目；
  - 在 `align` 模式中仅可用于在 `/tmp/` 生成只读参考基线，**严禁**对已有项目目录使用 `--force` 覆盖。
