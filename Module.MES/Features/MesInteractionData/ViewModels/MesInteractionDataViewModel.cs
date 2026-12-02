using ControlLibrary;
using Module.MES.Features.MesInteractionData.Services;
using Module.MES.Features.MesInteractionData.ViewModels.PresentationModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;

namespace Module.MES.Features.MesInteractionData.ViewModels;

/// <summary>
/// MES 交互数据查询界面：按时间段、结果、方法类型与产品 ID 过滤 MES 报文交互记录，
/// 支持分页浏览与手动上传未上传记录。当前为内存演示数据，
/// 接入真实 MES 交互记录存储后仅需替换数据源与查询实现。
/// </summary>
public sealed partial class MesInteractionDataViewModel : ViewModelBase
{
    /// <summary>测试结果筛选选项。</summary>
    private static readonly string[] ResultOptionItems = ["全部", "PASS", "FAIL"];

    /// <summary>方法类型筛选选项（MES 接口方法名）。</summary>
    private static readonly string[] MethodTypeOptionItems = ["全部", "上传测试结果", "查询工单", "过站校验", "追溯查询"];

    /// <summary>每页条数选项。</summary>
    private static readonly int[] PageSizeOptionItems = [20, 50, 100, 200];

    private static readonly Brush SuccessBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
    private static readonly Brush WarningBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D97706"));
    private static readonly Brush NeutralBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));

    /// <summary>数据全集；接入真实存储后替换为查询结果。</summary>
    private readonly List<MesInteractionRecord> _allRecords;

    /// <summary>当前筛选后的记录，分页数据由它切片。</summary>
    private List<MesInteractionRecord> _filteredRecords = [];

    private readonly RelayCommand _goToPageCommand;

    // 起止日期默认为空（不限），首次加载展示全部记录；由时间段控件点选或清空图标改变。
    private DateTime? _startDate = DateTime.Today;
    private DateTime? _endDate = DateTime.Today;
    private string _selectedResult = "全部";
    private string _selectedMethodType = "全部";
    private string _startTimeText = "00:00";
    private string _endTimeText = "23:59";
    private string _productId = string.Empty;
    private int _pageIndex = 1;
    private int _pageSize = 100;
    private int _totalCount;
    private bool _isAllSelected;
    private string _pageStatusText = "就绪";
    private Brush _pageStatusBrush = NeutralBrush;

    /// <summary>构造函数，生成演示数据并执行一次默认查询。</summary>
    public MesInteractionDataViewModel()
    {
        _allRecords = MesInteractionDemoDataProvider.CreateRows().ToList();
        Records = [];

        QueryCommand = new RelayCommand(_ => ExecuteQuery());
        ManualUploadCommand = new RelayCommand(_ => ExecuteManualUpload());
        _goToPageCommand = new RelayCommand(parameter =>
        {
            if (parameter is int page)
            {
                GoToPage(page);
            }
        });

        ExecuteQuery();
    }

    /// <summary>当前页展示的记录。</summary>
    public ObservableCollection<MesInteractionRecord> Records { get; }

    /// <summary>按全部筛选条件（含时间段）查询。</summary>
    public ICommand QueryCommand { get; }

    /// <summary>手动上传：把勾选的未上传 / 上传失败记录置为已上传。</summary>
    public ICommand ManualUploadCommand { get; }

    /// <summary>跳转到指定页码，参数为页码数字。</summary>
    public ICommand GoToPageCommand => _goToPageCommand;

    /// <summary>测试结果筛选选项。</summary>
    public IReadOnlyList<string> ResultOptions => ResultOptionItems;

    /// <summary>选中的测试结果。</summary>
    public string SelectedResult
    {
        get => _selectedResult;
        set => SetField(ref _selectedResult, value);
    }

    /// <summary>方法类型筛选选项。</summary>
    public IReadOnlyList<string> MethodTypeOptions => MethodTypeOptionItems;

    /// <summary>选中的方法类型。</summary>
    public string SelectedMethodType
    {
        get => _selectedMethodType;
        set => SetField(ref _selectedMethodType, value);
    }

    /// <summary>时间段查询的开始日期。</summary>
    public DateTime? StartDate
    {
        get => _startDate;
        set => SetField(ref _startDate, value);
    }

    /// <summary>时间段查询的结束日期。</summary>
    public DateTime? EndDate
    {
        get => _endDate;
        set => SetField(ref _endDate, value);
    }

    /// <summary>时间段查询的开始时间（HH:mm 文本）。</summary>
    public string StartTimeText
    {
        get => _startTimeText;
        set => SetField(ref _startTimeText, value);
    }

    /// <summary>时间段查询的结束时间（HH:mm 文本）。</summary>
    public string EndTimeText
    {
        get => _endTimeText;
        set => SetField(ref _endTimeText, value);
    }

    /// <summary>产品 ID 模糊匹配（为空表示不限）。</summary>
    public string ProductId
    {
        get => _productId;
        set => SetField(ref _productId, value);
    }

    /// <summary>满足筛选条件的记录总数。</summary>
    public int TotalCount
    {
        get => _totalCount;
        private set => SetField(ref _totalCount, value);
    }

    /// <summary>当前页码（从 1 开始）。</summary>
    public int PageIndex
    {
        get => _pageIndex;
        private set
        {
            if (SetField(ref _pageIndex, value))
            {
                RefreshCurrentPage();
            }
        }
    }

    /// <summary>每页条数。</summary>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (!SetField(ref _pageSize, value))
            {
                return;
            }

            _pageIndex = 1;
            OnPropertyChanged(nameof(PageIndex));
            OnPropertyChanged(nameof(TotalPages));
            RefreshCurrentPage();
        }
    }

    /// <summary>每页条数选项。</summary>
    public IReadOnlyList<int> PageSizeOptions => PageSizeOptionItems;

    /// <summary>总页数。</summary>
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    /// <summary>表头全选复选框：切换当前页所有行的选中状态。</summary>
    public bool IsAllSelected
    {
        get => _isAllSelected;
        set
        {
            if (!SetField(ref _isAllSelected, value))
            {
                return;
            }

            foreach (MesInteractionRecord record in Records)
            {
                record.IsSelected = value;
            }
        }
    }

    /// <summary>页面状态提示文本。</summary>
    public string PageStatusText
    {
        get => _pageStatusText;
        private set => SetField(ref _pageStatusText, value);
    }

    /// <summary>页面状态提示颜色。</summary>
    public Brush PageStatusBrush
    {
        get => _pageStatusBrush;
        private set => SetField(ref _pageStatusBrush, value);
    }
}
