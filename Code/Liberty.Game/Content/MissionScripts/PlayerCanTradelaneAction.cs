using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerCanTradelaneAction : TriggerAction
{
    public bool CanUseTradeLanes;

    public List<TradeLaneException> Exceptions = new();

    public PlayerCanTradelaneAction(MissionBase mission) : base(mission)
    {
        CanUseTradeLanes = true;
    }

    public override void Read(IniReader ini)
    {
        CanUseTradeLanes = ini.GetBool(0);

        for (uint valueIndex = 1; !ini.IsEmpty(valueIndex); valueIndex += 2)
        {
            ObjectId first = ObjectId.FromNickname(ini.GetString(valueIndex));
            ObjectId last = ObjectId.FromNickname(ini.GetString(valueIndex + 1));
            Exceptions.Add(new TradeLaneException(first, last));
        }
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            Mission.RequiredOwnerPlayer.SetTradeLanes(CanUseTradeLanes, Exceptions);
        }
    }
}
