global using static Liberty.Client.ShipKeyCommand_h;

namespace Liberty.Client;

public partial class ShipKeyCommand : IClone<ShipKeyCommand>
{
    public int @event = 0;
    public uint message = 0;
    public uint wParam = 0;
    public uint lParam = 0;
    public uint target = 0;
    public int subTarget = 0;
    public Vector position = new(0.0f, 0.0f, 0.0f);
    public byte modifiers = 0;
    public byte inputState = 0;
    public bool unknown26 = true;

    public ShipKeyCommand Clone()
    {
        ShipKeyCommand copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipKeyCommand other)
    {
        @event = other.@event;
        message = other.message;
        wParam = other.wParam;
        lParam = other.lParam;
        target = other.target;
        subTarget = other.subTarget;
        position = other.position;
        modifiers = other.modifiers;
        inputState = other.inputState;
        unknown26 = other.unknown26;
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
