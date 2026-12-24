namespace GameSharp.Engine.Serialization;

/// <summary>
/// Represents a converter that can serialize and deserialize a specific component type to and from binary format with a fixed size.
/// </summary>
public interface IFixedSizeComponentConverter : IComponentConverter
{
    /// <summary>
    /// Gets the size in bytes of the serialized data for the component.
    /// </summary>
    int Size { get; }
}
