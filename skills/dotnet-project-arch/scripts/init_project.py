#!/usr/bin/env python3
"""
跨平台 .NET 服务端架构初始化脚本（基于标准分层与可插拔 Provider 架构）。
零第三方依赖，兼容 Python 3.8+（macOS / Windows / Linux）。
"""

from __future__ import annotations

import argparse
import datetime
import os
import re
import sys
import uuid
from pathlib import Path
from typing import Dict, List, Set, Tuple

# 仅在启用多租户（--with-tenant）时生成的文件（相对 assets/template 的 POSIX 路径）
TENANT_ONLY_FILES: Set[str] = {
    "src/core/{{FullName}}.Abstractions/BuildingBlocks/ITenant.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/Entities/Base/TenantAuditMetaEntityBase.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/Entities/Extensions/MultiTenancyModelBuilderExtensions.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/DbContext/IQueryFilterProvider.cs",
}

# 仅在启用示例模块（--with-sample）时生成的文件（相对 assets/template 的 POSIX 路径）
SAMPLE_ONLY_FILES: Set[str] = {
    "src/core/{{FullName}}.Abstractions/Core/Models/Sample.cs",
    "src/core/{{FullName}}.Abstractions/Core/Models/SampleStatus.cs",
    "src/core/{{FullName}}.Abstractions/Core/Repositories/ISampleRepository.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/ISampleService.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/SampleCreateRequest.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/SampleUpdateRequest.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/SampleResponse.cs",
    "src/core/{{FullName}}/Sample/SampleService.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/Entities/SampleEntity.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/Entities/Extensions/SampleExtensions.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/EntityTypeConfigurations/SampleEntityConfiguration.cs",
    "src/providers/persistence/{{FullName}}.Persistence.EntityFramework/Provider/SampleRepository.cs",
    "src/app/webapi/{{FullName}}.WebApi/Controllers/{{ApiVersionNs}}/SamplesController.cs",
    "src/app/webapi/{{FullName}}.WebApi/Controllers/{{ApiVersionNs}}/Models/PagedResponse.cs",
    "tests/{{FullName}}.WebApi.Tests/SampleServiceTests.cs",
    "src/app/worker/{{FullName}}.QueueConsumer.Worker/HealthChecks/WorkerDatabaseHealthCheck.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/ISampleQueueService.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/SampleUpdateMessage.cs",
    "src/core/{{FullName}}/QueueConsumer/Handlers/SampleUpdateMessageHandler.cs",
    "src/core/{{FullName}}/Sample/SampleQueueService.cs",
}

WORKER_ONLY_PREFIXES = (
    "src/app/worker/",
    "src/core/{{FullName}}/QueueConsumer/",
    "src/core/{{FullName}}.Abstractions/Core/Services/QueueConsumer/",
    "docker/worker/",
)
WORKER_ONLY_FILES = {
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/ISampleQueueService.cs",
    "src/core/{{FullName}}.Abstractions/Core/Services/Sample/SampleUpdateMessage.cs",
    "src/core/{{FullName}}/Sample/SampleQueueService.cs",
    "src/app/webapi/{{FullName}}.WebApi/QueueProviderHostedService.cs",
    "tests/{{FullName}}.WebApi.Tests/QueueConsumerWorkerTests.cs",
    "tests/{{FullName}}.WebApi.Tests/WorkerHostTests.cs",
}

IDENTIFIER_PART_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
UNRESOLVED_PLACEHOLDER_RE = re.compile(r"(?<!\{)\{\{(?:[A-Za-z0-9_]+|#(?:IF|ELSE|ENDIF)_[A-Z_]+)\}\}(?!\})")


def split_words(pascal_or_name: str) -> List[str]:
    """将 PascalCase / camelCase / 带下划线或连字符的英文名拆分为小写单词列表。"""
    normalized = re.sub(r"[^A-Za-z0-9]+", " ", pascal_or_name).strip()
    # 在大写缩写与普通 Pascal 词之间插入空格，如 OrderAPI -> Order API, OrderCenter -> Order Center
    normalized = re.sub(r"([A-Z]+)([A-Z][a-z])", r"\1 \2", normalized)
    normalized = re.sub(r"([a-z0-9])([A-Z])", r"\1 \2", normalized)
    return [w.lower() for w in normalized.split() if w]


