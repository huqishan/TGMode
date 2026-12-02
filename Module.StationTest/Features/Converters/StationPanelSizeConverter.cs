using System;
using System.Globalization;
using System.Windows.Data;

namespace Module.StationTest.Features.Converters;

/// <summary>
/// 详细视图工位卡片尺寸转换器：按工位数量自适应卡片尺寸。
/// 1 个工位铺满可用区域；2 个工位平分宽度；3 个及以上固定 500×720；精简视图为 Auto。
/// 尺寸绑定在外层卡片 Border 上（Width / Height 已包含 Padding 与 BorderThickness，无需再扣内边距）。
/// MultiBinding values：[0] 工位数量，[1] 宿主可用宽度，[2] 宿主可用高度，[3] 是否详细视图；
/// ConverterParameter：width 计算宽度，height 计算高度。
/// </summary>
public sealed class StationPanelSizeConverter : IMultiValueConverter
{
    /// <summary>卡片 Margin 的右 / 下间距（px）。</summary>
    private const double CardMargin = 12;

    /// <summary>防止恰好铺满时出现滚动条的像素余量。</summary>
    private const double Slack = 2;

    /// <summary>双工位并排时预留的垂直滚动条宽度（约 17）与额外余量，避免临界宽度触发换行。</summary>
    private const double DoubleColumnReserve = 21;

    /// <summary>布局未完成时宿主尺寸为 0，用下限防止卡片塌缩。</summary>
    private const double MinWidth = 500;

    /// <summary>同上，高度下限。</summary>
    private const double MinHeight = 720;

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        int count = values.Length > 0 && values[0] is int ? (int)values[0] : 0;
        double hostWidth = values.Length > 1 && values[1] is double w ? w : 0;
        double hostHeight = values.Length > 2 && values[2] is double h ? h : 0;
        bool isDetailView = values.Length > 3 && values[3] is bool detail && detail;
        bool forWidth = string.Equals(parameter as string, "width", StringComparison.OrdinalIgnoreCase);

        // 精简视图卡片按内容自适应（TestMinView 固定宽度），不设尺寸。
        if (!isDetailView)
        {
            return double.NaN;
        }

        if (count >= 3)
        {
            //return forWidth ? FixedWidth : FixedHeight;
            return forWidth
                ? Math.Max(MinWidth, (hostWidth - CardMargin * 3 - Slack - DoubleColumnReserve) / 3)
                : Math.Max(MinHeight, hostHeight - CardMargin - Slack) - (count <= 3 ? 0 : 45);
        }

        if (count == 2)
        {
            return forWidth
                ? Math.Max(MinWidth, (hostWidth - CardMargin * 2 - Slack - DoubleColumnReserve) / 2)
                : Math.Max(MinHeight, hostHeight - CardMargin - Slack);
        }

        return forWidth
            ? Math.Max(MinWidth, hostWidth - CardMargin - Slack)
            : Math.Max(MinHeight, hostHeight - CardMargin - Slack);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
