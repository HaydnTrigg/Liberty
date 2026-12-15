using Liberty.Graphics;

namespace Liberty.Rendering.Alchemy;

public struct FxBlendPair
{
    public BlendFactor Source;

    public BlendFactor Destination;

    public FxBlendPair(BlendFactor source, BlendFactor destination)
    {
        Source = source;
        Destination = destination;
    }
}
