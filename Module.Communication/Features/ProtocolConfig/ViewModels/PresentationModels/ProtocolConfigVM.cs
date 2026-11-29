using System.Windows.Media;
using ControlLibrary;

namespace Module.Communication.Features.ProtocolConfig.ViewModels.PresentationModels;

/// <summary>
/// 协议通用下拉选项。
/// </summary>
public sealed class ProtocolOption<T>
{
    public ProtocolOption(T value, string displayName, string description)
    {
        Value = value;
        DisplayName = displayName;
        Description = description;
    }

    public T Value { get; }

    public string DisplayName { get; }

    public string Description { get; }
}

/// <summary>
/// 协议配置页绑定模型：承载搜索文本、指令抽屉状态、页面状态与预览文本等界面属性。
/// </summary>
public sealed class ProtocolConfigPresentationModel : ViewModelBase
{
    #region 搜索文本

    private string _searchText = string.Empty;

    /// <summary>协议配置列表搜索文本。</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetField(ref _searchText, value ?? string.Empty);
    }

    #endregion

    #region 指令抽屉打开状态

    private bool _isCommandDrawerOpen;

    /// <summary>指令抽屉打开状态。</summary>
    public bool IsCommandDrawerOpen
    {
        get => _isCommandDrawerOpen;
        set => SetField(ref _isCommandDrawerOpen, value);
    }

    #endregion

    #region 页面状态文本

    private string _pageStatusText = "等待初始化";

    /// <summary>页面状态文本。</summary>
    public string PageStatusText
    {
        get => _pageStatusText;
        set => SetField(ref _pageStatusText, value);
    }

    #endregion

    #region 页面状态颜色

    private Brush _pageStatusBrush = StatusBrushes.Neutral;

    /// <summary>页面状态颜色。</summary>
    public Brush PageStatusBrush
    {
        get => _pageStatusBrush;
        set => SetField(ref _pageStatusBrush, value);
    }

    #endregion

    #region 发送预览状态文本

    private string _requestPreviewStatusText = "等待输入";

    /// <summary>发送预览状态文本。</summary>
    public string RequestPreviewStatusText
    {
        get => _requestPreviewStatusText;
        set => SetField(ref _requestPreviewStatusText, value);
    }

    #endregion

    #region 发送预览状态颜色

    private Brush _requestPreviewStatusBrush = StatusBrushes.Neutral;

    /// <summary>发送预览状态颜色。</summary>
    public Brush RequestPreviewStatusBrush
    {
        get => _requestPreviewStatusBrush;
        set => SetField(ref _requestPreviewStatusBrush, value);
    }

    #endregion

    #region 返回预览状态文本

    private string _responsePreviewStatusText = "等待输入";

    /// <summary>返回预览状态文本。</summary>
    public string ResponsePreviewStatusText
    {
        get => _responsePreviewStatusText;
        set => SetField(ref _responsePreviewStatusText, value);
    }

    #endregion

    #region 返回预览状态颜色

    private Brush _responsePreviewStatusBrush = StatusBrushes.Neutral;

    /// <summary>返回预览状态颜色。</summary>
    public Brush ResponsePreviewStatusBrush
    {
        get => _responsePreviewStatusBrush;
        set => SetField(ref _responsePreviewStatusBrush, value);
    }

    #endregion

    #region 发送预览文本

    private string _requestPreviewText = "请先选择或创建一个协议配置。";

    /// <summary>发送预览文本。</summary>
    public string RequestPreviewText
    {
        get => _requestPreviewText;
        set => SetField(ref _requestPreviewText, value);
    }

    #endregion

    #region 返回预览文本

    private string _responsePreviewText = "请填写示例返回数据后查看解析预览。";

    /// <summary>返回预览文本。</summary>
    public string ResponsePreviewText
    {
        get => _responsePreviewText;
        set => SetField(ref _responsePreviewText, value);
    }

    #endregion

    #region 生成指令文本

    private string _generatedCommandText = string.Empty;

    /// <summary>生成指令文本。</summary>
    public string GeneratedCommandText
    {
        get => _generatedCommandText;
        set => SetField(ref _generatedCommandText, value);
    }

    #endregion

    #region 解析结果文本

    private string _parsedResultText = string.Empty;

    /// <summary>解析结果文本。</summary>
    public string ParsedResultText
    {
        get => _parsedResultText;
        set => SetField(ref _parsedResultText, value);
    }

    #endregion

    #region 状态颜色缓存

    private static class StatusBrushes
    {
        public static readonly Brush Success =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));

        public static readonly Brush Warning =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EA580C"));

        public static readonly Brush Neutral =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));
    }

    /// <summary>成功提示颜色。</summary>
    public static Brush SuccessBrush => StatusBrushes.Success;

    /// <summary>警告提示颜色。</summary>
    public static Brush WarningBrush => StatusBrushes.Warning;

    /// <summary>中性提示颜色。</summary>
    public static Brush NeutralBrush => StatusBrushes.Neutral;

    #endregion
}
