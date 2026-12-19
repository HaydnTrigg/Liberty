using System.Collections.Generic;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class CloakAction : TriggerAction
{
    public string Label { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool Cloak;

    public CloakAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Label = ini.GetString(0);
        Cloak = ini.GetBool(1);
    }

    public override void Execute()
    {
        uint id = NicknameId.Create(Label);

        for (LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(id); node != null; node = node.Next)
        {
            string name = NameLimits.Cut(Mission.GetObjectName(node.Value), NameLimits.Nickname);

            int decloaked = Mission.DecloakedObjects.IndexOf(name);
            bool found = decloaked != -1;

            if (Cloak)
            {
                if (found)
                {
                    Mission.DecloakedObjects.RemoveAt(decloaked);
                }
            }
            else if (!found)
            {
                Mission.DecloakedObjects.Add(name);
            }

            SpaceObjects.EquipmentInfo info = new();
            info.Type = EquipmentRequest.EquipmentCloak;
            info.Activate = Cloak;
            SpaceObjects.ActivateEquipment(node.Value, info);
        }
    }
}
