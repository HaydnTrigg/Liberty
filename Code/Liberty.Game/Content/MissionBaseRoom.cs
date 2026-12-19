using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionBaseRoom
{
    public RoomId Room;

    public int CharacterDensity;

    public List<Fixture> Fixtures = new();
}
