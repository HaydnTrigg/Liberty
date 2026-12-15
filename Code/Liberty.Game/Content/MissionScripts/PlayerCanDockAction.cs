using System.Collections.Generic;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerCanDockAction : TriggerAction
{
    public bool CanDock;

    public List<ObjectId> Exceptions = new();

    public PlayerCanDockAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        CanDock = ini.GetValueBool(0);

        for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            Exceptions.Add(ObjectId.FromNickname(ini.GetValueString(valueIndex)));
        }
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            Mission.RequiredOwnerPlayer.SetDock(CanDock, Exceptions);
        }
    }
}
