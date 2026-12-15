namespace Liberty.Game.Network;

public class ClientRequestCollisionGroupsPacket : CollisionGroupListPacket
{
    public ClientRequestCollisionGroupsPacket()
    {
        SetType(PacketType.RequestCollisionGroups);
    }
}
