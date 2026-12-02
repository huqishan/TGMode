using ControlLibrary;

namespace Module.MES.Features.MesInteractionData.ViewModels.PresentationModels;

/// <summary>
/// MES 交互数据行模型：一条 MES 报文交互记录的展示信息。
/// </summary>
public sealed class MesInteractionRecord : ViewModelBase
{
    private bool _isSelected;
    private string _messageStatus = string.Empty;

    /// <summary>行复选框选中状态，手动上传按勾选行执行。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    /// <summary>产品 ID。</summary>
    public string ProductId { get; set; } = string.Empty;

    /// <summary>测试结果（PASS / FAIL）。</summary>
    public string TestResult { get; set; } = string.Empty;

    /// <summary>记录时间。</summary>
    public DateTime RecordTime { get; set; }

    /// <summary>方法类型（MES 接口方法名）。</summary>
    public string MethodType { get; set; } = string.Empty;

    /// <summary>消息状态（已上传 / 未上传 / 上传失败）。</summary>
    public string MessageStatus
    {
        get => _messageStatus;
        set => SetField(ref _messageStatus, value);
    }

    /// <summary>客户端信息（来源工位 / IP）。</summary>
    public string ClientInfo { get; set; } = string.Empty;
}
