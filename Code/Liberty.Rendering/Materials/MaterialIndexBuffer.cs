using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public readonly record struct MaterialIndexBuffer(PipelineIndexBuffer Handle, uint BaseIndex)
{
    private readonly PipelineIndexBuffer? _handle = Handle;

    public PipelineIndexBuffer Handle
    {
        get => _handle ?? PipelineIndexBuffer.None;
        init => _handle = value;
    }
}
