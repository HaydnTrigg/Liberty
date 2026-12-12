namespace Liberty.Game.Server;

public class CharacterListPacket
{
    public OwnerList<CharacterSet.CharacterInfo> Characters = new();
    public uint FailedSaves;
}
