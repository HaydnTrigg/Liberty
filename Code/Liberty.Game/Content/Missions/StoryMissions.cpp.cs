
namespace Liberty.Game.Content;
using static Liberty.Game.Content.StoryMissions_cpp;

public partial class Mission02
{
    public Mission02(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 7, state = 8, unknown2C0 = 22200, text = 32200, file = "Missions\\M02\\m02.ini" });
    }
}

public partial class Mission03
{
    public Mission03(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 10, state = 11, unknown2C0 = 22400, text = 32300, file = "Missions\\M03\\m03.ini" });
    }
}

public partial class Mission04
{
    public Mission04(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 13, state = 14, unknown2C0 = 22600, text = 32400, file = "Missions\\M04\\m04.ini" });
    }
}

public partial class Mission05
{
    public Mission05(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 16, state = 17, unknown2C0 = 22800, text = 32500, file = "Missions\\M05\\m05.ini" });
    }
}

public partial class Mission06
{
    public Mission06(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 19, state = 20, unknown2C0 = 23000, text = 32600, file = "Missions\\M06\\m06.ini" });
    }
}

public partial class Mission07
{
    public Mission07(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 22, state = 23, unknown2C0 = 23200, text = 32700, file = "Missions\\M07\\m07.ini" });
    }
}

public partial class Mission08
{
    public Mission08(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 25, state = 26, unknown2C0 = 23400, text = 32800, file = "Missions\\M08\\m08.ini" });
    }
}

public partial class Mission09
{
    public Mission09(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 28, state = 29, unknown2C0 = 23600, text = 32900, file = "Missions\\M09\\m09.ini" });
    }
}

public partial class Mission10
{
    public Mission10(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 31, state = 32, unknown2C0 = 23800, text = 33000, file = "Missions\\M10\\m10.ini" });
    }
}

public partial class Mission11
{
    public Mission11(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 34, state = 35, unknown2C0 = 24000, text = 33100, file = "Missions\\M11\\m11.ini" });
    }
}

public partial class Mission12
{
    public Mission12(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 37, state = 38, unknown2C0 = 24200, text = 33200, file = "Missions\\M12\\m12.ini" });
    }
}

public partial class Mission13
{
    public Mission13(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StartStoryMission(this, new StoryMissionInfo { unknown2B4 = 40, state = 41, unknown2C0 = 24400, text = 33300, file = "Missions\\M13\\m13.ini" });
    }

    public override void succeed()
    {
        uint client = owner_client;

        base.succeed();

        FmtStr text = new();
        text.begin_mad_lib(IDS_STORY_COMPLETE);
        text.end_mad_lib();
        Pub.Player.DisplayMissionMessage(client, text, MISSION_MESSAGE_OBJECTIVE_HISTORY, true);
    }
}

internal static partial class StoryMissions_cpp
{
    public partial class StoryMissionInfo
    {
        public int unknown2B4;
        public int state;
        public int unknown2C0;
        public int text;
        public string? file;
    }

    internal static void StartStoryMission(MissionBase mission, StoryMissionInfo info)
    {
        mission.unknown2B4 = info.unknown2B4;
        mission.story_state = info.state;
        mission.unknown2C0 = info.unknown2C0;
        mission.save_strid = info.text;

        using INI_Reader ini = new();
        OpenDataIni(info.file, ini);
        mission.read_ini(ini);
        ini.close();
    }

    internal const uint IDS_STORY_COMPLETE = 24490;
}
