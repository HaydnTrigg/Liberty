using System.Collections.Generic;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerCanDockAction : TriggerAction
{
    public bool CanDock;

    public List<uint> Exceptions = new();

    public PlayerCanDockAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        CanDock = ini.GetValueBool(0);

        for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            Exceptions.Add(GameApi.GetNicknameId(ini.GetValueString(valueIndex)));
        }
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            Mission.OwnerPlayer.SetDock(CanDock, Exceptions);
        }
    }
}
