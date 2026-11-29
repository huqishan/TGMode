using ControlLibrary;
using Newtonsoft.Json;
using Shared.Models.MES;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace Module.MES.Features.ApiConfig.ViewModels.PresentationModels;

#region 接口选项模型

/// <summary>
/// 接口通用选项。
/// </summary>
public sealed class ApiOptionItem : ViewModelBase
{
    public ApiOptionItem(string value, string displayName, string description = "")
    {
        Value = value;
        DisplayName = displayName;
        Description = description;
    }

    /// <summary>选项值。</summary>
    public string Value { get; }

    /// <summary>显示名称。</summary>
    public string DisplayName { get; }

    /// <summary>说明文本。</summary>
    public string Description { get; }
}

#endregion

#region 请求头模型

/// <summary>
/// WebApi 请求头条目。
/// </summary>
public sealed class ApiHeaderItem : ViewModelBase
{
    #region 键

    private string _key = string.Empty;

    /// <summary>请求头键名。</summary>
    public string Key
    {
        get => _key;
        set => SetField(ref _key, value);
    }

    #endregion

    #region 值

    private string _value = string.Empty;

    /// <summary>请求头键值。</summary>
    public string Value
    {
        get => _value;
        set => SetField(ref _value, value);
    }

    #endregion

    /// <summary>复制当前请求头条目。</summary>
    public ApiHeaderItem Clone()
    {
        return new ApiHeaderItem
        {
            Key = Key,
            Value = Value
        };
    }
}

#endregion

#region 接口配置模型

/// <summary>
/// 单个 MES 接口配置的绑定模型。
/// </summary>
public sealed class ApiInterfaceProfile : ViewModelBase
{
    #region 常量

    private const string DefaultTcpLocalIpAddress = "127.0.0.1";

    #endregion

    #region 构造与事件

    public ApiInterfaceProfile()
    {
        Heads.CollectionChanged += Heads_CollectionChanged;
    }

    #endregion

    #region 接口名称

    private string _apiName = "MES 接口 1";

    /// <summary>接口名称。</summary>
    public string ApiName
    {
        get => _apiName;
        set => SetProfileField(ref _apiName, value, trimString: true);
    }

    #endregion

    #region 通信类型

    private string _selectMesType = "WEBAPI";

    /// <summary>通信类型（TCP CLIENT / WEBAPI / WEBSERVICE / FTP / P-INVOKE）。</summary>
    public string SelectMESType
    {
        get => _selectMesType;
        set
        {
            string normalizedValue = NormalizeTransportType(value);
            if (!SetProfileField(ref _selectMesType, normalizedValue, trimString: false))
            {
                return;
            }
            OnPropertyChanged(nameof(TypeDisplayName));
        }
    }

    #endregion

    #region 返回结果校验字段

    private string _resultCheck = string.Empty;

    /// <summary>返回结果校验字段。</summary>
    public string ResultCheck
    {
        get => _resultCheck;
        set => SetProfileField(ref _resultCheck, value, trimString: true);
    }

    #endregion

    #region 绑定数据结构

    private string _dataStructName = string.Empty;

    /// <summary>绑定的数据结构名称。</summary>
    public string DataStructName
    {
        get => _dataStructName;
        set => SetProfileField(ref _dataStructName, value, trimString: true);
    }

    #endregion

    #region 启用接口

    private bool _isEnabledApi = true;

    /// <summary>是否启用该接口。</summary>
    public bool IsEnabledAPI
    {
        get => _isEnabledApi;
        set => SetProfileField(ref _isEnabledApi, value, trimString: false);
    }

    #endregion

    #region 显示通讯查询

    private bool _isCommunicationQueryVisible = true;

    /// <summary>是否显示通讯查询。</summary>
    public bool IsCommunicationQueryVisible
    {
        get => _isCommunicationQueryVisible;
        set => SetProfileField(ref _isCommunicationQueryVisible, value, trimString: false);
    }

    #endregion

    #region 备注

    private string _remarks = string.Empty;

    /// <summary>备注。</summary>
    public string Remarks
    {
        get => _remarks;
        set => SetProfileField(ref _remarks, value, trimString: true);
    }

    #endregion

    #region Lua 脚本

    private string _lua = string.Empty;

