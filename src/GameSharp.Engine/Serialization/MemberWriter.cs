using System.IO.Hashing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Engine.Serialization;

/// <summary>
/// Represents a writer that can write member types to a binary writer and update a hash code with the member types.
/// </summary>
public ref struct MemberWriter
{
    private readonly XxHash64 _hasher;
    private readonly BinaryWriter _writer;

    private int _count;
    internal readonly int Count => _count;

    internal MemberWriter(XxHash64 hasher, BinaryWriter writer)
    {
        _hasher = hasher;
        _writer = writer;
    }

    /// <inheritdoc cref="Write{T}(ReadOnlySpan{char}, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write<T>(ReadOnlySpan<char> name) where T : unmanaged
    {
        Write<T>(name, Unsafe.SizeOf<T>());
    }

    /// <summary>
    /// Writes a member type to the binary writer and updates the hash code with the member type.
    /// </summary>
    /// <param name="name">The name of the member.</param>
    /// <param name="size">The size of the member.</param>
    /// <typeparam name="T">The type of the member.</typeparam>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write<T>(ReadOnlySpan<char> name, int size)
    {
        Write(typeof(T).AssemblyQualifiedName, _hasher, _writer);
        Write(name, _hasher, _writer);
        Write(size, _hasher, _writer);
        _count++;
    }

    private static void Write(ReadOnlySpan<char> chars, XxHash64 hasher, BinaryWriter writer)
    {
        hasher.Append(MemoryMarshal.AsBytes(chars));
        writer.Write7BitEncodedInt(chars.Length);
        writer.Write(chars);
    }

    private static unsafe void Write(int value, XxHash64 hasher, BinaryWriter writer)
    {
        ReadOnlySpan<byte> bytes = new(&value, sizeof(int));
        hasher.Append(bytes);
        writer.Write7BitEncodedInt(value);
    }
}
