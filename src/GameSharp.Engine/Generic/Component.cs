using GameSharp.Collections;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Engine.Generic;

/// <summary>
/// Represents a component that holds a model of type <typeparamref name="TModel"/> and processes changes to the model with optional debouncing.
/// </summary>
/// <typeparam name="TModel">The type of the model.</typeparam>
/// <typeparam name="TSelf">The type of the derived component.</typeparam>
/// <remarks>
/// Initializes a new instance <see cref="Component{TModel, TSelf}"/>.
/// </remarks>
/// <param name="services">The service lookup used to resolve services consumed by this component.</param>
public abstract class Component<TModel, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] TSelf>(IReadOnlyTypeLookup services) : 
    HierarchyElement<TSelf>
    where TModel : struct
    where TSelf : Component<TModel, TSelf>
{
    [StructLayout(LayoutKind.Explicit)]
    private protected struct State
    {
        [FieldOffset(0)]
        public uint value;

        [FieldOffset(0)]
        public byte cleanIndex;

        [FieldOffset(1)]
        public byte readerIndex;

        [FieldOffset(2)]
        public bool hasUnpublishedData;

        [FieldOffset(3)]
        public bool isProcessing;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator State(uint value)
        {
            return Unsafe.BitCast<uint, State>(value);
        }
    }

    [InlineArray(Length)]
    private struct TModel3
    {
        public const int Length = 3;
        public TModel data;
    }

    /// <summary>
    /// Gets the model provider for the component.
    /// </summary>
    protected virtual IModelProvider<TModel> ModelProvider => ModelProvider<TModel>.Default;

    /// <summary>
    /// Gets the equality comparer used to compare model values.
    /// </summary>
    protected virtual IEqualityComparer<TModel> ModelComparer => EqualityComparer<TModel>.Default;

    private readonly ComponentService _componentService = services.GetOne<ComponentService>();
    private protected State _state = new() { readerIndex = 1 };
    private TModel3 _buffer;

    /// <summary>
    /// Gets the logger associated with this component.
    /// </summary>
    protected ILogger Logger { get; } = services.GetTypedLogger<TSelf>();

    /// <summary>
    /// Gets the current model value.
    /// </summary>
    public TModel Model
    {
        get => GetModelRef();
        set
        {
            State currState = (State)Volatile.Read(ref _state.value), prevState;

            if (ModelComparer.Equals(value, GetModelRef(currState)))
            {
                return;
            }

            int writerIndex = TModel3.Length - currState.cleanIndex - currState.readerIndex;
            Unsafe.Add(ref _buffer.data, writerIndex) = value;

            do
            {
                State newState = currState with
                {
                    cleanIndex = (byte)writerIndex,
                    hasUnpublishedData = true,
                    isProcessing = true
                };
                (currState, prevState) = ((State)Interlocked.CompareExchange(ref _state.value, newState.value, currState.value), currState);
            }
            while (currState.value != prevState.value);

            if (RuntimeHelpers.IsReferenceOrContainsReferences<TModel>() && prevState.hasUnpublishedData)
            {
                Unsafe.Add(ref _buffer.data, prevState.cleanIndex) = default;
            }

            if (!prevState.isProcessing)
            {
                _componentService.TryEnqueue(PropagateComponentModelChangedNotifications);
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(Entity? current, Entity? previous)
    {
        TSelf self = Unsafe.As<TSelf>(this);
        if (previous is { } && previous.Remove(self))
        {
            _componentService.TryEnqueue(PropagateComponentRemovedNotifications);
        }
        if (current is { } && current.Add(self))
        {
            _componentService.TryEnqueue(PropagateComponentAddedNotifications);
        }
    }

    /// <inheritdoc/> 
    protected override async Task ExecuteAsync()
    {
        await Parent!.Startup;

        Task startup = base.ExecuteAsync();
        await startup.ConfigureAwait(false);
    }

    /// <summary>
    /// Notifies sibling components that the model has changed.
    /// </summary>
    /// <param name="model">The model state to pass to sibling change notifications as a read-only reference.</param>
    protected virtual void OnModelChanged(ref readonly TModel model)
    {
        ref byte address = ref Unsafe.As<TModel, byte>(ref Unsafe.AsRef(in model));
        foreach (INotifySiblingChanged nonGeneric in Parent!.GetComponents<INotifySiblingChanged>())
        {
            try
            {
                if (nonGeneric is INotifySiblingChanged<TSelf, TModel> generic)
                {
                    generic.OnSiblingChanged(Unsafe.As<TSelf>(this), in model);
                    continue;
                }

                nonGeneric.OnSiblingChanged(this, in address);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "An error occurred while notifying a sibling of a model change.");
            }
        }
    }

    /// <summary>
    /// Gets a read-only reference to the current model.
    /// </summary>
    /// <returns>A read-only reference to the model of this component.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected internal ref readonly TModel GetModelRef() => ref GetModelRef((State)Volatile.Read(ref _state.value));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref TModel GetModelRef(State currState)
    {
        return ref Unsafe.Add(ref _buffer.data, currState.hasUnpublishedData ? currState.cleanIndex : currState.readerIndex);
    }

    private void PropagateComponentRemovedNotifications(ComponentService service)
    {
        foreach (INotifySiblingRemoved nonGeneric in Parent!.GetComponents<INotifySiblingRemoved>())
        {
            try
            {
                if (nonGeneric is INotifySiblingRemoved<TSelf> generic)
                {
                    generic.OnSiblingRemoved(this);
                    continue;
                }

                nonGeneric.OnSiblingRemoved(this);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "An error occurred while notifying a sibling of a component removal.");
            }
        }
    }

    private void PropagateComponentAddedNotifications(ComponentService service)
    {
        foreach (INotifySiblingAdded nonGeneric in Parent!.GetComponents<INotifySiblingAdded>())
        {
            try
            {
                if (nonGeneric is INotifySiblingAdded<TSelf> generic)
                {
                    generic.OnSiblingAdded(this);
                    continue;
                }

                nonGeneric.OnSiblingAdded(this);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "An error occurred while notifying a sibling of a component addition.");
            }
        }
    }

    private void PropagateComponentModelChangedNotifications(ComponentService service)
    {
        Unsafe.SkipInit(out State currState);
        while (TryPublishPendingModel(ref currState))
        {
            OnModelChanged(in Unsafe.Add(ref _buffer.data, currState.readerIndex));
            if (TryCompleteProcessing(ref currState))
            {
                return;
            }
        }
    }

    [SkipLocalsInit]
    private bool TryPublishPendingModel(ref State newState)
    {
        State currState = (State)Volatile.Read(ref _state.value), prevState;

        while (currState.hasUnpublishedData)
        {
            newState = currState with
            {
                readerIndex = currState.cleanIndex,
                cleanIndex = currState.readerIndex,
                hasUnpublishedData = false
            };
            (currState, prevState) = ((State)Interlocked.CompareExchange(ref _state.value, newState.value, currState.value), currState);
            if (currState.value == prevState.value)
            {
                return true;
            }
        }

        return false;
    }

    [SkipLocalsInit]
    private bool TryCompleteProcessing(ref State currState)
    {
        State prevState, newState;
        newState = currState with { isProcessing = false };
        (currState, prevState) = ((State)Interlocked.CompareExchange(ref _state.value, newState.value, currState.value), currState);
        return currState.value == prevState.value;
    }
}