using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class CloakAction : TriggerAction
{
    public string Label { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool Cloak;

    public CloakAction(MissionBase? mission) : base(mission)
    {
        Cloak = false;
    }

    public override void Read(IniFileReader ini)
    {
        Label = ini.GetValueString(0);
        Cloak = ini.GetValueBool(1);
    }

    public override void Execute()
    {
        const int CloakEquipmentType = 2;
        uint id = NicknameId.Create(Label);

        for (LinkedListNode<uint>? node = Mission.LabelObjects.First(id); node != null; node = node.Next)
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
            info.Type = CloakEquipmentType;
            info.Activate = Cloak;
            SpaceObjects.ActivateEquipment(node.Value, info);
        }
    }
}
