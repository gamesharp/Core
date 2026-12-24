using GameSharp.Collections;
using GameSharp.Collections.Immutable;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using GameSharp.Engine.Generic;
using GameSharp.Collections.Concurrent;
using System.Diagnostics;
using System.Collections;

namespace GameSharp.Engine;

/// <summary>
/// Represents an entity in the entity-component model.
/// </summary>
public sealed class Entity : HierarchyElement<Entity>, ITypeLookup, IEquatable<Entity>, IAsyncDisposable
{
    private static readonly ConcurrentDictionary<Guid, Entity> _entities = new();
    private readonly ConcurrentTypeLookup _descendants;

    private long _currentTicks;

    /// <summary>
    /// Gets the unique identifier for this entity.
    /// </summary>
    public Guid ID { get; }

    /// <inheritdoc/>
    public int Count => _descendants.Count;

    /// <summary>
    /// Initializes a new instance of the <see cref="Entity"/> class.
    /// </summary>
    public Entity()
    {
        ID = Guid.NewGuid();
        _descendants = [];
        _currentTicks = Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Entity"/> class with the specified unique identifier.
    /// </summary>
    /// <param name="id">The unique identifier for the new entity.</param>
    public Entity(Guid id)
    {
        ID = id;
        _descendants = [];
        _currentTicks = Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Creates an immutable type lookup from the descendants of this entity.
    /// </summary>
    /// <returns>An <see cref="ImmutableTypeLookup"/> containing the descendants of this entity.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public ImmutableTypeLookup AsImmutableTypeLookup()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.AsImmutableTypeLookup();
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.GetAll(Type)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public ConcurrentTypeLookup.Query GetComponents([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.GetAll(type);
    }
    IEnumerable<object> IReadOnlyTypeLookup.GetAll([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return ((IReadOnlyTypeLookup)_descendants).GetAll(type);
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.GetAll{T}()"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public ConcurrentTypeLookup.Query<T> GetComponents<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>() where T : class
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.GetAll<T>();
    }
    IEnumerable<T> IReadOnlyTypeLookup.GetAll<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>() where T : class
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return ((IReadOnlyTypeLookup) _descendants).GetAll<T>();
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.GetOne{T}()"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public T GetComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>() where T : class
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.GetOne<T>();
    }
    T IReadOnlyTypeLookup.GetOne<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>() where T : class
    {
        return GetComponent<T>();
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.TryGetOne{T}(out T)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public bool TryGetComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>([NotNullWhen(true)] out T? result) where T : class
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.TryGetOne(out result);
    }
    bool IReadOnlyTypeLookup.TryGetOne<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>([NotNullWhen(true)] out T? result) where T : class
    {
        return TryGetComponent(out result);
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.GetOne(Type)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public HierarchyElement GetComponent(Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return Unsafe.As<HierarchyElement>(_descendants.GetOne(type));
    }
    object IReadOnlyTypeLookup.GetOne([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        return GetComponent(type);
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.TryGetOne(Type, out object)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public bool TryGetComponent([NotNullWhen(true)] Type? type, [NotNullWhen(true)] out HierarchyElement? item)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        bool result = _descendants.TryGetOne(type, out object? obj);
        item = Unsafe.As<HierarchyElement?>(obj);
        return result;
    }
    bool IReadOnlyTypeLookup.TryGetOne([NotNullWhen(true)] Type? type, [NotNullWhen(true)] out object? item)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.TryGetOne(type, out item);
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.Contains{T}(T)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public bool Contains<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T item) where T : class
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.Contains(item);
    }

    /// <inheritdoc cref="IReadOnlyTypeLookup.Contains(object, Type)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public bool Contains(object item, Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.Contains(item, type);
    }

    /// <inheritdoc cref="ITypeLookup.Add{T}(T)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public bool Add<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T item) where T : HierarchyElement
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.Add(item);
    }
    bool ITypeLookup.Add<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T item)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ThrowIfItemIsNonHierarchyElement(item);
        return _descendants.Add(item);
    }

    /// <inheritdoc cref="ITypeLookup.Add(object, Type)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Add(HierarchyElement item, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.Add(item, type);
    }
    bool ITypeLookup.Add(object item, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ThrowIfItemIsNonHierarchyElement(item);
        return _descendants.Add(item, type);
    }

    /// <inheritdoc cref="ITypeLookup.Remove{T}(T)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Remove<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T item) where T : HierarchyElement
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.Remove(item);
    }
    bool ITypeLookup.Remove<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T item)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ThrowIfItemIsNonHierarchyElement(item);
        return _descendants.Remove(item);
    }

    /// <inheritdoc cref="ITypeLookup.Remove(object, Type)"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    public bool Remove(HierarchyElement item, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.Remove(item, type);
    }
    bool ITypeLookup.Remove(object item, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ThrowIfItemIsNonHierarchyElement(item);
        return _descendants.Remove(item, type);
    }

    /// <inheritdoc cref="IEnumerable{T}.GetEnumerator"/>
    /// <exception cref="ObjectDisposedException">Thrown if the entity is disposed.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ConcurrentTypeLookup.Enumerator GetEnumerator()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _descendants.GetEnumerator();
    }

    /// <inheritdoc/>
    public bool Equals(Entity? other)
    {
        return Nullable.Equals(ID, other?.ID);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is Entity other && Equals(other);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return ID.GetHashCode();
    }

    /// <summary>
    /// Attempts to retrieve an entity by its unique identifier.
    /// </summary>
    /// <param name="id">The unique identifier of the entity.</param>
    /// <param name="entity">
    /// When this method returns, contains the entity associated with the specified ID, if the entity is found; 
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if the entity was found; otherwise, <see langword="false"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGet(Guid id, [NotNullWhen(true)] out Entity? entity)
    {
        return _entities.TryGetValue(id, out entity);
    }

    /// <inheritdoc/>
    protected override async Task OnStartingAsync(CancellationToken cancellationToken)
    {
        _descendants.Publish();
        Task whenAll = PooledList.WhenAll(GatherAsyncStarts, this, cancellationToken);
        await whenAll.ConfigureAwait(false);
        _entities[ID] = this;
    }

    /// <inheritdoc/>
    protected override Task OnStoppingAsync(CancellationToken cancellationToken)
    {
        ((ICollection<KeyValuePair<Guid, Entity>>)_entities).Remove(new KeyValuePair<Guid, Entity>(ID, this));
        Task main = base.OnStoppingAsync(cancellationToken);
        Task descendants = PooledList.WhenAll(GatherAsyncStops, _descendants.AsImmutableTypeLookup(), cancellationToken);
        return PooledList.WhenAll(main, descendants);
    }

    /// <inheritdoc/>
    protected override ValueTask ReleaseManagedResourcesAsync()
    {
        Task descendantDisposal = PooledList.WhenAll(GatherAsyncDisposals, _descendants.AsImmutableTypeLookup(), CancellationToken.None);
        ValueTask selfDispoal = base.ReleaseManagedResourcesAsync();
        return new ValueTask(selfDispoal.IsCompletedSuccessfully ? descendantDisposal : PooledList.WhenAll(descendantDisposal, selfDispoal.AsTask()));
    }

    /// <inheritdoc/>
    protected override void ReleaseManagedResources()
    {
        base.ReleaseManagedResources();
        foreach (IDisposable disposable in _descendants.GetAll<IDisposable>())
        {
            disposable.Dispose();
        }
    }

    internal void Update(ComponentService service)
    {
        ImmutableTypeLookup descendants = _descendants.AsImmutableTypeLookup();

        foreach (Entity child in descendants.GetAll<Entity>())
        {
            if (!service.TryEnqueue(child.Update))
            {
                return;
            }
        }

        long currTicks = Stopwatch.GetTimestamp();
        long prevTicks = Interlocked.Exchange(ref _currentTicks, currTicks);
        long deltaTicks = Stopwatch.GetElapsedTime(prevTicks, currTicks).Ticks;

        foreach (IUpdateHandler updateHandler in descendants.GetAll<IUpdateHandler>())
        {
            if (Interlocked.Add(ref updateHandler.AccumulatedTicks, deltaTicks) != deltaTicks)
            {
                continue;
            }

            if (!service.TryEnqueue(updateHandler.Update))
            {
                return;
            }
        }
    }

    private static void GatherAsyncStarts(ref PooledList<Task> list, in Entity entity, CancellationToken cancellationToken)
    {
        foreach (AsynchronousLifecycle lifecycle in entity._descendants.GetAll<AsynchronousLifecycle>())
        {
            if (lifecycle is HierarchyElement hierarchyElem)
            {
                hierarchyElem.InitParent(entity);
            }

            Task startup = lifecycle.StartAsync(cancellationToken);
            list.Add(startup);
        }
    }

    private static void GatherAsyncStops(ref PooledList<Task> list, in ImmutableTypeLookup descendants, CancellationToken cancellationToken)
    {
        foreach (AsynchronousLifecycle lifecycle in descendants.GetAll<AsynchronousLifecycle>())
        {
            Task shutdown = lifecycle.StopAsync(cancellationToken);
            list.Add(shutdown);
        }
    }

    private static void GatherAsyncDisposals(ref PooledList<Task> list, in ImmutableTypeLookup descendants, CancellationToken cancellationToken)
    {
        foreach (IAsyncDisposable asyncDisposable in descendants.GetAll<IAsyncDisposable>())
        {
            ValueTask disposal = asyncDisposable.DisposeAsync();
            if (!disposal.IsCompletedSuccessfully)
            {
                list.Add(disposal.AsTask());
            }
        }
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfItemIsNonHierarchyElement(object item)
    {
        if (item is not HierarchyElement)
        {
            ItemIsNonHierarchyElement(item);
        }
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ItemIsNonHierarchyElement<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T item) where T : class
    {
        throw new ArgumentException($"Cannot add item of type {item.GetType().FullName} because it does not inherit from {nameof(HierarchyElement)}.", nameof(item));
    }

    bool ITypeLookup.Replace(object? existingItem, object newItem, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return newItem is HierarchyElement && _descendants.Replace(existingItem, newItem, type);
    }

    bool ITypeLookup.Replace<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] T>(T? existingItem, T newItem) where T : class
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return newItem is HierarchyElement && _descendants.Replace(existingItem, newItem);
    }

    void ITypeLookup.Clear()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        _descendants.Clear();
    }

    void ICollection<KeyValuePair<Type, object>>.CopyTo(KeyValuePair<Type, object>[] array, int arrayIndex)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ((ICollection<KeyValuePair<Type, object>>)_descendants).CopyTo(array, arrayIndex);
    }

    IEnumerator<KeyValuePair<Type, object>> IEnumerable<KeyValuePair<Type, object>>.GetEnumerator()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return ((IEnumerable<KeyValuePair<Type, object>>)_descendants).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return ((IEnumerable<KeyValuePair<Type, object>>)this).GetEnumerator();
    }

    /// <summary>
    /// Compares two entities for equality.
    /// </summary>
    /// <param name="left">The left entity to compare.</param>
    /// <param name="right">The right entity to compare.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="left"/> is equal to <paramref name="right"/>; 
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public static bool operator ==(Entity? left, Entity? right)
    {
        return left?.Equals(right) ?? right is null;
    }

    /// <summary>
    /// Compares two entities for inequality.
    /// </summary>
    /// <param name="left">The left entity to compare.</param>
    /// <param name="right">The right entity to compare.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="left"/> is not equal to <paramref name="right"/>; 
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public static bool operator !=(Entity? left, Entity? right)
    {
        return !left?.Equals(right) ?? right is { };
    }
}
