namespace GameSharp.Engine.Generic;

/// <inheritdoc />
/// <typeparam name="TComponent">The type of the component to receive notifications for.</typeparam>
public interface INotifySiblingAdded<TComponent> : INotifySiblingAdded
{
    /// <inheritdoc cref="INotifySiblingAdded.OnSiblingAdded"/>
    void OnSiblingAdded(TComponent sender);

    void INotifySiblingAdded.OnSiblingAdded(object sender)
    {
        if (sender is TComponent typedSender)
        {
            OnSiblingAdded(typedSender);
        }
    }
}
