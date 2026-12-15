using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class MarkObjectAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool Marked;

    public MarkObjectAction(MissionBase mission) : base(mission)
    {
        Name = "";
        Marked = false;
    }

    public override void Read(IniFileReader ini)
    {
        Name = ini.GetValueString(0);
        Marked = ini.GetValueBool(1);
    }

    public override void Execute()
    {
        uint label = NicknameId.Create(Name);

        LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(label);
        if (node != null)
        {
            for (; node != null; node = node.Next)
            {
                if (node.Value.IsValid)
                {
                    Mission.MarkObject(node.Value, Marked, TriggerAction.GetMissionObjectName(Mission, node.Value));
                }
            }
        }
        else
        {
            ObjectId objectId = Mission.FindObjectId(Name);
            if (objectId.IsValid)
            {
                Mission.MarkObject(objectId, Marked, Name);
            }
        }
    }
}
