using ControlLibrary;
using ControlLibrary.Controls.Navigation.Models;
using Module.User.Features.Authentication.Services;
using Module.User.Services;
using Shared.Infrastructure.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WpfApp.Infrastructure;

namespace WpfApp
{
    /// <summary>
    /// 主窗口：承载无边框标题栏、导航菜单与页签内容宿主。
    /// 窗口本身只负责壳层交互（窗口控制、导航开页、页签管理），
    /// 各业务模块页面通过视图工厂创建后挂载到页签中。
    /// </summary>
    public partial class MainWindow : Window
    {
        #region 命令与常量

        /// <summary>关闭页签命令；由页签头部触发，参数为待关闭的 TabItem。</summary>
        public static RoutedUICommand CloseTabCommand { get; } =
            new RoutedUICommand("Close tab", nameof(CloseTabCommand), typeof(MainWindow));

        /// <summary>设置页签的标识键，用于复用已打开的设置页。</summary>
        private const string SettingsTabKey = "__settings__";

        /// <summary>Win32 消息：非客户区鼠标按下（标题栏拖拽）。</summary>
        private const int WmNclButtonDown = 0x00A1;

        /// <summary>Win32 消息：获取最大化尺寸与位置信息。</summary>
        private const int WmGetMinMaxInfo = 0x0024;

        /// <summary>非客户区命中测试代码：标题栏区域。</summary>
        private const int HtCaption = 0x02;

        /// <summary>显示器枚举标志：取窗口所在最近显示器。</summary>
        private const uint MonitorDefaultToNearest = 0x00000002;

        /// <summary>导航菜单数据；窗口只承载菜单数据与页签宿主。</summary>
        private readonly List<ControlInfoDataItem> _navigationInfo = [];

        /// <summary>视图工厂；用于按导航项创建页面实例。</summary>
        private readonly IViewFactory? _viewFactory;

        #endregion

        #region 构造与初始化

        /// <summary>设计器使用的不带参数构造。</summary>
        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += MainWindow_SourceInitialized;
        }

        /// <summary>
        /// 运行时构造：初始化导航菜单（应用权限过滤）、页签命令与语言切换联动，
        /// 并按导航目录默认打开主页。
        /// </summary>
        public MainWindow(IViewFactory viewFactory)
        {
            _viewFactory = viewFactory ?? throw new ArgumentNullException(nameof(viewFactory));
            InitializeComponent();
            SourceInitialized += MainWindow_SourceInitialized;
            CommandBindings.Add(new CommandBinding(CloseTabCommand, CloseTabExecuted, CanCloseTabExecuted));
            StateChanged += (_, _) => UpdateMaximizeRestoreButton();
            Loaded += (_, _) =>
            {
                UpdateMaximizeRestoreButton();
            };
            Closed += (_, _) => AppLanguageManager.LanguageChanged -= AppLanguageManager_LanguageChanged;
            AppLanguageManager.LanguageChanged += AppLanguageManager_LanguageChanged;
            UpdateLoginUserDisplay();

            // 复用既有导航项模型承载菜单数据，并应用界面权限过滤。
            _navigationInfo = NavigationCatalog.CreateItems();
            UiPermissionRuntime.ApplyToNavigation(_navigationInfo);

            // 导航控件只负责视觉呈现，窗口负责打开对应页面。
            NavigationBar.PaneTitle = "WpfApp";
            NavigationBar.ItemsSource = _navigationInfo;
            NavigationBar.SelectionChanged += NavigationBar_SelectionChanged;

            // 按图标特征定位主页导航项并默认打开。
            ControlInfoDataItem? homeItem = _navigationInfo.FirstOrDefault(item => string.Equals(item.ImageIconPath, IconFactory.House, StringComparison.Ordinal));
            if (homeItem is not null)
            {
                NavigationBar.SelectItem(homeItem);
                OpenContentTab(homeItem);
            }
        }

        #endregion

        #region 标题栏窗口控制

