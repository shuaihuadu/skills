// Copyright (c) {{Company}}. All rights reserved.

using System.Globalization;

namespace {{FullName}};

/// <summary>
/// 根据错误码、语义分类、公开参数及目标文化渲染本地化的错误文案。
/// </summary>
public interface IErrorMessageLocalizer
{
    /// <summary>
    /// 获取当前已支持的全部语言标识（如 <c>zh-CN</c>、<c>en-US</c>）。
    /// </summary>
    IReadOnlyList<string> SupportedCultures { get; }

    /// <summary>
    /// 使用当前线程的 UI 文化或指定文化，将错误码与公开参数渲染为本地化标题与详情。
    /// </summary>
    /// <param name="code">标准错误码。</param>
    /// <param name="fallbackKind">找不到错误码模板时的语义降级分类。</param>
    /// <param name="parameters">用于占位符替换的脱敏公开参数。</param>
    /// <param name="culture">目标文化；为 <see langword="null" /> 时使用 <see cref="CultureInfo.CurrentUICulture" />。</param>
    /// <returns>渲染后的本地化错误文案。</returns>
    LocalizedErrorMessage Localize(
        string code,
        ErrorKind fallbackKind,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CultureInfo? culture = null);

    /// <summary>
    /// 将单个字段校验错误渲染为面向用户的本地化提示语。
    /// </summary>
    /// <param name="fieldError">字段校验错误。</param>
    /// <param name="culture">目标文化；为 <see langword="null" /> 时使用 <see cref="CultureInfo.CurrentUICulture" />。</param>
    /// <returns>渲染后的字段提示消息。</returns>
    string LocalizeFieldError(FieldError fieldError, CultureInfo? culture = null);

    /// <summary>
    /// 尝试获取指定文化与错误码对应的原始模板，供完整性校验测试使用。
    /// </summary>
    /// <param name="cultureName">文化名称（如 <c>zh-CN</c> 或 <c>en-US</c>）。</param>
    /// <param name="code">标准错误码。</param>
    /// <param name="template">找到的原始模板。</param>
    /// <returns>存在模板时返回 <see langword="true" />，否则返回 <see langword="false" />。</returns>
    bool TryGetTemplate(string cultureName, string code, out ErrorMessageTemplate? template);
}
