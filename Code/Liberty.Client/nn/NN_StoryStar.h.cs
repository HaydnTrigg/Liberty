global using static Liberty.Client.NN_StoryStar_h;

namespace Liberty.Client;

public static partial class Globals
{
    public static MissionObjectiveWindow? missionObjectiveWindow;
}

public static partial class NN_StoryStar_h
{
    public const uint STORY_MESSAGE_FAILED = 0;
    public const uint STORY_MESSAGE_SUCCEEDED = 1;
    public const uint STORY_MESSAGE_FAILURE = 2;
    public const uint STORY_MESSAGE_SUCCESS = 3;
    public const uint STORY_MESSAGE_SHIP_LOST = 5;
    public const uint STORY_MESSAGE_OBJECTIVE = 7;
    public const uint STORY_MESSAGE_HISTORY = 8;
    public const uint STORY_MESSAGE_OBJECTIVE_HISTORY = 9;
    public const uint STORY_MESSAGE_START = 10;
}
