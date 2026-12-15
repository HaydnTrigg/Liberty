namespace Liberty.Game.Server.Messages;

public sealed class EquipmentLootMessage : ControllerMessage
{
    public SystemId System;
    public ObjectId Inflictor;
    public ObjectId Object;
    public EquipmentItem Item = new();
}
