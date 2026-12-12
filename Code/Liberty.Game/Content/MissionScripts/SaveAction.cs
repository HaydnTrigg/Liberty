using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class SaveAction : TriggerAction
{
    public IdString SavePoint = new();

    public uint Text;

    public SaveAction(MissionBase? mission) : base(mission)
    {
        Text = 1;
    }

    public override void Read(IniFileReader ini)
    {
        SavePoint.Id = NicknameId.Create(ini.GetValueString(0));
        if (!ini.IsValueEmpty(1))
        {
            Text = (uint)ini.GetValueInt(1);
        }
    }

    public override void Execute()
    {
        Mission.AtSavePoint = true;
        Mission.SaveTrigger = SavePoint;

        FormattedText message = new();
        message.BeginMadLib(IdsGameSaved);
        Player.DisplayMissionMessage(Mission.OwnerClient, message, MissionMessageType.Objective, true);
        GameApi.Save(Mission.OwnerClient, Text);
    }

    internal const uint IdsGameSaved = 0x762;
}
