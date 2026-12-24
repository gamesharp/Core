using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Random;

/// <summary>
/// Represents a seed value used for generating a sequence of pseudo-random numbers.
/// </summary>
[StructLayout(LayoutKind.Sequential, Size = 4)]
public struct Seed : IEquatable<Seed>,
    ISpanFormattable,
    IUtf8SpanFormattable,
    ISpanParsable<Seed>,
    IUtf8SpanParsable<Seed>,
    IEqualityOperators<Seed, Seed, bool>,
    IIncrementOperators<Seed>
{
    private static int _shared = Environment.TickCount;

    [ThreadStatic]
    private static Seed _current;

    [ThreadStatic]
    private static bool _initialized;

    /// <summary>
    /// Gets the current <see cref="Seed"/> instance for the executing thread.
    /// </summary>
    public static Seed Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (!_initialized)
            {
                _initialized = true;
                _current = new Seed();
                return _current;
            }

            return ++_current;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal set
        {
            _current = value;
            _initialized = true;
        }
    }

    internal static ref Seed CurrentRef
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (!_initialized)
            {
                _initialized = true;
                _current = new Seed();
            }

            return ref _current;
        }
    }

    /// <summary>
    /// Gets or sets the shared state used for random number generation across all threads.
    /// </summary>
    [Obsolete("This property is obsolete and will be removed in future versions. Use Seed.Next & Seed.InitState instead.")]
    public static int SharedState
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Volatile.Read(in _shared);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Volatile.Write(ref _shared, value);
    }

    internal int Value;

    /// <summary>
    /// Initializes a new instance of the <see cref="Seed"/> structure.
    /// </summary>
    public Seed()
    {
        Value = Interlocked.Add(ref _shared, Randomizer.LcgInc);
    }

    /// <inheritdoc cref="Seed()"/>
    /// <param name="value">
    /// The initial value to assign to the seed. This value determines the starting state of the random number
    /// generator.
    /// </param>
    public Seed(int value)
    {
        Value = value;
    }

    /// <summary>
    /// Initializes the shared seed with the specified value.
    /// </summary>
    /// <param name="value">The new shared seed value.</param>
    /// <returns>The previous shared seed value.</returns>
    public static Seed InitState(int value)
    {
        return Interlocked.Exchange(ref _shared, value);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Equals(Seed other)
    {
        return Value == other.Value;
    }

    /// <inheritdoc/>
    public override readonly bool Equals([NotNullWhen(true)] object? obj)
    {
        return obj is Seed other && Equals(other);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override readonly int GetHashCode()
    {
        return Value.GetHashCode();
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly override string ToString()
    {
        return Value.ToString();
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        return Value.ToString(format, formatProvider);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        return Value.TryFormat(destination, out charsWritten, format, provider);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        return Value.TryFormat(utf8Destination, out bytesWritten, format, provider);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Seed Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
    {
        return int.Parse(s, provider);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Seed result)
    {
        return int.TryParse(s, provider, out result.Value);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Seed Parse(string s, IFormatProvider? provider)
    {
        return int.Parse(s, provider);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out Seed result)
    {
        return int.TryParse(s, provider, out result.Value);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Seed Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider)
    {
        return int.Parse(utf8Text, provider);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, [MaybeNullWhen(false)] out Seed result)
    {
        return int.TryParse(utf8Text, provider, out result.Value);
    }

    /// <summary>
    /// Sets a <see cref="Seed"/> to a specified value and returns the original value, as an atomic operation.
    /// </summary>
    /// <inheritdoc cref="Interlocked.Exchange(ref int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Obsolete("Use Interlocked.Exchange(ref int, int) with the implicit conversion operators instead.", true)]
    public static Seed Exchange(ref Seed location1, Seed value)
    {
        return Interlocked.Exchange(ref Unsafe.As<Seed, int>(ref location1), value);
    }

    /// <summary>
    /// Compares two <see cref="Seed"/> values for equality and, if they are equal, replaces the first value, as an atomic operation.
    /// </summary>
    /// <inheritdoc cref="Interlocked.CompareExchange(ref long, long, long)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Obsolete("Use Interlocked.CompareExchange(ref int, int, int) with the implicit conversion operators instead.", true)]
    public static Seed CompareExchange(ref Seed location1, Seed value, Seed comparand)
    {
        return Interlocked.CompareExchange(ref Unsafe.As<Seed, int>(ref location1), value, comparand);
    }

    /// <inheritdoc/>
    public static bool operator ==(Seed left, Seed right) => left.Equals(right);

    /// <inheritdoc/>
    public static bool operator !=(Seed left, Seed right) => !left.Equals(right);

    /// <summary>
    /// Increments the specified Seed instance to advance it to the next state in its sequence.
    /// </summary>
    /// <param name="seed">The Seed instance to increment.</param>
    /// <returns>The incremented Seed instance, reflecting its new state after the operation.</returns>
    public static Seed operator ++(Seed seed)
    {
        return unchecked((int)((uint)seed.Value * Randomizer.LcgMult + Randomizer.LcgInc));
    }

    /// <summary>
    /// Implicitly converts a <see cref="Seed"/> instance to a signed, 32-bit integer.
    /// </summary>
    /// <param name="value">The <see cref="Seed"/> instance to convert to an integer.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator int(Seed value)
    {
        return Unsafe.BitCast<Seed, int>(value);
    }

    /// <summary>
    /// Implicitly converts an integer to a <see cref="Seed"/> instance, initializing the seed with the specified integer value.
    /// </summary>
    /// <param name="value">The <see cref="int"/> value to convert to a <see cref="Seed"/> instance.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Seed(int value)
    {
        return Unsafe.BitCast<int, Seed>(value);
    }

    /// <summary>
    /// Explicitly converts a <see cref="Seed"/> instance to an unsigned, 32-bit integer.
    /// </summary>
    /// <param name="value">The <see cref="Seed"/> instance to convert to an unsigned integer.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static explicit operator uint(Seed value)
    {
        return Unsafe.BitCast<Seed, uint>(value);
    }

    /// <summary>
    /// Explicitly converts an unsigned, 32-bit integer to a <see cref="Seed"/> instance, 
    /// initializing the seed with the specified unsigned integer value.
    /// </summary>
    /// <param name="value">The unsigned, 32-bit integer value to convert to a <see cref="Seed"/> instance.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static explicit operator Seed(uint value)
    {
        return Unsafe.BitCast<uint, Seed>(value);
    }

    /// <summary>
    /// Explicitly converts a <see cref="Seed"/> instance to a signed, 16-bit integer.
    /// </summary>
    /// <param name="value">The <see cref="Seed"/> instance to convert to an integer.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static explicit operator short(Seed value)
    {
        return (short)(value >> 16);
    }

    /// <summary>
    /// Explicitly converts a <see cref="Seed"/> instance to an unsigned, 8-bit integer.
    /// </summary>
    /// <param name="value">The <see cref="Seed"/> instance to convert to an integer.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static explicit operator byte(Seed value)
    {
        return (byte)(value >> 24);
    }

    /// <summary>
    /// Explicitly converts a <see cref="Seed"/> instance to a single-precision floating-point number in the range [0.0, 1.0).
    /// </summary>
    /// <param name="value">The <see cref="Seed"/> instance to convert to a <see cref="float"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static explicit operator float(Seed value)
    {
        return Unsafe.BitCast<uint, float>(unchecked((uint)value >> 9 | 0x3F800000U)) - 1.0f;
    }
}
