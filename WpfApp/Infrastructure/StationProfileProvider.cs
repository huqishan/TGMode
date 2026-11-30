using Module.Business.Features.StationConfiguration.Services;
using Module.StationTest.Features.Services;

namespace WpfApp.Infrastructure;

/// <summary>
/// 工位配置读取适配器：桥接 Business 的工位配置存储（Config\Station\*.station.json）
/// 与 StationTest 的工位预览，返回配置中所有启用的工位。
/// </summary>
internal sealed class StationProfileProvider : IStationProfileProvider
{
    /// <inheritdoc />
    public IReadOnlyList<StationProfileInfo> GetEnabledStations()
    {
        try
        {
            return StationConfigurationStore.LoadCatalog()
                .Stations
                .Where(station => station.IsEnabled)
                .Select(station => new StationProfileInfo(station.StationName, station.StationCode))
                .ToList();
        }
        catch (Exception)
        {
            // 配置读取失败（文件损坏 / IO 异常）时预览页退化为空集合，不阻断界面启动。
            return [];
        }
    }
}
