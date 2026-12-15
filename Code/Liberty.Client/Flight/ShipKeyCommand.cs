using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class ShipKeyCommand
{
    public UserCommand Event = UserCommand.None;

    public ushort Equipment = SubObjectIds.None;

    public ObjectId Target = ObjectId.None;

    public ActivateMode Mode = ActivateMode.Off;

    public ushort SubTarget = SubObjectIds.None;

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
        Equipment = other.Equipment;
        Target = other.Target;
        Mode = other.Mode;
        SubTarget = other.SubTarget;
        Position = other.Position;
    }
}
