using GameSharp.Collections;
using GameSharp.Engine.Rendering;
using Microsoft.Extensions.Logging;
using Silk.NET.Maths;
using Silk.NET.WebGPU;
using Silk.NET.Windowing;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace GameSharp.Engine;

/// <summary>
/// Represents the main game class that manages the game loop, updates, and rendering.
/// </summary>
public sealed partial class Game : IDisposable, IAsyncDisposable
{
    [StructLayout(LayoutKind.Explicit, Pack = 1, Size = sizeof(ushort))]
    private struct State(bool started, bool disposed)
    {
        [FieldOffset(0)]
        public ushort value;

        [FieldOffset(0)]
        public bool started = started;

        [FieldOffset(1)]
        public bool disposed = disposed;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator State(ushort value) => Unsafe.BitCast<ushort, State>(value);
    }

    private sealed class UpdateRunner(ILogger logger, CancellationToken cancellationToken)
    {
        private readonly ParallelOptions _options = new() { CancellationToken = cancellationToken };
        public List<IUpdateHandler> Handlers { get; } = [];
        public TimeSpan DeltaTime { get; set; }

        public void Run() => Parallel.For(0, Handlers.Count, _options, Update);

        private void Update(int index)
        {
            IUpdateHandler handler = Handlers[index];

            try
            {
                handler.Update(DeltaTime);
            }
            catch (Exception ex)
            {
                LogUpdateException(logger, ex, handler, handler.GetType(), nameof(IUpdateHandler.Update));
            }
        }
    }

    private interface IEntityVisitor
    {
        Stack<Entity> Entities { get; }
        void Visit(ReadOnlyTypeLookup descendants);
    }

    private readonly struct UpdateHandlerVisitor : IEntityVisitor
    {
        public required Stack<Entity> Entities { get; init; }
        public required UpdateRunner Runner { get; init; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Visit(ReadOnlyTypeLookup descendants)
        {
            foreach (IUpdateHandler handler in descendants.GetAll<IUpdateHandler>())
            {
                Runner.Handlers.Add(handler);
            }
        }
    }

    private struct RenderableVisitor : IEntityVisitor
    {
        public required Stack<Entity> Entities { get; init; }
        public required List<Renderer> Queued { get; init; }
        public required GraphicsContext Context { get; init; }
        public required ILogger Logger { get; init; }
        public CameraComponent? camera;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Visit(ReadOnlyTypeLookup descendants)
        {
            if (camera is null)
            {
                descendants.TryGetOne(out camera);
            }

            foreach (IRenderable component in descendants.GetAll<IRenderable>())
            {
                try
                {
                    Renderer renderer = Context.RendererCache.GetOrAdd(component, static (comp, ctx) => comp.CreateRenderer(ctx), Context);

                    if (renderer is { Disposal.IsStarted: true } or { Startup.IsCompletedSuccessfully: false })
                    {
                        continue;
                    }

                    renderer!.UnsafeAquireLock();

                    if (renderer.Disposal.IsStarted)
                    {
                        renderer.UnsafeReleaseLock();
                        continue;
                    }

                    Queued.Add(renderer);
                }
                catch (Exception ex)
                {
                    LogRenderException(Logger, ex, component, component.GetType(), nameof(IRenderable.CreateRenderer));
                }
            }
        }
    }

    private sealed class MainThreadDispatcher(IWindow window) : Dispatcher
    {
        public override void Invoke(Action action)
        {
            base.Invoke(action);
            window.ContinueEvents();
        }

        public override void Invoke(Action<Dispatcher> action)
        {
            base.Invoke(action);
            window.ContinueEvents();
        }

        public override void Invoke<T>(Action<T> action, T state)
        {
            base.Invoke(action, state);
            window.ContinueEvents();
        }

        public override void Invoke<T>(Action<Dispatcher, T> action, T state)
        {
            base.Invoke(action, state);
            window.ContinueEvents();
        }
    }

    private sealed class RenderThreadDispatcher : Dispatcher
    {
        public RenderThreadDispatcher(int managedThreadID) => Bind(managedThreadID);
    }

    private static readonly BoundedChannelOptions _conflatingChannelOptions = new(capacity: 1)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = true
    };
    private readonly IWindow _window;
    private readonly ReadOnlyTypeLookup _services;
    private readonly CancellationTokenSource _cts;
    private readonly CountdownEvent _countdown;
    private readonly TaskCompletionSource _tcs;
    private readonly SceneManager _sceneManager;
    private readonly ILogger _logger;
    private readonly Channel<Vector2D<int>> _resizeChannel;
    private State _state;

