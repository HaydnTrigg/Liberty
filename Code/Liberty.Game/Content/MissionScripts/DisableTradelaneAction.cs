using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DisableTradelaneAction : TriggerAction
{
    public ObjectId Ring;

    public DisableTradelaneAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Ring = ObjectId.FromNickname(ini.GetString(0));
    }

    public override void Execute()
    {
        SpaceObjects.DrainShields(Ring);
    }
}
