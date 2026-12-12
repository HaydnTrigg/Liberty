using System;

namespace Liberty.Game.Content.MissionScripts;

public class PopUpDialogCondition : TriggerCondition
{
    public PopUpDialogCondition(MissionBase? mission) : base(mission)
    {
        Button = 0;
    }

    public int Button;

    public override void Read(IniFileReader ini)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);

        if (string.Equals(name, "YES", StringComparison.OrdinalIgnoreCase))
        {
            Button = 1;
        }
        else if (string.Equals(name, "NO", StringComparison.OrdinalIgnoreCase))
        {
            Button = 2;
        }
        else if (string.Equals(name, "LATER", StringComparison.OrdinalIgnoreCase))
        {
            Button = 4;
        }
        else if (string.Equals(name, "CLOSE", StringComparison.OrdinalIgnoreCase))
        {
            Button = 8;
        }
    }

    public override bool Test(int @event, object? data)
    {
        return data != null && (((PopUpDialogMessage)data).Button & (uint)Button) != 0;
    }
}
