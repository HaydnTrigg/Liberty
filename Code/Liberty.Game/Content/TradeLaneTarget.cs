namespace Liberty.Game.Content;

public class TradeLaneTarget
{
    public int RingIndex;
    public WeightedVector<SystemZone?> Zones = new();
}
