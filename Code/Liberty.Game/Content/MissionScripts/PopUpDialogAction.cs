using System;
using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PopUpDialogAction : TriggerAction
{
    public StringId Title;

    public StringId Message;

    public DialogButtons Buttons;

    public PopUpDialogAction(MissionBase mission) : base(mission)
    {
        Title = FormattedStringIds.IdsSpace;
        Message = FormattedStringIds.IdsSpace;
    }

    public override void Read(IniReader ini)
    {
        Title = (StringId)ini.GetInt(0);
        Message = (StringId)ini.GetInt(1);

        if (!ini.IsEmpty(2))
        {
            string kind = ini.GetString(2);
            if (string.Equals(kind, "YES_NO", StringComparison.OrdinalIgnoreCase))
            {
                Buttons = new() { Yes = true, No = true };
            }
            else if (string.Equals(kind, "YES_NO_LATER", StringComparison.OrdinalIgnoreCase))
            {
                Buttons = new() { Yes = true, No = true, Later = true };
            }
            else if (string.Equals(kind, "CLOSE", StringComparison.OrdinalIgnoreCase))
            {
                Buttons = new() { Close = true };
            }
        }
    }

    public override void Execute()
    {
        FormattedText titleText = new();
        titleText.BeginMadLib(Title);

        FormattedText messageText = new();
        messageText.BeginMadLib(Message);

        Player.PopUpDialog(Mission.OwnerClient, titleText, messageText, Buttons);
    }
}
