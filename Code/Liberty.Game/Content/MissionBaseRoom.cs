using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionBaseRoom
{
    public MissionBaseRoom()
    {
        Room = 0;
        CharacterDensity = 0;
    }

    public uint Room;

    public int CharacterDensity;

    public List<Fixture> Fixtures = new();
}
