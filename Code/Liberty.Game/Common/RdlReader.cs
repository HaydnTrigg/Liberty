namespace Liberty.Game.Common;

public abstract class RdlReader
{
    public abstract bool ReadBuffer(RenderDisplayList list, global::System.ReadOnlySpan<byte> buffer, uint size);

    public abstract void ExtractTextFromBuffer(ref string text, uint maxLength, global::System.ReadOnlySpan<byte> buffer, uint size);
}
