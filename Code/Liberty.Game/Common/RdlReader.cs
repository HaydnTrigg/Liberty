using System;

namespace Liberty.Game.Common;

public abstract class RdlReader
{
    public abstract bool ReadBuffer(RenderDisplayList list, ReadOnlySpan<byte> buffer, uint size);

    public abstract void ExtractTextFromBuffer(ref string text, uint maxLength, ReadOnlySpan<byte> buffer, uint size);
}
