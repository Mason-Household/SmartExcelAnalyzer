namespace SmartExcelAnalyzer.Tests.TestUtilities;

/// <summary>
/// Records progress reports on the calling thread.
/// System.Progress&lt;T&gt; posts each report to the thread pool when there is no
/// synchronization context, so a test can assert before the last report arrives.
/// </summary>
public sealed class SynchronousProgress<T> : IProgress<T>
{
    private readonly object _lock = new();
    private readonly List<T> _reports = [];

    public IReadOnlyList<T> Reports
    {
        get { lock (_lock) return [.. _reports]; }
    }

    public void Report(T value)
    {
        lock (_lock) _reports.Add(value);
    }
}
