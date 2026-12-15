using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content;

public class SpaceNpc
{
    public ReputationGroupId Affiliation;
    public StringId IndividualName;
    public IdString NpcShipArchetype = new();
    public Costume Costume = new();
    public uint Voice;

    public void CopyFrom(SpaceNpc other)
    {
        Affiliation = other.Affiliation;
        IndividualName = other.IndividualName;
        NpcShipArchetype = other.NpcShipArchetype;
        Costume = other.Costume;
        Voice = other.Voice;
    }

    public SpaceNpc()
    {
        Affiliation = ReputationGroupId.None;
        IndividualName = StringId.None;
        Voice = 0;
    }

    public static void ReadCostume(ref Costume costume, IniFileReader ini)
    {
        costume.Head = (uint)Gameflow.GetBodyPart(ini.GetValueString(0), CostumePart.Head);
        costume.Body = (uint)Gameflow.GetBodyPart(ini.GetValueString(1), CostumePart.Body);
        for (uint valueIndex = 2; !ini.IsValueEmpty(valueIndex) && costume.AccessoryCount < Costume.MaxAccessories; valueIndex++)
        {
            costume.AddAccessory((uint)Gameflow.GetAccessory(ini.GetValueString(valueIndex)));
        }
    }

    public static void Read(ref IdString nickname, SpaceNpc npc, IniFileReader ini)
    {
        npc.Voice = 0;
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("space_costume"))
            {
                ReadCostume(ref npc.Costume, ini);
            }
            else if (ini.IsValue("voice"))
            {
                GameApi.GetVoiceId(ref npc.Voice, ini.GetValueString());
            }
            else if (ini.IsValue("npc_ship_arch"))
            {
                npc.NpcShipArchetype.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("affiliation"))
            {
                Reputations.GetReputationGroup(ref npc.Affiliation, ini.GetValueString());
            }
            else if (ini.IsValue("individual_name"))
            {
                npc.IndividualName = (StringId)ini.GetValueInt(0);
            }
        }
    }
}