def validate_project_name(raw_name: str, company_override: str | None) -> Tuple[str, str, str]:
    """校验并拆解 (FullName, Company, Product)。"""
    name = raw_name.strip()
    if not name:
        raise ValueError("项目英文名不能为空。")

    parts = name.split(".")
    for part in parts:
        if not IDENTIFIER_PART_RE.match(part):
            raise ValueError(
                f"项目名 '{name}' 中的段 '{part}' 不是合法的 C# 标识符（仅支持字母、数字、下划线，且不能以数字开头）。"
            )

    if len(parts) == 1:
        product = parts[0]
        if company_override:
            company = company_override.strip()
            if not IDENTIFIER_PART_RE.match(company):
                raise ValueError(f"组织前缀 '{company}' 不是合法的 C# 标识符。")
            full_name = f"{company}.{product}"
        else:
            company = product
            full_name = product
    else:
        company = company_override.strip() if company_override else parts[0]
        if not IDENTIFIER_PART_RE.match(company):
            raise ValueError(f"组织前缀 '{company}' 不是合法的 C# 标识符。")
        product = parts[-1]
        full_name = name

    return full_name, company, product


def parse_api_version(raw_date: str | None) -> Tuple[str, int, int, int, str]:
    """解析 API 日期版本，返回 (YYYY-MM-DD, year, month, day, vYYYY_MM_DD)。"""
    if raw_date:
        try:
            d = datetime.date.fromisoformat(raw_date.strip())
        except ValueError as exc:
            raise ValueError(f"API 版本日期 '{raw_date}' 格式无效，请使用 YYYY-MM-DD（例如 2026-12-10）。") from exc
    else:
        d = datetime.date.today()

    iso = d.isoformat()
    ns = f"v{d.year:04d}_{d.month:02d}_{d.day:02d}"
    return iso, d.year, d.month, d.day, ns


def build_tokens(
    full_name: str,
    company: str,
    product: str,
    display_name: str | None,
    description: str | None,
    api_version: str | None,
) -> Dict[str, str]:
    product_words = split_words(product)
    company_words = split_words(company)

    product_kebab = "-".join(product_words) if product_words else product.lower()
    product_snake = "_".join(product_words) if product_words else product.lower()
    product_lower = "".join(product_words) if product_words else product.lower()
    product_upper = product_lower.upper()

    company_kebab = "-".join(company_words) if company_words else company.lower()
    company_lower = "".join(company_words) if company_words else company.lower()

    iso_date, year, month, day, api_ns = parse_api_version(api_version)

    effective_display = display_name.strip() if display_name and display_name.strip() else product
    effective_desc = (
        description.strip()
        if description and description.strip()
        else f"{effective_display} 后端服务（基于分层与可插拔 Provider 架构）。"
    )

    return {
        "FullName": full_name,
        "Company": company,
        "CompanyKebab": company_kebab,
        "CompanyLower": company_lower,
        "Product": product,
        "ProductDisplayName": effective_display,
        "Description": effective_desc,
        "ProductKebab": product_kebab,
        "ProductSnake": product_snake,
        "ProductLower": product_lower,
        "ProductUpper": product_upper,
        "ApiVersionDate": iso_date,
        "ApiVersionYear": str(year),
        "ApiVersionMonth": str(month),
        "ApiVersionDay": str(day),
        "ApiVersionNs": api_ns,
        "DockerProjectGuid": str(uuid.uuid4()),
    }


