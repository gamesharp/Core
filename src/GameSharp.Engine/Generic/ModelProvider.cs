namespace GameSharp.Engine.Generic;

internal class ModelProvider<TModel> : IModelProvider<TModel> where TModel : struct
{
    public static ModelProvider<TModel> Default { get; } = new ModelProvider<TModel>();
    public TModel Create() => default;
}
