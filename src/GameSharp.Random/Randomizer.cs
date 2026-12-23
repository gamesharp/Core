using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace GameSharp.Random;

/// <summary>
/// Provides thread-safe utilities for generating random values, selecting collection elements, and managing factor with various distribution biases.
/// </summary>
public static class Randomizer
{
    private static readonly ConditionalWeakTable<Type, Array> _enumValues = [];
    internal const uint LcgMult = 1_664_525U;
    internal const int LcgInc = 1_013_904_223;
    private const float TwoPi = 2.0f * MathF.PI;
    private const float DegreesToRadians = MathF.PI / 180.0f;

    /// <summary>
    /// Gets the default <see cref="Seed"/> instance for the current thread.
    /// </summary>
    [Obsolete("This property is obsolete and will be removed in future versions. Use Seed.Current instead.")]
    public static Seed CurrentSeed => Seed.Current;

    /// <summary>
    /// Generates a pseudo-random floating-point number and updates the local factor for the current thread.
    /// </summary>
    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <returns>A new <see cref="float"/> with a factor greater than or equal to 0.0 and less than 1.0.</returns>
    public static float NextFloat()
    {
        return (float)Seed.Current;
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextGaussian(ref Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float NextGaussian(float mean = 0.0f, float standardDeviation = 1.0f)
    {
        return NextGaussian(ref Seed.CurrentRef, mean, standardDeviation);
    }

    /// <summary>
    /// Generates a random floating-point factor that follows a Gaussian (normal) distribution.
    /// </summary>
    /// <param name="mean">The mean factor around which the Gaussian distribution is centered. Defaults to 0.0.</param>
    /// <param name="standardDeviation">The standard deviation that determines the spread of the distribution. Defaults to 1.0.</param>
    /// <returns>
    /// A new <see cref="float"/> sampled from the Gaussian distribution defined by the specified <paramref name="mean"/> 
    /// and <paramref name="standardDeviation"/>.
    /// </returns>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    /// <param name="seed"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float NextGaussian(ref Seed seed, float mean = 0.0f, float standardDeviation = 1.0f)
    {
        return mean + MathF.Sqrt(-2.0f * MathF.Log((float)seed)) * MathF.Cos(TwoPi * (float)++seed) * standardDeviation;
    }

    /// <summary>Generates a pseudo-random integer.</summary>
    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <returns>A new 32-bit signed integer set to a random factor.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int NextInteger()
    {
        return Seed.Current;
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextLong(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long NextLong()
    {
        return NextLong(ref Seed.CurrentRef);
    }

    /// <summary>Generates a pseudo-random integer.</summary>
    /// <returns>A new 64-bit signed integer set to a random factor.</returns>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long NextLong(ref Seed seed)
    {
        return ((long)(int)seed << 32) | (long)(int)++seed;
    }

    /// <returns>A new 16-bit signed integer set to a random factor.</returns>
    /// <inheritdoc cref="NextInteger()"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static short NextShort()
    {
        return (short)Seed.Current;
    }

    /// <returns>A new 8-bit unsigned integer set to a random factor.</returns>
    /// <inheritdoc cref="NextInteger()"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte NextByte()
    {
        return (byte)Seed.Current;
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextEnum{T}(Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T NextEnum<T>() where T : unmanaged, Enum
    {
        return NextEnum<T>(Seed.Current);
    }

    /// <summary>
    /// Generates a pseudo-random factor of the specified enum type.
    /// </summary>
    /// <typeparam name="T">
    /// The enum type for which to generate a random factor. Must be an enum.
    /// </typeparam>
    /// <returns>A new <typeparamref name="T"/> set to a random factor.</returns>
    /// <inheritdoc cref="Condition(Seed, Chance)"/>
    public static T NextEnum<T>(Seed seed) where T : struct, Enum
    {
        T[] values = Unsafe.As<T[]>(_enumValues.GetOrAdd(typeof(T), static type => Enum.GetValues<T>()));
        return values[(uint)seed++ % (uint)values.Length];
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextRotation(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Quaternion NextRotation()
    {
        return NextRotation(ref Seed.CurrentRef);
    }

    /// <summary>
    /// Generates a pseudo-random rotation as a quaternion.
    /// </summary>
    /// <returns>A <see cref="Quaternion"/> representing a rotation derived from random values.</returns>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Quaternion NextRotation(ref Seed seed)
    {
        if (Vector128.IsHardwareAccelerated)
        {
            Vector128<float> negativeHalfTurn = Vector128.Create(-180.0f);
            Vector128<float> fullRotation = Vector128.Create(360.0f);
            Vector128<float> degrees = Vector128.FusedMultiplyAdd(ToSingle(ref seed, 2), fullRotation, negativeHalfTurn);
            Vector128<float> radians = degrees * DegreesToRadians;
            return Quaternion.CreateFromYawPitchRoll(radians.GetElement(0), radians.GetElement(1), radians.GetElement(2));
        }

        float yaw = MathF.FusedMultiplyAdd((float)seed, 360.0f, -180.0f) * DegreesToRadians;
        float pitch = MathF.FusedMultiplyAdd((float)++seed, 360.0f, -180.0f) * DegreesToRadians;
        float roll = MathF.FusedMultiplyAdd((float)++seed, 360.0f, -180.0f) * DegreesToRadians;
        return Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextUnitVector4(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 NextUnitVector4()
    {
        return NextUnitVector4(ref Seed.CurrentRef);
    }

    /// <summary>
    /// Generates a pseudo-random, four-dimensional vector.
    /// </summary>
    /// <returns>A new <see cref="Vector4"/>, where each component is a random floating-point factor.</returns>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 NextUnitVector4(ref Seed seed)
    {
        Vector128<float> cube4 = ToSingle(ref seed, 3);
        float lenSqr = Vector128.Dot(cube4, cube4);
        float invLen = MathF.ReciprocalSqrtEstimate(lenSqr);
        return (cube4 * invLen).AsVector4();
    }

    /// <summary>
    /// Generates a pseudo-random, three-dimensional vector.
    /// </summary>
    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 NextUnitVector3()
    {
        return NextUnitVector3(ref Seed.CurrentRef);
    }

    /// <summary>
    /// Generates a pseudo-random, three-dimensional vector.
    /// </summary>
    /// <remarks>
    /// This method may advance the factor of the specified <paramref name="seed"/> to the 
    /// next factor in the sequence.
    /// </remarks>
    /// <returns>
    /// A new <see cref="Vector3"/>, where each component is a random floating-point factor. 
    /// The vector is normalized to ensure it has a length of 1.
    /// </returns>
    /// <inheritdoc cref="Condition(Seed, Chance)"/>
    [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 NextUnitVector3(ref Seed seed)
    {
        if (Vector128.IsHardwareAccelerated)
        {
            Vector128<float> cube4 = ToSingle(ref seed, 2);
            Vector128<float> cube3 = cube4.WithElement(3, 0.0f);
            float lenSqr = Vector128.Dot(cube3, cube3);
            float invLen = MathF.ReciprocalSqrtEstimate(lenSqr);
            return (cube3 * invLen).AsVector3();
        }
        
        return new Vector3((float)seed, (float)++seed, (float)++seed);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextUnitVector2(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 NextUnitVector2()
    {
        return NextUnitVector2(ref Seed.CurrentRef);
    }

    /// <summary>
    /// Generates a pseudo-random, two-dimensional vector.
    /// </summary>
    /// <returns>
    /// A new <see cref="Vector2"/>, where each component is a random floating-point factor. 
    /// The vector is normalized to ensure it has a length of 1.
    /// </returns>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 NextUnitVector2(ref Seed seed)
    {
        return new Vector2((float)seed, (float)++seed);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="NextUnitCircleVector2(Seed, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 NextUnitCircleVector2(float radius = 1.0f)
    {
        return NextUnitCircleVector2(Seed.Current, radius);
    }

    /// <summary>
    /// Generates a random <see cref="Vector2"/> point on a circle of a given radius.
    /// </summary>
    /// <param name="radius">Radius of circle. Default 1.0.</param>
    /// <returns>A random <see cref="Vector2"/>.</returns>
    /// <inheritdoc cref="Condition(Seed, Chance)"/>
    /// <param name="seed"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 NextUnitCircleVector2(Seed seed, float radius = 1.0f)
    {
        float randomRadian = (float)seed * TwoPi;
        return new Vector2(MathF.Cos(randomRadian) * radius, MathF.Sin(randomRadian) * radius);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Choose{T}(Seed, ReadOnlySpan{T})"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(ReadOnlySpan<T> items)
    {
        return Choose(Seed.Current, items);
    }

    /// <summary>
    /// Selects a <typeparamref name="T"/> from <paramref name="items"/> using 
    /// a uniformly distributed, pseudo-random, floating-point number.
    /// </summary>
    /// <typeparam name="T">The type of elements contained in the collection.</typeparam>
    /// <param name="items">The collection of items from which to select a random element. Cannot be empty.</param>
    /// <returns>A randomly selected <typeparamref name="T"/> from the collection.</returns>
    /// <exception cref="ArgumentException">Thrown when the <paramref name="items"/> collection is empty.</exception>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    /// <param name="seed"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(Seed seed, ReadOnlySpan<T> items)
    {
        ThrowIfNullOrEmpty(items);
        return items[UniformRange(seed, items.Length)];
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Choose{T}(Seed, IList{T})"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(IList<T> items)
    {
        return Choose(Seed.Current, items);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Choose{T}(Seed, IList{T}, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(IList<T> items, int offset, int length)
    {
        return Choose(Seed.Current, items, offset, length);
    }

    /// <param name="offset">
    /// The zero-based index at which to start the selection range within 
    /// the <paramref name="items"/> collection.
    /// </param>
    /// <param name="length">
    /// The number of elements in the selection range starting from the 
    /// <paramref name="offset"/>.
    /// </param>
    /// <inheritdoc cref="Choose{T}(Seed, ReadOnlySpan{T})"/>
    /// <param name="seed"/>
    /// <param name="items"/>
    /// <exception cref="ArgumentNullException">Thrown when the <paramref name="items"/> collection is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the offset and length are out of bounds.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(Seed seed, IList<T> items, int offset, int length)
    {
        ThrowIfNullOrEmpty(items, out int count);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)offset, (uint)count);
        int end = count - offset;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)length, (uint)end);
        return items[UniformRange(seed, end, offset)];
    }

    /// <inheritdoc cref="Choose{T}(Seed, ReadOnlySpan{T})"/>
    /// <exception cref="ArgumentNullException">Thrown when the <paramref name="items"/> collection is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(Seed seed, IList<T> items)
    {
        ThrowIfNullOrEmpty(items, out int count);
        return items[UniformRange(seed, count)];
    }

    /// <inheritdoc cref="Choose{T}(IList{T})"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(IReadOnlyList<T> items)
    {
        return Choose(Seed.Current, items);
    }

    /// <inheritdoc cref="Choose{T}(IList{T}, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(IReadOnlyList<T> items, int offset, int length)
    {
        return Choose(Seed.Current, items, offset, length);
    }

    /// <inheritdoc cref="Choose{T}(Seed, IList{T}, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(Seed seed, IReadOnlyList<T> items, int offset, int length)
    {
        ThrowIfNullOrEmpty(items, out int count);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)offset, (uint)count);
        int end = count - offset;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)length, (uint)end);
        return items[UniformRange(seed, end, offset)];
    }

    /// <inheritdoc cref="Choose{T}(Seed, ReadOnlySpan{T})"/>
    /// <exception cref="ArgumentNullException">Thrown when the <paramref name="items"/> collection is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Choose<T>(Seed seed, IReadOnlyList<T> items)
    {
        ThrowIfNullOrEmpty(items, out int count);
        return items[UniformRange(seed, count)];
    }

    /// <inheritdoc cref="Condition(Seed, Chance)"/>
    /// <inheritdoc cref="NextInteger()"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Condition(Chance chance = Chance.Even)
    {
        return Condition(Seed.Current, chance);
    }

    /// <summary>
    /// Evaluates a probabilistic condition based on the specified <paramref name="chance"/>.
    /// </summary>
    /// <param name="chance">
    /// The probability of the condition being <see langword="true"/>. 
    /// Defaults to <see cref="Chance.Even"/> if not specified.
    /// </param>
    /// <param name="seed">The <see cref="Seed"/> instance to use for generating the random factor.</param>
    /// <returns>
    /// <see langword="true"/> if the condition is met according to the evaluated chance; 
    /// otherwise, <see langword="false"/>.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Condition(Seed seed, Chance chance = Chance.Even)
    {
        return (uint)seed.Value < (uint)chance;
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Fluctuate(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Fluctuate(float value, float maxDeviation)
    {
        return Fluctuate(Seed.Current, value, maxDeviation);
    }

    /// <summary>
    /// Applies a random fluctuation to the specified factor within the range defined by the maximum deviation.
    /// </summary>
    /// <param name="value">The base factor to which the random fluctuation will be applied.</param>
    /// <param name="maxDeviation">The maximum allowable deviation from the base factor. Determines the range within which the factor may fluctuate.</param>
    /// <returns>A factor that is randomly adjusted from the original factor by an amount within the specified maximum deviation.</returns>
    /// <inheritdoc cref="Condition(Seed, Chance)"/>
    /// <param name="seed"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Fluctuate(Seed seed, float value, float maxDeviation)
    {
        return Fluctuate((float)seed, value, maxDeviation);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Fluctuate(Seed, double, double)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Fluctuate(double value, double maxDeviation)
    {
        return Fluctuate(Seed.Current, value, maxDeviation);
    }

    /// <inheritdoc cref="Fluctuate(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Fluctuate(Seed seed, double value, double maxDeviation)
    {
        return Fluctuate((float)seed, value, maxDeviation);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T Fluctuate<T>(T factor, T value, T maxDeviation) where T : struct, IFloatingPointIeee754<T>
    {
        return T.FusedMultiplyAdd(ToSignedRange(factor), maxDeviation, value);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Shuffle{T}(Span{T}, ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Shuffle<T>(this Span<T> items)
    {
        Shuffle(items, ref Seed.CurrentRef);
    }

    /// <summary>
    /// Randomly rearranges the elements within the specified collection in place.
    /// </summary>
    /// <typeparam name="T">The type of elements contained in the collection.</typeparam>
    /// <param name="items">A span of items to shuffle. The span must contain at least one element.</param>
    /// <returns/>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    /// <param name="seed"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Shuffle<T>(this Span<T> items, ref Seed seed)
    {
        ref T first = ref MemoryMarshal.GetReference(items);
        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = UniformRange(seed++, i + 1);
            (Unsafe.Add(ref first, i), Unsafe.Add(ref first, j)) = (Unsafe.Add(ref first, j), Unsafe.Add(ref first, i));
        }
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="Shuffle{T}(IList{T}, ref Seed)"/>
    public static void Shuffle<T>(this IList<T> items)
    {
        Shuffle(items, ref Seed.CurrentRef);
    }

    /// <inheritdoc cref="Shuffle{T}(Span{T})"/>
    /// <returns/>
    /// <inheritdoc cref="NextUnitVector3(ref Seed)"/>
    /// <exception cref="ArgumentNullException">Thrown when the <paramref name="items"/> collection is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Shuffle<T>(this IList<T> items, ref Seed seed)
    {
        ArgumentNullException.ThrowIfNull(items);
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = UniformRange(seed++, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    /// <inheritdoc cref="Shuffle{T}(IList{T}, ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Shuffle<T>(this T[] items)
    {
        Shuffle(items, ref Seed.CurrentRef);
    }

    /// <inheritdoc cref="Shuffle{T}(IList{T}, ref Seed)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Shuffle<T>(this List<T> items, ref Seed seed)
    {
        ArgumentNullException.ThrowIfNull(items);
        Shuffle(CollectionsMarshal.AsSpan(items), ref seed);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float UniformRange(float min, float max)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <summary>
    /// Generates a random number that is uniformly distributed within the specified range.
    /// </summary>
    /// <param name="min">
    /// The inclusive lower bound of the range. 
    /// The generated factor will be greater than or equal to this factor.
    /// </param>
    /// <param name="max">
    /// The exclusive upper bound of the range. 
    /// The generated factor will be less than this factor.
    /// </param>
    /// <returns>
    /// A random number that is greater than or equal to <paramref name="min"/> 
    /// and less than <paramref name="max"/>.
    /// </returns>
    /// <inheritdoc cref="Condition(Seed, Chance)"/>
    /// <param name="seed"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float UniformRange(Seed seed, float max, float min = default)
    {
        return Range((float)seed, min, max);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int UniformRange(int max, int min = default)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="min"/> is greater than or equal to <paramref name="max"/>.</exception>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int UniformRange(Seed seed, int max, int min = default)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(min, max);
        ulong width = (ulong)((long)max - min);
        ulong offset = (unchecked((uint)(int)seed) * width) >> 32;
        return unchecked((int)(min + (long)offset));
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="UniformRange(Seed, uint, uint)"/>
    public static uint UniformRange(uint max, uint min = default)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="min"/> is greater than or equal to <paramref name="max"/>.</exception>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint UniformRange(Seed seed, uint max, uint min = default)
    {
        return NonNegativeRange((uint)seed, min, max);
    }

    /// <inheritdoc cref="UniformRange(int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong UniformRange(ulong max, ulong min = default)
    {
        return UniformRange(ref Seed.CurrentRef, max, min);
    }

    /// <remarks>
    /// This method may advance the factor of the specified <paramref name="seed"/> to the 
    /// next factor in the sequence.
    /// </remarks>
    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong UniformRange(ref Seed seed, ulong max, ulong min = default)
    {
        return NonNegativeRange((ulong)NextLong(ref seed), min, max);
    }

    /// <inheritdoc cref="UniformRange(int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long UniformRange(long max, long min = default)
    {
        return UniformRange(ref Seed.CurrentRef, max, min);
    }

    /// <remarks>
    /// This method may advance the factor of the specified <paramref name="seed"/> to the 
    /// next factor in the sequence.
    /// </remarks>
    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long UniformRange(ref Seed seed, long max, long min = default)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(min, max);
        UInt128 width = (UInt128)((Int128)max - min);
        UInt128 offset = (unchecked((ulong)NextLong(ref seed)) * width) >> 64;
        return unchecked((long)(min + (Int128)offset));
    }

    /// <inheritdoc cref="UniformRange(int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static short UniformRange(short max, short min = default)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static short UniformRange(Seed seed, short max, short min = default)
    {
        return (short)UniformRange(seed, (int)max, min);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort UniformRange(ushort max, ushort min = default)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort UniformRange(Seed seed, ushort max, ushort min = default)
    {
        return NonNegativeRange((ushort)seed, min, max);
    }

    /// <inheritdoc cref="UniformRange(int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static sbyte UniformRange(sbyte max, sbyte min = default)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static sbyte UniformRange(Seed seed, sbyte max, sbyte min = default)
    {
        return (sbyte)UniformRange(seed, (int)max, min);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="UniformRange(Seed, byte, byte)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte UniformRange(byte max, byte min = default)
    {
        return UniformRange(Seed.Current, max, min);
    }

    /// <inheritdoc cref="UniformRange(Seed, int, int)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte UniformRange(Seed seed, byte max, byte min = default)
    {
        return NonNegativeRange((byte)seed, min, max);
    }

    /// <inheritdoc cref="MedianBiasedRange(float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double MedianBiasedRange(double min, double max)
    {
        return MedianBiasedRange(Seed.Current, min, max);
    }

    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double MedianBiasedRange(Seed seed, double min, double max)
    {
        return MedianBiasedRange((float)seed, min, max, 0.5);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="MedianBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MedianBiasedRange(float min, float max)
    {
        return MedianBiasedRange(Seed.Current, min, max);
    }

    /// <summary>
    /// Generates a random number that is biased towards the median of the specified range.
    /// </summary>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MedianBiasedRange(Seed seed, float min, float max)
    {
        return MedianBiasedRange((float)seed, min, max, 0.5f);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T MedianBiasedRange<T>(T factor, T min, T max, T half) where T : struct, IFloatingPointIeee754<T>
    {
        T signed = ToSignedRange(factor);
        return Range(T.FusedMultiplyAdd(signed, T.Abs(signed), T.One) * half, min, max);
    }

    /// <inheritdoc cref="ExtremesBiasedRange(float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ExtremesBiasedRange(double min, double max)
    {
        return ExtremesBiasedRange(Seed.Current, min, max);
    }

    /// <inheritdoc cref="ExtremesBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ExtremesBiasedRange(Seed seed, double min, double max)
    {
        return ExtremesBiasedRange((float)seed, min, max, 0.5);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="ExtremesBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ExtremesBiasedRange(float min, float max)
    {
        return ExtremesBiasedRange(Seed.Current, min, max);
    }

    /// <summary>
    /// Generates a random number that is biased towards the minimum and maximum of the specified range.
    /// </summary>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ExtremesBiasedRange(Seed seed, float min, float max)
    {
        return ExtremesBiasedRange((float)seed, min, max, 0.5f);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T ExtremesBiasedRange<T>(T factor, T min, T max, T half) where T : struct, IFloatingPointIeee754<T>
    {
        T signed = ToSignedRange(factor);
        T inward = T.One - T.Abs(signed);
        T outward = T.FusedMultiplyAdd(inward, inward, -T.One);
        return Range(min, max, (T.CopySign(outward, signed) + T.One) * half);
    }

    /// <inheritdoc cref="MaxBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double MaxBiasedRange(double min, double max)
    {
        return MaxBiasedRange(Seed.Current, min, max);
    }

    /// <inheritdoc cref="MaxBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double MaxBiasedRange(Seed seed, double min, double max)
    {
        return MaxBiasedRange((float)seed, min, max);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="MaxBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MaxBiasedRange(float min, float max)
    {
        return MaxBiasedRange(Seed.Current, min, max);
    }

    /// <summary>
    /// Generates a random number that is biased towards the maximum factor of the specified range.
    /// </summary>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MaxBiasedRange(Seed seed, float min, float max)
    {
        return MaxBiasedRange((float)seed, min, max);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T MaxBiasedRange<T>(T factor, T min, T max) where T : struct, IFloatingPointIeee754<T>
    {
        T inv = T.One - factor;
        T biased = T.FusedMultiplyAdd(inv, inv, -T.One);
        return Range(max, min, biased);
    }

    /// <inheritdoc cref="MinBiasedRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double MinBiasedRange(Seed seed, double min, double max)
    {
        return MinBiasedRange((float)seed, min, max);
    }

    /// <remarks>This method may advance the local <see cref="Seed"/> for the current thread to the next factor in the sequence.</remarks>
    /// <inheritdoc cref="MinBiasedRange(Seed, float, float)"/>
    public static float MinBiasedRange(float min, float max)
    {
        return MinBiasedRange(min, max, Seed.Current);
    }

    /// <summary>
    /// Generates a random number that is biased towards the minimum factor of the specified range.
    /// </summary>
    /// <inheritdoc cref="UniformRange(Seed, float, float)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MinBiasedRange(Seed seed, float min, float max)
    {
        return MinBiasedRange((float)seed, min, max);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T MinBiasedRange<T>(T factor, T min, T max) where T : struct, IFloatingPointIeee754<T>
    {
        return Range(factor * factor, min, max);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static unsafe T NonNegativeRange<T>(T value, T min, T max) where T : unmanaged, IUnsignedNumber<T>, IBinaryInteger<T>
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(min, max);
        return min + ((value * (max + T.One - min)) >> (sizeof(T) * 8));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<float> ToSingle(ref Seed seed, int outputIndex)
    {
        Vector128<uint> lcgMultVec = Vector128.Create(LcgMult, 
            unchecked(LcgMult * LcgMult), 
            unchecked(LcgMult * LcgMult * LcgMult),
            unchecked(LcgMult * LcgMult * LcgMult * LcgMult));
        Vector128<uint> lcgIncVec = Vector128.Create(LcgInc,
            unchecked(LcgInc * (LcgMult + 1U)),
            unchecked(LcgInc * (LcgMult * LcgMult + LcgMult + 1U)),
            unchecked(LcgInc * (LcgMult * LcgMult * LcgMult + LcgMult * LcgMult + LcgMult + 1U)));
        Vector128<uint> lcgState = Vector128.Create((uint)seed) * lcgMultVec + lcgIncVec;
        seed = (Seed)lcgState.GetElement(outputIndex);
        Vector128<float> bias = (lcgState >>> 9 | Vector128.Create(0x3F800000U)).AsSingle();
        return Vector128.FusedMultiplyAdd(bias, Vector128.Create(2.0f), Vector128.Create(-3.0f));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T Range<T>(T factor, T min, T max) where T : struct, IFloatingPointIeee754<T>
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(min, max);
        return T.FusedMultiplyAdd(factor, max + T.One - min, min);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T ToSignedRange<T>(this T factor) where T : struct, IFloatingPointIeee754<T>
    {
        return T.FusedMultiplyAdd(factor, T.One + T.One, -T.One);
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfNullOrEmpty<T>(ReadOnlySpan<T> items, [CallerArgumentExpression(nameof(items))] string? paramName = null)
    {
        if (items.IsEmpty)
        {
            ThrowEmptyCollection(paramName);
        }
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfNullOrEmpty<T>([NotNull] IEnumerable<T>? items,
        out int count,
        [CallerArgumentExpression(nameof(items))] string? paramName = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!items.TryGetNonEnumeratedCount(out count) || count == 0)
        {
            ThrowEmptyCollection(paramName);
        }
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowEmptyCollection(string? paramName)
    {
        throw new ArgumentException("The collection must contain at least one item.", paramName);
    }
}
