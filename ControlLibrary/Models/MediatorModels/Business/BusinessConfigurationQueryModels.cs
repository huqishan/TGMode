using Shared.Infrastructure.Mediator;
using System.Collections.Generic;

namespace ControlLibrary.Models.MediatorModels.Business;

public sealed record GetBusinessSchemesRequest : IRequest<GetBusinessSchemesResponse>;

public sealed record GetBusinessStationsRequest : IRequest<GetBusinessStationsResponse>;

public sealed record GetBusinessSchemesResponse(IReadOnlyList<BusinessSchemeInfo> Schemes);

public sealed record GetBusinessStationsResponse(IReadOnlyList<BusinessStationInfo> Stations);

public sealed record BusinessSchemeInfo(
    string Id,
    string SchemeName,
    IReadOnlyList<BusinessSchemeStepInfo> BusinessSteps);

/// <summary>
/// 方案业务步骤摘要（跨模块查询契约）。
/// </summary>
/// <param name="Id">步骤唯一标识。</param>
/// <param name="DisplayOrder">在方案中的执行序号（从 1 开始）。</param>
/// <param name="DisplayName">步骤显示名称（用户自定义标签）。</param>
/// <param name="BusinessName">所引用业务的名称（执行键）。</param>
/// <param name="OperationCount">所引用业务包含的操作数量。</param>
public sealed record BusinessSchemeStepInfo(
    string Id,
    int DisplayOrder,
    string DisplayName,
    string BusinessName,
    int OperationCount);

public sealed record BusinessStationInfo(
    string Id,
    string StationName,
    string StationCode,
    bool IsEnabled);
