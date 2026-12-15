namespace Liberty.Game.Network;

public class ServerRevertCameraPacket : Packet
{
    public ServerRevertCameraPacket()
    {
        SetType(PacketType.RevertCamera);
    }
}
