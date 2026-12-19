using System;

namespace Liberty.Game.Common;

public abstract class RdlWriter
{
    public abstract bool WriteBuffer(RenderDisplayList list, Span<byte> buffer, uint size, ref uint written);
}
