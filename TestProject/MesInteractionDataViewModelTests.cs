using Module.MES.Features.MesInteractionData.ViewModels;
using System;
using System.Linq;
using System.Threading;

namespace TestProject
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class MesInteractionDataViewModelTests
    {
        [Test]
        public void DefaultQuery_NoDateRange_ReturnsAllRecords()
        {
            MesInteractionDataViewModel viewModel = new();
            int allCount = viewModel.TotalCount;

            viewModel.StartDate = DateTime.Today;
            viewModel.EndDate = DateTime.Today;
            viewModel.StartTimeText = "00:00";
            viewModel.EndTimeText = "23:59";
            viewModel.QueryCommand.Execute(null);

            // 默认日期为空表示不限，选中今天后结果应收窄而不是相反。
            Assert.That(viewModel.TotalCount, Is.LessThan(allCount));
        }

        [Test]
        public void Query_AppliesTimeRangeAndResultTogether()
        {
            MesInteractionDataViewModel viewModel = new();
            viewModel.StartDate = DateTime.Today.AddDays(-1);
            viewModel.EndDate = DateTime.Today;
            viewModel.SelectedResult = "PASS";
            viewModel.QueryCommand.Execute(null);

            DateTime start = DateTime.Today.AddDays(-1);
            DateTime end = DateTime.Today.AddDays(1);

            // 单一查询入口必须同时应用时间段与结果条件，不能像旧的「按时间段查询」那样忽略其它条件。
            Assert.That(viewModel.Records.All(record =>
                record.RecordTime >= start && record.RecordTime < end
                && record.TestResult == "PASS"), Is.True);
        }

        [Test]
        public void Query_StartAfterEnd_ShowsWarningAndKeepsResult()
        {
            MesInteractionDataViewModel viewModel = new();
            int before = viewModel.TotalCount;

            viewModel.StartDate = DateTime.Today.AddDays(1);
            viewModel.EndDate = DateTime.Today;
            viewModel.QueryCommand.Execute(null);

            Assert.Multiple(() =>
            {
                Assert.That(viewModel.TotalCount, Is.EqualTo(before));
                Assert.That(viewModel.PageStatusText, Does.Contain("开始时间不能晚于结束时间"));
            });
        }
    }
}
