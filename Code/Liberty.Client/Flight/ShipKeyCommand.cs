namespace Liberty.Client.Flight;

public class ShipKeyCommand
{
    public int Event = 0;

    public uint Target = 0;

    public int SubTarget = 0;

    public Vector Position = new(0.0f, 0.0f, 0.0f);

    public ShipKeyCommand Clone()
    {
        ShipKeyCommand copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipKeyCommand other)
    {
        Event = other.Event;
        Target = other.Target;
        SubTarget = other.SubTarget;
        Position = other.Position;
    }

    public const int ActivateOff = 0;
    public const int ActivateOn = 1;
    public const int ActivateToggle = 2;

    public const int ActivateAlone = 3;

    public const int ActivateAllAlike = 4;
}
