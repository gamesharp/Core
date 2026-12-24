using System.Runtime.CompilerServices;

namespace GameSharp.Engine;

public sealed class SceneManager : IDisposable
{
    public delegate void SceneChangedHandler(Entity? previous, Entity? current);
    public delegate void SceneLoadHandler(Entity scene);

    public event SceneLoadHandler? SceneUnloading;
    public event SceneLoadHandler? SceneLoading;
    public event SceneChangedHandler? ActiveSceneChanged;

    private ManualResetEventSlim? _nonNullScene = new(initialState: false);

    public Entity? ActiveScene
    {
        get => Volatile.Read(ref field);
        set
        {
            ObjectDisposedException.ThrowIf(_nonNullScene is null, this);

            Entity? prevScene = Interlocked.Exchange(ref field, value);

            if (prevScene == value)
            {
                return;
            }

            if (value is { })
            {
                _nonNullScene.Set();
                SceneLoading?.Invoke(value);
                value.Start();
            }
            else
            {
                _nonNullScene.Reset();
            }

            if (prevScene is { })
            {
                Unload(prevScene);
            }

            ActiveSceneChanged?.Invoke(prevScene, value);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_nonNullScene is { })
        {
            _nonNullScene.Dispose();
        }

        _nonNullScene = null;
    }

    internal Entity WaitForScene(CancellationToken cancellationToken)
    {
        Entity? scene = ActiveScene;
        
        for (; scene is null; scene = ActiveScene)
        {
            ObjectDisposedException.ThrowIf(_nonNullScene is null, this);
            _nonNullScene.Wait(cancellationToken);
        }

        return scene;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Unload(Entity scene)
    {
        try
        {
            SceneUnloading?.Invoke(scene);
        }
        finally
        {
            scene.Dispose();
        }
    }
}