using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ControlLibrary.Controls.TimeRangePicker
{
    /// <summary>
    /// 时间段选择控件：单个「开始 → 结束」范围框 + 日历图标，点击弹出面板。
    /// 面板内：自绘主题化日历（两次单击选起止日、«‹›» 翻月/翻年）常显，
    /// 点击开始/结束时间按钮时在按钮上方浮出 tooltip 式轻量时/分选择器，
    /// 清空与最近1周/1个月/一年快捷项、确定/取消。
    /// 范围框显示的是「日期 DP + 时间 DP」，面板打开时实时预览待提交值，取消或点击面板外还原。
    /// 点「确定」才把范围与时间写回依赖属性；日期为空表示不限。
    /// </summary>
    public partial class TimeRangePicker : UserControl
    {
        public static readonly DependencyProperty StartDateProperty =
            DependencyProperty.Register(
                nameof(StartDate),
                typeof(DateTime?),
                typeof(TimeRangePicker),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnStartDateChanged));

        public static readonly DependencyProperty StartTimeTextProperty =
            DependencyProperty.Register(
                nameof(StartTimeText),
                typeof(string),
                typeof(TimeRangePicker),
                new FrameworkPropertyMetadata("00:00", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnStartTimeTextChanged));

        public static readonly DependencyProperty EndDateProperty =
            DependencyProperty.Register(
                nameof(EndDate),
                typeof(DateTime?),
                typeof(TimeRangePicker),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnEndDateChanged));

        public static readonly DependencyProperty EndTimeTextProperty =
            DependencyProperty.Register(
                nameof(EndTimeText),
                typeof(string),
                typeof(TimeRangePicker),
                new FrameworkPropertyMetadata("23:59", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnEndTimeTextChanged));

        /// <summary>面板内待提交的日期范围。</summary>
        private DateTime? _pendingStart;
        private DateTime? _pendingEnd;

        /// <summary>面板内待提交的时间（HH:mm，由时/分列表点选产生）。</summary>
        private string _pendingStartTimeText = "00:00";
        private string _pendingEndTimeText = "23:59";

        /// <summary>日历上已点击的起始日，等待点结束日（两次单击选区间）。</summary>
        private DateTime? _awaitingEnd;

        /// <summary>面板内是否改过日期范围（决定确定时是否写回，支持「清空」）。</summary>
        private bool _pendingDirty;

        /// <summary>当前在时间选择器里编辑的是开始时间还是结束时间。</summary>
        private bool _editingStartTime = true;

        /// <summary>程序化同步时/分选中项时抑制 SelectionChanged。</summary>
        private bool _suppressTimeSync;

        /// <summary>日历当前显示的月份（月初）。</summary>
        private DateTime _displayMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

        /// <summary>最近一次有效的时间文本，外部绑定传入无效值时回退使用。</summary>
        private string _lastValidStartTime = "00:00";
        private string _lastValidEndTime = "23:59";

        public TimeRangePicker()
        {
            InitializeComponent();
            HourList.ItemsSource = Enumerable.Range(0, 24).Select(i => i.ToString("D2")).ToList();
            MinuteList.ItemsSource = Enumerable.Range(0, 60).Select(i => i.ToString("D2")).ToList();
            RefreshRangeText();
            RefreshCalendar();
        }

        /// <summary>开始日期（为空表示不限）。</summary>
        public DateTime? StartDate
        {
            get => (DateTime?)GetValue(StartDateProperty);
            set => SetValue(StartDateProperty, value);
        }

        /// <summary>开始时间文本（HH:mm）。</summary>
        public string StartTimeText
        {
            get => (string)GetValue(StartTimeTextProperty);
            set => SetValue(StartTimeTextProperty, value);
        }

        /// <summary>结束日期（为空表示不限）。</summary>
        public DateTime? EndDate
        {
            get => (DateTime?)GetValue(EndDateProperty);
            set => SetValue(EndDateProperty, value);
        }

        /// <summary>结束时间文本（HH:mm）。</summary>
        public string EndTimeText
        {
            get => (string)GetValue(EndTimeTextProperty);
            set => SetValue(EndTimeTextProperty, value);
        }

        private static void OnStartDateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((TimeRangePicker)d).RefreshRangeText();
        }

        private static void OnEndDateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((TimeRangePicker)d).RefreshRangeText();
        }

        private static void OnStartTimeTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            TimeRangePicker picker = (TimeRangePicker)d;
            picker.NormalizeTime(isStart: true, e.NewValue as string);
            picker.RefreshRangeText();
        }

        private static void OnEndTimeTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            TimeRangePicker picker = (TimeRangePicker)d;
            picker.NormalizeTime(isStart: false, e.NewValue as string);
            picker.RefreshRangeText();
        }

        /// <summary>
        /// 刷新范围框：日期取日期 DP、时间取时间 DP（不能用 DateTime 自带的 00:00）。
        /// 面板打开时显示待提交值，让日历/时间选择即时反映到框里；关闭后回到已提交值。
        /// </summary>
        private void RefreshRangeText()
        {
            bool isPanelOpen = RangePanel.IsOpen;
            DateTime? startDate = isPanelOpen ? _pendingStart : StartDate;
            DateTime? endDate = isPanelOpen ? _pendingEnd : EndDate;
            string startTime = isPanelOpen ? _pendingStartTimeText : StartTimeText;
            string endTime = isPanelOpen ? _pendingEndTimeText : EndTimeText;
            bool hasRange = startDate.HasValue && endDate.HasValue;

            if (startDate is DateTime start && endDate is DateTime end)
            {
                RangeText.Text = $"{start:yyyy-MM-dd} {startTime} → {end:yyyy-MM-dd} {endTime}";
                RangeText.Visibility = Visibility.Visible;
                PlaceholderText.Visibility = Visibility.Collapsed;
            }
            else
            {
                RangeText.Text = string.Empty;
                RangeText.Visibility = Visibility.Collapsed;
                PlaceholderText.Visibility = Visibility.Visible;
            }

            ClearRangeButton.Visibility = hasRange ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>点击范围框右侧清空图标：立即清空已提交范围并恢复全天时间（无需确定）。</summary>
        private void ClearRange_Click(object sender, RoutedEventArgs e)
        {
            RangePanel.IsOpen = false;
            StartDate = null;
            EndDate = null;
            StartTimeText = "00:00";
            EndTimeText = "23:59";
        }

        /// <summary>把外部绑定进来的时间文本规范化为 HH:mm；无法解析时回退到最近一次有效值。</summary>
        private void NormalizeTime(bool isStart, string? text)
        {
            string fallback = isStart ? _lastValidStartTime : _lastValidEndTime;
            string normalized = TryNormalizeTime(text, out string? result) ? result : fallback;

            if (!string.Equals(normalized, text, StringComparison.Ordinal))
            {
                if (isStart)
                {
                    SetValue(StartTimeTextProperty, normalized);
                }
                else
                {
                    SetValue(EndTimeTextProperty, normalized);
                }

                return;
            }

            if (isStart)
            {
                _lastValidStartTime = normalized;
            }
            else
            {
                _lastValidEndTime = normalized;
            }
        }

        /// <summary>解析 HH:mm 时间文本并规范化，失败（含超出 0~24 点）返回 false。</summary>
        private static bool TryNormalizeTime(string? text, out string normalized)
        {
            if (TimeSpan.TryParse(text?.Trim(), out TimeSpan time)
                && time >= TimeSpan.Zero
                && time < TimeSpan.FromDays(1))
            {
                normalized = $"{time.Hours:D2}:{time.Minutes:D2}";
                return true;
            }

            normalized = string.Empty;
            return false;
        }

        /// <summary>打开面板：载入已提交值作为待提交值，收起时间浮层。</summary>
        private void RangePanel_Opened(object sender, EventArgs e)
        {
            _pendingStart = StartDate;
            _pendingEnd = EndDate;
            _pendingStartTimeText = StartTimeText;
            _pendingEndTimeText = EndTimeText;
            _pendingDirty = false;
            _awaitingEnd = null;

            DateTime anchor = StartDate ?? DateTime.Today;
            _displayMonth = new DateTime(anchor.Year, anchor.Month, 1);
            StartTimeButton.Content = _pendingStartTimeText;
            EndTimeButton.Content = _pendingEndTimeText;
            CloseTimeFlyout();
            RefreshCalendar();
            RefreshRangeText();
        }

        /// <summary>关闭面板：丢弃未提交的修改，范围框恢复显示已提交值。</summary>
        private void RangePanel_Closed(object sender, EventArgs e)
        {
            _awaitingEnd = null;
            _pendingDirty = false;
            _pendingStart = null;
            _pendingEnd = null;
            CloseTimeFlyout();
            RefreshRangeText();
        }

        /// <summary>收起时间浮层并清除时间按钮的编辑态。</summary>
        private void CloseTimeFlyout()
        {
            TimeFlyout.Visibility = Visibility.Collapsed;
            StartTimeButton.IsChecked = false;
            EndTimeButton.IsChecked = false;
        }

        /// <summary>点击时间按钮：在按钮上方浮出/收起轻量时/分选择器（tooltip 效果）。</summary>
        private void StartTimeButton_Click(object sender, RoutedEventArgs e) => ToggleTimeFlyout(isStart: true);

        private void EndTimeButton_Click(object sender, RoutedEventArgs e) => ToggleTimeFlyout(isStart: false);

        private void ToggleTimeFlyout(bool isStart)
        {
            if (TimeFlyout.Visibility == Visibility.Visible && _editingStartTime == isStart)
            {
                CloseTimeFlyout();
                return;
            }

            _editingStartTime = isStart;
            StartTimeButton.IsChecked = isStart;
            EndTimeButton.IsChecked = !isStart;
            TimeFlyout.Visibility = Visibility.Visible;
            PanelRoot.UpdateLayout();

            FrameworkElement target = isStart ? StartTimeButton : EndTimeButton;
            Point offset = target.TransformToAncestor(PanelRoot).Transform(new Point(0, 0));
            double top = offset.Y - TimeFlyout.ActualHeight - 6;
            if (top < 0)
            {
                top = offset.Y + target.ActualHeight + 6;
            }

            TimeFlyout.Margin = new Thickness(offset.X, top, 0, 0);
            SyncTimeSelection(isStart ? _pendingStartTimeText : _pendingEndTimeText);
        }

        /// <summary>点击浮层与时间按钮以外的区域时收起浮层（挂在有背景的面板 Border 上，空白区也生效）。</summary>
        private void Panel_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (TimeFlyout.Visibility != Visibility.Visible || e.OriginalSource is not DependencyObject source)
            {
                return;
            }

            if (TimeFlyout.IsAncestorOf(source)
                || StartTimeButton.IsAncestorOf(source)
                || EndTimeButton.IsAncestorOf(source))
            {
                return;
            }

            CloseTimeFlyout();
        }

        /// <summary>把 HH:mm 文本同步为时/分列表的选中项，并滚动到可见位置。</summary>
        private void SyncTimeSelection(string text)
        {
            string[] parts = (text ?? string.Empty).Split(':');
            int hour = parts.Length > 0 && int.TryParse(parts[0], out int h) ? Math.Clamp(h, 0, 23) : 0;
            int minute = parts.Length > 1 && int.TryParse(parts[1], out int m) ? Math.Clamp(m, 0, 59) : 0;

            _suppressTimeSync = true;
            try
            {
                HourList.SelectedIndex = hour;
                MinuteList.SelectedIndex = minute;
            }
            finally
            {
                _suppressTimeSync = false;
            }

            Dispatcher.BeginInvoke((Action)(() =>
            {
                if (HourList.SelectedItem is not null)
                {
                    HourList.ScrollIntoView(HourList.SelectedItem);
                }

                if (MinuteList.SelectedItem is not null)
                {
                    MinuteList.ScrollIntoView(MinuteList.SelectedItem);
                }
            }));
        }

        /// <summary>点选时或分：立即更新待提交时间、按钮文本与范围框预览。</summary>
        private void TimePart_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressTimeSync)
            {
                return;
            }

            string value = $"{HourList.SelectedItem as string ?? "00"}:{MinuteList.SelectedItem as string ?? "00"}";
            if (_editingStartTime)
            {
                _pendingStartTimeText = value;
                StartTimeButton.Content = value;
            }
            else
            {
                _pendingEndTimeText = value;
                EndTimeButton.Content = value;
            }

            RefreshRangeText();
        }

        /// <summary>按当前显示月份与待提交范围生成 6×7 个日期格（周一起始）。</summary>
        private void RefreshCalendar()
        {
            DateTime first = new(_displayMonth.Year, _displayMonth.Month, 1);
            int leadingDays = ((int)first.DayOfWeek + 6) % 7;
            DateTime gridStart = first.AddDays(-leadingDays);
            MonthTitle.Text = $"{_displayMonth.Year}年{_displayMonth.Month}月";

            DateTime? start = _pendingStart?.Date;
            DateTime? end = _pendingEnd?.Date;
            List<CalendarDayItem> days = new(42);
            for (int i = 0; i < 42; i++)
            {
                DateTime date = gridStart.AddDays(i);
                days.Add(new CalendarDayItem
                {
                    Date = date,
                    IsCurrentMonth = date.Month == _displayMonth.Month,
                    IsToday = date == DateTime.Today,
                    IsInRange = start.HasValue && end.HasValue && date >= start && date <= end,
                    IsRangeStart = start.HasValue && date == start,
                    IsRangeEnd = end.HasValue && date == end
                });
            }

            DaysControl.ItemsSource = days;
        }

        /// <summary>点击日期：第一次记起始日，第二次与起始日组成区间（顺序自动交换）。</summary>
        private void Day_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: CalendarDayItem item })
            {
                return;
            }

            DateTime day = item.Date;
            if (_awaitingEnd is DateTime start && start != day)
            {
                _pendingStart = start <= day ? start : day;
                _pendingEnd = start <= day ? day : start;
                _awaitingEnd = null;
            }
            else
            {
                _pendingStart = day;
                _pendingEnd = day;
                _awaitingEnd = day;
            }

            _pendingDirty = true;
            if (!item.IsCurrentMonth)
            {
                _displayMonth = new DateTime(day.Year, day.Month, 1);
            }

            RefreshCalendar();
            RefreshRangeText();
        }

        private void PrevYear_Click(object sender, RoutedEventArgs e) => ShiftMonth(-12);

        private void PrevMonth_Click(object sender, RoutedEventArgs e) => ShiftMonth(-1);

        private void NextMonth_Click(object sender, RoutedEventArgs e) => ShiftMonth(1);

        private void NextYear_Click(object sender, RoutedEventArgs e) => ShiftMonth(12);

        private void ShiftMonth(int months)
        {
            _displayMonth = _displayMonth.AddMonths(months);
            RefreshCalendar();
        }

        /// <summary>设置待提交范围（快捷项同时把时间重置为全天 00:00 → 23:59）、跳到结束月并刷新日历高亮与范围框预览。</summary>
        private void SetPendingRange(DateTime start, DateTime end)
        {
            _pendingStart = start;
            _pendingEnd = end;
            _awaitingEnd = null;
            _pendingDirty = true;
            _pendingStartTimeText = "00:00";
            _pendingEndTimeText = "23:59";
            StartTimeButton.Content = _pendingStartTimeText;
            EndTimeButton.Content = _pendingEndTimeText;
            _displayMonth = new DateTime(end.Year, end.Month, 1);
            RefreshCalendar();
            RefreshRangeText();
        }

        /// <summary>清空待提交范围（确定后日期为空 = 不限）。</summary>
        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            _pendingStart = null;
            _pendingEnd = null;
            _awaitingEnd = null;
            _pendingDirty = true;
            RefreshCalendar();
            RefreshRangeText();
        }

        /// <summary>今天：起止都取当天（单日范围）。</summary>
        private void Today_Click(object sender, RoutedEventArgs e)
        {
            SetPendingRange(DateTime.Today, DateTime.Today);
        }

        private void RecentWeek_Click(object sender, RoutedEventArgs e)
        {
            SetPendingRange(DateTime.Today.AddDays(-7), DateTime.Today);
        }

        private void RecentMonth_Click(object sender, RoutedEventArgs e)
        {
            SetPendingRange(DateTime.Today.AddMonths(-1), DateTime.Today);
        }

        private void RecentYear_Click(object sender, RoutedEventArgs e)
        {
            SetPendingRange(DateTime.Today.AddYears(-1), DateTime.Today);
        }

        /// <summary>确定：写回日期范围与点选产生的时间，关闭面板。</summary>
        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingDirty)
            {
                StartDate = _pendingStart;
                EndDate = _pendingEnd;
            }

            StartTimeText = _pendingStartTimeText;
            EndTimeText = _pendingEndTimeText;
            RangePanel.IsOpen = false;
        }

        /// <summary>取消：关闭面板（Closed 里丢弃待提交值）。</summary>
        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            RangePanel.IsOpen = false;
        }
    }
    /// <summary>日历面板中的一个日期格（自绘日历用，供样式 DataTrigger 判断显示状态）。</summary>
    public sealed class CalendarDayItem
    {
        /// <summary>该格对应的日期。</summary>
        public DateTime Date { get; set; }

        /// <summary>格内显示的数字。</summary>
        public int Day => Date.Day;

        /// <summary>是否属于当前显示月份（否则灰显）。</summary>
        public bool IsCurrentMonth { get; set; }

        /// <summary>是否为今天（描边标记）。</summary>
        public bool IsToday { get; set; }

        /// <summary>是否落在待提交范围内（淡主色底）。</summary>
        public bool IsInRange { get; set; }

        /// <summary>是否为范围起始日（主色实心）。</summary>
        public bool IsRangeStart { get; set; }

        /// <summary>是否为范围结束日（主色实心）。</summary>
        public bool IsRangeEnd { get; set; }
    }
}
