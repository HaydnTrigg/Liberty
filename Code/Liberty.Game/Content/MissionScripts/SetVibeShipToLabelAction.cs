using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetVibeShipToLabelAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public IdString Label = new();

    public float Min;

    public float Max;

    public SetVibeShipToLabelAction(MissionBase mission) : base(mission)
    {
        Object = "";
    }

    public override void Read(IniReader ini)
    {
        Object = ini.GetString(0);
        Label.CopyFrom(ini.GetString(1));

        Min = TriggerAction.ReadReputationValue(ini, 2, Mission);
        Max = Min;
        if (!ini.IsEmpty(3))
        {
            Max = TriggerAction.ReadReputationValue(ini, 3, Mission);
        }
    }

    public override void Execute()
    {
        ObjectId id = Mission.FindObjectId(Object);

        for (LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            if (id.IsValid && node.Value.IsValid)
            {
                Mission.SetVibe(id, node.Value, Min, Max);
            }
        }
    }
}
