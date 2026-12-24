namespace GameSharp.Engine;

/// <summary>
/// Receives notifications when a sibling element changes at the same hierarchy level.
/// </summary>
public interface INotifySiblingChanged
{
    /// <summary>
    /// Called when a sibling of the current element has changed.
    /// </summary>
    /// <param name="sender">Component that raised the sibling change notification.</param>
    /// <param name="model">Read-only reference to the model state associated with the change.</param>
    void OnSiblingChanged(object sender, ref readonly byte model);
}