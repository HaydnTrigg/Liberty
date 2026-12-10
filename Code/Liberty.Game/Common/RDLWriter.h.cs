
namespace Liberty.Game.Common;

public abstract partial class RDLWriter
{
    public abstract bool write_buffer(RenderDisplayList list, global::System.Span<byte> buffer, uint size, ref uint written);
}
