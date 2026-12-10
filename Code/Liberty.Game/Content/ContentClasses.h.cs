global using static Liberty.Game.Content.ContentClasses_h;

namespace Liberty.Game.Content;

public partial class GameSupport : IDLL
{
    public const string NAME = "GameSupport";

    private uint controller;
}

public partial class SpaceSupport : IDLL
{
    public const string NAME = "SpaceSupport";

    public static GcsHandlerList gcs_handlers = new();
    public static StdList<DockReservation> dock_requests = new(() => new DockReservation());
    public static StdList<DockReservation> dock_queue = new(() => new DockReservation());
    public static StdList<NpcShip?> behavior_ships = new();
}

public partial class DestroyMission : RandomMission
{
    public const string NAME = "DestroyMission";

    public override bool fail_on_ship_lost()
    {
        return false;
    }

    public new RefPtr<DestroyMissionInfo> info = new();
    public SystemInfo? system;
    public ObjectiveListEx objectives = new();
    public bool unknown25C;
    public VectorSet<uint> pending_machines = new();
    public VectorSet<uint> starting_machines = new();
    public VectorSet<uint> running_machines = new();
}

public partial class SpacePop : IDLL
{
    public const string NAME = "SpacePop";

    public uint unknown04;
}

public partial class StoryLauncher : IDLL
{
    public const string NAME = "StoryLauncher";

    public uint id;
}

public partial class Story : IDLL, MissionOwner
{
    public const string NAME = "Story";

    public uint id;
    public uint client;
    public int state;
    public float next_worth;
    public bool ship_bought;
    public string mission { get; set => field = Text.Fit(value, 31); } = "";
}

public partial class Mission01a : MissionBase
{
    public const string NAME = "Mission_01a";

    public bool docked;
    public int unknown330;
    public int unknown334;
    public int unknown3B8;
    public bool unknown43C;
    public bool unknown43D;
}

public partial class Mission01b : MissionBase
{
    public const string NAME = "Mission_01b";

    public bool started;
}

public partial class Mission13 : MissionBase
{
    public const string NAME = "Mission_13";
}

public partial class Mission02 : MissionBase
{
    public const string NAME = "Mission_02";
}

public partial class Mission03 : MissionBase
{
    public const string NAME = "Mission_03";
}

public partial class Mission04 : MissionBase
{
    public const string NAME = "Mission_04";
}

public partial class Mission05 : MissionBase
{
    public const string NAME = "Mission_05";
}

public partial class Mission06 : MissionBase
{
    public const string NAME = "Mission_06";
}

public partial class Mission07 : MissionBase
{
    public const string NAME = "Mission_07";
}

public partial class Mission08 : MissionBase
{
    public const string NAME = "Mission_08";
}

public partial class Mission09 : MissionBase
{
    public const string NAME = "Mission_09";
}

public partial class Mission10 : MissionBase
{
    public const string NAME = "Mission_10";
}

public partial class Mission11 : MissionBase
{
    public const string NAME = "Mission_11";
}

public partial class Mission12 : MissionBase
{
    public const string NAME = "Mission_12";
}

public partial class GenericMission : MissionBase
{
    public const string NAME = "GenericMission";
}

public static partial class ContentClasses_h
{
}
