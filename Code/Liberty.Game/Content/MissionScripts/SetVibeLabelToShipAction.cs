using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class SetVibeLabelToShipAction : TriggerAction
{
    public IdString Label = new();

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Min;

    public float Max;

    public SetVibeLabelToShipAction(MissionBase? mission) : base(mission)
    {
        Object = "";
    }

    public override void Read(IniFileReader ini)
    {
        Label.CopyFrom(ini.GetValueString(0));
        Object = ini.GetValueString(1);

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
            if (!NicknameId.IsNull(node.Value) && !NicknameId.IsNull(id))
            {
                Mission.SetVibe(node.Value, id, Min, Max);
            }
        }
    }
}
