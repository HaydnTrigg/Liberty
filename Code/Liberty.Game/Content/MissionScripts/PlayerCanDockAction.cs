using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerCanDockAction : TriggerAction
{
    public bool CanDock;

    public List<ObjectId> Exceptions = new();

    public PlayerCanDockAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        CanDock = ini.GetBool(0);

        for (uint valueIndex = 1; !ini.IsEmpty(valueIndex); valueIndex++)
        {
            Exceptions.Add(ObjectId.FromNickname(ini.GetString(valueIndex)));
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