        /// <summary>最小化窗口。</summary>
        private void MinimizeWindowButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        /// <summary>在最大化与还原之间切换窗口状态。</summary>
        private void MaximizeRestoreWindowButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        /// <summary>关闭主窗口。</summary>
        private void CloseWindowButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        /// <summary>
        /// 标题栏按下：双击切换最大化，单击走原生非客户区拖拽；
        /// 命中标题栏内按钮时放行给按钮自身处理。
        /// </summary>
        private void TitleBar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed || IsWithinElement<Button>(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (e.ClickCount == 2)
            {
                MaximizeRestoreWindowButton_Click(sender, e);
                e.Handled = true;
                return;
            }

            BeginTitleBarDrag();
            e.Handled = true;
        }

        /// <summary>按当前窗口状态更新最大化/还原按钮的图标与多语言提示。</summary>
        private void UpdateMaximizeRestoreButton()
        {
            if (MaximizeRestoreWindowButton is null)
            {
                return;
            }

            bool isMaximized = WindowState == WindowState.Maximized;
            MaximizeRestoreWindowButton.Content = isMaximized ? "❐" : "□";
            MaximizeRestoreWindowButton.ToolTip = isMaximized
                ? AppLanguageManager.GetString("WindowRestoreToolTip", "还原")
                : AppLanguageManager.GetString("WindowMaximizeToolTip", "最大化");
        }

