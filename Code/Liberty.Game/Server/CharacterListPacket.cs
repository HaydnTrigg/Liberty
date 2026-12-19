using System.Collections.Generic;

namespace Liberty.Game.Server;

public class CharacterListPacket
{
    public List<CharacterSet.CharacterInfo> Characters = [];
    public uint FailedSaves;
}
