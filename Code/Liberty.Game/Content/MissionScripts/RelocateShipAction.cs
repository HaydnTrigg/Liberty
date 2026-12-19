using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RelocateShipAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public RelocateShipAction(MissionBase mission) : base(mission)
    {
        Ship = "";
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        float z = ini.GetFloat(3);
        float y = ini.GetFloat(2);
        float x = ini.GetFloat(1);
        Transform.Translation = new Vector(x, y, z);
        TriggerAction.ReadOrientation(ini, 4, ref Transform);
    }

    public override void Execute()
    {
        ObjectId id = Mission.FindObjectId(Ship);
        if (!id.IsValid)
        {
            return;
        }

        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            SystemId system = Mission.OwnerSystem.GetId();
            NpcGroups.RelocateShip(id, system, Transform.Translation, Transform.Orientation);
        }
    }
}
