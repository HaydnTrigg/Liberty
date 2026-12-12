using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class MarkObjectAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int Mark;

    public MarkObjectAction(MissionBase? mission) : base(mission)
    {
        Name = "";
        Mark = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Name = ini.GetValueString(0);
        Mark = ini.GetValueInt(1);
    }

    public override void Execute()
    {
        uint label = NicknameId.Create(Name);

        LinkedListNode<uint>? node = Mission.LabelObjects.First(label);
        if (node != null)
        {
            for (; node != null; node = node.Next)
            {
                if (!NicknameId.IsNull(node.Value))
                {
                    Mission.MarkObject(node.Value, Mark, TriggerAction.GetMissionObjectName(Mission, node.Value));
                }
            }
        }
        else
        {
            uint objectId = Mission.FindObjectId(Name);
            if (!NicknameId.IsNull(objectId))
            {
                Mission.MarkObject(objectId, Mark, Name);
            }
        }
    }
}
