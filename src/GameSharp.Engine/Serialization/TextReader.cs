using GameSharp.Collections;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace GameSharp.Engine.Serialization;

internal ref struct TextReader(BinaryReader reader, Encoding encoding)
{
    private PooledList<byte> _buffer = PooledList.Empty<byte>(1024);

    public readonly ReadOnlySpan<char> Text => MemoryMarshal.Cast<byte, char>(_buffer.AsSpan());

    public unsafe Range Load()
    {
        int byteOffset = _buffer.Count;
        int encodedBytes = reader.Read7BitEncodedInt();
        int maxDecodedChars = encoding.GetMaxCharCount(encodedBytes);
        _buffer.Count = byteOffset + encodedBytes + maxDecodedChars;
        Span<byte> bytes = _buffer.AsSpan(byteOffset);
        reader.Read(bytes);
        int charCount;
        fixed (byte* ptr = bytes)
        {
            charCount = encoding.GetChars(ptr, encodedBytes, (char*)(ptr + encodedBytes), maxDecodedChars);
        }
        int decodedBytes = charCount * sizeof(char);
        Span<byte> chars = bytes.Slice(encodedBytes, decodedBytes);
        chars.CopyTo(bytes);
        _buffer.Count = byteOffset + decodedBytes;
        int charOffset = byteOffset >> 1;
        return new Range(charOffset, charOffset + charCount);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset() => _buffer.Clear();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _buffer.Dispose();
}