        /// <summary>通过原生非客户区消息启动标题栏拖拽，避免自绘标题栏丢失系统拖拽行为。</summary>
        private void BeginTitleBarDrag()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            ReleaseCapture();
            SendMessage(handle, WmNclButtonDown, new IntPtr(HtCaption), IntPtr.Zero);
        }

        /// <summary>判断事件源是否处于指定类型元素内部（沿逻辑树与可视树向上查找）。</summary>
        private static bool IsWithinElement<TElement>(DependencyObject? source)
            where TElement : DependencyObject
        {
            while (source is not null)
            {
                if (source is TElement)
                {
                    return true;
                }

                source = LogicalTreeHelper.GetParent(source)
                    ?? (source is Visual ? VisualTreeHelper.GetParent(source) : null);
            }

            return false;
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        #endregion

        #region 登录用户显示

        /// <summary>在标题栏显示当前登录用户名后两位，完整用户名放入悬浮提示。</summary>
        private void UpdateLoginUserDisplay()
        {
            string userName = GetCurrentUserName();
            loginuser.Text = GetLastTwoCharacters(userName);
            loginuser.ToolTip = string.IsNullOrWhiteSpace(userName) ? null : userName;
            loginuserHost.ToolTip = loginuser.ToolTip;
        }

        /// <summary>读取当前会话用户名；无会话时返回空文本。</summary>
        private static string GetCurrentUserName()
        {
            return CurrentUserSession.Current?.Name?.Trim() ?? string.Empty;
        }

        /// <summary>取文本末两位用于头像位显示；长度不足时原样返回。</summary>
        private static string GetLastTwoCharacters(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= 2)
            {
                return text;
            }

            return text[^2..];
        }

        #endregion

        #region 语言切换联动

        /// <summary>语言切换时刷新最大化按钮提示、页签标题并重建导航菜单文本。</summary>
        private void AppLanguageManager_LanguageChanged(object? sender, EventArgs e)
        {
            UpdateMaximizeRestoreButton();
            UpdateTabHeaders();
            NavigationBar.ItemsSource = _navigationInfo;
        }

        #endregion

        #region 无边框窗口最大化边界

        /// <summary>
        /// 窗口句柄创建后接入原生消息。无边框窗口需要显式处理最大化工作区，
        /// 否则部分 Windows 环境会使用整块显示器区域并覆盖任务栏。
        /// </summary>
        private void MainWindow_SourceInitialized(object? sender, EventArgs e)
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(MainWindowWindowProc);
        }

        /// <summary>
        /// 使用当前窗口所在显示器的 rcWork 计算最大化位置和尺寸。
        /// rcWork 已扣除任务栏区域，同时可以正确支持任务栏位于顶部、左侧、右侧以及多显示器场景。
        /// </summary>
        private static IntPtr MainWindowWindowProc(
            IntPtr hwnd,
            int message,
            IntPtr wParam,
            IntPtr lParam,
            ref bool handled)
        {
            if (message != WmGetMinMaxInfo || lParam == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            MonitorInfo monitorInfo = new() { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref monitorInfo))
            {
                return IntPtr.Zero;
            }

            MinMaxInfo minMaxInfo = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            minMaxInfo.MaxPosition.X = monitorInfo.WorkArea.Left - monitorInfo.MonitorArea.Left;
            minMaxInfo.MaxPosition.Y = monitorInfo.WorkArea.Top - monitorInfo.MonitorArea.Top;
            minMaxInfo.MaxSize.X = monitorInfo.WorkArea.Right - monitorInfo.WorkArea.Left;
            minMaxInfo.MaxSize.Y = monitorInfo.WorkArea.Bottom - monitorInfo.WorkArea.Top;
            Marshal.StructureToPtr(minMaxInfo, lParam, false);

            // 只覆盖最大化位置和尺寸，其余字段保留消息中已有值；标记完成可避免默认过程再次改回整屏尺寸。
            handled = true;
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinTrackSize;
            public NativePoint MaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect MonitorArea;
            public NativeRect WorkArea;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo monitorInfo);

        #endregion

        #region 导航选择与页签管理

        /// <summary>导航选中：设置页走专用页签，其余导航项按内容打开页签。</summary>
        private void NavigationBar_SelectionChanged(object? sender, ModernNavigationSelectionChangedEventArgs e)
        {
            // 设置页使用独立页签，不走常规内容激活流程。
            if (e.IsSettingsSelected)
            {
                OpenSettingsTab();
                return;
            }

            if (e.SelectedItem is null || string.IsNullOrWhiteSpace(e.SelectedItem.Content))
            {
                return;
            }

            OpenContentTab(e.SelectedItem);
        }

        /// <summary>打开设置页签；已存在时直接激活复用。</summary>
        private void OpenSettingsTab()
        {
            foreach (object item in tabControl.Items)
            {
                if (item is TabItem existingTab && string.Equals(existingTab.Tag?.ToString(), SettingsTabKey, StringComparison.Ordinal))
                {
                    tabControl.SelectedItem = existingTab;
                    return;
                }
            }

            SettingsView settingsView = _viewFactory?.Create(typeof(SettingsView)) as SettingsView
                ?? throw new InvalidOperationException("SettingsView was not registered in the view factory.");
            settingsView.HorizontalAlignment = HorizontalAlignment.Stretch;
            settingsView.VerticalAlignment = VerticalAlignment.Stretch;
            UiPermissionRuntime.Attach(settingsView);

            TabItem tabItem = new TabItem
            {
                Header = AppLanguageManager.GetString("SettingsTabHeader", "设置"),
                Tag = SettingsTabKey,
                Content = settingsView
            };

            tabControl.Items.Add(tabItem);
            tabControl.SelectedItem = tabItem;
        }

        /// <summary>
        /// 打开导航项对应的页签：已存在同UniqueId页签时激活复用；
        /// 视图类型解析或实例创建失败时给出多语言提示。
        /// </summary>
        private void OpenContentTab(ControlInfoDataItem controlItem)
        {
            // 权限不可见或不可用的导航项不打开页面。
            if (!controlItem.IsVisibility || !controlItem.IsEnable)
            {
                return;
            }

            // 按 UniqueId 复用已打开的页签，避免重复创建。
            foreach (object item in tabControl.Items)
            {
                if (item is TabItem existingTab &&
                    existingTab.Tag is ControlInfoDataItem existingItem &&
                    string.Equals(existingItem.UniqueId, controlItem.UniqueId, StringComparison.Ordinal))
                {
                    tabControl.SelectedItem = existingTab;
                    return;
                }
            }

            Type? targetType = ResolveContentType(controlItem.Content!);
            if (targetType is null)
            {
                MessageBox.Show(
                    this,
                    string.Format(
                        AppLanguageManager.GetString("NavigationViewTypeNotFoundMessage", "无法打开“{0}”页面，未找到对应的视图类型。\r\n{1}"),
                        AppLanguageManager.GetString(controlItem.Title, controlItem.Title),
                        controlItem.Content),
                    AppLanguageManager.GetString("NavigationMessageTitle", "导航提示"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (CreateContentInstance(targetType) is not FrameworkElement content)
            {
                MessageBox.Show(
                    this,
                    string.Format(
                        AppLanguageManager.GetString("NavigationViewCreateFailedMessage", "无法打开“{0}”页面，对应视图创建失败。\r\n{1}"),
                        AppLanguageManager.GetString(controlItem.Title, controlItem.Title),
                        controlItem.Content),
                    AppLanguageManager.GetString("NavigationMessageTitle", "导航提示"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            content.HorizontalAlignment = HorizontalAlignment.Stretch;
            content.VerticalAlignment = VerticalAlignment.Stretch;
            UiPermissionRuntime.Attach(content);

            TabItem tabItem = new TabItem
            {
                Header = AppLanguageManager.GetString(controlItem.Title, controlItem.Title),
                Tag = controlItem,
                Content = content
            };

            tabControl.Items.Add(tabItem);
            tabControl.SelectedItem = tabItem;
        }

        /// <summary>语言切换时按页签标识刷新所有页签标题。</summary>
        private void UpdateTabHeaders()
        {
            foreach (object item in tabControl.Items)
            {
                if (item is not TabItem tabItem)
                {
                    continue;
                }

                if (string.Equals(tabItem.Tag?.ToString(), SettingsTabKey, StringComparison.Ordinal))
                {
                    tabItem.Header = AppLanguageManager.GetString("SettingsTabHeader", "设置");
                }
                else if (tabItem.Tag is ControlInfoDataItem controlItem)
                {
                    tabItem.Header = AppLanguageManager.GetString(controlItem.Title, controlItem.Title);
                }
            }
        }

        /// <summary>关闭页签命令：仅当参数为页签时可用。</summary>
        private void CanCloseTabExecuted(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = e.Parameter is TabItem;
        }

        /// <summary>执行关闭页签：关闭后把选中态就近转移到相邻页签。</summary>
        private void CloseTabExecuted(object sender, ExecutedRoutedEventArgs e)
        {
            if (e.Parameter is not TabItem tabItem)
            {
                return;
            }

            int closedIndex = tabControl.Items.IndexOf(tabItem);
            bool wasSelected = ReferenceEquals(tabControl.SelectedItem, tabItem);
            tabControl.Items.Remove(tabItem);

            if (wasSelected && tabControl.Items.Count > 0)
            {
                tabControl.SelectedIndex = Math.Min(closedIndex, tabControl.Items.Count - 1);
            }
        }

        #endregion

        #region 页面内容解析

        /// <summary>按导航项配置的完整类型名解析视图类型；支持当前程序集短名与“类型, 程序集”全名两种形式。</summary>
        private static Type? ResolveContentType(string contentTypeName)
        {
            Type? targetType = Type.GetType(contentTypeName, throwOnError: false);
            if (targetType is not null)
            {
                return targetType;
            }

            string[] typeParts = contentTypeName.Split(',', 2, StringSplitOptions.TrimEntries);
            if (typeParts.Length != 2 || string.IsNullOrWhiteSpace(typeParts[1]))
            {
                return null;
            }

            try
            {
                Assembly assembly = Assembly.Load(typeParts[1]);
                return assembly.GetType(typeParts[0], throwOnError: false);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>通过视图工厂创建页面实例；工厂未注册时返回空。</summary>
        private FrameworkElement? CreateContentInstance(Type targetType)
        {
            return _viewFactory?.Create(targetType);
        }

        #endregion
    }
}
