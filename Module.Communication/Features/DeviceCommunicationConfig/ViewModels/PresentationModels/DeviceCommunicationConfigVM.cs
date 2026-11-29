using ControlLibrary;
using Shared.Abstractions.Enum;
using System.Windows.Media;

namespace Module.Communication.Features.DeviceCommunicationConfig.ViewModels.PresentationModels
{
    #region 通用选项模型

    /// <summary>
    /// 通信类型下拉选项。
    /// </summary>
    public sealed class CommunicationTypeOption
    {
        /// <summary>
        /// 创建通信类型选项。
        /// </summary>
        /// <param name="value">通信配置类型标识。</param>
        /// <param name="displayName">显示名称。</param>
        /// <param name="description">说明文本。</param>
        public CommunicationTypeOption(string value, string displayName, string description)
        {
            Value = value;
            DisplayName = displayName;
            Description = description;
        }

        /// <summary>
        /// 通信配置类型标识。
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// 显示名称。
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// 说明文本。
        /// </summary>
        public string Description { get; }

    }

    /// <summary>
    /// 通用值与显示文本选项。
    /// </summary>
    public sealed class SelectionOption
    {
        /// <summary>
        /// 创建通用下拉选项。
        /// </summary>
        /// <param name="value">选项值。</param>
        /// <param name="displayName">选项显示文本。</param>
        public SelectionOption(string value, string displayName)
        {
            Value = value;
            DisplayName = displayName;
        }

        /// <summary>
        /// 选项值。
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// 选项显示文本。
        /// </summary>
        public string DisplayName { get; }
    }

    /// <summary>
    /// TCP 服务端已连接客户端选项。
    /// </summary>
    public sealed class ConnectedClientOption
    {
        /// <summary>
        /// 创建 TCP 服务端客户端选项。
        /// </summary>
        /// <param name="clientId">客户端标识。</param>
        /// <param name="displayName">显示名称。</param>
        /// <param name="address">客户端地址。</param>
        /// <param name="port">客户端端口。</param>
        public ConnectedClientOption(string clientId, string displayName, string address, int port)
        {
            ClientId = clientId;
            DisplayName = displayName;
            Address = address;
            Port = port;
        }

        /// <summary>
        /// 客户端标识。
        /// </summary>
        public string ClientId { get; }

        /// <summary>
        /// 显示名称。
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// 客户端地址。
        /// </summary>
        public string Address { get; }

        /// <summary>
        /// 客户端端口。
        /// </summary>
        public int Port { get; }
    }

    /// <summary>
    /// 可关联协议选项。
    /// </summary>
    public sealed class AvailableProtocolOption
    {
        /// <summary>
        /// 创建可关联协议选项。
        /// </summary>
        /// <param name="name">协议名称。</param>
        /// <param name="filePath">协议文件路径。</param>
        /// <param name="summary">协议摘要。</param>
        public AvailableProtocolOption(string name, string filePath, string summary)
        {
            Name = name;
            FilePath = filePath;
            Summary = summary;
        }

        /// <summary>
        /// 协议名称。
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// 协议文件路径。
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// 协议摘要。
        /// </summary>
        public string Summary { get; }
    }

    /// <summary>
    /// 支持协议中的指令选项。
    /// </summary>
    public sealed class SupportedProtocolCommandOption
    {
        /// <summary>
        /// 创建支持协议指令选项。
        /// </summary>
        /// <param name="protocolName">协议名称。</param>
        /// <param name="protocolFilePath">协议文件路径。</param>
        /// <param name="commandName">指令名称。</param>
        /// <param name="summary">指令摘要。</param>
        /// <param name="previewMessage">预览报文。</param>
        /// <param name="fillMessage">填充报文。</param>
        /// <param name="canFill">是否允许填充到发送框。</param>
        public SupportedProtocolCommandOption(
            string protocolName,
            string protocolFilePath,
            string commandName,
            string summary,
            string previewMessage,
            string fillMessage,
            bool canFill)
        {
            ProtocolName = protocolName;
            ProtocolFilePath = protocolFilePath;
            CommandName = commandName;
            Summary = summary;
            PreviewMessage = previewMessage;
            FillMessage = fillMessage;
            CanFill = canFill;
        }

        /// <summary>
        /// 协议名称。
        /// </summary>
        public string ProtocolName { get; }

        /// <summary>
        /// 协议文件路径。
        /// </summary>
        public string ProtocolFilePath { get; }

        /// <summary>
        /// 指令名称。
        /// </summary>
        public string CommandName { get; }

        /// <summary>
        /// 指令摘要。
        /// </summary>
        public string Summary { get; }

        /// <summary>
        /// 预览报文。
        /// </summary>
        public string PreviewMessage { get; }

        /// <summary>
        /// 填充报文。
        /// </summary>
        public string FillMessage { get; }

        /// <summary>
        /// 是否允许填充到发送框。
        /// </summary>
        public bool CanFill { get; }

        /// <summary>
        /// 指令显示名称。
        /// </summary>
        public string DisplayName => $"{ProtocolName} / {CommandName}";
    }

    #endregion

