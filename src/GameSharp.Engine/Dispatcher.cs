using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading.Tasks.Sources;

namespace GameSharp.Engine;

internal abstract class Dispatcher : TaskScheduler, IValueTaskSource, IDisposable, IAsyncDisposable
{
    private ManualResetValueTaskSourceCore<byte> _disposeTaskSource;
    private readonly BlockingCollection<Task> _tasks = [];
    protected abstract int ManagedThreadID { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public virtual ValueTask DisposeAsync()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
        return new ValueTask(this, _disposeTaskSource.Version);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Pump()
    {
        if (_tasks.TryTake(out Task? task))
        {
            Pump(task);
        }
    }

    /// <summary>
    /// Releases the unmanaged resources used by the <see cref="Dispatcher"/> and optionally releases the managed resources.
    /// </summary>
    /// <param name="disposing">
    /// <see langword="true"/> to release both managed and unmanaged resources; 
    /// <see langword="false"/> to release only unmanaged resources.
    /// </param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing || _tasks.IsAddingCompleted)
        {
            return;
        }

        _tasks.CompleteAdding();
        if (_tasks.IsCompleted)
        {
            _tasks.Dispose();
            _disposeTaskSource.SetResult(default);
        }
    }

    /// <inheritdoc/>
    protected override IEnumerable<Task>? GetScheduledTasks() => _tasks;

    /// <inheritdoc/>
    protected override void QueueTask(Task task) => ObjectDisposedException.ThrowIf(!_tasks.TryAdd(task), this);

    /// <inheritdoc/>
    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
    {
        return Environment.CurrentManagedThreadId == ManagedThreadID && TryExecuteTask(task);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Pump([DisallowNull] Task? task)
    {
        do
        {
            TryExecuteTask(task);
        }
        while (_tasks.TryTake(out task));

        if (_tasks.IsCompleted)
        {
            _tasks.Dispose();
            _disposeTaskSource.SetResult(default);
        }
    }

    void IValueTaskSource.GetResult(short token)
    {
        _disposeTaskSource.GetResult(token);
    }

    ValueTaskSourceStatus IValueTaskSource.GetStatus(short token)
    {
        return _disposeTaskSource.GetStatus(token);
    }

    void IValueTaskSource.OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        _disposeTaskSource.OnCompleted(continuation, state, token, flags);
    }
}
