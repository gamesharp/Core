namespace GameSharp.Interop;

internal interface IHeapPageStateTransformer<TSelf> where TSelf : IHeapPageStateTransformer<TSelf>
{
    HeapPageState Transform(HeapPageState state);
    static abstract TSelf Create(uint bitmask);
}
