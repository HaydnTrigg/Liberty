using System;

namespace Liberty.Game.Content.MissionScripts;

public class PopUpDialogCondition : TriggerCondition
{
    public PopUpDialogCondition(MissionBase mission) : base(mission)
    {
        Button = DialogButton.None;
    }

    public DialogButton Button;

    public override void Read(IniFileReader ini)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);

        if (string.Equals(name, "YES", StringComparison.OrdinalIgnoreCase))
        {
            Button = DialogButton.Yes;
        }
        else if (string.Equals(name, "NO", StringComparison.OrdinalIgnoreCase))
        {
            Button = DialogButton.No;
        }
        else if (string.Equals(name, "LATER", StringComparison.OrdinalIgnoreCase))
        {
            Button = DialogButton.Later;
        }
        else if (string.Equals(name, "CLOSE", StringComparison.OrdinalIgnoreCase))
        {
            Button = DialogButton.Close;
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is PopUpDialogMessage popUp && Button != DialogButton.None && popUp.Button == Button;
    }
}
