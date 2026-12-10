---
description: {{FullName}} PowerShell 脚本规则。约束编码、PS 5.1 / pwsh 7+ 兼容及安全运维。
applyTo: "**/*.{ps1,psm1,psd1}"
---

# PowerShell 编码规则

## 一、硬约束（违反必须打回）

### 1. PowerShell 文件统一使用 UTF-8 无 BOM

- `.ps1` / `.psm1` / `.psd1` 与仓库其他文本文件一致，统一保存为 **UTF-8 without BOM**
- 编码与行尾遵循 `.editorconfig`；不要引用尚未创建的检查脚本
- PS 5.1 会以系统 ANSI 编码读取无 BOM 源码，因此兼容 PS 5.1 的脚本源码（包括注释）必须只包含 ASCII
- 需要非 ASCII 文本时，从显式按 UTF-8 读取的外部资源获取，并设置输出编码；设置输出编码不能修复源码解析
- 必须直接用 `powershell.exe` 和 `pwsh` 分别检查实际文件解析及执行；仅对已解码字符串执行 ParseInput 不足以证明兼容

### 2. 文件头三件套：`#Requires` + `[CmdletBinding()]` + `param()`

```powershell
#Requires -Version 5.1
<#
.SYNOPSIS
  一行简介
#>

[CmdletBinding()]
param(
  [string]$RepoRoot,
  [switch]$DryRun,
  [ValidateSet('staging','production')][string]$Env = 'staging'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
```

- `#Requires -Version 5.1`：明确目标版本；要求 pwsh 7+ 写 `-Version 7.0`
- `[CmdletBinding()]`：启用 `-Verbose` / `-WhatIf` / `-ErrorAction` 等公共参数
- `param()` 用 `[ValidateSet]` / `[ValidateRange]` / `[ValidatePattern]` 替代手写校验
- `$ErrorActionPreference = 'Stop'`：脚本默认行为应是「错了就停」而不是「错了继续往下走」
- `[Console]::OutputEncoding = ...`：避免输出到管道时被 ANSI 编码截断中文

### 3. 跨 PS 5.1 / pwsh 7+ 兼容

仓里所有部署脚本必须能同时在两个版本下跑通。常见**仅 .NET 5+ / pwsh 7 才有**的 API（在 PS 5.1 = .NET Framework 4.x 上不存在）：

| API | 替代写法（5.1 兼容） |
| --- | --- |
| `[System.IO.Path]::GetRelativePath($base, $path)` | `[uri]::new($base).MakeRelativeUri([uri]::new($path)).ToString().Replace('/', [IO.Path]::DirectorySeparatorChar)` |
| `?.`（null-conditional） | 显式 `if ($x -ne $null) { $x.Foo }` |
| `??`（null-coalescing） | `if ($null -ne $x) { $x } else { $default }` |
| `Get-Date -UFormat '%FT%T%:z'` | 5.1 的 `%:z` 不存在，用 `[datetimeoffset]::Now.ToString('yyyy-MM-ddTHH:mm:sszzz')` |
| `Split-Path -LeafBase` | `[IO.Path]::GetFileNameWithoutExtension($p)` |
| `ConvertFrom-Json -AsHashtable` | 5.1 没有 `-AsHashtable`，回退到 `pscustomobject` 然后手转 |

**自检**：写完后**两个版本各跑一次**——`powershell -NoProfile -File script.ps1` 和 `pwsh -NoProfile -File script.ps1`。

### 4. 函数：Verb-Noun + Approved Verbs

```powershell
# 正确
function Get-FeatureStatus { ... }   # Get 是 approved verb
function Sync-ProjectCharts { ... }
function Test-DeploymentHealth { ... }

# 错误
function PrintReport { ... }         # 不是 verb-noun
function Fetch-Data { ... }          # Fetch 不在 approved 列表，会报 PSAvoidUsingApprovedVerbs
function CheckEnv { ... }            # 同上
```

- 用 `Get-Verb` 查 approved verb 列表
- 常用：`Get` / `Set` / `New` / `Remove` / `Add` / `Test` / `Invoke` / `Build` / `Install` / `Uninstall` / `Deploy` / `Sync` / `Show` / `Write` / `Read` / `Convert` / `Format` / `Update` / `Confirm` / `Start` / `Stop` / `Restart`

## 二、通用规范

### 命名

- 函数：`Verb-Noun` PascalCase（`Get-FeatureStatus`）
- 变量：`$camelCase`（局部）/ `$PascalCase`（脚本级或常量）
- 参数：`$PascalCase`（约定俗成，方便和 cmdlet 风格对齐）

### 输出

- **不要混用**写日志和返回值：日志走 `Write-Host` / `Write-Verbose` / `Write-Warning` / `Write-Error`，结果走 `return` 或裸表达式（写入 pipeline）
- 函数内**避免无意中的 pipeline 泄漏**——下面这种写法会把每次赋值的值也吐到管道：
  ```powershell
  function Get-Stats {
    $h = [ordered]@{}
    $h['a'] = @($items | Where ...).Count   # 看似只赋值，PS 不会泄漏
    return $h
  }
  ```
  实际上**赋值给 hashtable 索引不会泄漏**；但是下面这种会：
  ```powershell
  function Bad-Stats {
    $h = @{}
    $h.Add('a', 1)   # Add() 返回 $null 但有些方法返回值会进 pipeline
    @($items).Count  # ← 裸表达式，泄漏到 pipeline
    return $h        # 调用方拿到的是数组 [count, $h]，不是 $h
  }
  ```
  自检：函数返回多个对象时先想清楚，必要时 `$null = expression` 或 `[void] expression` 显式吞掉
- 大块 markdown / 文本输出用 `List[string]` + `$lines.Add(...)` 收集，最后 `-join "`n"` 一次性返回

### 错误处理

- **首选** `$ErrorActionPreference = 'Stop'` + `try/catch`，**不要**遍地 `-ErrorAction SilentlyContinue` 吞错
- 必须吞错的场景（如可选检测）：
  ```powershell
  try { git -C $RepoRoot log -1 -- $rel 2>$null } catch { $null }
  ```
- `throw` 抛业务错时给具体上下文：`throw "Cannot find deploy/values-$Env.yaml — pass -Env staging|production"`，不写 `throw "error"`

### 路径与跨平台

- 路径拼接用 `Join-Path`：`Join-Path $RepoRoot 'docs/issues'`，不硬编码 `\` 或 `/`
- 需要正斜杠输出（如给 git）：`($path -replace '\\','/')`
- 解相对路径用 `Resolve-Path` 或 `[uri]::new(...).MakeRelativeUri(...)`

### 不要轻易做的事

- `Invoke-Expression`（任意代码执行，安全风险）
- `Set-ExecutionPolicy`（应是用户决定，不是脚本决定）
- 静默 `rm -rf` / `Remove-Item -Recurse -Force`（运维脚本里这种操作必须先 confirm）
- `Start-Sleep` 用作"等服务起来"（用轮询 + 超时；纯 Sleep 不可靠）

## 三、内联文档（`comment-based help`）

公开的脚本和函数加 PS 标准 help 块：

```powershell
<#
.SYNOPSIS
  一行简介
.DESCRIPTION
  详细说明
.PARAMETER RepoRoot
  仓库根目录，省略时自动向上查找
.EXAMPLE
  pwsh ./scripts/scan.ps1 -StaleDays 5
.NOTES
  跨 PS 5.1 / pwsh 7 兼容
#>
```

`Get-Help script.ps1 -Full` 能渲染出来，对仓主和未来接手的同事友好。
