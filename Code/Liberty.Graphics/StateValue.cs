using Liberty.Files;

namespace Liberty.Graphics;

public readonly record struct StateValue(uint Number)
{
    public static implicit operator StateValue(bool enable) => new(enable ? 1u : 0u);

    public static implicit operator StateValue(TextureOperation operation) => new((uint)operation);

    public static implicit operator StateValue(BlendFactor factor) => new((uint)factor);

    public static implicit operator StateValue(BlendOperation operation) => new((uint)operation);

    public static implicit operator StateValue(CompareFunction function) => new((uint)function);

    public static implicit operator StateValue(CullMode mode) => new((uint)mode);

    public static implicit operator StateValue(FillMode mode) => new((uint)mode);

    public static implicit operator StateValue(StencilOperation operation) => new((uint)operation);

    public static implicit operator StateValue(TextureArgument argument) => new((uint)argument);

    public static implicit operator StateValue(TextureFilter filter) => new((uint)filter);

    public static implicit operator StateValue(TextureAddress address) => new((uint)address);

    public static implicit operator StateValue(TextureTransformFlags flags) => new((uint)flags);

    public static implicit operator StateValue(TextureCoordinateGeneration generation) => new((uint)generation);

    public static implicit operator StateValue(MaterialColorSource source) => new((uint)source);

    public static implicit operator StateValue(FogMode mode) => new((uint)mode);
}