    /// <summary>调用前执行的 Lua 脚本。</summary>
    public string Lua
    {
        get => _lua;
        set => SetProfileField(ref _lua, value, trimString: false);
    }

    #endregion

    #region 回车触发

    private bool _isEnter;

    /// <summary>是否回车触发。</summary>
    public bool IsEnter
    {
        get => _isEnter;
        set => SetProfileField(ref _isEnter, value, trimString: false);
    }

    #endregion

    #region 启用 TCP KeepAlive

    private bool _isEnabledTcpKeepAlive;

    /// <summary>是否启用 TCP KeepAlive。</summary>
    public bool IsEnabledTCPKeepAlive
    {
        get => _isEnabledTcpKeepAlive;
        set => SetProfileField(ref _isEnabledTcpKeepAlive, value, trimString: false);
    }

    #endregion

    #region TCP 本地 IP

    private string _tcpLocalIpAddress = "127.0.0.1";

    /// <summary>TCP 本地 IP 地址。</summary>
    public string TCPLocalIpAddress
    {
        get => _tcpLocalIpAddress;
        set => SetProfileField(ref _tcpLocalIpAddress, value, trimString: true);
    }

    #endregion

    #region TCP 本地端口

    private string _tcpLocalPort = "0";

    /// <summary>TCP 本地端口。</summary>
    public string TCPLocalPort
    {
        get => _tcpLocalPort;
        set => SetProfileField(ref _tcpLocalPort, value, trimString: true);
    }

    #endregion

    #region TCP 远程 IP

    private string _tcpRemoteIpAddress = "127.0.0.1";

    /// <summary>TCP 远程 IP 地址。</summary>
    public string TCPRemoteIpAddress
    {
        get => _tcpRemoteIpAddress;
        set => SetProfileField(ref _tcpRemoteIpAddress, value, trimString: true);
    }

    #endregion

    #region TCP 远程端口

    private string _tcpRemotePort = "0";

    /// <summary>TCP 远程端口。</summary>
    public string TCPRemotePort
    {
        get => _tcpRemotePort;
        set => SetProfileField(ref _tcpRemotePort, value, trimString: true);
    }

    #endregion

    #region 接口地址

    private string _url = string.Empty;

    /// <summary>接口地址。</summary>
    public string Url
    {
        get => _url;
        set => SetProfileField(ref _url, value, trimString: false);
    }

    #endregion

    #region 用户名

    private string _userName = string.Empty;

    /// <summary>登录用户名。</summary>
    public string UserName
    {
        get => _userName;
        set => SetProfileField(ref _userName, value, trimString: false);
    }

    #endregion

    #region 密码

    private string _password = string.Empty;

    /// <summary>登录密码。</summary>
    public string Password
    {
        get => _password;
        set => SetProfileField(ref _password, value, trimString: false);
    }

    #endregion

    #region 方法名

    private string _action = string.Empty;

    /// <summary>调用的方法名。</summary>
    public string Action
    {
        get => _action;
        set => SetProfileField(ref _action, value, trimString: false);
    }

    #endregion

    #region 令牌地址

    private string _tokenUrl = string.Empty;

    /// <summary>令牌获取地址。</summary>
    public string TokenUrl
    {
        get => _tokenUrl;
        set => SetProfileField(ref _tokenUrl, value, trimString: false);
    }

    #endregion

    #region 令牌字段名

    private string _tokenName = "accessToken";

    /// <summary>令牌字段名。</summary>
    public string TokenName
    {
        get => _tokenName;
        set => SetProfileField(ref _tokenName, value, trimString: true);
    }

    #endregion

    #region 请求方式

    private string _webApiType = "POST";

    /// <summary>WebApi 请求方式（POST / GET）。</summary>
    public string WebApiType
    {
        get => _webApiType;
        set => SetProfileField(ref _webApiType, NormalizeHttpMethod(value), trimString: false);
    }

    #endregion

    #region 下载路径

    private string _downPath = string.Empty;

    /// <summary>FTP 下载路径。</summary>
    public string DownPath
    {
        get => _downPath;
        set => SetProfileField(ref _downPath, value, trimString: false);
    }

    #endregion

    #region 启用下载

    private bool _isDown;

    /// <summary>是否启用下载。</summary>
    public bool IsDown
    {
        get => _isDown;
        set => SetProfileField(ref _isDown, value, trimString: false);
    }

    #endregion

    #region 请求示例