def apply_single_conditional(text: str, flag_name: str, enabled: bool) -> str:
    """处理单个命名条件标记（HTML 注释块与 C# 行级注释块）。"""
    inline_re = re.compile(
        rf"<!--\s*\{{\{{#IF_{flag_name}\}}\}}\s*-->(.*?)(?:<!--\s*\{{\{{#ELSE_{flag_name}\}}\}}\s*-->(.*?))?<!--\s*\{{\{{#ENDIF_{flag_name}\}}\}}\s*-->",
        re.DOTALL,
    )

    def _replace_inline(match: re.Match) -> str:
        then_part = match.group(1)
        else_part = match.group(2) or ""
        return then_part if enabled else else_part

    text = inline_re.sub(_replace_inline, text)

    if_marker = f"// {{{{#IF_{flag_name}}}}}"
    else_marker = f"// {{{{#ELSE_{flag_name}}}}}"
    endif_marker = f"// {{{{#ENDIF_{flag_name}}}}}"

    out_lines: List[str] = []
    state = "NORMAL"  # NORMAL | IN_IF | IN_ELSE

    for line in text.splitlines(keepends=True):
        stripped = line.strip()
        if stripped == if_marker:
            state = "IN_IF"
            continue
        if stripped == else_marker:
            state = "IN_ELSE"
            continue
        if stripped == endif_marker:
            state = "NORMAL"
            continue

        if state == "NORMAL":
            out_lines.append(line)
        elif state == "IN_IF" and enabled:
            out_lines.append(line)
        elif state == "IN_ELSE" and not enabled:
            out_lines.append(line)

    return "".join(out_lines)


def apply_conditionals(text: str, with_tenant: bool, with_sample: bool, with_worker: bool = False) -> str:
    """按开关依次处理 TENANT、SAMPLE 与 WORKER 条件块。"""
    text = apply_single_conditional(text, "TENANT", with_tenant)
    text = apply_single_conditional(text, "SAMPLE", with_sample)
    text = apply_single_conditional(text, "WORKER", with_worker)
    return re.sub(r"\n{3,}", "\n\n", text)


def replace_tokens(text: str, tokens: Dict[str, str]) -> str:
    for key, val in tokens.items():
        text = text.replace("{{" + key + "}}", val)
    return text


def render_project(
    template_dir: Path,
    output_dir: Path,
    tokens: Dict[str, str],
    with_tenant: bool,
    with_sample: bool,
    force: bool,
    with_worker: bool = False,
) -> int:
    if not template_dir.is_dir():
        raise FileNotFoundError(f"找不到模板目录：{template_dir}")

    if output_dir.exists():
        existing = [p for p in output_dir.iterdir() if p.name not in (".git", ".DS_Store")]
        if existing and not force:
            raise FileExistsError(
                f"目标目录 '{output_dir}' 非空，已中止以防覆盖已有文件。如确认覆盖，请传入 --force。"
            )
    else:
        output_dir.mkdir(parents=True, exist_ok=True)

    written_count = 0
    for root, dirs, files in os.walk(template_dir):
        dirs[:] = sorted(d for d in dirs if d not in {"bin", "obj", ".vs", "TestResults"})
        files.sort()
        for fn in files:
            if fn == ".DS_Store":
                continue
            src_path = Path(root) / fn
            rel_posix = src_path.relative_to(template_dir).as_posix()

            if not with_tenant and rel_posix in TENANT_ONLY_FILES:
                continue
            if not with_sample and rel_posix in SAMPLE_ONLY_FILES:
                continue
            if not with_worker and (rel_posix in WORKER_ONLY_FILES or rel_posix.startswith(WORKER_ONLY_PREFIXES)):
                continue

            rendered_rel = replace_tokens(rel_posix, tokens)
            dst_path = output_dir / Path(*rendered_rel.split("/"))
            dst_path.parent.mkdir(parents=True, exist_ok=True)

            with open(src_path, "r", encoding="utf-8") as f:
                raw = f.read()

            content = apply_conditionals(raw, with_tenant, with_sample, with_worker)
            content = replace_tokens(content, tokens)

            with open(dst_path, "w", encoding="utf-8", newline="\n") as f:
                f.write(content)
            written_count += 1

    return written_count


def audit_output(output_dir: Path) -> List[str]:
    """扫描输出目录，确保无未替换占位符与历史项目名残留。"""
    problems: List[str] = []
    for p in sorted(output_dir.rglob("*")):
        if not p.is_file():
            continue
        rel = p.relative_to(output_dir).as_posix()
        if UNRESOLVED_PLACEHOLDER_RE.search(rel):
            problems.append(f"[未替换路径占位符] {rel}")
        try:
            text = p.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            continue
        for idx, line in enumerate(text.splitlines(), 1):
            if UNRESOLVED_PLACEHOLDER_RE.search(line):
                problems.append(f"[未替换内容占位符] {rel}:{idx}: {line.strip()[:100]}")
    return problems


