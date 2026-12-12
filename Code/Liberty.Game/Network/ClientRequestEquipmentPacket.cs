namespace Liberty.Game.Network;

public class ClientRequestEquipmentPacket : EquipmentListPacket
{
    public ClientRequestEquipmentPacket()
    {
        SetType(ClientPacketType.RequestEquipment);
    }
}
