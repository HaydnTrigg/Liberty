using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SetOrientationAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Quaternion Orientation;

    public SetOrientationAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        Orientation.W = ini.GetValueFloat(1);
        Orientation.X = ini.GetValueFloat(2);
        Orientation.Y = ini.GetValueFloat(3);
        Orientation.Z = ini.GetValueFloat(4);
    }

    public override void Execute()
    {
        ObjectId id = Mission.FindObjectId(Object);
        if (!id.IsValid)
        {
            return;
        }

        Vector position = default;
        Matrix3 current = default;
        SpaceObjects.GetLocation(id, ref position, ref current);

        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            SystemInfo? system = Mission.RequiredOwnerPlayer.GetSystem();
            if (system != null)
            {
                NpcGroups.RelocateShip(id, system.GetId(), position, new Matrix3(Orientation));
            }
        }
    }
}
