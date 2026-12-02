namespace ControlLibrary.Controls.Pagination.Control
{
    /// <summary>ItemsControl 的页码项：Number 为空表示省略号。</summary>
    public sealed record PageNumberItem(int? Number, bool IsCurrent, bool IsEllipsis)
    {
        public static PageNumberItem ForPage(int number, bool isCurrent) => new(number, isCurrent, false);

        public static PageNumberItem Ellipsis() => new(null, false, true);
    }
}
