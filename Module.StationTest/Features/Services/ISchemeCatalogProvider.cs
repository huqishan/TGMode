namespace Module.StationTest.Features.Services;

/// <summary>方案摘要：方案名称与按执行顺序排列的 Step 分组名称。</summary>
/// <param name="Name">方案名称，对应工位卡片方案下拉的选项。</param>
/// <param name="StepGroupNames">方案业务步骤的显示名称集合，每个步骤对应工位面板的一个 Step 分组。</param>
public sealed record SchemeInfo(string Name, IReadOnlyList<string> StepGroupNames);

/// <summary>
/// 方案目录读取器：为工位预览提供方案管理中配置的方案列表。
/// 实际配置存储由宿主（组合根）提供实现，模块内不直接依赖配置存储细节。
/// </summary>
public interface ISchemeCatalogProvider
{
    /// <summary>读取配置中的全部方案（按配置文件顺序）。</summary>
    /// <returns>方案摘要集合；无配置时返回空集合。</returns>
    IReadOnlyList<SchemeInfo> GetSchemes();
}
