using System;
using Liberty.Game.Server.Players;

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
        Buttons = default;
    }

    public override void Read(IniFileReader ini)
    {
        Title = (StringId)ini.GetValueInt(0);
        Message = (StringId)ini.GetValueInt(1);

        if (!ini.IsValueEmpty(2))
        {
            string kind = ini.GetValueString(2);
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
