namespace Liberty.Game.Common;

public static class SolarReputations
{
    public static int Find(in IdString nickname)
    {
        if (Reputation.Vibe.Verify((int)nickname.GetId()))
        {
            return (int)nickname.GetId();
        }
        return -1;
    }

    internal static void CreateVibe(in IdString nickname, StringId idsName, string group, StringId infocard, Archetype.Solar? solarArchetype)
    {
        int vibe = (int)nickname.GetId();
        Reputation.Vibe.Alloc(vibe);
        Reputation.Vibe.SetAffiliation(vibe, Reputation.GetId(group), false);
        FormattedText name = new();
        FormattedText shortName = new();
        name.BeginMadLib(idsName);
        Reputation.Vibe.SetName(vibe, name, shortName, null);
        Reputation.Vibe.SetInfocard(vibe, infocard);
        if (solarArchetype != null)
        {
            Reputation.Vibe.SetRank(vibe, (uint)solarArchetype.Toughness);
        }
    }

    internal static void ReadObjectReputation(IniFileReader ini)
    {
        IdString nickname = new();
        string group = "";
        StringId idsName = StringId.None;
        StringId infocard = StringId.None;
        Archetype.Solar? solarArchetype = null;
        while (ini.ReadValue())
        {
            if (idsName != StringId.None && !nickname.IsEmpty() && group.Length != 0)
            {
                break;
            }
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString();
            }
            else if (ini.IsValue("ids_name"))
            {
                idsName = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("infocard_ids") || ini.IsValue("ids_info"))
            {
                infocard = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("group"))
            {
                group = ini.GetValueString();
            }
            else if (ini.IsValue("archetype"))
            {
                solarArchetype = Archetype.GetSolar(Archetype.GetSolarId(ini.GetValueString()));
            }
        }
        if (!nickname.IsEmpty())
        {
            SolarReputations.CreateVibe(nickname, idsName, group, infocard, solarArchetype);
            return;
        }
    }

    public static void Load(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Object"))
            {
                SolarReputations.ReadObjectReputation(ini);
            }
        }
    }

    public static void Clear()
    {
        Reputation.FreeStaticVibes();
    }
}
