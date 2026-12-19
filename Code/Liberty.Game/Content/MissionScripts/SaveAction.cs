using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SaveAction : TriggerAction
{
    public IdString SavePoint = new();

    public StringId Text;

    public SaveAction(MissionBase mission) : base(mission)
    {
        Text = FormattedStringIds.IdsSpace;
    }

    public override void Read(IniReader ini)
    {
        SavePoint.Id = NicknameId.Create(ini.GetString(0));
        if (!ini.IsEmpty(1))
        {
            Text = (StringId)ini.GetInt(1);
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

    public const StringId IdsGameSaved = (StringId)0x762;
}
