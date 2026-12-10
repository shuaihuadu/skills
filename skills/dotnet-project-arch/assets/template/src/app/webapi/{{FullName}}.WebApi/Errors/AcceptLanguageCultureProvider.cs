// Copyright (c) {{Company}}. All rights reserved.

using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Net.Http.Headers;

namespace {{FullName}}.WebApi;

/// <summary>
/// 解析请求头 <c>Accept-Language</c> 并按权重匹配项目支持的特定文化（<c>zh-CN</c> / <c>en-US</c>），
/// 同时兼容调用方仅发送父级语言标识（如 <c>en</c>、<c>zh</c>）或同语系区域标识（如 <c>en-GB</c>、<c>zh-Hans</c>）。
/// </summary>
/// <remarks>
/// ASP.NET Core 默认的 <see cref="AcceptLanguageHeaderRequestCultureProvider"/> 仅在请求头标签与
/// <c>SupportedUICultures</c> 精确匹配时才命中，无法将 <c>en</c> 或 <c>en-GB</c> 映射到特定文化 <c>en-US</c>。
/// 本提供器按 HTTP <c>q</c> 权重顺序将同语系标签归一化为项目已支持的特定文化；若无匹配项则返回空结果，
/// 由中间件回退至默认请求文化。
/// </remarks>
public sealed class AcceptLanguageCultureProvider : RequestCultureProvider
{
    /// <inheritdoc />
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        // 通过强类型请求头解析 Accept-Language 列表及其可选 q 权重值。
        IList<StringWithQualityHeaderValue> acceptLanguages = httpContext.Request.GetTypedHeaders().AcceptLanguage;
        if (acceptLanguages is null || acceptLanguages.Count == 0)
        {
            return NullProviderCultureResult;
        }

        // 按 RFC 9110 约定，未显式声明 q 值时默认权重为 1.0；LINQ OrderByDescending 为稳定排序，
        // 权重相同时保留客户端在请求头中的声明先后顺序。
        foreach (StringWithQualityHeaderValue entry in acceptLanguages.OrderByDescending(item => item.Quality ?? 1.0))
        {
            // q=0 表示客户端明确拒绝该语言；空白标签直接跳过。
            if (entry.Quality == 0.0 || string.IsNullOrWhiteSpace(entry.Value.Value))
            {
                continue;
            }

            string rawTag = entry.Value.Value.Trim();
            // 通配符 "*" 不指定具体语种，跳过并由后续候选项或默认文化兜底。
            if (rawTag == "*")
            {
                continue;
            }

            if (TryMatchSupportedCulture(rawTag, out string matchedCulture))
            {
                return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(matchedCulture));
            }
        }

        // 未命中任何已支持语系时返回空结果，交由 RequestLocalizationMiddleware 应用默认文化（zh-CN）。
        return NullProviderCultureResult;
    }

    /// <summary>
    /// 将单个 BCP 47 语言标签按语系归一化为项目已支持的特定文化名称。
    /// </summary>
    /// <param name="languageTag">从请求头提取的语言标签（如 <c>en</c>、<c>en-GB</c>、<c>zh-Hans</c>）。</param>
    /// <param name="matchedCulture">匹配成功时输出对应的特定文化名称；失败时为空字符串。</param>
    /// <returns>命中已支持语系时返回 <see langword="true" />，否则返回 <see langword="false" />。</returns>
    private static bool TryMatchSupportedCulture(string languageTag, out string matchedCulture)
    {
        try
        {
            // 借助 CultureInfo 解析 BCP 47 标签并提取 ISO 639-1 两位语言码，
            // 从而统一覆盖中性文化（en/zh）、脚本变体（zh-Hans）及同语系地区变体（en-GB/zh-HK）。
            CultureInfo parsed = CultureInfo.GetCultureInfo(languageTag);
            string twoLetter = parsed.TwoLetterISOLanguageName;
            if (string.Equals(twoLetter, "zh", StringComparison.OrdinalIgnoreCase))
            {
                matchedCulture = "zh-CN";
                return true;
            }

            if (string.Equals(twoLetter, "en", StringComparison.OrdinalIgnoreCase))
            {
                matchedCulture = "en-US";
                return true;
            }
        }
        catch (CultureNotFoundException)
        {
            // 客户端可能携带非标准或伪造的语言标签，吞掉解析异常并继续尝试下一个候选项。
        }

        matchedCulture = string.Empty;
        return false;
    }
}
