// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供示例模块的领域服务实现，统一承接校验、唯一性检查与状态流转规则。
/// </summary>
/// <param name="sampleRepository">示例数据仓储。</param>
public sealed class SampleService(ISampleRepository sampleRepository) : ISampleService
{
    /// <inheritdoc />
    public Task<PagedResult<Sample>> GetPagedListAsync(
        string? keyword = null,
        SampleStatus? status = null,
        int pageNumber = 1,
        int pageSize = Constants.PageSize,
        CancellationToken cancellationToken = default)
    {
        return sampleRepository.GetPagedListAsync(keyword, status, pageNumber, pageSize, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Sample> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new {{Product}}Exception(CommonErrors.NotFound);
        }

        Sample? sample = await sampleRepository.GetByIdAsync(id.Trim(), cancellationToken).ConfigureAwait(false);
        return sample ?? throw new {{Product}}Exception(CommonErrors.NotFound);
    }

    /// <inheritdoc />
    public async Task<Sample> CreateAsync(
        string code,
        string name,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        string normalizedCode = NormalizeRequired(code, "code", 64);
        string normalizedName = NormalizeRequired(name, "name", 200);
        string? normalizedDescription = NormalizeOptional(description, "description", 1000);

        bool exists = await sampleRepository.ExistsByCodeAsync(normalizedCode, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            throw new ConflictException(
                CommonErrors.Conflict,
                diagnosticMessage: $"Sample code '{normalizedCode}' already exists.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Sample sample = new(
            Id: Guid.NewBusinessId(),
            Code: normalizedCode,
            Name: normalizedName,
            Description: normalizedDescription,
            Status: SampleStatus.Active,
            CreatedTime: now,
            ModifiedTime: now);

        return await sampleRepository.AddAsync(sample, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Sample> UpdateAsync(
        string id,
        string name,
        string? description,
        SampleStatus status,
        CancellationToken cancellationToken = default)
    {
        Sample existing = await this.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        string normalizedName = NormalizeRequired(name, "name", 200);
        string? normalizedDescription = NormalizeOptional(description, "description", 1000);

        Sample updated = existing with
        {
            Name = normalizedName,
            Description = normalizedDescription,
            Status = status,
            ModifiedTime = DateTimeOffset.UtcNow
        };

        Sample? saved = await sampleRepository.UpdateAsync(updated, cancellationToken).ConfigureAwait(false);
        return saved ?? throw new {{Product}}Exception(CommonErrors.NotFound);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new {{Product}}Exception(CommonErrors.NotFound);
        }

        bool deleted = await sampleRepository.DeleteAsync(id.Trim(), cancellationToken).ConfigureAwait(false);
        if (!deleted)
        {
            throw new {{Product}}Exception(CommonErrors.NotFound);
        }
    }

    private static string NormalizeRequired(string value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new {{Product}}Exception(
                CommonErrors.ValidationFailed,
                fieldErrors: [new FieldError(fieldName, CommonErrors.ValidationRequired.Code)]);
        }

        string trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new {{Product}}Exception(
                CommonErrors.ValidationFailed,
                fieldErrors: [new FieldError(
                    fieldName,
                    CommonErrors.ValidationMaxLength.Code,
                    new Dictionary<string, object?> { ["max"] = maxLength })]);
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new {{Product}}Exception(
                CommonErrors.ValidationFailed,
                fieldErrors: [new FieldError(
                    fieldName,
                    CommonErrors.ValidationMaxLength.Code,
                    new Dictionary<string, object?> { ["max"] = maxLength })]);
        }

        return trimmed;
    }
}
