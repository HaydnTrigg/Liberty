
namespace Liberty.Game.Common;

public abstract partial class RDLReader
{
    public abstract bool read_buffer(RenderDisplayList list, global::System.ReadOnlySpan<byte> buffer, uint size);

    public abstract void extract_text_from_buffer(ref string text, uint max_length, global::System.ReadOnlySpan<byte> buffer, uint size);
}
