using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class ShipKeyCommand
{
    public UserCommand Event;

    public ushort Equipment;

    public ObjectId Target;

    public ActivateMode Mode;

    public ushort SubTarget;

    public Vector Position;

    public ShipKeyCommand Clone()
    {
        ShipKeyCommand copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipKeyCommand other)
    {
        Event = other.Event;
        Equipment = other.Equipment;
        Target = other.Target;
        Mode = other.Mode;
        SubTarget = other.SubTarget;
        Position = other.Position;
    }
}
