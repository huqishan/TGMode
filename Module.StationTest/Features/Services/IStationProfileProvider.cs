namespace Module.StationTest.Features.Services;

/// <summary>工位配置摘要：工位预览卡片所需的最小信息。</summary>
/// <param name="StationName">工位名称。</param>
/// <param name="StationCode">工位编号。</param>
public sealed record StationProfileInfo(string StationName, string StationCode);

/// <summary>
/// 工位配置读取器：为工位预览提供配置文件中启用的工位列表。
/// 实际配置存储由宿主（组合根）提供实现，模块内不直接依赖配置存储细节。
/// </summary>
public interface IStationProfileProvider
{
    /// <summary>读取配置中所有启用的工位（按配置文件顺序）。</summary>
    /// <returns>启用的工位摘要集合；无配置时返回空集合。</returns>
    IReadOnlyList<StationProfileInfo> GetEnabledStations();
}
