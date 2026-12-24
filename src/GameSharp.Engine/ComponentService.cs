using GameSharp.Collections;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using System.Threading.Tasks.Sources;

namespace GameSharp.Engine;

internal sealed partial class ComponentService(IReadOnlyTypeLookup services) : AsynchronousLifecycle, IValueTaskSource<Entity>
{
    private static readonly UnboundedChannelOptions _channelOptions = new()
    {
        SingleReader = false,
        SingleWriter = false
    };

    private readonly ILogger _logger  = services.GetTypedLogger<ComponentService>();
    private readonly SceneManager _sceneManager = services.GetOne<SceneManager>();
    private readonly Task[] _workers = new Task[Environment.ProcessorCount + 1];
    private readonly Channel<Action<ComponentService>> _actions = Channel.CreateUnbounded<Action<ComponentService>>(_channelOptions);
    private ManualResetValueTaskSourceCore<Entity> _mrvtsc = new() { RunContinuationsAsynchronously = true };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryEnqueue(Action<ComponentService> action)
    {
        return _actions.Writer.TryWrite(action);
    }

    /// <inheritdoc/>
    protected override Task OnStartingAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (ref Task worker in _workers.AsSpan(0, Environment.ProcessorCount))
        {
            worker = ReadEventsAsync();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync()
    {
        if (_sceneManager.ActiveScene is { } activeScene)
        {
            _mrvtsc.SetResult(activeScene);
        }
        _sceneManager.ActiveSceneChanged += OnActiveSceneChanged;

        PeriodicTimer periodicTimer = new(TimeSpan.FromSeconds(1.0 / 60.0));
        try
        {
            while (await WaitNextTickConfigured(periodicTimer, StoppingToken))
            {
                ValueTask<Entity> sceneLoad = new(this, _mrvtsc.Version);
                Entity entity = await sceneLoad.ConfigureAwait(false);

                _actions.Writer.TryWrite(entity.Update);
            }
        }
        finally
        {
            periodicTimer.Dispose();
            _sceneManager.ActiveSceneChanged -= OnActiveSceneChanged;
        }
    }

    /// <inheritdoc/>
    protected override async Task OnStoppingAsync(CancellationToken cancellationToken)
    {
        _mrvtsc.SetException(new OperationCanceledException(StoppingToken));
        _actions.Writer.Complete();
        _workers[^1] = base.OnStoppingAsync(cancellationToken);
        Task whenAll = Task.WhenAll(_workers);
        Task wait = whenAll.WaitAsync(cancellationToken);
        await wait.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        Array.Clear(_workers);
        wait.GetAwaiter().GetResult();
    }

    private void OnActiveSceneChanged(Entity? previous, Entity? current)
    {
        if (current is { })
        {
            _mrvtsc.SetResult(current);
        }
        else
        {
            _mrvtsc.Reset();
        }
    }

    private async Task ReadEventsAsync()
    {
        IAsyncEnumerable<Action<ComponentService>> enumerable = _actions.Reader.ReadAllAsync(CancellationToken.None);
        await foreach (Action<ComponentService> action in enumerable.ConfigureAwait(false))
        {
            try
            {
                action(this);
            }
            catch (Exception ex)
            {
                LogComponentProcessingException(_logger, ex);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ConfiguredValueTaskAwaitable<bool> WaitNextTickConfigured(PeriodicTimer periodicTimer, CancellationToken cancellationToken)
    {
        ValueTask<bool> valueTask = periodicTimer.WaitForNextTickAsync(cancellationToken);
        return valueTask.ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An error occurred while processing a component.")]
    private static partial void LogComponentProcessingException(ILogger logger, Exception exception);

    Entity IValueTaskSource<Entity>.GetResult(short token)
    {
        return _mrvtsc.GetResult(token);
    }

    ValueTaskSourceStatus IValueTaskSource<Entity>.GetStatus(short token)
    {
        return _mrvtsc.GetStatus(token);
    }

    void IValueTaskSource<Entity>.OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        _mrvtsc.OnCompleted(continuation, state, token, flags);
    }
}