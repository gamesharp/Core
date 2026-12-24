using System.Runtime.CompilerServices;

namespace GameSharp.Engine.Generic;

/// <typeparam name="TComponent">The type of the component.</typeparam>
/// <typeparam name="TModel">The type of the model.</typeparam>
/// <inheritdoc/>
public interface INotifySiblingChanged<TComponent, TModel> : INotifySiblingChanged
    where TComponent : class
    where TModel : struct
{
    /// <summary>
    /// Called when a sibling of the current element has changed.
    /// </summary>
    /// <param name="sender">Component that raised the sibling change notification.</param>
    /// <param name="model">Read-only reference to the model state associated with the change.</param>
    void OnSiblingChanged(TComponent sender, ref readonly TModel model);

    void INotifySiblingChanged.OnSiblingChanged(object sender, ref readonly byte model)
    {
        if (sender is TComponent typedSender)
        {
            OnSiblingChanged(typedSender, in Unsafe.As<byte, TModel>(ref Unsafe.AsRef(in model)));
        }
    }
}