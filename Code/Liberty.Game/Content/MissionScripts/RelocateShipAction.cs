using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.MissionScripts;

public class RelocateShipAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public RelocateShipAction(MissionBase? mission) : base(mission)
    {
        Ship = "";
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        float z = ini.GetValueFloat(3);
        float y = ini.GetValueFloat(2);
        float x = ini.GetValueFloat(1);
        Transform.Translation = new Vector(x, y, z);
        TriggerAction.ReadOrientation(ini, 4, ref Transform);
    }

    public override void Execute()
    {
        uint id = Mission.FindObjectId(Ship);
        if (NicknameId.IsNull(id))
        {
            return;
        }

        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            uint system = Mission.OwnerPlayer.GetSystem().GetId();
            NpcGroups.RelocateShip(id, system, Transform.Translation, Transform.Orientation);
        }
    }
}