    /// <summary>
    /// Gets the dispatcher associated with the main thread.
    /// </summary>
    public Dispatcher Dispatcher { get; }

    internal Game(IWindow window, ReadOnlyTypeLookup services)
    {
        _countdown = new(initialCount: 3);
        _services = services;
        _window = window;
        _cts = new CancellationTokenSource();
        _tcs = new TaskCompletionSource();
        _logger = services.GetTypedLogger<Game>();
        _sceneManager = services.GetOne<SceneManager>();
        _resizeChannel = Channel.CreateBounded<Vector2D<int>>(_conflatingChannelOptions);
        Dispatcher = new MainThreadDispatcher(window);
    }

    /// <summary>
    /// Runs the game loop, which handles window events, updates the game state, and renders frames. 
    /// </summary>
    /// <remarks>This method blocks until the game is closed or an exception occurs.</remarks>
    /// <returns>A task that represents the game loop.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the game has already started.</exception>
    /// <exception cref="ObjectDisposedException">Thrown if the game has been disposed.</exception>
    public void Start()
    {
        State currState = (State)Volatile.Read(ref _state.value), prevState;
        do
        {
            ThrowIfGameHasStarted(currState);
            ObjectDisposedException.ThrowIf(currState.disposed, this);
            State newState = currState with { started = true };
            (currState, prevState) = ((State)Interlocked.CompareExchange(ref _state.value, newState.value, currState.value), currState);
        }
        while (currState.value != prevState.value);

        Task main = Main();
        main.ContinueWith(static (task, tcs) => tcs.SetFromTask(task), 
            _tcs, 
            TaskContinuationOptions.ExecuteSynchronously);
        main.GetAwaiter().GetResult();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!TryDispose(out State state))
        {
            return;
        }

        if (state.started)
        {
            _cts.Cancel();
            _tcs.Task.ContinueWith(
                static (task, game) => game.DisposeImpl(), 
                this, 
                TaskContinuationOptions.ExecuteSynchronously);
            return;
        }

        DisposeImpl();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (!TryDispose(out State state))
        {
            return;
        }

        if (state.started)
        {
            Task cancel = _cts.CancelAsync();
            await cancel.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await _tcs.Task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        Task asyncDisposals = DisposeAsyncDisposableServicesAsync();
        await asyncDisposals.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        DisposeImpl();
    }

    private Task DisposeAsyncDisposableServicesAsync()
    {
        PooledList<Task> tasks = PooledList.Empty<Task>();

        try
        {
            foreach (IAsyncDisposable asyncDisposable in _services.GetAll<IAsyncDisposable>())
            {
                ValueTask disposal = asyncDisposable.DisposeAsync();
                if (!disposal.IsCompletedSuccessfully)
                {
                    tasks.Add(disposal.AsTask());
                }
            }

            return tasks.WhenAll();
        }
        catch
        {
            tasks.Dispose();
            throw;
        }
    }

    private void DisposeImpl()
    {
        foreach (IDisposable disposable in _services.GetAll<IDisposable>())
        {
            disposable.Dispose();
        }

        _cts.Dispose();
        _countdown.Dispose();
        _window.Dispose();
        Dispatcher.Dispose();
    }

    private bool TryDispose(out State newState)
    {
        State currState = (State)Volatile.Read(ref _state.value), prevState;
        do
        {
            if (currState.disposed)
            {
                newState = currState;
                return false;
            }
            newState = currState with { disposed = true };
            (currState, prevState) = ((State)Interlocked.CompareExchange(ref _state.value, newState.value, currState.value), currState);
        }
        while (currState.value != prevState.value);
        return true;
    }

    private Task Main()
    {
        Dispatcher.Bind(Environment.CurrentManagedThreadId);

        _window.Initialize();
        _window.FramebufferResize += OnResize;

        CancellationToken cancellationToken = _cts.Token;
        Task render = Task.Factory.StartNew(BeginRender, TaskCreationOptions.LongRunning);
        Task update = UpdateAsync();

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                if (_window.IsClosing)
                {
                    _cts.Cancel();
                    break;
                }

                Dispatcher.Pump(_logger);
                _window.DoEvents();
            }

