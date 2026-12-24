using GameSharp.Collections;

namespace GameSharp.Engine.Serialization;

/// <summary>
/// Represents a converter that can serialize and deserialize a specific component type to and from binary format.
/// </summary>
public interface IComponentConverter
{
    /// <summary>
    /// Gets the type of the component being serialized.
    /// </summary>
    Type Type { get; }

    /// <summary>
    /// Writes the members of the component to the provided member writer.
    /// </summary>
    /// <param name="writer">The <see cref="MemberWriter"/> to write the members to.</param>
    void WriteMembers(ref MemberWriter writer);

    /// <summary>
    /// Creates a deserializer function that can deserialize a component from a <see cref="BinaryReader"/>.
    /// </summary>
    /// <param name="reader">The <see cref="MemberReader"/> to read the members from.</param>
    /// <returns>A function that deserializes an object from a <see cref="BinaryReader"/>.</returns>
    DeserializerDelegate CreateDeserializer(scoped ref MemberReader reader);

    /// <summary>
    /// Serializes the specified object to the provided binary writer.
    /// </summary>
    /// <param name="value">The object to serialize.</param>
    /// <param name="writer">The binary writer to write the serialized data to.</param>
    void Serialize(object value, BinaryWriter writer);
}
