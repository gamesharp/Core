namespace GameSharp.Engine;

/// <summary>
/// Represents a handler that can be updated every frame with a given delta time.
/// </summary>
public interface IUpdateHandler
{
    /// <summary>
    /// Gets a reference to the total number of accumulated ticks since the last update.
    /// </summary>
    ref long AccumulatedTicks { get; }

    /// <summary>
    /// Updates the current instance state.
    /// </summary>
    void Update(TimeSpan deltaTime);

    internal virtual void Update(ComponentService service)
    {
        for (long ticksToProcess = Volatile.Read(ref AccumulatedTicks), remainingTicks; ticksToProcess > 0; ticksToProcess = remainingTicks)
        {
            Update(TimeSpan.FromTicks(ticksToProcess));
            remainingTicks = Interlocked.Add(ref AccumulatedTicks, -ticksToProcess);
        }
    }
}
