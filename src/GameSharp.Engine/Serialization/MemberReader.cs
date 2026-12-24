using GameSharp.Collections;
using GameSharp.Engine.Serialization.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO.Hashing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Engine.Serialization;

/// <summary>
/// Represents a reader that can read member types from a binary reader.
/// </summary>
public ref struct MemberReader
{
    /// <summary>
    /// Enumerates the members read from the binary reader.
    /// </summary>
    public ref struct Enumerator
    {
        private TextReader _txtReader;
        private readonly BinaryReader _binReader;
        private readonly int _count;
        private int _index;

        /// <inheritdoc cref="System.Collections.IEnumerator.Current"/>
        public ActualMember Current { get; private set; }

        internal Enumerator(int count, ref TextReader txtReader, BinaryReader binReader)
        {
            _txtReader = txtReader;
            _binReader = binReader;
            _count = count;
            _index = -1;
        }

        /// <inheritdoc cref="System.Collections.IEnumerator.MoveNext"/>
        public bool MoveNext()
        {
            if (++_index >= _count)
            {
                return false;
            }

            Range typeAliasRange = _txtReader.Load();
            Range nameRange = _txtReader.Load();
            ReadOnlySpan<char> text = _txtReader.Text;
            int size = _binReader.Read7BitEncodedInt();
            Current = new ActualMember(text[typeAliasRange], text[nameRange], size);

            return true;
        }

        /// <inheritdoc cref="IDisposable.Dispose"/>
        public void Dispose() => _txtReader.Reset();
    }

    private readonly XxHash64 _hasher;
    private readonly BinaryReader _binReader;
    private TextReader _txtReader;
    private readonly ulong _actualHash;
    private readonly long _startPosition;
    private PooledList<object?> _expected;

    internal MemberReader(XxHash64 hasher, BinaryReader binReader, ref TextReader txtReader, ulong actualHash)
    {
        _hasher = hasher;
        _binReader = binReader;
        _txtReader = txtReader;
        _actualHash = actualHash;
        _startPosition = binReader.BaseStream.Position;
        _expected = PooledList.Empty<object?>();
    }

    /// <summary>
    /// Adds an expected member type to the reader.
    /// </summary>
    /// <typeparam name="TModel">The type of the model.</typeparam>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    /// <param name="name">The name of the member.</param>
    /// <param name="read">The deserializer delegate for the member.</param>
    public void Expect<TModel, TValue>(string name, DeserializerDelegate<TModel> read) where TValue : unmanaged
    {
        string? typeAlias = typeof(TValue).AssemblyQualifiedName;
        _hasher.Append(MemoryMarshal.AsBytes<char>(typeAlias));
        _hasher.Append(MemoryMarshal.AsBytes<char>(name));
        Append(Unsafe.SizeOf<TValue>(), _hasher);
        _expected.Add(typeAlias);
        _expected.Add(name);
        _expected.Add(read);
    }

    /// <summary>
    /// Checks if the current hash matches the expected hash and resets the hasher.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> if the current hash matches the expected hash; 
    /// otherwise, <see langword="false"/>.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool IsExpected()
    {
        bool result = _hasher.GetCurrentHashAsUInt64() == _actualHash;
        _hasher.Reset();
        return result;
    }

    /// <summary>
    /// Creates a deserializer delegate for the specified model type <typeparamref name="TModel"/>.
    /// </summary>
    /// <typeparam name="TModel">The type of the model to deserialize.</typeparam>
    /// <returns>A deserializer delegate for the specified model type.</returns>
    public DeserializerDelegate<TModel> CreateModelDeserializer<TModel>() where TModel : struct
    {
        // This is a hack that allows us to store ExpectedMember<TModel> instances in
        // ArrayPool<object>.Shared instead of ArrayPool<ExpectedMember<TModel>>.Shared.
        Span<object?> objects = _expected.AsSpan();
        ref object? firstObj = ref MemoryMarshal.GetReference(objects);
        ref ExpectedMember<TModel> firstMember = ref Unsafe.As<object?, ExpectedMember<TModel>>(ref firstObj);
        ref ExpectedMember<TModel> lastMember = ref Unsafe.As<object?, ExpectedMember<TModel>>(ref Unsafe.Add(ref firstObj, objects.Length - 3));

        DeserializerDelegate<TModel>? deserialize = null;

        foreach (ActualMember member in this)
        {
            for (ref ExpectedMember<TModel> field = ref firstMember;
                    Unsafe.IsAddressLessThanOrEqualTo(ref field, ref lastMember);
                    field = ref Unsafe.Add(ref field, 1))
            {
                if (!field.Is(member))
                {
                    continue;
                }

                deserialize += field.Read;

                if (!Unsafe.AreSame(in field, in lastMember))
                {
                    (field, lastMember) = (lastMember, field);
                }
                lastMember = ref Unsafe.Subtract(ref lastMember, 1);

                goto Found;
            }

            deserialize += member.CreateDiscard<TModel>();

        Found:;
        }

        return deserialize ?? NullDeserializer;
    }

    /// <summary>
    /// Returns an enumerator that iterates through the members read from the binary reader.
    /// </summary>
    /// <returns>An enumerator that can be used to iterate through the members.</returns>
    [UnscopedRef]
    public Enumerator GetEnumerator()
    {
        _binReader.BaseStream.Seek(_startPosition, SeekOrigin.Begin);
        int count = _binReader.Read7BitEncodedInt();
        return new Enumerator(count, ref _txtReader, _binReader);
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public void Dispose()
    {
        _expected.Dispose();
    }

    private static unsafe void Append(int value, XxHash64 hasher)
    {
        ReadOnlySpan<byte> bytes = new(&value, sizeof(int));
        hasher.Append(bytes);
    }

    private static void NullDeserializer<TModel>(BinaryReader reader, ref TModel model) where TModel : struct { }
}
