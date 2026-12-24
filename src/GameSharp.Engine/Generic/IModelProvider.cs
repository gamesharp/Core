namespace GameSharp.Engine.Generic;

/// <summary>
/// Provides a mechanism for creating instances of a model type.
/// </summary>
/// <typeparam name="TModel">The type of the model.</typeparam>
public interface IModelProvider<TModel> where TModel : struct
{
    /// <summary>
    /// Creates a new instance of the model.
    /// </summary>
    /// <returns>The new instance of the model.</returns>
    TModel Create();
}
