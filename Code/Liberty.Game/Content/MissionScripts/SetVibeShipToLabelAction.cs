using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class SetVibeShipToLabelAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public IdString Label = new();

    public float Min;

    public float Max;

    public SetVibeShipToLabelAction(MissionBase? mission) : base(mission)
    {
        Object = "";
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        Label.CopyFrom(ini.GetValueString(1));

        Min = TriggerAction.ReadReputationValue(ini, 2, Mission);
        Max = Min;
        if (!ini.IsValueEmpty(3))
        {
            Max = TriggerAction.ReadReputationValue(ini, 3, Mission);
        }
    }

    public override void Execute()
    {
        uint id = Mission!.FindObjectId(Object);

        for (LinkedListNode<uint>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            if (!NicknameId.IsNull(id) && !NicknameId.IsNull(node.Value))
            {
                Mission.SetVibe(id, node.Value, Min, Max);
            }
        }
    }
}
