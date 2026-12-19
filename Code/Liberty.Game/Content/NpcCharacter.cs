using Liberty.Game.Server.Bases;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class NpcCharacter
{
    public Costume Costume = new();

    public uint Voice;

    public StringId IndividualName;

    public ReputationGroupId Affiliation;

    public IdString Nickname = new();

    public NpcCharacter()
    {
        Affiliation = ReputationGroupId.None;
    }

    public bool ReadValue(IniReader ini, ref IdString nickname)
    {
        if (ini.IsValue("base_appr"))
        {
            int id = 0;
            if (GameApi.GetCostumeId(ref id, ini.Value))
            {
                Gameflow.GetCostumeById(id, ref Costume);
            }
        }
        else if (ini.IsValue("head"))
        {
            Costume.Head = (uint)Gameflow.GetBodyPart(ini.Value, CostumePart.Head);
        }
        else if (ini.IsValue("body"))
        {
            Costume.Body = (uint)Gameflow.GetBodyPart(ini.Value, CostumePart.Body);
        }
        else if (ini.IsValue("lefthand"))
        {
            Costume.LeftHand = (uint)Gameflow.GetBodyPart(ini.Value, CostumePart.LeftHand);
        }
        else if (ini.IsValue("righthand"))
        {
            Costume.RightHand = (uint)Gameflow.GetBodyPart(ini.Value, CostumePart.RightHand);
        }
        else if (ini.IsValue("accessory"))
        {
            if (Costume.AccessoryCount < Costume.MaxAccessories)
            {
                Costume.AddAccessory((uint)Gameflow.GetAccessory(ini.Value));
            }
        }
        else if (ini.IsValue("nickname"))
        {
            nickname = ini.Value;
            this.Nickname = nickname;
        }
        else if (ini.IsValue("voice"))
        {
            GameApi.GetVoiceId(ref Voice, ini.Value);
        }
        else if (ini.IsValue("individual_name"))
        {
            IndividualName = (StringId)ini.GetInt(0);
        }
        else if (ini.IsValue("affiliation"))
        {
            Reputations.GetReputationGroup(ref Affiliation, ini.Value);
        }
        else
        {
            return false;
        }
        return true;
    }

    public static void Read(ref IdString nickname, NpcCharacter npc, IniReader ini)
    {
        while (ini.ReadValue())
        {
            npc.ReadValue(ini, ref nickname);
        }
    }
}
