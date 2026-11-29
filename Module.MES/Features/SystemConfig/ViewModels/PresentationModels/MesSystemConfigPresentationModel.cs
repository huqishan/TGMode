using System.Windows.Media;
using ControlLibrary;

namespace Module.MES.Features.SystemConfig.ViewModels.PresentationModels;

/// <summary>
/// MES 系统配置页绑定模型：承载超时时间、重传次数输入与页面状态展示。
/// 输入变化时联动刷新对应的摘要文案。
/// </summary>
public sealed class MesSystemConfigPresentationModel : ViewModelBase
{
    #region 超时时间

    private string _timeoutText = "10";

    /// <summary>接口超时时间（文本输入）。</summary>
    public string TimeoutText
    {
        get => _timeoutText;
        set
        {
            if (SetField(ref _timeoutText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(TimeoutSummary));
            }
        }
    }

    /// <summary>超时时间摘要文案。</summary>
    public string TimeoutSummary => int.TryParse(TimeoutText, out int seconds) && seconds > 0
        ? $"{seconds} 秒"
        : "请输入大于 0 的整数";

    #endregion

    #region 重传次数

    private string _retransmissionsText = "0";

    /// <summary>重传次数（文本输入）。</summary>
    public string RetransmissionsText
    {
        get => _retransmissionsText;
        set
        {
            if (SetField(ref _retransmissionsText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(RetrySummary));
            }
        }
    }

    /// <summary>重传次数摘要文案。</summary>
    public string RetrySummary => int.TryParse(RetransmissionsText, out int count) && count >= 0
        ? $"{count} 次"
        : "请输入不小于 0 的整数";

    #endregion

    #region 页面状态文本

    private string _pageStatusText = "等待编辑";

    /// <summary>页面状态提示文本。</summary>
    public string PageStatusText
    {
        get => _pageStatusText;
        set => SetField(ref _pageStatusText, value);
    }

    #endregion

    #region 页面状态颜色

    private Brush _pageStatusBrush = SystemBrushes.Neutral;

    /// <summary>页面状态提示颜色。</summary>
    public Brush PageStatusBrush
    {
        get => _pageStatusBrush;
        set => SetField(ref _pageStatusBrush, value);
    }

    #endregion

    #region 状态颜色缓存

    private static class SystemBrushes
    {
        public static readonly Brush Success =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));

        public static readonly Brush Warning =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EA580C"));

        public static readonly Brush Neutral =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));
    }

    /// <summary>成功提示颜色。</summary>
    public static Brush SuccessBrush => SystemBrushes.Success;

    /// <summary>警告提示颜色。</summary>
    public static Brush WarningBrush => SystemBrushes.Warning;

    /// <summary>中性提示颜色。</summary>
    public static Brush NeutralBrush => SystemBrushes.Neutral;

    #endregion
}
