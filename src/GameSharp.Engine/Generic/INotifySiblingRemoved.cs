namespace GameSharp.Engine.Generic;

public interface INotifySiblingRemoved<TComponent> : INotifySiblingRemoved
{
    void OnSiblingRemoved(TComponent sender);

    void INotifySiblingRemoved.OnSiblingRemoved(object sender)
    {
        if (sender is TComponent component)
        {
            OnSiblingRemoved(component);
        }
    }
}
