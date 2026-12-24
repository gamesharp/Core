namespace GameSharp.Rendering;

public interface IResource : IDisposable
{
    string? Label { get; set; }
}
