using System.Collections.Generic;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerCanTradelaneAction : TriggerAction
{
    public bool CanUseTradeLanes;

    public List<TradeLaneException> Exceptions = new();

    public PlayerCanTradelaneAction(MissionBase mission) : base(mission)
    {
        CanUseTradeLanes = true;
    }

    public override void Read(IniFileReader ini)
    {
        CanUseTradeLanes = ini.GetValueBool(0);

        for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex += 2)
        {
            ObjectId first = ObjectId.FromNickname(ini.GetValueString(valueIndex));
            ObjectId last = ObjectId.FromNickname(ini.GetValueString(valueIndex + 1));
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