            return Task.WhenAll(render, update);
        }
        catch (Exception ex)
        {
            _cts.Cancel();
            Task main = Task.FromException(ex);
            return Task.WhenAll(main, render, update);
        }
        finally
        {
            if (!_countdown.Signal())
            {
                _countdown.Wait();
            }
            
            Dispatcher.Dispose();
            Dispatcher.Pump(_logger);

            _window.Reset();
        }
    }

    private void OnResize(Vector2D<int> frameBufferSize) => _resizeChannel.Writer.TryWrite(frameBufferSize);

    private void BeginRender()
    {
        try
        {
            RenderThreadDispatcher dispatcher = new(Environment.CurrentManagedThreadId);
            GraphicsContext context = new(_window, _services.GetTypedLogger<WebGPU>(), dispatcher);
            RenderableVisitor visitor = new()
            {
                Entities = [],
                Queued = [],
                Context = context,
                Logger = _logger
            };

            try
            {
                RenderLoop(context, dispatcher, ref visitor);
            }
            finally
            {
                dispatcher.Dispose();
                dispatcher.Pump(_logger);

                context.Dispose();
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            _cts.Cancel();
            throw;
        }
        finally
        {
            _countdown.Signal();
        }
    }

    private unsafe void RenderLoop(GraphicsContext context, RenderThreadDispatcher dispatcher, scoped ref RenderableVisitor visitor)
    {
        Entity? currScene = _sceneManager.WaitForScene(_cts.Token);
        long startTicks = Stopwatch.GetTimestamp(), frameIndex = 0;
        TimeSpan prevTime = TimeSpan.Zero, currTime = TimeSpan.Zero;
        while (!_cts.IsCancellationRequested)
        {
            dispatcher.Pump(_logger);

            if (_resizeChannel.Reader.TryRead(out Vector2D<int> newSize))
            {
                context.Resize(newSize);
                continue;
            }

            SurfaceTexture st;
            context.Api.SurfaceGetCurrentTexture(context.Surface, &st);
            if (st.Texture is null)
            {
                continue;
            }

            TextureView* backbuffer = context.Api.TextureCreateView(st.Texture, null);
            CommandEncoder* encoder = context.Api.DeviceCreateCommandEncoder(context.Device, null);

            try
            {
                Visit(currScene, ref visitor);

                if (visitor.camera is not { Model: CameraModel cameraModel })
                {
                    EnsureActiveScene(context.RendererCache, ref currScene);
                    continue;
                }
                visitor.camera = null;

                Span<Renderer> renderers = CollectionsMarshal.AsSpan(visitor.Queued);
                ref Renderer data = ref MemoryMarshal.GetReference(renderers);
                ref Renderer last = ref Unsafe.Add(ref data, renderers.Length - 1);

                (currTime, prevTime) = (Stopwatch.GetElapsedTime(startTicks), currTime);

                FrameContext frame = new()
                {
                    FrameIndex = ++frameIndex,
                    Time = currTime,
                    DeltaTime = currTime - prevTime,
                    ViewportSize = context.Size,
                    Camera = cameraModel
                };

                for (ref Renderer curr = ref data; Unsafe.IsAddressLessThanOrEqualTo(in curr, in last);)
                {
                    try
                    {
                        curr.Prepare(in frame);
                    }
                    catch (Exception ex)
                    {
                        curr.UnsafeReleaseLock();
                        LogRenderException(_logger, ex, curr, curr.GetType(), nameof(Renderer.Prepare));
                        if (!Unsafe.AreSame(in curr, in last))
                        {
                            curr = last;
                        }
                        last = ref Unsafe.Subtract(ref last, 1);
                        CollectionsMarshal.SetCount(visitor.Queued, visitor.Queued.Count - 1);
                        continue;
                    }

                    curr = ref Unsafe.Add(ref curr, 1);
                }

                RenderPassColorAttachment color = new()
                {
                    View = backbuffer,
                    LoadOp = LoadOp.Clear,
                    StoreOp = StoreOp.Store,
                    ClearValue = new Color(0.4, 0.6, 0.9, 1)
                };
                RenderPassDepthStencilAttachment depth = new()
                {
                    View = context.DepthView,
                    DepthLoadOp = LoadOp.Clear,
                    DepthStoreOp = StoreOp.Store,
                    DepthClearValue = 0f // reverse-Z
                };
                RenderPassDescriptor passDesc = new()
                {
                    ColorAttachmentCount = 1,
                    ColorAttachments = &color,
                    DepthStencilAttachment = &depth
                };

                RenderPassEncoder* pass = context.Api.CommandEncoderBeginRenderPass(encoder, &passDesc);
                try
                {
                    for (ref Renderer curr = ref data;
                        Unsafe.IsAddressLessThanOrEqualTo(in curr, in last);
                        curr = ref Unsafe.Add(ref curr, 1))
                    {
                        try
                        {
                            curr.Render(in frame, new RenderPassEncoderRef(context.Api, pass));
                        }
                        catch (Exception ex)
                        {
                            LogRenderException(_logger, ex, curr, curr.GetType(), nameof(Renderer.Render));
                        }
                    }

                    context.Api.RenderPassEncoderEnd(pass);
                }
                finally
                {
                    context.Api.RenderPassEncoderRelease(pass);
                }
            }
            finally
            {
                foreach (Renderer renderer in visitor.Queued)
                {
                    renderer.UnsafeReleaseLock();
                }
                visitor.Queued.Clear();

                CommandBuffer* cmd = context.Api.CommandEncoderFinish(encoder, null);
                context.Api.QueueSubmit(context.Queue, 1, &cmd);
                context.Api.SurfacePresent(context.Surface);
                context.Api.CommandBufferRelease(cmd);
                context.Api.CommandEncoderRelease(encoder);
                context.Api.TextureViewRelease(backbuffer);
                context.Api.TextureRelease(st.Texture);
            }

            EnsureActiveScene(context.RendererCache, ref currScene);
        }
    }

    private void EnsureActiveScene(ConcurrentDictionary<IRenderable, Renderer> cache, [NotNull] scoped ref Entity? currScene)
    {
        (currScene, Entity? prevScene) = (_sceneManager.ActiveScene, currScene);
        if (currScene != prevScene)
        {
            foreach (Renderer renderer in cache.Values)
            {
                renderer.Dispose();
            }
        }
        currScene ??= _sceneManager.WaitForScene(_cts.Token);
    }

    private async Task UpdateAsync()
    {
        PeriodicTimer periodicTimer = new(TimeSpan.FromSeconds(1.0 / 60.0));
        try
        {
            UpdateRunner runner = new(_logger, _cts.Token);
            UpdateHandlerVisitor visitor = new()
            {
                Entities = [],
                Runner = runner
            };

            long startTicks = Stopwatch.GetTimestamp();
            TimeSpan currTime = TimeSpan.Zero, prevTime = TimeSpan.Zero;
            while (await periodicTimer.WaitForNextTickAsync(_cts.Token))
            {
                Entity entity = _sceneManager.WaitForScene(_cts.Token);

                (currTime, prevTime) = (Stopwatch.GetElapsedTime(startTicks), currTime);
                runner.DeltaTime = currTime - prevTime;

                Visit(entity, ref visitor);

                if (runner.Handlers.Count != 0)
                {
                    runner.Run();
                    runner.Handlers.Clear();
                }
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            _cts.Cancel();
            throw;
        }
        finally
        {
            periodicTimer.Dispose();
            _countdown.Signal();
        }
    }

    private static void Visit<TVisitor>([DisallowNull] Entity? entity, scoped ref TVisitor visitor) where TVisitor : struct, IEntityVisitor
    {
        do
        {
            ReadOnlyTypeLookup descendants = entity.GetDescendantsUnsafe(out bool lockTaken);

            try
            {
                foreach (Entity child in descendants.GetAll<Entity>())
                {
                    visitor.Entities.Push(child);
                }

                visitor.Visit(descendants);
            }
            finally
            {
                if (lockTaken)
                {
                    entity.ReleaseOneUnsafe();
                }
            }
        }
        while (visitor.Entities.TryPop(out entity));
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfGameHasStarted(State state)
    {
        if (state.started)
        {
            GameHasAlreadyStarted();
        }
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void GameHasAlreadyStarted() => throw new InvalidOperationException("The game has already started.");

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot update {Obj} ({Type}) because {MethodName} failed to complete successfully.")]
    private static partial void LogUpdateException(ILogger logger, Exception exception, object obj, Type type, string methodName);

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot render {Obj} ({Type}) this frame because {MethodName} failed to complete successfully.")]
    private static partial void LogRenderException(ILogger logger, Exception exception, object obj, Type type, string methodName);
}
