using Module.MES.Features.MesInteractionData.ViewModels.PresentationModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace Module.MES.Features.MesInteractionData.ViewModels;

/// <summary>MES 交互数据 ViewModel 的查询、上传与分页实现。</summary>
public sealed partial class MesInteractionDataViewModel
{
    /// <summary>按全部筛选条件（时间段、结果、方法类型、产品 ID）执行查询并回到第一页。</summary>
    private void ExecuteQuery()
    {
        if (!TryGetTimeRange(out DateTime start, out DateTime end))
        {
            SetPageStatus("开始时间不能晚于结束时间。", WarningBrush);
            return;
        }

        IEnumerable<MesInteractionRecord> query = _allRecords;

        // 起止日期都为空表示不限时间段；任一端有值即按合成后的起止时刻过滤。
        if (StartDate is not null || EndDate is not null)
        {
            query = query.Where(record => record.RecordTime >= start && record.RecordTime <= end);
        }

        if (SelectedResult is { Length: > 0 } result && result != "全部")
        {
            query = query.Where(record => record.TestResult == result);
        }

        if (SelectedMethodType is { Length: > 0 } methodType && methodType != "全部")
        {
            query = query.Where(record => record.MethodType == methodType);
        }

        string productId = ProductId.Trim();
        if (productId.Length > 0)
        {
            query = query.Where(record => record.ProductId.Contains(productId, StringComparison.OrdinalIgnoreCase));
        }

        _filteredRecords = query.OrderByDescending(record => record.RecordTime).ToList();
        RefreshCurrentPage();
        SetPageStatus($"查询完成：共 {TotalCount} 条记录。", SuccessBrush);
    }

    /// <summary>把日期与时间文本合成起止时刻；某端日期为空时该端取极值（表示不限）。</summary>
    private bool TryGetTimeRange(out DateTime start, out DateTime end)
    {
        start = (StartDate?.Date ?? DateTime.MinValue.Date)
            + (TryParseTime(StartTimeText, out TimeSpan startTime) ? startTime : TimeSpan.Zero);
        end = (EndDate?.Date ?? DateTime.MaxValue.Date)
            + (TryParseTime(EndTimeText, out TimeSpan endTime) ? endTime : new TimeSpan(23, 59, 59));

        return start <= end;
    }

    /// <summary>
    /// 手动上传勾选的记录：把未上传 / 上传失败的记录置为已上传。
    /// 演示实现仅更新本地状态；接入真实 MES 后在此调用 MESService 上传并按返回结果更新。
    /// </summary>
    private void ExecuteManualUpload()
    {
        List<MesInteractionRecord> selected = Records.Where(record => record.IsSelected).ToList();
        if (selected.Count == 0)
        {
            SetPageStatus("请先勾选要手动上传的记录。", WarningBrush);
            return;
        }

        int uploaded = 0;
        foreach (MesInteractionRecord record in selected)
        {
            if (record.MessageStatus != "已上传")
            {
                record.MessageStatus = "已上传";
                uploaded++;
            }
        }

        SetPageStatus($"手动上传完成：本次上传 {uploaded} 条（勾选 {selected.Count} 条）。", SuccessBrush);
    }

    /// <summary>跳转到指定页码（自动收敛到有效范围）。</summary>
    private void GoToPage(int page)
    {
        PageIndex = Math.Clamp(page, 1, TotalPages);
    }

    /// <summary>按当前筛选结果与页码刷新当前页数据。</summary>
    private void RefreshCurrentPage()
    {
        TotalCount = _filteredRecords.Count;

        // 数据集变小后当前页可能越界，收敛回有效范围，保证与分页控件显示同步。
        int maxPage = Math.Max(1, TotalPages);
        if (PageIndex > maxPage)
        {
            _pageIndex = maxPage;
            OnPropertyChanged(nameof(PageIndex));
        }

        Records.Clear();
        foreach (MesInteractionRecord record in _filteredRecords.Skip((PageIndex - 1) * PageSize).Take(PageSize))
        {
            Records.Add(record);
        }

        IsAllSelected = false;
    }

    /// <summary>解析 HH:mm 时间文本，失败返回 false。</summary>
    private static bool TryParseTime(string? text, out TimeSpan time)
    {
        return TimeSpan.TryParse(text?.Trim(), out time) && time >= TimeSpan.Zero && time < TimeSpan.FromDays(1);
    }

    /// <summary>更新页面状态提示。</summary>
    private void SetPageStatus(string text, Brush brush)
    {
        PageStatusText = text;
        PageStatusBrush = brush;
    }
}
