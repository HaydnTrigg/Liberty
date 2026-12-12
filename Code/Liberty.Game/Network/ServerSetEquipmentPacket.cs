namespace Liberty.Game.Network;

public class ServerSetEquipmentPacket : EquipmentListPacket
{
    public ServerSetEquipmentPacket()
    {
        SetType(ServerPacketType.SetEquipment);
    }
}
