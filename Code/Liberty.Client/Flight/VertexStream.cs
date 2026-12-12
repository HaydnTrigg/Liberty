using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class VertexStream
{
    public VertexStream()
    {
        Acquired = default;
        Offset = 0;
        Stride = 0;
    }

    public void Next()
    {
        Offset += (int)Stride;
    }

    public ref Vector AsVector()
    {
        return ref global::System.Runtime.InteropServices.MemoryMarshal.AsRef<Vector>(Acquired.Locked<byte>(Offset + 3 * sizeof(float)).Slice(Offset));
    }

    public ref uint AsColor()
    {
        return ref global::System.Runtime.InteropServices.MemoryMarshal.AsRef<uint>(Acquired.Locked<byte>(Offset + sizeof(uint)).Slice(Offset));
    }

    public global::System.Span<float> AsFloats()
    {
        return global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(Acquired.Locked<byte>(Offset + 2 * sizeof(float)).Slice(Offset));
    }

    public global::Liberty.Graphics.VertexAcquire Acquired;
    public int Offset;
    public uint Stride;

    internal static void SetStreams(VertexStream positions, VertexStream colors, VertexStream textureCoordinates, global::Liberty.Graphics.VertexAcquire acquired, global::Liberty.Graphics.VertexFormat format)
    {
        uint stride = VertexFormatSize.Of(format);
        positions.Acquired = acquired;
        positions.Offset = 0;
        positions.Stride = stride;
        colors.Acquired = acquired;
        colors.Offset = (int)(VertexFormatSize.Position(format) + VertexFormatSize.Normal(format));
        colors.Stride = stride;
        textureCoordinates.Acquired = acquired;
        textureCoordinates.Offset = (int)(VertexFormatSize.Position(format) + VertexFormatSize.Normal(format) + VertexFormatSize.Colors(format));
        textureCoordinates.Stride = stride;
    }
}
