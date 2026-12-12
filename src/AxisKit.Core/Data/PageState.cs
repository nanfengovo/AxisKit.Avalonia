namespace AxisKit.Core.Data;

/// <summary>One-based pagination. An empty collection has one empty page.</summary>
public sealed class PageState
{
    private readonly bool _managed;
    private int _pageSize;
    private int _current = 1;
    private int _totalCount;

    public PageState(int totalCount = 0, int pageSize = 10) : this(totalCount, pageSize, false) { }

    internal PageState(int totalCount, int pageSize, bool managed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        _totalCount = totalCount;
        _pageSize = pageSize;
        _managed = managed;
    }

    public event EventHandler? Changed;

    public int TotalCount
    {
        get => _totalCount;
        set
        {
            if (_managed)
                throw new InvalidOperationException("The table owns its row count. Update its data source instead.");
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            SetCount(value, false);
        }
    }

    public int PageCount => TotalCount == 0 ? 1 : 1 + (TotalCount - 1) / PageSize;
    public int Offset => (Current - 1) * PageSize;
    public bool HasPrevious => Current > 1;
    public bool HasNext => Current < PageCount;

    public int Current
    {
        get => _current;
        set
        {
            var next = Math.Clamp(value, 1, PageCount);
            if (next == _current)
                return;
            _current = next;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public int PageSize
    {
        get => _pageSize;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (value == _pageSize)
                return;
            var first = Offset;
            _pageSize = value;
            _current = first / value + 1;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    internal bool SetCount(int count, bool reset)
    {
        if (_totalCount == count && (!reset || _current == 1))
            return false;
        _totalCount = count;
        _current = reset ? 1 : Math.Min(_current, PageCount);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
