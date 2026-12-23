using System.Buffers;

namespace GameSharp.Interop.Tests;

internal static class BufferWriterExtensions
{
    public static void Write<T>(this IBufferWriter<char> writer, T value, string? format = null, IFormatProvider? formatProvider = null) 
        where T : ISpanFormattable
    {
        Span<char> buffer = writer.GetSpan();
        int charsWritten;
        while (!value.TryFormat(buffer, out charsWritten, format, formatProvider))
        {
            int length = buffer.Length;
            buffer = writer.GetSpan(length + Math.Max(1, length >> 1));
        }

        writer.Advance(charsWritten);
    }
}
