namespace Liberty.Game.Network;

public class ServerCancelMusicPacket : Packet
{
    public ServerCancelMusicPacket()
    {
        SetType(PacketType.CancelMusic);
    }
}
