using System.Buffers;
using System.Globalization;

namespace GameSharp.Interop.Tests;

[TestArtifactWriter]
internal sealed class CsvTestArtifactWriter : TestArtifactWriter
{
    public override string FileExtension => "csv";

    public override void WriteHeader(IBufferWriter<char> writer)
    {
        writer.Write(nameof(TraceEvent.Timestamp));
        writer.Write(",");
        writer.Write(nameof(TraceEvent.Operation));
        writer.Write(",");
        writer.Write(nameof(TraceEvent.AllocationID));
        writer.Write(",");
        writer.Write(nameof(TraceEvent.Address));
        writer.Write(",");
        writer.Write(nameof(TraceEvent.ByteLength));
        writer.Write(",");
        writer.Write(nameof(TraceEvent.ManagedThreadID));
        writer.Write(",");
        writer.Write(nameof(TraceEvent.CompletionTime));
        writer.Write(Environment.NewLine);
    }

    public override void WriteTrace(IBufferWriter<char> writer, TraceEvent traceEvent)
    {
        writer.Write(traceEvent.Timestamp, "O", CultureInfo.CurrentCulture);
        writer.Write(",");
        writer.Write(Enum.GetName(traceEvent.Operation));
        writer.Write(",");
        writer.Write(traceEvent.AllocationID, "G", CultureInfo.CurrentCulture);
        writer.Write(",");
        writer.Write(traceEvent.Address, "X", CultureInfo.CurrentCulture);
        writer.Write(",");
        writer.Write(traceEvent.ByteLength, "G", CultureInfo.CurrentCulture);
        writer.Write(",");
        writer.Write(traceEvent.ManagedThreadID, "G", CultureInfo.CurrentCulture);
        writer.Write(",");
        writer.Write(traceEvent.CompletionTime, "c", CultureInfo.CurrentCulture);
        writer.Write(Environment.NewLine);
    }

    public override void WriteFooter(IBufferWriter<char> writer)
    {  
    }
}