using Silk.NET.Windowing;
using System.Reflection;

namespace GameSharp.Engine;

public sealed class WindowService
{
    private sealed class WindowDispatcher(IWindow window, int managedThreadID) : Dispatcher
    {
        protected override int ManagedThreadID { get; } = managedThreadID;
        protected override void QueueTask(Task task)
        {
            base.QueueTask(task);
            window.ContinueEvents();
        }
    }

    private readonly IWindow _window;

    private readonly CancellationTokenSource _cts;
    public CancellationToken StoppingToken => _cts.Token;

    private readonly WindowDispatcher _dispatcher;
    public TaskScheduler TaskScheduler => _dispatcher;

    public SynchronizationContext? SynchronizationContext { get; }

    public WindowService()
    {
        WindowOptions windowOptions = WindowOptions.Default with
        {
            Size = new(800, 600),
            Title = GetDefaultWindowTitle(),
            IsEventDriven = true
        };
        _window = Window.Create(windowOptions);

        _dispatcher = new WindowDispatcher(_window, Environment.CurrentManagedThreadId);

        SynchronizationContext = SynchronizationContext.Current;

        _cts = new CancellationTokenSource();
        _window.Closing += _cts.Cancel;
        _cts.Token.Register(_dispatcher.Dispose);
    }

    internal void Run()
    {
        _window.Initialize();

        do
        {
            _window.DoEvents();
            _dispatcher.Pump();
        }
        while (!_window.IsClosing);

        _dispatcher.Pump();
    }

    public void Close() => _window.Invoke(_window.Close);

    private static string GetDefaultWindowTitle()
    {
        if (Assembly.GetEntryAssembly() is { } asm 
            && asm.GetCustomAttribute<AssemblyProductAttribute>() is { Product: string product })
        {
            return product;
        }

        return "GameSharp Application";
    }
}
