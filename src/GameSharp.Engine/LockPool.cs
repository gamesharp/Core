using System.Diagnostics.CodeAnalysis;

namespace GameSharp.Engine;

internal sealed class LockPool : ObjectPool<Lock>
{
    protected override Lock Create()
    {
        return new Lock();
    }

    protected override bool TryReset([NotNullWhen(true)] Lock? item)
    {
        if (item is { } && item.TryEnter())
        {
            item.Exit();
            return true;
        }

        return false;
    }
}