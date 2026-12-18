// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供示例模块的领域服务实现，统一承接校验、唯一性检查与状态流转规则。
/// </summary>
/// <param name="sampleRepository">示例数据仓储。</param>
public sealed class SampleService(ISampleRepository sampleRepository) : ISampleService
{
    /// <inheritdoc />
    public async Task<PagedResult<SampleResponse>> GetPagedListAsync(
        string? keyword = null,
        SampleStatus? status = null,
        int pageNumber = 1,
        int pageSize = Constants.PageSize,
        CancellationToken cancellationToken = default)
    {
        PagedResult<Sample> result = await sampleRepository.GetPagedListAsync(keyword, status, pageNumber, pageSize, cancellationToken).ConfigureAwait(false);
        return new PagedResult<SampleResponse>([.. result.Items.Select(ToResponse)], result.TotalCount, result.PageNumber, result.PageSize);
    }

    /// <inheritdoc />
    public async Task<SampleResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        Sample sample = await this.GetModelByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return ToResponse(sample);
    }

    private async Task<Sample> GetModelByIdAsync(string id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new {{Product}}Exception(CommonErrors.NotFound);
        }

        Sample? sample = await sampleRepository.GetByIdAsync(id.Trim(), cancellationToken).ConfigureAwait(false);
        return sample ?? throw new {{Product}}Exception(CommonErrors.NotFound);
    }

    /// <inheritdoc />
    public async Task<SampleResponse> CreateAsync(
        SampleCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string normalizedCode = NormalizeRequired(request.Code, "code", 64);
        string normalizedName = NormalizeRequired(request.Name, "name", 200);
        string? normalizedDescription = NormalizeOptional(request.Description, "description", 1000);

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

        Sample saved = await sampleRepository.AddAsync(sample, cancellationToken).ConfigureAwait(false);
        return ToResponse(saved);
    }

    /// <inheritdoc />
    public async Task<SampleResponse> UpdateAsync(
        string id,
        SampleUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Sample existing = await this.GetModelByIdAsync(id, cancellationToken).ConfigureAwait(false);
        string normalizedName = NormalizeRequired(request.Name, "name", 200);
        string? normalizedDescription = NormalizeOptional(request.Description, "description", 1000);

        Sample updated = existing with
// {{#IF_WORKER}}
        {
            Name = normalizedName,
            Description = normalizedDescription,
            Status = request.Status,
        };
        if (updated == existing)
        {
            return ToResponse(existing);
        }

        updated = updated with
// {{#ENDIF_WORKER}}
        {
            Name = normalizedName,
            Description = normalizedDescription,
            Status = request.Status,
            ModifiedTime = DateTimeOffset.UtcNow
        };

        Sample? saved = await sampleRepository.UpdateAsync(updated, cancellationToken).ConfigureAwait(false);
        return ToResponse(saved ?? throw new {{Product}}Exception(CommonErrors.NotFound));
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

    private static SampleResponse ToResponse(Sample sample) => new(
        sample.Id, sample.Code, sample.Name, sample.Description, sample.Status.ToString(), sample.CreatedTime, sample.ModifiedTime);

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
