using GameSharp.Engine.Generic;
using GameSharp.Engine.Serialization;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace GameSharp.Engine.Serialization.Generic;

/// <summary>
/// Represents a converter for serializing and deserializing components of type 
/// <typeparamref name="TComponent"/> with model type <typeparamref name="TModel"/>.
/// </summary>
/// <typeparam name="TComponent">The type of the component.</typeparam>
/// <typeparam name="TModel">The type of the model.</typeparam>
public abstract class ComponentConverter<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] TComponent, TModel> : IComponentConverter
    where TComponent : Component<TModel, TComponent>
    where TModel : struct
{
    /// <summary>
    /// Gets the model provider for the converter.
    /// </summary>
    protected virtual IModelProvider<TModel> ModelProvider => ModelProvider<TModel>.Default;

    Type IComponentConverter.Type => typeof(TComponent);

    /// <inheritdoc/>
    public virtual DeserializerDelegate CreateDeserializer(scoped ref MemberReader reader)
    {
        DeserializerDelegate<TModel> modelDeserializer = reader.CreateModelDeserializer<TModel>();
        return (reader, entity) =>
        {
            TModel model = ModelProvider.Create();
            modelDeserializer(reader, ref model);
            TComponent component = CreateComponent(ref model);
            entity.Add(component);
        };
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Serialize(TComponent value, BinaryWriter writer)
    {
        Serialize(value.Model, writer);
    }

    /// <inheritdoc/>
    public abstract void WriteMembers(ref MemberWriter writer);

    /// <summary>
    /// Serializes the model of the component to the binary writer.
    /// </summary>
    /// <param name="value">The model value to serialize.</param>
    /// <param name="writer">The binary writer to write the serialized data to.</param>
    protected abstract void Serialize(TModel value, BinaryWriter writer);
    
    /// <summary>
    /// Creates a component of type <typeparamref name="TComponent"/> from the given model.
    /// </summary>
    /// <param name="model">The model to create the component from.</param>
    /// <returns>A component of type <typeparamref name="TComponent"/>.</returns>
    protected abstract TComponent CreateComponent(ref readonly TModel model);

    void IComponentConverter.Serialize(object value, BinaryWriter writer)
    {
        if (value is TComponent component)
        {
            Serialize(component, writer);
            return;
        }

        NotAComponent(nameof(value));
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    private static void NotAComponent(string? paramName = null)
    {
        throw new ArgumentException($"Value must be of type {typeof(TComponent).FullName}.", paramName);
    }
}
