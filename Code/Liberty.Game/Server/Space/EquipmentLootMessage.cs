namespace Liberty.Game.Server.Space;

public class EquipmentLootMessage
{
    public uint System;
    public uint Inflictor;
    public uint Object;
    public EquipmentItem Item = new();
}
