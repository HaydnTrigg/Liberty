using Liberty.Game.Content.Missions;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class NeuroNetPathAction : TriggerAction
{
    public Vector Position;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint System;

    public int PathIds;

    public int ArrivalIds;

    public NeuroNetPathAction(MissionBase? mission) : base(mission)
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        System = 0;
    }

    public override void Read(IniFileReader ini)
    {
        PathIds = ini.GetValueInt(0);
        ArrivalIds = ini.GetValueInt(1);

        if (!ini.IsValueEmpty(4))
        {
            Position.X = ini.GetValueFloat(2);
            Position.Y = ini.GetValueFloat(3);
            Position.Z = ini.GetValueFloat(4);
            if (!ini.IsValueEmpty(5))
            {
                GameApi.GetSystemId(ref System, ini.GetValueString(5));
            }
        }
        else if (!ini.IsValueEmpty(2))
        {
            Object = ini.GetValueString(2);
            if (!ini.IsValueEmpty(3))
            {
                GameApi.GetSystemId(ref System, ini.GetValueString(3));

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

        SystemInfo? playerSystem = Mission.OwnerPlayer.GetSystem();
        if (playerSystem == null)
        {
            return;
        }

        MissionNavPath path = Mission.NavPath;
        path.Reset();
        path.TargetPosition = Position;
        path.Owner = Mission;
        path.PathIds = PathIds;
        path.ArrivalIds = ArrivalIds;
        path.TargetSystem = !NicknameId.IsNull(System) ? System : playerSystem.GetId();
        if (Object.Length != 0)
        {
            path.TargetName = Object;
        }
        path.PathState = 1;
        path.Active = true;
    }
}
