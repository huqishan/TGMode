using Module.MES.Features.MesInteractionData.ViewModels.PresentationModels;

namespace Module.MES.Features.MesInteractionData.Services;

/// <summary>
/// MES 交互数据演示数据生成器：生成跨近几天的内存记录，供查询界面演示筛选与分页。
/// 接入真实 MES 交互记录存储后可整体移除。
/// </summary>
public static class MesInteractionDemoDataProvider
{
    /// <summary>生成演示记录（320 条，覆盖近 6 天，今天约占六分之一）。</summary>
    public static IEnumerable<MesInteractionRecord> CreateRows()
    {
        string[] methodTypes = ["上传测试结果", "查询工单", "过站校验", "追溯查询"];
        string[] clients = ["FCT-01 (192.168.1.21)", "FCT-02 (192.168.1.22)", "ICT-01 (192.168.1.23)", "装配扫码枪 (192.168.1.35)"];

        for (int index = 1; index <= 1000; index++)
        {
            bool isPass = index % 7 != 0;
            yield return new MesInteractionRecord
            {
                ProductId = $"P2026{(index % 8) + 1:000}{index:0000}",
                TestResult = isPass ? "PASS" : "FAIL",
                RecordTime = DateTime.Today.AddDays(-(index % 6)).AddMinutes(540 + index * 7 % 540),
                MethodType = methodTypes[(index - 1) % methodTypes.Length],
                MessageStatus = isPass
                    ? (index % 5 == 0 ? "未上传" : "已上传")
                    : (index % 3 == 0 ? "上传失败" : "未上传"),
                ClientInfo = clients[(index - 1) % clients.Length]
            };
        }
    }
}
