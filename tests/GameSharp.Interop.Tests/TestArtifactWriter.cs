using System.Buffers;
using System.Collections.Immutable;
using System.Reflection;

namespace GameSharp.Interop.Tests;

internal abstract class TestArtifactWriter
{
    public static ImmutableArray<TestArtifactWriter> Writers { get; }

    static TestArtifactWriter()
    {
        ImmutableArray<TestArtifactWriter>.Builder builder = ImmutableArray.CreateBuilder<TestArtifactWriter>();
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (Type type in asm.GetTypes())
            {
                if (Attribute.IsDefined(type, typeof(TestArtifactWriterAttribute)) 
                    && Activator.CreateInstance(type) is TestArtifactWriter writer)
                {
                    builder.Add(writer);
                }
            }
        }

        Writers = builder.ToImmutable();
    }

    public abstract string FileExtension { get; }

    public string GetAbsoluteFileName(DateTime time, string? testName)
    {
        return $"..{Path.DirectorySeparatorChar}Test Results{Path.DirectorySeparatorChar}{time:yyyy-MM-dd_HH-mm-ss}_{testName}.{FileExtension}";
    }

    public abstract void WriteHeader(IBufferWriter<char> writer);

    public abstract void WriteTrace(IBufferWriter<char> writer, TraceEvent traceEvent);

    public abstract void WriteFooter(IBufferWriter<char> writer);
}
