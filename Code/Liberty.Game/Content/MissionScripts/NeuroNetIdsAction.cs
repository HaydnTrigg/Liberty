using System;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class NeuroNetIdsAction : TriggerAction
{
    public StringId TextIds;

    public MissionMessageType Type;

    public NeuroNetIdsAction(MissionBase mission) : base(mission)
    {
        TextIds = FormattedStringIds.IdsSpace;
        Type = MissionMessageType.ObjectiveHistory;
    }

    public override void Read(IniFileReader ini)
    {
        TextIds = (StringId)ini.GetValueInt(0);

        if (!ini.IsValueEmpty(1))
        {
            string kind = ini.GetValueString(1);
            if (string.Equals(kind, "OBJECTIVE", StringComparison.OrdinalIgnoreCase))
            {
                Type = MissionMessageType.Objective;
            }
            else if (string.Equals(kind, "HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                Type = MissionMessageType.History;
            }
            else if (string.Equals(kind, "OBJECTIVE_HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                Type = MissionMessageType.ObjectiveHistory;
            }
        }
    }

    public override void Execute()
    {
        FormattedText text = new();
        text.BeginMadLib(TextIds);
        Player.DisplayMissionMessage(Mission.OwnerClient, text, Type, true);
    }
}
