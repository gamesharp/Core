namespace GameSharp.Engine.Serialization.Generic;

/// <summary>
/// Represents a delegate that deserializes data from a binary reader into a target of type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The type of the target to deserialize into.</typeparam>
/// <param name="reader">The binary reader to read data from.</param>
/// <param name="target">The target to populate with deserialized data.</param>
public delegate void DeserializerDelegate<T>(BinaryReader reader, ref T target);