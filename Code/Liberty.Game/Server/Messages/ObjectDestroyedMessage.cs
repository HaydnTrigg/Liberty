namespace Liberty.Game.Server.Messages;

public sealed class ObjectDestroyedMessage : ControllerMessage
{
    public ObjectDestroyedMessage()
    {
        Object = ObjectId.None;
        Killer = ObjectId.None;
        System = SystemId.None;
        OwnerPlayer = ClientId.None;
        Type = DestroyType.Vanish;
        Position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public ObjectId Object;
    public ObjectId Killer;
    public SystemId System;
    public ClientId OwnerPlayer;

    public DestroyType Type;
    public Vector Position;

    public EquipmentItemVector Loot = new();
}
