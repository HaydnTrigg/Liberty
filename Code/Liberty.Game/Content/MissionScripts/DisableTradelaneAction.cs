using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class DisableTradelaneAction : TriggerAction
{
    public uint Ring;

    public DisableTradelaneAction(MissionBase? mission) : base(mission)
    {
        Ring = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Ring = GameApi.GetNicknameId(ini.GetValueString(0));
    }

    public override void Execute()
    {
        SpaceObjects.DrainShields(Ring);
    }
}
