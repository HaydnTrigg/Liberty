namespace Liberty.Game.Server.Space;

public class ObjectDestroyedMessage
{
    public ObjectDestroyedMessage()
    {
        Object = 0;
        Killer = 0;
        System = 0;
        OwnerPlayer = 0;
        Type = 0;
        Position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public uint Object;
    public uint Killer;
    public uint System;
    public uint OwnerPlayer;

    public uint Type;
    public Vector Position;

    public EquipmentItemVector Loot = new();
}
