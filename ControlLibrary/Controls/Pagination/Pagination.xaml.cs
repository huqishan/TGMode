using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ControlLibrary.Controls.Pagination.Control
{
    /// <summary>
    /// 通用分页条：左侧显示总数与每页条数，右侧为首页/上一页/页码/下一页/末页与页码跳转。
    /// 属性驱动（CurrentPageIndex / PageSize / TotalCount 可双向绑定），
    /// 也可通过 PageChangedCommand 对接命令式 ViewModel（用户翻页时执行，参数为新页码）。
    /// </summary>
    public partial class Pagination : UserControl
    {
        public static readonly DependencyProperty CurrentPageIndexProperty =
            DependencyProperty.Register(
                nameof(CurrentPageIndex),
                typeof(int),
                typeof(Pagination),
                new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPaginationPropertyChanged));

        public static readonly DependencyProperty PageSizeProperty =
            DependencyProperty.Register(
                nameof(PageSize),
                typeof(int),
                typeof(Pagination),
                new FrameworkPropertyMetadata(20, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPageSizeChanged));

        public static readonly DependencyProperty TotalCountProperty =
            DependencyProperty.Register(
                nameof(TotalCount),
                typeof(int),
                typeof(Pagination),
                new FrameworkPropertyMetadata(0, OnPaginationPropertyChanged));

        public static readonly DependencyProperty PageSizeOptionsProperty =
            DependencyProperty.Register(
                nameof(PageSizeOptions),
                typeof(IEnumerable<int>),
                typeof(Pagination),
                new FrameworkPropertyMetadata(new[] { 20, 50, 100, 200 }));

        public static readonly DependencyProperty MaxPageButtonsProperty =
            DependencyProperty.Register(
                nameof(MaxPageButtons),
                typeof(int),
                typeof(Pagination),
                new FrameworkPropertyMetadata(5, OnPaginationPropertyChanged));

        public static readonly DependencyProperty PageChangedCommandProperty =
            DependencyProperty.Register(
                nameof(PageChangedCommand),
                typeof(ICommand),
                typeof(Pagination),
                new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty NavButtonStyleProperty =
            DependencyProperty.Register(
                nameof(NavButtonStyle),
                typeof(Style),
                typeof(Pagination),
                new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty NumberButtonStyleProperty =
            DependencyProperty.Register(
                nameof(NumberButtonStyle),
                typeof(Style),
                typeof(Pagination),
                new FrameworkPropertyMetadata(null));

        private static readonly DependencyPropertyKey TotalPagesPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(TotalPages),
                typeof(int),
                typeof(Pagination),
                new FrameworkPropertyMetadata(1));

        public static readonly DependencyProperty TotalPagesProperty = TotalPagesPropertyKey.DependencyProperty;

        public Pagination()
        {
            InitializeComponent();
            Refresh();
        }

        /// <summary>当前页码（从 1 开始，默认双向绑定）。</summary>
        public int CurrentPageIndex
        {
            get => (int)GetValue(CurrentPageIndexProperty);
            set => SetValue(CurrentPageIndexProperty, value);
        }

        /// <summary>每页条数（默认双向绑定），变化时回到第 1 页。</summary>
        public int PageSize
        {
            get => (int)GetValue(PageSizeProperty);
            set => SetValue(PageSizeProperty, value);
        }

        /// <summary>记录总数。</summary>
        public int TotalCount
        {
            get => (int)GetValue(TotalCountProperty);
            set => SetValue(TotalCountProperty, value);
        }

        /// <summary>每页条数下拉选项。</summary>
        public IEnumerable<int> PageSizeOptions
        {
            get => (IEnumerable<int>)GetValue(PageSizeOptionsProperty);
            set => SetValue(PageSizeOptionsProperty, value);
        }

        /// <summary>页码窗口最多显示几个数字按钮（超出时首尾用省略号）。</summary>
        public int MaxPageButtons
        {
            get => (int)GetValue(MaxPageButtonsProperty);
            set => SetValue(MaxPageButtonsProperty, value);
        }

        /// <summary>用户翻页（点击按钮、输入页码或调用 GoToPage）后执行的命令（可选），参数为新页码；用于 ViewModel 页码属性不可写的场景。</summary>
        public ICommand? PageChangedCommand
        {
            get => (ICommand?)GetValue(PageChangedCommandProperty);
            set => SetValue(PageChangedCommandProperty, value);
        }

        /// <summary>导航按钮样式（null 用控件内置默认样式）。</summary>
        public Style? NavButtonStyle
        {
            get => (Style?)GetValue(NavButtonStyleProperty);
            set => SetValue(NavButtonStyleProperty, value);
        }

        /// <summary>页码按钮样式（null 用控件内置默认样式）。</summary>
        public Style? NumberButtonStyle
        {
            get => (Style?)GetValue(NumberButtonStyleProperty);
            set => SetValue(NumberButtonStyleProperty, value);
        }

        /// <summary>总页数（由 TotalCount / PageSize 计算，只读）。</summary>
        public int TotalPages => (int)GetValue(TotalPagesProperty);

        /// <summary>页码项集合（含省略号项），供 ItemsControl 绑定。</summary>
        public ObservableCollection<PageNumberItem> PageNumbers { get; } = [];

        private static void OnPaginationPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is Pagination pager && pager.IsInitialized)
            {
                pager.Refresh();
            }
        }

        private static void OnPageSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Pagination pager || !pager.IsInitialized)
            {
                return;
            }

            if (pager.CurrentPageIndex != 1)
            {
                pager.SetValue(CurrentPageIndexProperty, 1);
            }

            pager.Refresh();
        }

        private void Refresh()
        {
            int totalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
            SetValue(TotalPagesPropertyKey, totalPages);

            int index = Math.Clamp(CurrentPageIndex, 1, totalPages);
            if (index != CurrentPageIndex)
            {
                SetValue(CurrentPageIndexProperty, index);
            }

            RefreshPageNumbers();

            FirstButton.IsEnabled = PreviousButton.IsEnabled = index > 1;
            NextButton.IsEnabled = LastButton.IsEnabled = index < totalPages;
        }

        private void RefreshPageNumbers()
        {
            PageNumbers.Clear();
            int totalPages = TotalPages;
            int max = Math.Max(1, MaxPageButtons);

            if (totalPages <= max + 2)
            {
                for (int page = 1; page <= totalPages; page++)
                {
                    PageNumbers.Add(PageNumberItem.ForPage(page, page == CurrentPageIndex));
                }

                return;
            }

            int count = Math.Min(max, totalPages);
            int start = Math.Clamp(CurrentPageIndex - count / 2, 1, totalPages - count + 1);
            int end = start + count - 1;

            if (start > 1)
            {
                PageNumbers.Add(PageNumberItem.ForPage(1, CurrentPageIndex == 1));
                if (start > 2)
                {
                    PageNumbers.Add(PageNumberItem.Ellipsis());
                }
            }

            for (int page = start; page <= end; page++)
            {
                PageNumbers.Add(PageNumberItem.ForPage(page, page == CurrentPageIndex));
            }

            if (end < totalPages)
            {
                if (end < totalPages - 1)
                {
                    PageNumbers.Add(PageNumberItem.Ellipsis());
                }

                PageNumbers.Add(PageNumberItem.ForPage(totalPages, CurrentPageIndex == totalPages));
            }
        }

        /// <summary>翻到指定页码（自动收敛到有效范围）；与点击按钮等价，页码真的变化时才触发 PageChangedCommand。</summary>
        public void GoToPage(int page)
        {
            int target = Math.Clamp(page, 1, TotalPages);
            if (target == CurrentPageIndex)
            {
                return;
            }

            CurrentPageIndex = target;
            PageChangedCommand?.Execute(target);
        }

        private void FirstButton_Click(object sender, RoutedEventArgs e) => GoToPage(1);

        private void PreviousButton_Click(object sender, RoutedEventArgs e) => GoToPage(CurrentPageIndex - 1);

        private void NextButton_Click(object sender, RoutedEventArgs e) => GoToPage(CurrentPageIndex + 1);

        private void LastButton_Click(object sender, RoutedEventArgs e) => GoToPage(TotalPages);

        private void PageNumberButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: PageNumberItem { Number: int page } })
            {
                GoToPage(page);
            }
        }

        private void TargetPageBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                JumpToTargetPage();
            }
        }

        private void GoToButton_Click(object sender, RoutedEventArgs e) => JumpToTargetPage();

        private void JumpToTargetPage()
        {
            if (int.TryParse(TargetPageBox.Text.Trim(), out int page))
            {
                GoToPage(page);
            }

            TargetPageBox.Clear();
        }
    }
}
