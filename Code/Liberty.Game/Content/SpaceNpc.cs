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

    private static readonly IniFields<SpaceNpc> s_npcFields = new()
    {
        ["space_costume"] = (npc, ini) => ReadCostume(ref npc.Costume, ini),
        ["voice"] = (npc, ini) => GameApi.GetVoiceId(ref npc.Voice, ini.GetValueString()),
        ["npc_ship_arch"] = (npc, ini) => npc.NpcShipArchetype.Id = NicknameId.Create(ini.GetValueString()),
        ["affiliation"] = (npc, ini) => Reputations.GetReputationGroup(ref npc.Affiliation, ini.GetValueString()),
        ["individual_name"] = (npc, ini) => npc.IndividualName = (StringId)ini.GetValueInt(0),
    };

    public static void Read(ref IdString nickname, SpaceNpc npc, IniFileReader ini)
    {
        npc.Voice = 0;
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
            }
            else
            {
                s_npcFields.Read(ini, npc);
            }
        }
    }
}
