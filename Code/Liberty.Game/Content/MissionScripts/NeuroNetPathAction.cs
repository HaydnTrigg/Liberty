using Liberty.Game.Content.Missions;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class NeuroNetPathAction : TriggerAction
{
    public Vector Position;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public SystemId System;

    public StringId PathIds;

    public StringId ArrivalIds;

    public NeuroNetPathAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        PathIds = (StringId)ini.GetInt(0);
        ArrivalIds = (StringId)ini.GetInt(1);

        if (!ini.IsEmpty(4))
        {
            Position.X = ini.GetFloat(2);
            Position.Y = ini.GetFloat(3);
            Position.Z = ini.GetFloat(4);
            if (!ini.IsEmpty(5))
            {
                GameApi.GetSystemId(ref System, ini.GetString(5));
            }
        }
        else if (!ini.IsEmpty(2))
        {
            Object = ini.GetString(2);
            if (!ini.IsEmpty(3))
            {
                GameApi.GetSystemId(ref System, ini.GetString(3));

                NeuroNetPathObjectFinder finder = new(Object);
                if (StarSystems.EnumerateObjects(System, finder))
                {
                    Position = finder.Found ? finder.Position : new Vector(0.0f, 0.0f, 0.0f);
                }
            }
        }
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        SystemInfo? playerSystem = Mission.RequiredOwnerPlayer.GetSystem();
        if (playerSystem == null)
        {
            return;
        }

        MissionNavPath path = Mission.NavPath;
        path.Reset();
        path.TargetPosition = Position;
        path.PathIds = PathIds;
        path.ArrivalIds = ArrivalIds;
        path.TargetSystem = System.IsValid ? System : playerSystem.GetId();
        if (Object.Length != 0)
        {
            path.TargetName = Object;
        }
        path.PathState = MissionNavPathState.Loaded;
        path.Active = true;
    }
}
