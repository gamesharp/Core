// Important: MemberReader depends on the specific layout of this struct!
// Ensure that it is updated accordingly if any changes are made to the fields or their order.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Engine.Serialization.Generic;

/// <summary>
/// Represents an expected member in a serialized data structure, including its type alias, name, and size.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ExpectedMember<TModel>
{
    internal readonly string? typeAlias;
    /// <summary>
    /// Gets the type alias of the expected member.
    /// </summary>
    public string? TypeAlias
    {
        get => typeAlias;
        init => typeAlias = value;
    }

    internal readonly string name;
    /// <summary>
    /// Gets the name of the expected member.
    /// </summary>
    public string Name
    {
        get => name;
        init => name = value;
    }

    internal readonly DeserializerDelegate<TModel> read;
    /// <summary>
    /// Gets the delegate used to read the value of this member from a serialized data structure.
    /// </summary>
    public DeserializerDelegate<TModel> Read
    {
        get => read;
        init => read = value;
    }

    /// <summary>
    /// Determines whether the specified <see cref="ActualMember"/> matches this <see cref="ExpectedMember"/>.
    /// </summary>
    /// <param name="member">The member to compare with this expected member.</param>
    /// <returns><see langword="true"/> if the member matches this expected member; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="InvalidDataException">Thrown when the member's name matches the expected name but the type does not match.</exception>
    public bool Is(ActualMember member)
    {
        if (!member.Name.SequenceEqual(Name))
        {
            return false;
        }

        if (!member.TypeAlias.SequenceEqual(TypeAlias))
        {
            TypeMismatch(this, member);
        }

        return true;
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    private static void TypeMismatch(ExpectedMember<TModel> expected, ActualMember actual)
    {
        throw new InvalidDataException($"Member '{expected.Name}' has an unexpected type. Expected: '{expected.TypeAlias}', Actual: '{actual.TypeAlias}'.");
    }
}
