using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class DisableTradelaneAction : TriggerAction
{
    public ObjectId Ring;

    public DisableTradelaneAction(MissionBase mission) : base(mission)
    {
        Ring = ObjectId.None;
    }

    public override void Read(IniFileReader ini)
    {
        Ring = ObjectId.FromNickname(ini.GetValueString(0));
    }

    public override void Execute()
    {
        SpaceObjects.DrainShields(Ring);
    }
}
