using ControlLibrary.Controls.TimeRangePicker;
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace TestProject
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class TimeRangePickerTests
    {
        [Test]
        public void Defaults_NullDatesAndFullDayRange()
        {
            TimeRangePicker picker = new();

            Assert.Multiple(() =>
            {
                Assert.That(picker.StartDate, Is.Null);
                Assert.That(picker.EndDate, Is.Null);
                Assert.That(picker.StartTimeText, Is.EqualTo("00:00"));
                Assert.That(picker.EndTimeText, Is.EqualTo("23:59"));
            });
        }

        [Test]
        public void StartTimeText_ShortInput_Normalized()
        {
            TimeRangePicker picker = new() { StartTimeText = "9:5" };

            Assert.That(picker.StartTimeText, Is.EqualTo("09:05"));
        }

        [Test]
        public void StartTimeText_InvalidInput_RevertsToLastValid()
        {
            TimeRangePicker picker = new() { StartTimeText = "09:05", EndTimeText = "8:00" };
            picker.StartTimeText = "abc";

            Assert.That(picker.StartTimeText, Is.EqualTo("09:05"));
        }

        [Test]
        public void EndTimeText_OutOfRange_RevertsToLastValid()
        {
            TimeRangePicker picker = new() { EndTimeText = "22:30" };
            picker.EndTimeText = "25:00";

            Assert.That(picker.EndTimeText, Is.EqualTo("22:30"));
        }

        [Test]
        public void Dates_RoundTrip()
        {
            DateTime date = new(2026, 12, 2);
            TimeRangePicker picker = new() { StartDate = date, EndDate = date };

            Assert.Multiple(() =>
            {
                Assert.That(picker.StartDate, Is.EqualTo(date));
                Assert.That(picker.EndDate, Is.EqualTo(date));
            });
        }

        [Test]
        public void RangeText_UsesTimeProperties_NotDateTimeClock()
        {
            DateTime date = new(2026, 12, 1);
            TimeRangePicker picker = new()
            {
                StartDate = date,
                StartTimeText = "09:33",
                EndDate = date,
                EndTimeText = "12:33"
            };

            TextBlock rangeText = (TextBlock)LogicalTreeHelper.FindLogicalNode(picker, "RangeText");

            Assert.Multiple(() =>
            {
                Assert.That(rangeText.Text, Is.EqualTo("2026-12-01 09:33 → 2026-12-01 12:33"));
                Assert.That(rangeText.Visibility, Is.EqualTo(Visibility.Visible));
            });
        }

        [Test]
        public void RangeText_UpdatesWhenTimePropertyChanges()
        {
            DateTime date = new(2026, 12, 1);
            TimeRangePicker picker = new() { StartDate = date, EndDate = date };
            picker.EndTimeText = "18:45";

            TextBlock rangeText = (TextBlock)LogicalTreeHelper.FindLogicalNode(picker, "RangeText");

            Assert.That(rangeText.Text, Does.Contain("18:45"));
        }

        [Test]
        public void TodayShortcut_ConfirmsFullDayRange()
        {
            TimeRangePicker picker = new();
            Button todayButton = (Button)picker.FindName("TodayShortcutButton");
            Button confirmButton = (Button)picker.FindName("ConfirmButton");

            todayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            confirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Multiple(() =>
            {
                Assert.That(picker.StartDate, Is.EqualTo(DateTime.Today));
                Assert.That(picker.EndDate, Is.EqualTo(DateTime.Today));
                Assert.That(picker.StartTimeText, Is.EqualTo("00:00"));
                Assert.That(picker.EndTimeText, Is.EqualTo("23:59"));
            });
        }

        [Test]
        public void ClearRangeIcon_ResetsDatesAndTimes()
        {
            DateTime date = new(2026, 12, 2);
            TimeRangePicker picker = new()
            {
                StartDate = date,
                StartTimeText = "09:33",
                EndDate = date,
                EndTimeText = "12:33"
            };
            Button clearButton = (Button)picker.FindName("ClearRangeButton");

            Assert.That(clearButton.Visibility, Is.EqualTo(Visibility.Visible));

            clearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Multiple(() =>
            {
                Assert.That(picker.StartDate, Is.Null);
                Assert.That(picker.EndDate, Is.Null);
                Assert.That(picker.StartTimeText, Is.EqualTo("00:00"));
                Assert.That(picker.EndTimeText, Is.EqualTo("23:59"));
                Assert.That(clearButton.Visibility, Is.EqualTo(Visibility.Collapsed));
            });
        }

        [Test]
        public void MeasureArrange_LoadsWithoutError()
        {
            TimeRangePicker picker = new();

            Assert.DoesNotThrow(() =>
            {
                picker.Measure(new Size(420, 32));
                picker.Arrange(new Rect(0, 0, 420, 32));
                picker.UpdateLayout();
            });
        }
    }
}
