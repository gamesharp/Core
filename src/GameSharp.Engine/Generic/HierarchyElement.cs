using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace GameSharp.Engine.Generic;

/// <summary>
/// Represents a hierarchy element that can be part of a hierarchy of entities.
/// </summary>
/// <typeparam name="TSelf">The type of the derived hierarchy element.</typeparam>
public abstract class HierarchyElement<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] TSelf> : HierarchyElement
    where TSelf : HierarchyElement<TSelf>
{
    /// <inheritdoc/>
    public override Entity? Parent
    {
        get => Volatile.Read(ref _parent);
        set
        {
            Entity? prev = Interlocked.Exchange(ref _parent, value);
            if (!ReferenceEquals(prev, value))
            {
                OnParentChanged(value, prev);
            }
        }
    }

    /// <summary>
    /// Called when the parent entity of this component changes.
    /// </summary>
    /// <param name="current">The new parent entity.</param>
    /// <param name="previous">The previous parent entity.</param>
    protected virtual void OnParentChanged(Entity? current, Entity? previous)
    {
        previous?.Remove(Unsafe.As<TSelf>(this));
        current?.Add(Unsafe.As<TSelf>(this));
    }
}
