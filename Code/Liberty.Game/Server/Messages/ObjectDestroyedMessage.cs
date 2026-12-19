namespace Liberty.Game.Server.Messages;

public sealed class ObjectDestroyedMessage : ControllerMessage
{
    public ObjectId Object;
    public ObjectId Killer;
    public SystemId System;
    public ClientId OwnerPlayer;

    public DestroyType Type;
    public Vector Position;

    public EquipmentItemVector Loot = new();
}
