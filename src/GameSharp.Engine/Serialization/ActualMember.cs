namespace GameSharp.Engine.Serialization;

/// <summary>
/// Represents a member with a type alias and name.
/// </summary>
/// <param name="typeAlias">The type alias of the member.</param>
/// <param name="name">The name of the member.</param>
/// <param name="size">The size of the member in bytes.</param>
public readonly ref struct ActualMember(ReadOnlySpan<char> typeAlias, ReadOnlySpan<char> name, int size)
{
    /// <summary>
    /// Gets the type alias of the member.
    /// </summary>
    public ReadOnlySpan<char> TypeAlias { get; init; } = typeAlias;

    /// <summary>
    /// Gets the name of the member.
    /// </summary>
    public ReadOnlySpan<char> Name { get; init; } = name;

    /// <summary>
    /// Gets the size of the member in bytes.
    /// </summary>
    public int Size { get; init; } = size;
}