    #region 设备通信配置页绑定模型

    /// <summary>
    /// 设备通信配置页绑定模型：承载搜索文本、报文收发文本、PLC 测试输入、抽屉状态与通信状态展示。
    /// </summary>
    public sealed class DeviceCommunicationConfigPresentationModel : ViewModelBase
    {
        #region 配置列表搜索文本

        private string _searchText = string.Empty;

        /// <summary>左侧配置列表搜索关键字。</summary>
        public string SearchText
        {
            get => _searchText;
            set => SetField(ref _searchText, value ?? string.Empty);
        }

        #endregion

        #region 协议库搜索文本

        private string _availableProtocolSearchText = string.Empty;

        /// <summary>协议列表抽屉搜索关键字。</summary>
        public string AvailableProtocolSearchText
        {
            get => _availableProtocolSearchText;
            set => SetField(ref _availableProtocolSearchText, value ?? string.Empty);
        }

        #endregion

        #region 指令库搜索文本

        private string _supportedProtocolCommandSearchText = string.Empty;

        /// <summary>指令列表抽屉搜索关键字。</summary>
        public string SupportedProtocolCommandSearchText
        {
            get => _supportedProtocolCommandSearchText;
            set => SetField(ref _supportedProtocolCommandSearchText, value ?? string.Empty);
        }

        #endregion

        #region 报文发送文本

        private string _sendText = string.Empty;

        /// <summary>当前待发送报文。</summary>
        public string SendText
        {
            get => _sendText;
            set => SetField(ref _sendText, value ?? string.Empty);
        }

        #endregion

        #region 接收日志文本

        private string _receiveText = string.Empty;

        /// <summary>接收区和日志区的完整文本内容。</summary>
        public string ReceiveText
        {
            get => _receiveText;
            set => SetField(ref _receiveText, value ?? string.Empty);
        }

        #endregion

        #region PLC 测试地址

        private string _plcAddress = "D100";

        /// <summary>PLC 读写测试地址。</summary>
        public string PlcAddress
        {
            get => _plcAddress;
            set => SetField(ref _plcAddress, value ?? string.Empty);
        }

        #endregion

        #region PLC 测试长度

        private string _plcLength = "1";

        /// <summary>PLC 读写测试长度。</summary>
        public string PlcLength
        {
            get => _plcLength;
            set => SetField(ref _plcLength, value ?? string.Empty);
        }

        #endregion

        #region PLC 写入值

        private string _plcWriteValue = "0";

        /// <summary>PLC 写入测试值。</summary>
        public string PlcWriteValue
        {
            get => _plcWriteValue;
            set => SetField(ref _plcWriteValue, value ?? string.Empty);
        }

        #endregion

        #region PLC 测试数据类型

        private string _selectedPlcDataType = DataType.Decimal.ToString();

        /// <summary>PLC 读写测试当前选择的数据类型。</summary>
        public string SelectedPlcDataType
        {
            get => _selectedPlcDataType;
            set => SetField(ref _selectedPlcDataType, value ?? DataType.Decimal.ToString());
        }

        #endregion

        #region 选中的服务端客户端

        private ConnectedClientOption? _selectedServerClient;

        /// <summary>TCP 服务端模式下当前选中的客户端。</summary>
        public ConnectedClientOption? SelectedServerClient
        {
            get => _selectedServerClient;
            set => SetField(ref _selectedServerClient, value);
        }

        #endregion

        #region 协议列表抽屉打开状态

        private bool _isProtocolLibraryOpen;

        /// <summary>协议列表抽屉是否处于打开状态。</summary>
        public bool IsProtocolLibraryOpen
        {
            get => _isProtocolLibraryOpen;
            set => SetField(ref _isProtocolLibraryOpen, value);
        }

        #endregion

        #region 指令列表抽屉打开状态

        private bool _isProtocolCommandLibraryOpen;

        /// <summary>指令列表抽屉是否处于打开状态。</summary>
        public bool IsProtocolCommandLibraryOpen
        {
            get => _isProtocolCommandLibraryOpen;
            set => SetField(ref _isProtocolCommandLibraryOpen, value);
        }

        #endregion

        #region 通信状态文本

        private string _connectionStatusText = "未连接";

        /// <summary>顶部通信状态文案。</summary>
        public string ConnectionStatusText
        {
            get => _connectionStatusText;
            set => SetField(ref _connectionStatusText, value);
        }

        #endregion

        #region 通信状态颜色

        private Brush _connectionStatusBrush = StatusBrushes.Neutral;

        /// <summary>顶部通信状态文案对应的画刷。</summary>
        public Brush ConnectionStatusBrush
        {
            get => _connectionStatusBrush;
            set => SetField(ref _connectionStatusBrush, value);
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

        /// <summary>成功状态颜色。</summary>
        public static Brush SuccessBrush => StatusBrushes.Success;

        /// <summary>警告状态颜色。</summary>
        public static Brush WarningBrush => StatusBrushes.Warning;

        /// <summary>中性状态颜色。</summary>
        public static Brush NeutralBrush => StatusBrushes.Neutral;

        #endregion
    }

    #endregion
}
