using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content;

public class NpcCharacter
{
    public Costume Costume = new();

    public uint Voice;

    public int IndividualName;

    public uint Affiliation;

    public IdString Nickname = new();

    public NpcCharacter()
    {
        Voice = 0;
        IndividualName = 0;
        Affiliation = unchecked((uint)-1);
    }

    public bool ReadValue(IniFileReader ini, ref IdString nickname)
    {
        if (ini.IsValue("base_appr"))
        {
            int id = 0;
            if (GameApi.GetCostumeId(ref id, ini.GetValueString()))
            {
                Gameflow.GetCostumeById(id, ref Costume);
            }
        }
        else if (ini.IsValue("head"))
        {
            Costume.Head = (uint)Gameflow.GetBodyPart(ini.GetValueString(), 1);
        }
        else if (ini.IsValue("body"))
        {
            Costume.Body = (uint)Gameflow.GetBodyPart(ini.GetValueString(), 0);
        }
        else if (ini.IsValue("lefthand"))
        {
            Costume.LeftHand = (uint)Gameflow.GetBodyPart(ini.GetValueString(), 2);
        }
        else if (ini.IsValue("righthand"))
        {
            Costume.RightHand = (uint)Gameflow.GetBodyPart(ini.GetValueString(), 3);
        }
        else if (ini.IsValue("accessory"))
        {
            if (Costume.AccessoryCount < 8)
            {
                Costume.AddAccessory((uint)Gameflow.GetAccessory(ini.GetValueString()));
            }
        }
        else if (ini.IsValue("nickname"))
        {
            nickname = ini.GetValueString();
            this.Nickname = nickname;
        }
        else if (ini.IsValue("voice"))
        {
            GameApi.GetVoiceId(ref Voice, ini.GetValueString());
        }
        else if (ini.IsValue("individual_name"))
        {
            IndividualName = ini.GetValueInt(0);
        }
        else if (ini.IsValue("affiliation"))
        {
            Reputations.GetReputationGroup(ref Affiliation, ini.GetValueString());
        }
        else
        {
            return false;
        }
        return true;
    }

    public static void Read(ref IdString nickname, NpcCharacter npc, IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            npc.ReadValue(ini, ref nickname);
        }
    }
}