    private string _sampleRequestBody = string.Empty;

    /// <summary>请求示例报文。</summary>
    [JsonIgnore]
    public string SampleRequestBody
    {
        get => _sampleRequestBody;
        set => SetProfileField(ref _sampleRequestBody, value, trimString: false);
    }

    #endregion

    #region 返回示例

    private string _sampleResponseBody = string.Empty;

    /// <summary>返回示例报文。</summary>
    [JsonIgnore]
    public string SampleResponseBody
    {
        get => _sampleResponseBody;
        set => SetProfileField(ref _sampleResponseBody, value, trimString: false);
    }

    #endregion

    #region 选中请求头

    private ApiHeaderItem? _selectedHeader;

    /// <summary>当前选中的请求头条目。</summary>
    public ApiHeaderItem? SelectedHeader
    {
        get => _selectedHeader;
        set
        {
            if (ReferenceEquals(_selectedHeader, value))
            {
                return;
            }

            _selectedHeader = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedHeader));
        }
    }

    /// <summary>是否已选中请求头。</summary>
    public bool HasSelectedHeader => SelectedHeader is not null;

    #endregion

    #region 请求头集合

    /// <summary>请求头集合。</summary>
    public ObservableCollection<ApiHeaderItem> Heads { get; } = new();

    #endregion

    #region 派生摘要属性

    /// <summary>通信类型显示文本。</summary>
    public string TypeDisplayName =>
        SelectMESType.ToUpperInvariant() switch
        {
            "TCP CLIENT" => "TCP Client",
            "WEBAPI" => "WebApi",
            "WEBSERVICE" => "WebService",
            "FTP" => "FTP",
            "P-INVOKE" => "P-Invoke",
            _ => SelectMESType
        };

    /// <summary>接口配置摘要。</summary>
    public string Summary
    {
        get
        {
            string structureText = string.IsNullOrWhiteSpace(DataStructName) ? "未绑定结构" : DataStructName;
            string enabledText = IsEnabledAPI ? "已启用" : "未启用";
            return $"{TypeDisplayName} / {structureText} / {enabledText}";
        }
    }

    /// <summary>请求头配置摘要。</summary>
    public string HeaderSummaryText =>
        Heads.Count == 0
            ? "未配置请求头"
            : $"已配置 {Heads.Count} 个请求头";

    /// <summary>Lua 脚本配置摘要。</summary>
    public string LuaSummaryText
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Lua))
            {
                return "未配置脚本，将按默认 SendMES 调用。";
            }

            int lineCount = Lua.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Length;
            return $"已配置脚本，共 {lineCount} 行。";
        }
    }

    #endregion

    #region 配置转换方法

    /// <summary>转换为持久化的 APIConfig 对象。</summary>
    public APIConfig ToApiConfig()
    {
        return new APIConfig
        {
            ApiName = ApiName,
            SelectMESType = NormalizeTransportType(SelectMESType),
            ResultCheck = ResultCheck,
            DataStructName = DataStructName,
            IsEnabledAPI = IsEnabledAPI,
            IsCommunicationQueryVisible = IsCommunicationQueryVisible,
            Remarks = Remarks,
            Lua = Lua,
            IsEnter = IsEnter,
            IsEnabledTCPKeepAlive = IsEnabledTCPKeepAlive,
            TCPLocalIpAddress = TCPLocalIpAddress,
            TCPLocalPort = ParsePort(TCPLocalPort),
            TCPRemoteIpAddress = TCPRemoteIpAddress,
            TCPRemotePort = ParsePort(TCPRemotePort),
            Url = Url,
            UserName = UserName,
            Password = Password,
            Action = Action,
            TokenUrl = TokenUrl,
            TokenName = TokenName,
            WebApiType = NormalizeHttpMethod(WebApiType),
            Heads = Heads
                .Where(item => !string.IsNullOrWhiteSpace(item.Key))
                .Select(item => new WebApiHeader
                {
                    Key = item.Key.Trim(),
                    Value = item.Value ?? string.Empty
                })
                .ToList(),
            DownPath = DownPath,
            IsDown = IsDown
        };
    }

    /// <summary>从持久化的 APIConfig 对象构建绑定模型。</summary>
    public static ApiInterfaceProfile FromApiConfig(APIConfig? config, string fallbackName)
    {
        ApiInterfaceProfile profile = new()
        {
            ApiName = string.IsNullOrWhiteSpace(config?.ApiName) ? fallbackName : config.ApiName.Trim(),
            SelectMESType = NormalizeTransportType(config?.SelectMESType),
            ResultCheck = config?.ResultCheck ?? string.Empty,
            DataStructName = config?.DataStructName ?? string.Empty,
            IsEnabledAPI = config?.IsEnabledAPI ?? true,
            IsCommunicationQueryVisible = config?.IsCommunicationQueryVisible ?? true,
            Remarks = config?.Remarks ?? string.Empty,
            Lua = config?.Lua ?? string.Empty,
            IsEnter = config?.IsEnter ?? false,
            IsEnabledTCPKeepAlive = config?.IsEnabledTCPKeepAlive ?? false,
            TCPLocalIpAddress = string.IsNullOrWhiteSpace(config?.TCPLocalIpAddress) ? DefaultTcpLocalIpAddress : config.TCPLocalIpAddress.Trim(),
            TCPLocalPort = (config?.TCPLocalPort ?? 0).ToString(),
            TCPRemoteIpAddress = string.IsNullOrWhiteSpace(config?.TCPRemoteIpAddress) ? DefaultTcpLocalIpAddress : config.TCPRemoteIpAddress.Trim(),
            TCPRemotePort = (config?.TCPRemotePort ?? 0).ToString(),
            Url = config?.Url ?? string.Empty,
            UserName = config?.UserName ?? string.Empty,
            Password = config?.Password ?? string.Empty,
            Action = config?.Action ?? string.Empty,
            TokenUrl = config?.TokenUrl ?? string.Empty,
            TokenName = string.IsNullOrWhiteSpace(config?.TokenName) ? "accessToken" : config.TokenName.Trim(),
            WebApiType = NormalizeHttpMethod(config?.WebApiType),
            DownPath = config?.DownPath ?? string.Empty,
            IsDown = config?.IsDown ?? false
        };

        if (config?.Heads is not null)
        {
            foreach (WebApiHeader header in config.Heads)
            {
                profile.Heads.Add(new ApiHeaderItem
                {
                    Key = header.Key ?? string.Empty,
                    Value = header.Value ?? string.Empty
                });
            }
        }

        return profile;
    }

    /// <summary>按新名称复制当前接口配置。</summary>
    public ApiInterfaceProfile Clone(string newName)
    {
        ApiInterfaceProfile clone = FromApiConfig(ToApiConfig(), newName);
        clone.ApiName = newName;
        clone.SelectedHeader = clone.Heads.FirstOrDefault();
        return clone;
    }

    #endregion

    #region 标准化方法

    private static ushort ParsePort(string value)
    {
        return ushort.TryParse(value?.Trim(), out ushort port) ? port : (ushort)0;
    }

    private static string NormalizeHttpMethod(string? value)
    {
        return string.Equals(value?.Trim(), "GET", StringComparison.OrdinalIgnoreCase)
            ? "GET"
            : "POST";
    }

    public static string NormalizeTransportType(string? value)
    {
        string normalized = value?.Trim().Replace("_", " ").Replace("-", " ").ToUpperInvariant() ?? string.Empty;
        return normalized switch
        {
            "TCPCLIENT" => "TCP CLIENT",
            "TCP CLIENT" => "TCP CLIENT",
            "WEBAPI" => "WEBAPI",
            "WEBSERVICE" => "WEBSERVICE",
            "WEB SERVICE" => "WEBSERVICE",
            "FTP" => "FTP",
            "PINVOKE" => "P-INVOKE",
            "P INVOKE" => "P-INVOKE",
            "P-INVOKE" => "P-INVOKE",
            _ => string.IsNullOrWhiteSpace(normalized) ? "WEBAPI" : normalized
        };
    }

    #endregion

    #region 集合与属性通知

    private void Heads_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HeaderSummaryText));
    }

    /// <summary>
    /// 通过 ViewModelBase 更新字段，并刷新依赖当前接口内容的摘要绑定。
    /// </summary>
    private bool SetProfileField<T>(ref T field, T value, bool trimString, [CallerMemberName] string? propertyName = null)
    {
        if (!SetField(ref field, value, trimString, propertyName))
        {
            return false;
        }

        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(LuaSummaryText));
        return true;
    }

    #endregion
}

#endregion
