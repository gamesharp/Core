using GameSharp.Collections;
using GameSharp.Engine;

namespace GameSharp.Engine.Serialization;

/// <summary>
/// Represents a delegate that deserializes data from a binary reader.
/// </summary>
/// <param name="reader">The binary reader to read data from.</param>
/// <param name="parent">The parent entity to populate with deserialized components.</param>
public delegate void DeserializerDelegate(BinaryReader reader, Entity parent);