namespace Liberty.Rendering.Alchemy;

public struct FxBlendPair
{
    public uint Source;

    public uint Destination;

    public FxBlendPair(uint source, uint destination)
    {
        Source = source;
        Destination = destination;
    }
}
