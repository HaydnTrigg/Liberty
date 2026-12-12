namespace Liberty.Game.Network;

public class ServerSetCollisionGroupsPacket : CollisionGroupListPacket
{
    public ServerSetCollisionGroupsPacket()
    {
        SetType(ServerPacketType.SetCollisionGroups);
    }
}
