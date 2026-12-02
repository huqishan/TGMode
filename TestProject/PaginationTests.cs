using ControlLibrary.Controls.Pagination.Control;
using System.Threading;
using System.Windows;
using System.Windows.Input;

namespace TestProject
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class PaginationTests
    {
        private sealed class RecordingCommand : ICommand
        {
            public object? LastParameter { get; private set; }

            public event EventHandler? CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter) => LastParameter = parameter;
        }

        [Test]
        public void Defaults_ShowSinglePage()
        {
            Pagination pager = new();

            Assert.Multiple(() =>
            {
                Assert.That(pager.CurrentPageIndex, Is.EqualTo(1));
                Assert.That(pager.TotalPages, Is.EqualTo(1));
                Assert.That(pager.PageNumbers, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void TotalCount_ComputesTotalPages()
        {
            Pagination pager = new() { TotalCount = 250, PageSize = 100 };

            Assert.That(pager.TotalPages, Is.EqualTo(3));
            Assert.That(pager.PageNumbers, Has.Count.EqualTo(3));
        }

        [Test]
        public void CurrentPageIndex_ClampsToValidRange()
        {
            Pagination pager = new() { TotalCount = 250, PageSize = 100, CurrentPageIndex = 99 };

            Assert.That(pager.CurrentPageIndex, Is.EqualTo(3));
        }

        [Test]
        public void PageSizeChange_ResetsToFirstPage()
        {
            Pagination pager = new() { TotalCount = 250, PageSize = 100, CurrentPageIndex = 3 };
            pager.PageSize = 50;

            Assert.Multiple(() =>
            {
                Assert.That(pager.CurrentPageIndex, Is.EqualTo(1));
                Assert.That(pager.TotalPages, Is.EqualTo(5));
            });
        }

        [Test]
        public void ManyPages_ShowEllipsis()
        {
            Pagination pager = new() { TotalCount = 1000, PageSize = 10, CurrentPageIndex = 50 };

            Assert.That(pager.PageNumbers.Any(item => item.IsEllipsis), Is.True);
            Assert.That(pager.PageNumbers.Any(item => item.IsCurrent && item.Number == 50), Is.True);
        }

        [Test]
        public void PageChangedCommand_ReceivesNewPage()
        {
            RecordingCommand command = new();
            Pagination pager = new()
            {
                TotalCount = 250,
                PageSize = 100,
                PageChangedCommand = command
            };

            pager.GoToPage(2);

            Assert.Multiple(() =>
            {
                Assert.That(pager.CurrentPageIndex, Is.EqualTo(2));
                Assert.That(command.LastParameter, Is.EqualTo(2));
            });
        }

        [Test]
        public void MeasureArrange_LoadsTemplatesWithoutError()
        {
            Pagination pager = new() { TotalCount = 250, PageSize = 100 };

            Assert.DoesNotThrow(() =>
            {
                pager.Measure(new Size(900, 60));
                pager.Arrange(new Rect(0, 0, 900, 60));
                pager.UpdateLayout();
            });
        }
    }
}
