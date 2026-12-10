global using static Liberty.Client.ShipKeyCommand_h;

namespace Liberty.Client;

public partial class ShipKeyCommand : IClone<ShipKeyCommand>
{
    public int @event = 0;
    public uint target = 0;
    public int subTarget = 0;
    public Vector position = new(0.0f, 0.0f, 0.0f);

    public ShipKeyCommand Clone()
    {
        ShipKeyCommand copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipKeyCommand other)
    {
        @event = other.@event;
        target = other.target;
        subTarget = other.subTarget;
        position = other.position;
    }
}

public static partial class ShipKeyCommand_h
{
    public const int ACTIVATE_OFF = 0;
    public const int ACTIVATE_ON = 1;
    public const int ACTIVATE_TOGGLE = 2;
    public const int ACTIVATE_ALONE = 3;
    public const int ACTIVATE_ALL_ALIKE = 4;
}
