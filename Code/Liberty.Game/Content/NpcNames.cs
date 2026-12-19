using System;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public static class NpcNames
{
    public static void PickGender(ReputationGroupId faction, NpcReputationInfo info)
    {
        FactionProperties? properties = FactionProperties.Find(faction);
        if (properties != null)
        {
            properties.PickGender(ref info.Gender);
        }
    }

    public static bool Create(ReputationGroupId faction, in NpcNameInfo name, NpcReputationInfo info, bool personal)
    {
        info.Affiliation = faction;
        FactionNames names = FactionNames.Require(faction);

        if (name.Rank == 0)
        {
            if (personal)
            {
                info.Name.BeginMadLib(NameMadLib.NamePersonal);
                info.Name.AppendString(names.GetShortName());
                AppendFormation(info.Name, names, in name);
            }

            if (name.Level != 0)
            {
                info.CallSign.BeginMadLib(NameMadLib.CallSignRanked);
                info.CallSign.AppendString(names.GetRankDesignation(name.Level));
            }
            else
            {
                info.CallSign.BeginMadLib(NameMadLib.CallSignPlain);
            }

            names.PickName(out StringId first, out StringId last, info.Gender, true);
            info.CallSign.AppendString(first);
            info.CallSign.AppendString(last);
            return true;
        }

        ObjectType type = ObjectType.None;
        GameApi.GetType(name.ShipArchetype, ref type);
        bool fighter = type.IsFighterOrFreighter;

        if (name.ShipCount == 1)
        {
            info.Name.BeginMadLib(fighter ? NameMadLib.NameFighter : NameMadLib.NameLargeShip);
        }
        else if (fighter)
        {
            info.Name.BeginMadLib(name.Number == 0 ? NameMadLib.NameFighterWing : NameMadLib.NameFighterNumbered);
        }
        else
        {
            info.Name.BeginMadLib(NameMadLib.NameLargeShipWing);
        }
        info.Name.AppendString(names.GetShortName());
        info.Name.AppendString(names.GetText((int)name.Rank));
        AppendFormation(info.Name, names, in name);

        FormattedText callSign = info.CallSign;
        if (fighter)
        {
            if (name.ShipCount == 1)
            {
                callSign.BeginMadLib(NameMadLib.CallSignFighter);
            }
            else
            {
                callSign.BeginMadLib(name.Number == 0 ? NameMadLib.CallSignFighterWing : NameMadLib.CallSignFighterNumbered);
            }

            if (callSign.StringId != NameMadLib.CallSignFighterNumbered)
            {
                callSign.AppendString(names.GetRankDesignation(name.Level));
                names.PickName(out StringId first, out StringId last, info.Gender, true);
                callSign.AppendString(first);
                callSign.AppendString(last);
            }
            else
            {
                callSign.AppendString(NameMadLib.NumberText);
                callSign.AppendInt(name.Number);
                callSign.AppendString(names.GetRankDesignation(name.Level));
                callSign.AppendString(names.PickLastName(info.Gender, true));
            }
            return true;
        }

        callSign.BeginMadLib(name.ShipCount == 1 ? NameMadLib.CallSignLargeShip : NameMadLib.CallSignLargeShipWing);
        StringId archetypeNameId = StringId.None;
        GameApi.GetShipNameId(name.ShipArchetype, ref archetypeNameId);
        callSign.AppendString(archetypeNameId);
        callSign.AppendString(names.LargeShipDesignation);
        StringId shipName = StringId.None;
        names.PickLargeShipName(ref shipName, true);
        callSign.AppendString(shipName);
        return true;
    }

    public static void GetCallSign(FormattedText callSign, ref StringId firstName, ref StringId lastName)
    {
        lastName = FormattedStringIds.IdsSpace;
        firstName = FormattedStringIds.IdsSpace;

        switch (callSign.StringId)
        {
            case NameMadLib.CallSignFighter:
            case NameMadLib.CallSignFighterWing:
            case NameMadLib.CallSignRanked:
                firstName = StringOf(callSign, 1);
                lastName = StringOf(callSign, 2);
                return;

            case NameMadLib.CallSignPlain:
                firstName = StringOf(callSign, 0);
                lastName = StringOf(callSign, 1);
                return;

            case NameMadLib.CallSignFighterNumbered:
                lastName = StringOf(callSign, 3);
                return;
        }
    }

    public static void GetLargeShipName(FormattedText callSign, ref StringId shipName)
    {
        shipName = FormattedStringIds.IdsSpace;

        switch (callSign.StringId)
        {
            case NameMadLib.CallSignLargeShip:
            case NameMadLib.CallSignLargeShipWing:
                shipName = StringOf(callSign, 2);
                return;
        }
    }

    public static bool GetFormationDesignation(FormattedText name, ref StringId designation)
    {
        designation = FormattedStringIds.IdsSpace;

        switch (name.StringId)
        {
            case NameMadLib.NameFighter:
            case NameMadLib.NameLargeShip:
            case NameMadLib.NameLargeShipWing:
            case NameMadLib.NameFighterNumbered:
            case NameMadLib.NameFighterWing:
                designation = StringOf(name, 2);
                return true;

            case NameMadLib.NamePersonal:
                designation = StringOf(name, 1);
                return true;
        }
        return false;
    }

    public static bool GetFormationNumber(FormattedText name, ref int number)
    {
        number = -1;

        switch (name.StringId)
        {
            case NameMadLib.NameFighter:
            case NameMadLib.NameLargeShip:
            case NameMadLib.NameLargeShipWing:
            case NameMadLib.NameFighterNumbered:
            case NameMadLib.NameFighterWing:
                number = ValueOf(name, 3);
                return true;

            case NameMadLib.NamePersonal:
                number = ValueOf(name, 2);
                return true;
        }
        return false;
    }

    public static void GetWingNumber(ref int value)
    {
        value = GameRandom.Index(5) + 1;
    }

    public static class NameMadLib
    {
        public const StringId NameFighter = (StringId)0x3F17;

        public const StringId CallSignFighter = (StringId)0x3F18;

        public const StringId NameLargeShip = (StringId)0x3F19;

        public const StringId CallSignLargeShip = (StringId)0x3F1A;

        public const StringId NameLargeShipWing = (StringId)0x3F1B;

        public const StringId CallSignLargeShipWing = (StringId)0x3F1C;

        public const StringId NameFighterNumbered = (StringId)0x3F1D;

        public const StringId CallSignFighterNumbered = (StringId)0x3F1E;

        public const StringId NumberText = (StringId)0x3F1F;

        public const StringId NameFighterWing = (StringId)0x3F20;

        public const StringId CallSignFighterWing = (StringId)0x3F21;

        public const StringId CallSignRanked = (StringId)0x3F22;

        public const StringId CallSignPlain = (StringId)0x3F23;

        public const StringId NamePersonal = (StringId)0x3F24;
    }

    private static StringId StringOf(FormattedText text, int position) => ArgumentAt(text, position).StringId;

    private static int ValueOf(FormattedText text, int position) => unchecked((int)ArgumentAt(text, position).Number);

    private static FormattedText.Argument ArgumentAt(FormattedText text, int position)
    {
        FormattedText.Argument? value = text.Arguments;
        for (int index = 0; index < position && value != null; index++)
        {
            value = value.Next;
        }
        return value ?? throw new InvalidOperationException("The text lacks an argument.");
    }

    private static void AppendFormation(FormattedText name, FactionNames names, in NpcNameInfo info)
    {
        StringId designation = info.FirstName;
        int number = (int)info.LastName;
        if (designation != StringId.None)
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
