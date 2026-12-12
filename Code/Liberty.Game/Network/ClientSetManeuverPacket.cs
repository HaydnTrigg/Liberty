namespace Liberty.Game.Network;

public class ClientSetManeuverPacket : ValueTripletPacket
{
    public ClientSetManeuverPacket()
    {
        SetType(ClientPacketType.SetManeuver);
    }
}
