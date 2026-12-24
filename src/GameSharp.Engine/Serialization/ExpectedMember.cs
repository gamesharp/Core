using GameSharp.Engine.Serialization.Generic;

namespace GameSharp.Engine.Serialization;

/// <summary>
/// Provides a static class for creating expected members of a model type for serialization and deserialization purposes.
/// </summary>
public static class ExpectedMember
{
    /// <summary>
    /// Creates an <see cref="ExpectedMember{TModel}"/> instance for a member of type <typeparamref name="TValue"/> 
    /// with the specified name and deserializer delegate.
    /// </summary>
    /// <typeparam name="TValue">The type of the member.</typeparam>
    /// <typeparam name="TModel">The type of the model.</typeparam>
    /// <param name="name">The name of the member.</param>
    /// <param name="read">The deserializer delegate for the member.</param>
    /// <returns>An <see cref="ExpectedMember{TModel}"/> instance representing the expected member.</returns>
    public static ExpectedMember<TModel> OfType<TValue, TModel>(string name, DeserializerDelegate<TModel> read) => new()
    {
        TypeAlias = typeof(TValue).AssemblyQualifiedName,
        Name = name,
        Read = read
    };
}
