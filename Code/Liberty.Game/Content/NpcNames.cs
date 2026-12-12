using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public static class NpcNames
{
    public static void PickGender(uint faction, NpcReputationInfo info)
    {
        FactionProperties? properties = FactionProperties.Find(faction);
        if (properties != null)
        {
            properties.PickGender(ref info.Gender);
        }
    }

    public static bool Create(uint faction, in NpcNameInfo name, NpcReputationInfo info, bool personal)
    {
        info.Affiliation = faction;
        FactionNames? names = FactionNames.Find(faction);

        if (name.Rank == 0)
        {
            if (personal)
            {
                info.Name.BeginMadLib((uint)NameMadLib.NamePersonal);
                info.Name.AppendString(names.GetShortName());
                AppendFormation(info.Name, names, in name);
            }

            if (name.Level != 0)
            {
                info.CallSign.BeginMadLib((uint)NameMadLib.CallSignRanked);
                info.CallSign.AppendString(names.GetRankDesignation(name.Level));
            }
            else
            {
                info.CallSign.BeginMadLib((uint)NameMadLib.CallSignPlain);
            }

            names.PickName(out uint first, out uint last, info.Gender, true);
            info.CallSign.AppendString(first);
            info.CallSign.AppendString(last);
            return true;
        }

        ObjectType type = ObjectType.None;
        GameApi.GetType(name.ShipArchetype, ref type);
        bool fighter = (type & (ObjectType.Fighter | ObjectType.Freighter)) != 0;

        if (name.Kind == 1)
        {
            info.Name.BeginMadLib((uint)(fighter ? NameMadLib.NameFighter : NameMadLib.NameLargeShip));
        }
        else if (fighter)
        {
            info.Name.BeginMadLib((uint)(name.Number == 0 ? NameMadLib.NameFighterWing : NameMadLib.NameFighterNumbered));
        }
        else
        {
            info.Name.BeginMadLib((uint)NameMadLib.NameLargeShipWing);
        }
        info.Name.AppendString(names.GetShortName());
        info.Name.AppendString(names.GetText((int)name.Rank));
        AppendFormation(info.Name, names, in name);

        FormattedText callSign = info.CallSign;
        if (fighter)
        {
            if (name.Kind == 1)
            {
                callSign.BeginMadLib((uint)NameMadLib.CallSignFighter);
            }
            else
            {
                callSign.BeginMadLib((uint)(name.Number == 0 ? NameMadLib.CallSignFighterWing : NameMadLib.CallSignFighterNumbered));
            }

            if (callSign.StringId != (uint)NameMadLib.CallSignFighterNumbered)
            {
                callSign.AppendString(names.GetRankDesignation(name.Level));
                names.PickName(out uint first, out uint last, info.Gender, true);
                callSign.AppendString(first);
                callSign.AppendString(last);
            }
            else
            {
                callSign.AppendString((uint)NameMadLib.NumberText);
                callSign.AppendInt(name.Number);
                callSign.AppendString(names.GetRankDesignation(name.Level));
                callSign.AppendString(names.PickLastName(info.Gender, true));
            }
            return true;
        }

        callSign.BeginMadLib((uint)(name.Kind == 1 ? NameMadLib.CallSignLargeShip : NameMadLib.CallSignLargeShipWing));
        uint archetypeNameId = 0;
        GameApi.GetShipNameId(name.ShipArchetype, ref archetypeNameId);
        callSign.AppendString(archetypeNameId);
        callSign.AppendString(names.GetLargeShipDesignation());
        uint shipName = 0;
        names.PickLargeShipName(ref shipName, true);
        callSign.AppendString(shipName);
        return true;
    }

    public static void GetCallSign(FormattedText callSign, ref int firstName, ref int lastName)
    {
        lastName = 1;
        firstName = 1;

        switch (callSign.StringId)
        {
            case (uint)NameMadLib.CallSignFighter:
            case (uint)NameMadLib.CallSignFighterWing:
            case (uint)NameMadLib.CallSignRanked:
                firstName = ValueOf(callSign.Arguments.Next);
                lastName = ValueOf(callSign.Arguments.Next.Next);
                return;

            case (uint)NameMadLib.CallSignPlain:
                firstName = ValueOf(callSign.Arguments);
                lastName = ValueOf(callSign.Arguments.Next);
                return;

            case (uint)NameMadLib.CallSignFighterNumbered:
                lastName = ValueOf(callSign.Arguments.Next.Next.Next);
                return;
        }
    }

    public static void GetLargeShipName(FormattedText callSign, ref int shipName)
    {
        shipName = 1;

        switch (callSign.StringId)
        {
            case (uint)NameMadLib.CallSignLargeShip:
            case (uint)NameMadLib.CallSignLargeShipWing:
                shipName = ValueOf(callSign.Arguments.Next.Next);
                return;
        }
    }

    public static bool GetFormationDesignation(FormattedText name, ref int designation)
    {
        designation = 1;

        switch (name.StringId)
        {
            case (uint)NameMadLib.NameFighter:
            case (uint)NameMadLib.NameLargeShip:
            case (uint)NameMadLib.NameLargeShipWing:
            case (uint)NameMadLib.NameFighterNumbered:
            case (uint)NameMadLib.NameFighterWing:
                designation = ValueOf(name.Arguments.Next.Next);
                return true;

            case (uint)NameMadLib.NamePersonal:
                designation = ValueOf(name.Arguments.Next);
                return true;
        }
        return false;
    }

    public static bool GetFormationNumber(FormattedText name, ref int number)
    {
        number = -1;

        switch (name.StringId)
        {
            case (uint)NameMadLib.NameFighter:
            case (uint)NameMadLib.NameLargeShip:
            case (uint)NameMadLib.NameLargeShipWing:
            case (uint)NameMadLib.NameFighterNumbered:
            case (uint)NameMadLib.NameFighterWing:
                number = ValueOf(name.Arguments.Next.Next.Next);
                return true;

            case (uint)NameMadLib.NamePersonal:
                number = ValueOf(name.Arguments.Next.Next);
                return true;
        }
        return false;
    }

    public static void GetWingNumber(ref int value)
    {
        value = GameRandom.Index(5) + 1;
    }

    public enum NameMadLib : uint
    {
        NameFighter = 0x3F17,

        CallSignFighter = 0x3F18,

        NameLargeShip = 0x3F19,

        CallSignLargeShip = 0x3F1A,

        NameLargeShipWing = 0x3F1B,

        CallSignLargeShipWing = 0x3F1C,

        NameFighterNumbered = 0x3F1D,

        CallSignFighterNumbered = 0x3F1E,

        NumberText = 0x3F1F,

        NameFighterWing = 0x3F20,

        CallSignFighterWing = 0x3F21,

        CallSignRanked = 0x3F22,

        CallSignPlain = 0x3F23,

        NamePersonal = 0x3F24,
    }

    private static int ValueOf(FormattedText.Argument? value)
    {
        return unchecked((int)(uint)value.Value);
    }

    private static void AppendFormation(FormattedText name, FactionNames? names, in NpcNameInfo info)
    {
        uint designation = info.FirstName;
        int number = (int)info.LastName;
        if (designation != 0)
        {
            names.UseFormation(designation, number);
        }
        else
        {
            names.PickFormation(ref designation, ref number, true);
        }
        name.AppendString(designation);
        name.AppendInt((uint)number);
    }
}
