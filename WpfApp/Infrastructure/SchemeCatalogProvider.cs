using Module.Business.Features.SchemeConfiguration.Services;
using Module.StationTest.Features.Services;

namespace WpfApp.Infrastructure;

/// <summary>
/// 方案目录读取适配器：桥接 Business 的方案配置存储（方案管理保存的方案 JSON）
/// 与 StationTest 的工位预览，返回配置中的全部方案及其业务步骤分组。
/// </summary>
internal sealed class SchemeCatalogProvider : ISchemeCatalogProvider
{
    /// <inheritdoc />
    public IReadOnlyList<SchemeInfo> GetSchemes()
    {
        try
        {
            return SchemeConfigurationStore.LoadCatalog()
                .Schemes
                .Select(scheme => new SchemeInfo(
                    scheme.SchemeName,
                    scheme.Steps
                        .Where(step => step.IsStartupEnabled)
                        .OrderBy(step => step.Num)
                        .Select(step => step.DisplayName)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .ToList()))
                .ToList();
        }
        catch (Exception)
        {
            // 配置读取失败（文件损坏 / IO 异常）时预览页退化为空目录，不阻断界面启动。
            return [];
        }
    }
}
