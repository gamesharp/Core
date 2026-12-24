using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace GameSharp.Mathematics;

/// <summary>
/// Provides extension methods for validating vector components.
/// </summary>
public static class ArgumentOutOfRangeExceptionExtensions
{
    extension (ArgumentOutOfRangeException)
    {
        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanAll(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.GreaterThanAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanAll(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.GreaterThanAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanOrEqualAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanOrEqualAll(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.GreaterThanOrEqualAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanOrEqualAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanOrEqualAll(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.GreaterThanOrEqualAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanOrEqualAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanOrEqualAny(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.GreaterThanOrEqualAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanOrEqualAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanOrEqualAny(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.GreaterThanOrEqualAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanAny(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.GreaterThanAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfGreaterThanAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfGreaterThanAny(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.GreaterThanAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanOrEqualAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanOrEqualAll(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.LessThanOrEqualAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanOrEqualAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanOrEqualAll(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.LessThanOrEqualAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanAll(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.LessThanAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanAll/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanAll(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.LessThanAll(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanAny(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.LessThanAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanAny(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.LessThanAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanOrEqualAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanOrEqualAny(Int2 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int2.LessThanOrEqualAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }

        /// <include file='IntX.xml' path='doc/members[@name="IntX"]/ThrowIfLessThanOrEqualAny/*' />
        [MethodImpl(MethodImplOptions.AggressiveInlining), StackTraceHidden]
        public static void ThrowIfLessThanOrEqualAny(Int3 value, int comparand, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        {
            if (Int3.LessThanOrEqualAny(value, comparand))
            {
                ThrowHelpers.ThrowArgumentOutOfRangeException(value, paramName);
            }
        }
    }
}
