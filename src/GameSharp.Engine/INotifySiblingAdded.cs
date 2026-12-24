namespace GameSharp.Engine;

/// <summary>
/// Receives notifications when a sibling element is added at the same hierarchy level.
/// </summary>
public interface INotifySiblingAdded
{
    /// <summary>
    /// Called when a sibling of the current element is added to the hierarchy.
    /// </summary>
    /// <param name="sender">The sibling element that has been added.</param>
    void OnSiblingAdded(object sender);
}