def parse_args(argv: List[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="按标准分层与可插拔 Provider 架构初始化新的 .NET 服务端项目。"
    )
    parser.add_argument(
        "--name",
        required=True,
        help="项目英文名称（如 Acme.OrderCenter 或 OrderCenter），用作根命名空间和程序集前缀。",
    )
    parser.add_argument(
        "--output",
        required=True,
        help="目标输出目录路径。",
    )
    parser.add_argument(
        "--company",
        default=None,
        help="可选的组织/公司前缀（如 Acme）。若 --name 已包含点号，默认取第一段。",
    )
    parser.add_argument(
        "--display-name",
        default=None,
        help="可选的中文名或展示名称（如 订单中心），用于 README.md 与顶层说明。",
    )
    parser.add_argument(
        "--description",
        default=None,
        help="可选的项目描述，用于 README.md。",
    )
    tenant_group = parser.add_mutually_exclusive_group()
    tenant_group.add_argument(
        "--with-tenant",
        dest="with_tenant",
        action="store_true",
        default=True,
        help="启用多租户（Tenant）基础设施（默认启用）。",
    )
    tenant_group.add_argument(
        "--no-tenant",
        dest="with_tenant",
        action="store_false",
        help="关闭多租户基础设施（单租户模式）。",
    )
    sample_group = parser.add_mutually_exclusive_group()
    sample_group.add_argument(
        "--with-sample",
        dest="with_sample",
        action="store_true",
        default=False,
        help="包含一套完整的 Sample 示例（从 WebApi Controller、Service 到 EF Repository / SampleEntity）。",
    )
    sample_group.add_argument(
        "--no-sample",
        dest="with_sample",
        action="store_false",
        help="不包含 Sample 示例，生成纯净空业务基座（默认）。",
    )
    worker_group = parser.add_mutually_exclusive_group()
    worker_group.add_argument("--with-worker", dest="with_worker", action="store_true", default=False,
                              help="包含可靠队列消费服务、消息处理器契约和独立 Worker 宿主。")
    worker_group.add_argument("--no-worker", dest="with_worker", action="store_false",
                              help="不生成消费服务或 Worker（默认），保留基础队列 Provider。")
    parser.add_argument(
        "--api-version",
        default=None,
        help="可选的默认 API 日期版本，格式 YYYY-MM-DD（默认使用当天日期）。",
    )
    parser.add_argument(
        "--force",
        action="store_true",
        help="允许写入非空目标目录。",
    )
    return parser.parse_args(argv)


def main(argv: List[str]) -> int:
    args = parse_args(argv)
    try:
        full_name, company, product = validate_project_name(args.name, args.company)
        tokens = build_tokens(
            full_name=full_name,
            company=company,
            product=product,
            display_name=args.display_name,
            description=args.description,
            api_version=args.api_version,
        )
    except ValueError as exc:
        print(f"参数错误：{exc}", file=sys.stderr)
        return 2

    skill_root = Path(__file__).resolve().parent.parent
    template_dir = skill_root / "assets" / "template"
    output_dir = Path(args.output).expanduser().resolve()

    try:
        file_count = render_project(
            template_dir=template_dir,
            output_dir=output_dir,
            tokens=tokens,
            with_tenant=args.with_tenant,
            with_sample=args.with_sample,
            force=args.force,
            with_worker=args.with_worker,
        )
    except Exception as exc:
        print(f"初始化失败：{exc}", file=sys.stderr)
        return 1

    problems = audit_output(output_dir)
    if problems:
        print("初始化完成，但残留自检发现问题：", file=sys.stderr)
        for item in problems[:30]:
            print(f"  - {item}", file=sys.stderr)
        return 3

    print("项目初始化成功！")
    print(f"  输出目录   : {output_dir}")
    print(f"  完整名称   : {tokens['FullName']}")
    print(f"  展示名称   : {tokens['ProductDisplayName']}")
    print(f"  多租户支持 : {'已启用' if args.with_tenant else '未启用（单租户）'}")
    print(f"  示例模块   : {'已包含（Sample 完整分层示例）' if args.with_sample else '未包含'}")
    print(f"  消费 Worker: {'已包含' if args.with_worker else '未包含'}")
    print(f"  默认 API   : {tokens['ApiVersionDate']} ({tokens['ApiVersionNs']})")
    print(f"  生成文件数 : {file_count}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
