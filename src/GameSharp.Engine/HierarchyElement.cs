using System.Runtime.CompilerServices;
using GameSharp.Engine.Generic;

namespace GameSharp.Engine;

/// <inheritdoc cref="HierarchyElement{TSelf}"/>
public abstract class HierarchyElement : AsynchronousLifecycle
{
    private protected Entity? _parent;

    /// <summary>
    /// Gets the parent entity of this hierarchy element.
    /// </summary>
    public abstract Entity? Parent { get; set; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void InitParent(Entity? parent)
    {
        Volatile.Write(ref _parent, parent);
    }
}