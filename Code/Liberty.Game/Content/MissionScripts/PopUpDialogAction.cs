using System;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PopUpDialogAction : TriggerAction
{
    private const uint YesNoButtons = 3;
    private const uint YesNoLaterButtons = 7;
    private const uint CloseButton = 8;

    public uint Title;

    public uint Message;

    public uint Buttons;

    public PopUpDialogAction(MissionBase? mission) : base(mission)
    {
        Title = 1;
        Message = 1;
        Buttons = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Title = (uint)ini.GetValueInt(0);
        Message = (uint)ini.GetValueInt(1);

        if (!ini.IsValueEmpty(2))
        {
            string? kind = ini.GetValueString(2);
            if (string.Equals(kind, "YES_NO", StringComparison.OrdinalIgnoreCase))
            {
                Buttons = YesNoButtons;
            }
            else if (string.Equals(kind, "YES_NO_LATER", StringComparison.OrdinalIgnoreCase))
            {
                Buttons = YesNoLaterButtons;
            }
            else if (string.Equals(kind, "CLOSE", StringComparison.OrdinalIgnoreCase))
            {
                Buttons = CloseButton;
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
