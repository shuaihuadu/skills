// Copyright (c) {{Company}}. All rights reserved.

using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace {{FullName}};

/// <summary>
/// 基于标准 .NET <c>.resx</c> 资源与 <see cref="ResourceManager"/> 实现的错误文案本地化器。
/// 位于 Abstractions 程序集内，不依赖 ASP.NET Core，可供 WebApi、后台 Worker 等任意宿主复用。
/// </summary>
public sealed partial class ResxErrorMessageLocalizer : IErrorMessageLocalizer
{
    /// <summary>
    /// 默认回退文化名称。
    /// </summary>
    public const string DefaultCultureName = "zh-CN";

    private static readonly string[] supportedCultureNames = ["zh-CN", "en-US"];

    private static readonly ResourceManager resourceManager = new(
        "{{FullName}}.Resources.ErrorMessages",
        typeof(ResxErrorMessageLocalizer).Assembly);

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedCultures => supportedCultureNames;

    /// <inheritdoc />
    public LocalizedErrorMessage Localize(
        string code,
        ErrorKind fallbackKind,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CultureInfo? culture = null)
    {
        CultureInfo effectiveCulture = culture ?? CultureInfo.CurrentUICulture;
        string normalizedCulture = ResolveCultureName(effectiveCulture);
        ErrorMessageTemplate template = this.ResolveTemplate(normalizedCulture, code, fallbackKind);
        CultureInfo formatCulture = CultureInfo.GetCultureInfo(normalizedCulture);
        string title = FormatTemplate(template.Title, parameters, formatCulture);
        string detail = FormatTemplate(template.Detail, parameters, formatCulture);
        return new LocalizedErrorMessage(title, detail);
    }

    /// <inheritdoc />
    public string LocalizeFieldError(FieldError fieldError, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(fieldError);
        LocalizedErrorMessage localized = this.Localize(
            fieldError.Code,
            ErrorKind.Validation,
            fieldError.Params,
            culture);
        return localized.Detail;
    }

    /// <inheritdoc />
    public bool TryGetTemplate(string cultureName, string code, out ErrorMessageTemplate? template)
    {
        if (string.IsNullOrWhiteSpace(cultureName) || string.IsNullOrWhiteSpace(code))
        {
            template = null;
            return false;
        }

        CultureInfo targetCulture = CultureInfo.GetCultureInfo(cultureName);
        ResourceSet? resourceSet = resourceManager.GetResourceSet(targetCulture, createIfNotExists: true, tryParents: false);
        string? title = resourceSet?.GetString($"{code}.title");
        string? detail = resourceSet?.GetString($"{code}.detail");

        if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(detail))
        {
            template = new ErrorMessageTemplate(title, detail);
            return true;
        }

        template = null;
        return false;
    }

    /// <summary>
    /// 将请求文化规范化为当前已支持的特定文化名称（<c>zh-CN</c> / <c>en-US</c>），不支持时回退到默认文化。
    /// </summary>
    /// <param name="culture">待解析的文化信息。</param>
    /// <returns>规范化后的支持文化名称。</returns>
    public static string ResolveCultureName(CultureInfo? culture)
    {
        if (culture is null || string.IsNullOrWhiteSpace(culture.Name))
        {
            return DefaultCultureName;
        }

        string name = culture.Name;
        foreach (string supported in supportedCultureNames)
        {
            if (string.Equals(name, supported, StringComparison.OrdinalIgnoreCase))
            {
                return supported;
            }
        }

        string twoLetter = culture.TwoLetterISOLanguageName;
        if (string.Equals(twoLetter, "zh", StringComparison.OrdinalIgnoreCase))
        {
            return "zh-CN";
        }

        if (string.Equals(twoLetter, "en", StringComparison.OrdinalIgnoreCase))
        {
            return "en-US";
        }

        return DefaultCultureName;
    }

    /// <summary>
    /// 使用命名占位符 <c>{name}</c> 安全格式化错误文案模板，缺失参数或非法花括号不会抛出异常。
    /// </summary>
    /// <param name="template">原始模板字符串。</param>
    /// <param name="parameters">公开参数字典。</param>
    /// <param name="culture">用于数值和日期格式化的文化。</param>
    /// <returns>格式化后的文本。</returns>
    public static string FormatTemplate(
        string template,
        IReadOnlyDictionary<string, object?>? parameters,
        CultureInfo culture)
    {
        if (string.IsNullOrEmpty(template) || parameters is null || parameters.Count == 0)
        {
            return template;
        }

        return PlaceholderRegex().Replace(template, match =>
        {
            string key = match.Groups["name"].Value;
            if (!TryGetParameter(parameters, key, out object? value) || value is null)
            {
                return match.Value;
            }

            return value is IFormattable formattable
                ? formattable.ToString(null, culture)
                : value.ToString() ?? string.Empty;
        });
    }

    private ErrorMessageTemplate ResolveTemplate(string cultureName, string code, ErrorKind fallbackKind)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (this.TryGetTemplate(cultureName, code, out ErrorMessageTemplate? exact) && exact is not null)
            {
                return exact;
            }

            if (!string.Equals(cultureName, DefaultCultureName, StringComparison.OrdinalIgnoreCase)
                && this.TryGetTemplate(DefaultCultureName, code, out ErrorMessageTemplate? defaultExact)
                && defaultExact is not null)
            {
                return defaultExact;
            }
        }

        string fallbackCode = GetFallbackCode(fallbackKind);
        if (this.TryGetTemplate(cultureName, fallbackCode, out ErrorMessageTemplate? kindTemplate) && kindTemplate is not null)
        {
            return kindTemplate;
        }

        if (this.TryGetTemplate(DefaultCultureName, fallbackCode, out ErrorMessageTemplate? defaultKindTemplate) && defaultKindTemplate is not null)
        {
            return defaultKindTemplate;
        }

        return new ErrorMessageTemplate(
            "Internal server error",
            "Something went wrong while processing your request. Please try again later.");
    }

    private static string GetFallbackCode(ErrorKind kind)
    {
        return kind switch
        {
            ErrorKind.InvalidRequest => CommonErrors.InvalidRequest.Code,
            ErrorKind.Validation => CommonErrors.ValidationFailed.Code,
            ErrorKind.Unauthorized => CommonErrors.Unauthorized.Code,
            ErrorKind.Forbidden => CommonErrors.Forbidden.Code,
            ErrorKind.NotFound => CommonErrors.NotFound.Code,
            ErrorKind.MethodNotAllowed => CommonErrors.MethodNotAllowed.Code,
            ErrorKind.Conflict => CommonErrors.Conflict.Code,
            ErrorKind.RateLimited => CommonErrors.RateLimited.Code,
            ErrorKind.DependencyUnavailable => CommonErrors.ServiceUnavailable.Code,
            _ => CommonErrors.InternalError.Code,
        };
    }

    private static bool TryGetParameter(
        IReadOnlyDictionary<string, object?> parameters,
        string key,
        out object? value)
    {
        if (parameters.TryGetValue(key, out value))
        {
            return true;
        }

        foreach (KeyValuePair<string, object?> entry in parameters)
        {
            if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = entry.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    [GeneratedRegex(@"\{(?<name>[a-zA-Z_][a-zA-Z0-9_]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();
}
