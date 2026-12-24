using GameSharp.Collections;
using GameSharp.Collections.Immutable;
using GameSharp.Engine;
using GameSharp.Engine.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.IO.Hashing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace GameSharp.EntityComponentModel.Serialization;

/// <summary>
/// Represents a serializer for serializing and deserializing entities and their components to and from a binary format.
/// </summary>
public sealed partial class BinarySerializer
{
    // I prefix the length of the serialized data so that the bare array
    // can be put into the PooledList, which will then route it ArrayPool<object>.Shared
    // instead of ArrayPool<SerializedData>.Shared.
    private ref struct SerializationContext
    {
        private interface ISerializedDataBuilder
        {
            static abstract byte[] Allocate(int size);
            static abstract int GetPrefix(int length);
            static abstract SerializedData Build(byte[] array, int logicalCount);
        }

        private readonly struct PooledSerializedDataBuilder : ISerializedDataBuilder
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static byte[] Allocate(int size) => ArrayPool<byte>.Shared.Rent(size);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static int GetPrefix(int length) => ~length;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static SerializedData Build(byte[] array, int logicalCount) => new(array, logicalCount, isPooled: true);
        }

        private readonly struct SerializedDataBuilder : ISerializedDataBuilder
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static byte[] Allocate(int size) => GC.AllocateUninitializedArray<byte>(size, pinned: false);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static int GetPrefix(int length) => length;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static SerializedData Build(byte[] array, int logicalCount) => new(array, logicalCount, isPooled: false);
        }

        public MemoryStream Input { get; }
        public BinaryWriter Writer { get; }
        public GZipStream Output { get; }

        public readonly ArraySegment<byte> Buffer
        {
            get
            {
                Writer.Flush();
                if (!Input.TryGetBuffer(out ArraySegment<byte> buffer))
                {
                    BufferIsNotExposed();
                }
                return buffer;
            }
        }

        private PooledList<IComponentConverter> _converterRefs;
        public ref PooledList<IComponentConverter> ConverterRefs
        {
            [UnscopedRef]
            get => ref _converterRefs;
        }

        public SerializationContext(Encoding encoding, Stream output)
        {
            Input = new MemoryStream();
            Writer = new BinaryWriter(Input, encoding, leaveOpen: true);
            Output = new GZipStream(output, CompressionMode.Compress, leaveOpen: true);
            _converterRefs = PooledList.Empty<IComponentConverter>();
        }

        public void Dispose()
        {
            Writer.Dispose();
            Input.Dispose();
            Output.Dispose();
            _converterRefs.Dispose();
        }

        public readonly SerializedData Consume()
        {
            ArraySegment<byte> src = Buffer;
            int allocationSize = src.Count + sizeof(int);
            if (allocationSize < LargeObjectHeapThreshold)
            {
                return Consume<PooledSerializedDataBuilder>(src, allocationSize);
            }
            else
            {
                return Consume<SerializedDataBuilder>(src, allocationSize);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static SerializedData Consume<T>(ArraySegment<byte> src, int allocationSize) where T : ISerializedDataBuilder
        {
            byte[] array = T.Allocate(allocationSize);
            Unsafe.WriteUnaligned(ref MemoryMarshal.GetArrayDataReference(array), T.GetPrefix(src.Count));
            ArraySegment<byte> dst = new(array, sizeof(int), src.Count);
            src.CopyTo(dst);
            return T.Build(array, src.Count);
        }

        [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
        private static void BufferIsNotExposed()
        {
            throw new InvalidOperationException("The stream does not support getting the underlying buffer.");
        }
    }

    private ref struct SerializedData
    {
        public int LogicalCount { get; }
        public byte[] Array { get; private set; }
        private bool _disposed;
        public readonly Span<byte> Span => new(Array, sizeof(int), LogicalCount);

        public SerializedData(byte[] array)
        {
            Array = array;
            ref byte data = ref MemoryMarshal.GetArrayDataReference(array);
            int length = Unsafe.ReadUnaligned<int>(ref data);
            LogicalCount = (_disposed = length >= 0) ? length : ~length;
        }

        public SerializedData(byte[] array, int logicalCount, bool isPooled)
        {
            Array = array;
            LogicalCount = logicalCount;
            _disposed = isPooled;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose()
        {
            if (!_disposed)
            {
                ArrayPool<byte>.Shared.Return(Array, clearArray: false);
                _disposed = true;
            }

            Array = null!;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly void WriteTo(Stream stream)
        {
            stream.Write(Array, sizeof(int), LogicalCount);
        }
    }

    private sealed class RentedBinaryReader : BinaryReader
    {
        private byte[]? _rentedArray;

        public RentedBinaryReader(Stream source, int length, Encoding encoding) 
            : base(Copy(length, source, out byte[]? rentedArray), encoding, leaveOpen: false)
        {
            _rentedArray = rentedArray;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (_rentedArray is { })
            {
                ArrayPool<byte>.Shared.Return(_rentedArray, clearArray: false);
            }
            _rentedArray = null;
        }

        private static MemoryStream Copy(int length, Stream source, out byte[]? rentedArray)
        {
            byte[] array;
            if (length < LargeObjectHeapThreshold)
            {
                rentedArray = ArrayPool<byte>.Shared.Rent(length);
                array = rentedArray;
            }
            else
            {
                rentedArray = null;
                array = GC.AllocateUninitializedArray<byte>(length, pinned: false);
            }
            source.ReadExactly(array, 0, length);
            return new MemoryStream(array, 0, length, writable: false, publiclyVisible: true);
        }
    }

    private const int LargeObjectHeapThreshold = 85_000;
    private readonly FrozenDictionary<string, IComponentConverter> _converters;
    private readonly ILogger _entityLogger;
    private readonly ILogger _logger;
    private readonly Encoding _encoding;

    [ThreadStatic]
    private static XxHash64? _hasher;

    /// <summary>
    /// Initializes a new instance of the <see cref="BinarySerializer"/> class.
    /// </summary>
    /// <param name="converters">The component converters to use for serialization.</param>
    /// <param name="services">The services to use for logging.</param>
    /// <param name="encoding">The encoding to use for text data.</param>
    public BinarySerializer(IEnumerable<IComponentConverter> converters, ReadOnlyTypeLookup services, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(converters);
        _converters = converters.ToFrozenDictionary(GetTypeAlias);

        ArgumentNullException.ThrowIfNull(services);
        if (services.TryGetOne(out ILoggerFactory? factory))
        {
            _entityLogger = factory.CreateLogger<Entity>();
            _logger = factory.CreateLogger<BinarySerializer>();
        }
        else
        {
            _entityLogger = NullLogger.Instance;
            _logger = NullLogger.Instance;
        }

        ArgumentNullException.ThrowIfNull(encoding);
        _encoding = encoding;
    }
    
    /// <summary>
    /// Serializes the specified root entity to the given output stream.
    /// </summary>
    /// <param name="root">The root entity to serialize.</param>
    /// <param name="output">The output stream to write the serialized data to.</param>
    /// <exception cref="ArgumentNullException">Thrown when the root entity or output stream is null.</exception>
    public void Serialize(Entity root, Stream output)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(output);

        _hasher ??= new XxHash64();

        SerializationContext context = new(_encoding, output);
        try
        {
            WriteBody(root, ref context);
            using SerializedData body = context.Consume();
            WriteHeader(ref context);
            body.WriteTo(context.Output);
        }
        finally
        {
            context.Output.Dispose();
        }
    }

    /// <summary>
    /// Deserializes an entity from the specified input stream.
    /// </summary>
    /// <param name="input">The input stream to read the serialized data from.</param>
    /// <returns>The deserialized entity.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the input stream is null.</exception>
    /// <exception cref="InvalidDataException">Thrown when the serialized data is malformed.</exception>
    public Entity Deserialize(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);

        _hasher ??= new XxHash64();

        Entity root;
        DeserializerDelegate[] deserializers;
        using PooledList<RentedBinaryReader> readers = PooledList.Empty<RentedBinaryReader>();

        using (BinaryReader reader = new(input, _encoding, leaveOpen: true))
        {
            deserializers = GetDeserializers(reader);

            if (reader.Read7BitEncodedInt() != 0)
            {
                RootEntityIsMissing();
            }

            root = ReadEntity(reader, out int size);
            using PooledList<RentedBinaryReader> innerReaders = ReadDecendants(root, reader, deserializers);
            readers.AddRange(innerReaders);
        }

        for (Entity? current, parent = root; readers.TryTake(out RentedBinaryReader? reader); parent = current)
        {
            try
            {
                current = ReadEntity(reader, out int size);
                parent.Add(current);
                using PooledList<RentedBinaryReader> innerReaders = ReadDecendants(current, reader, deserializers);
                readers.AddRange(innerReaders);
            }
            catch
            {
                foreach (BinaryReader innerReader in readers)
                {
                    innerReader.Dispose();
                }

                throw;
            }
            finally
            {
                reader.Dispose();
            }
        }

        return root;
    }

    private Entity ReadEntity(BinaryReader reader, out int size)
    {
        Span<byte> guidBytes = stackalloc byte[Unsafe.SizeOf<Guid>()];  
        size = reader.Read7BitEncodedInt() - guidBytes.Length;
        reader.Read(guidBytes);
        Guid id = new(guidBytes, bigEndian: true);
        return new Entity(_entityLogger, id);
    }

    private PooledList<RentedBinaryReader> ReadDecendants(Entity entity, BinaryReader outerReader, ReadOnlySpan<DeserializerDelegate> deserializers)
    {
        ref DeserializerDelegate data = ref MemoryMarshal.GetReference(deserializers);
        PooledList<RentedBinaryReader> readers = PooledList.Empty<RentedBinaryReader>();
        try
        {
            for (int i = outerReader.Read7BitEncodedInt(); i >= 0; i--)
            {
                int converterIndex = outerReader.Read7BitEncodedInt() - 1;

                if (converterIndex == -1)
                {
                    RentedBinaryReader innerReader = new(outerReader.BaseStream, outerReader.Read7BitEncodedInt(), _encoding);
                    readers.Add(innerReader);
                    continue;
                }

                if ((uint)converterIndex >= (uint)deserializers.Length)
                {
                    InvalidConverterIndex(converterIndex);
                }

                Unsafe.Add(ref data, converterIndex)(outerReader, entity);
            }

            return readers;
        }
        catch
        {
            foreach (BinaryReader innerReader in readers)
            {
                innerReader.Dispose();
            }

            readers.Dispose();

            throw;
        }
    }

    private DeserializerDelegate[] GetDeserializers(BinaryReader reader)
    {
        TextReader txtReader = new(reader, _encoding);
        try
        {
            int converterCount = reader.Read7BitEncodedInt();
            DeserializerDelegate[] deserializers = new DeserializerDelegate[converterCount];
            var altLookup = _converters.GetAlternateLookup<ReadOnlySpan<char>>();
            Stream baseStream = reader.BaseStream;
            for (int i = 0; i < converterCount; i++)
            {
                ReadOnlySpan<char> typeAlias = txtReader.Text[txtReader.Load()];

                if (!altLookup.TryGetValue(typeAlias, out IComponentConverter? converter))
                {
                    baseStream.Seek(sizeof(ulong), SeekOrigin.Current);           // Member List Hash (ulong)
                    int componentSize = reader.Read7BitEncodedInt();              // Size of the component (7-bit encoded int)
                    int memberListSize = reader.Read7BitEncodedInt();             // Size of the member list (7-bit encoded int)
                    if (componentSize == 0)                                                
                    {                                                             
                        deserializers[i] = static (reader, components) => reader.BaseStream.Seek(reader.Read7BitEncodedInt64(), SeekOrigin.Current);           
                    }                                                             
                    else                                                          
                    {                                                                                                       
                        deserializers[i] = (reader, components) => reader.BaseStream.Seek(componentSize, SeekOrigin.Current);                
                    }     
                    baseStream.Seek(memberListSize, SeekOrigin.Current);
                    LogSkippingDeserialization(_logger, typeAlias.ToString());               
                    continue;                                                     
                }                                                                 
                                                                                  
                ulong actualHash = reader.ReadUInt64();                           // Member List Hash (ulong)
                _ = reader.Read7BitEncodedInt();                                  // Size of the component (7-bit encoded int)
                long nextPos = reader.Read7BitEncodedInt() + baseStream.Position; // Size of the member list (7-bit encoded int)
                MemberReader memReader = new(_hasher!, reader, ref txtReader, actualHash);
                try
                {
                    deserializers[i] = converter.CreateDeserializer(ref memReader);
                }
                finally
                {
                    memReader.Dispose();
                    _hasher!.Reset();
                }
                baseStream.Seek(nextPos, SeekOrigin.Begin);
            }
            return deserializers;
        }
        finally
        {
            txtReader.Dispose();
        }
    }

    private static void WriteHeader(scoped ref SerializationContext context)
    {
        BinaryWriter writer = context.Writer;
        GZipStream output = context.Output;

        writer.Write7BitEncodedInt(context.ConverterRefs.Count);
        ArraySegment<byte> buffer = context.Buffer;
        output.Write(buffer.Array!, buffer.Offset, buffer.Count);

        foreach (IComponentConverter converter in context.ConverterRefs)
        {
            MemberWriter memWriter = new(_hasher!, writer);
            converter.WriteMembers(ref memWriter);
            using SerializedData memberList = context.Consume();
            writer.Write(converter.Type.AssemblyQualifiedName!);
            WriteAndResetHash(writer);
            WriteComponentSize(writer, converter);
            writer.Write7BitEncodedInt(memberList.LogicalCount);
            writer.Write7BitEncodedInt(memWriter.Count);

            buffer = context.Buffer;
            output.Write(buffer.Array!, buffer.Offset, buffer.Count);

            memberList.WriteTo(output);
        }
    }

    private void WriteBody([DisallowNull] Entity? entity, scoped ref SerializationContext context)
    {
        PooledList<Entity> entities = PooledList.Empty<Entity>();
        PooledList<byte[]> bytes = PooledList.Empty<byte[]>();
        try
        {
            Span<byte> guidBytes = stackalloc byte[Unsafe.SizeOf<Guid>()];
            do
            {
                context.Writer.Write7BitEncodedInt(0);

                SerializedData body = context.Consume();
                bytes.Add(body.Array);

                entity.ID.TryWriteBytes(guidBytes, bigEndian: true, out _);
                context.Writer.Write(guidBytes);

                ReadOnlyTypeLookup decendants = entity.GetDescendantsUnsafe(out bool lockTaken);
                try
                {
                    context.Writer.Write7BitEncodedInt(decendants.Count);

                    foreach (ReadOnlyTypeLookup.TypeLookupCluster cluster in decendants.Clusters)
                    {
                        if (cluster.TryCast(out ReadOnlySpan<Entity> nested))
                        {
                            entities.AddRange(nested);
                            continue;
                        }

                        Type type = cluster.Type;
                        string? typeAlias = type.AssemblyQualifiedName;
                        if (typeAlias is null)
                        {
                            AssemblyQualifiedNameIsMissing(type);
                        }
                        if (!_converters.TryGetValue(typeAlias, out IComponentConverter? converter))
                        {
                            ConverterIsMissing(typeAlias);
                        }

                        int index = context.ConverterRefs.IndexOf(converter);
                        if (index == -1)
                        {
                            index = context.ConverterRefs.Count;
                            context.ConverterRefs.Add(converter);
                        }
                        context.Writer.Write7BitEncodedInt(index + 1);
                        context.Writer.Write7BitEncodedInt(cluster.Count);

                        foreach (object item in cluster)
                        {
                            converter.Serialize(item, context.Writer);
                        }
                    }
                }
                finally
                {
                    if (lockTaken)
                    {
                        entity.ReleaseOneUnsafe();
                    }
                }
            }
            while (entities.TryTake(out entity));

            for (int curr = 0, next; bytes.TryTake(out byte[]? array); curr = next)
            {
                using SerializedData body = new(array);
                next = curr + body.LogicalCount;
                context.Writer.Write7BitEncodedInt(next);
            }
        }
        catch
        {
            foreach (byte[] array in bytes)
            {
                SerializedData body = new(array);
                body.Dispose();
            }

            throw;
        }
        finally
        {
            entities.Dispose();
            bytes.Dispose();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteAndResetHash(BinaryWriter writer)
    {
        writer.Write(_hasher!.GetCurrentHashAsUInt64());
        _hasher!.Reset();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteComponentSize(BinaryWriter writer, IComponentConverter converter)
    {
        if (converter is IFixedSizeComponentConverter fixedSizeConverter)
        {
            writer.Write7BitEncodedInt(fixedSizeConverter.Size);
        }
        else
        {
            writer.Write7BitEncodedInt(0);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string GetTypeAlias(IComponentConverter converter)
    {
        Type type = converter.Type;
        string? alias = type.AssemblyQualifiedName;

        if (alias is null)
        {
            AssemblyQualifiedNameIsMissing(type);
        }

        return alias;
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    private static void InvalidConverterIndex(int converterIndex)
    {
        throw new InvalidDataException($"Invalid converter index {converterIndex}.");
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    private static void RootEntityIsMissing()
    {
        throw new InvalidDataException("The body of the serialized data must contain at least one entity.");
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    private static void AssemblyQualifiedNameIsMissing(Type type)
    {
        throw new InvalidOperationException($"The type {type} does not have an assembly qualified name.");
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ConverterIsMissing(string typeAlias)
    {
        throw new InvalidOperationException($"No converter found for type alias {typeAlias}.");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping deserialization of type alias {TypeAlias} because no converter was found.")]
    private static partial void LogSkippingDeserialization(ILogger logger, string typeAlias);
}
