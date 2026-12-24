using GameSharp.Engine.Serialization;

namespace GameSharp.Engine.Serialization.Generic;

/// <summary>
/// Provides extension methods for the <see cref="ActualMember"/> struct.
/// </summary>
public static class ActualMemberExtensions
{
    /// <summary>
    /// Creates a deserializer delegate that discards the value of the member during deserialization.
    /// </summary>
    /// <typeparam name="T">The type of the target struct.</typeparam>
    /// <returns>A deserializer delegate that discards the value of the member.</returns>
    public static DeserializerDelegate<T> CreateDiscard<T>(this ActualMember member) where T : struct
    {
        int size = member.Size;

        if (size == 0)
        {
            return SkipVariableLength;
        }

        void SkipFixedLength(BinaryReader reader, ref T target)
        {
            reader.BaseStream.Seek(size, SeekOrigin.Current);
        }

        return SkipFixedLength;
    }

    private static void SkipVariableLength<T>(BinaryReader reader, ref T target) where T : struct
    {
        reader.BaseStream.Seek(reader.Read7BitEncodedInt(), SeekOrigin.Current);
    }
}
