using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionBaseRoom
{
    public MissionBaseRoom()
    {
        Room = RoomId.None;
        CharacterDensity = 0;
    }

    public RoomId Room;

    public int CharacterDensity;

    public List<Fixture> Fixtures = new();
}
