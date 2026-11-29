using ControlLibrary;
using Module.MES.Configuration;
using Module.MES.Features.SystemConfig.ViewModels.PresentationModels;
using Shared.Infrastructure.PackMethod;
using Shared.Models.MES;
using System;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;

namespace Module.MES.Features.SystemConfig.ViewModels;

/// <summary>
/// MES 系统配置页 ViewModel：持有保存 / 读取 / 恢复默认命令与配置读写流程，
/// 界面绑定属性集中在 <see cref="MesSystemConfigPresentationModel"/>。
/// </summary>
public sealed class MesSystemConfigViewModel : ViewModelBase
{
    #region 常量

    private static readonly string MesSystemConfigFilePath =
        MesConfigRegistry.MesSystemConfigFilePath;

    #endregion

    #region 字段

    /// <summary>界面绑定模型，承载输入与页面状态。</summary>
    private readonly MesSystemConfigPresentationModel _model;

    #endregion

    #region 构造函数

    /// <summary>
    /// 构造函数，初始化命令并读取当前通讯配置。
    /// </summary>
    public MesSystemConfigViewModel()
    {
        _model = new MesSystemConfigPresentationModel();
        SaveCommand = new RelayCommand(_ => Save());
        ReloadCommand = new RelayCommand(_ => Load());
        ResetCommand = new RelayCommand(_ => ResetToDefault());
        Load();
    }

    #endregion

    #region 属性与命令

    /// <summary>界面绑定模型，承载超时 / 重传输入与页面状态。</summary>
    public MesSystemConfigPresentationModel Model => _model;

    /// <summary>配置文件路径。</summary>
    public string ConfigFilePath => MesSystemConfigFilePath;

    /// <summary>保存配置命令。</summary>
    public ICommand SaveCommand { get; }

    /// <summary>重新读取配置命令。</summary>
    public ICommand ReloadCommand { get; }

    /// <summary>恢复默认值命令。</summary>
    public ICommand ResetCommand { get; }

    #endregion

    #region 内部方法

    /// <summary>读取通讯配置并刷新输入与页面状态。</summary>
    private void Load()
    {
        MesSystemConfig config = ReadConfig();
        _model.TimeoutText = config.TimeOut.ToString();
        _model.RetransmissionsText = config.RetransmissionsNum.ToString();
        SetPageStatus(File.Exists(MesSystemConfigFilePath)
            ? "已读取通讯配置。"
            : "未发现通讯配置，已载入默认值。", MesSystemConfigPresentationModel.NeutralBrush);
    }

    /// <summary>校验输入并保存通讯配置。</summary>
    private void Save()
    {
        if (!TryBuildConfig(out MesSystemConfig config, out string message))
        {
            SetPageStatus(message, MesSystemConfigPresentationModel.WarningBrush);
            return;
        }

        JsonHelper.SaveJson(config, MesSystemConfigFilePath);
        SetPageStatus("通讯配置已保存。", MesSystemConfigPresentationModel.SuccessBrush);
    }

    /// <summary>恢复默认值，点击保存后生效。</summary>
    private void ResetToDefault()
    {
        MesSystemConfig defaults = new();
        _model.TimeoutText = defaults.TimeOut.ToString();
        _model.RetransmissionsText = defaults.RetransmissionsNum.ToString();
        SetPageStatus("已恢复默认值，点击保存后生效。", MesSystemConfigPresentationModel.NeutralBrush);
    }

    /// <summary>解析输入文本并构建配置对象。</summary>
    private bool TryBuildConfig(out MesSystemConfig config, out string message)
    {
        config = ReadConfig();

        if (!int.TryParse(_model.TimeoutText?.Trim(), out int timeout) || timeout <= 0)
        {
            message = "接口超时时间必须是大于 0 的整数。";
            return false;
        }

        if (!int.TryParse(_model.RetransmissionsText?.Trim(), out int retransmissions) || retransmissions < 0)
        {
            message = "重传次数必须是不小于 0 的整数。";
            return false;
        }

        config.TimeOut = timeout;
        config.RetransmissionsNum = retransmissions;
        message = string.Empty;
        return true;
    }

    /// <summary>读取磁盘上的配置文件，缺失或损坏时回退默认值。</summary>
    private static MesSystemConfig ReadConfig()
    {
        try
        {
            return JsonHelper.ReadJson<MesSystemConfig>(MesSystemConfigFilePath) ?? new MesSystemConfig();
        }
        catch
        {
            return new MesSystemConfig();
        }
    }

    /// <summary>统一刷新页面状态文本与颜色。</summary>
    private void SetPageStatus(string text, Brush brush)
    {
        _model.PageStatusText = text;
        _model.PageStatusBrush = brush;
    }

    #endregion
}
