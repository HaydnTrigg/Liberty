using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public class NpcReputation : ReputationInstance
{
    public NpcReputation(NpcReputationInfo info)
    {
        Reputations.Alloc(ref Reputation, info.Name, info.CallSign);
        Reputations.SetAffiliation(Reputation, info.Affiliation);
    }

    protected override void Destruct()
    {
        StringId callSignFirstName = StringId.None;
        StringId callSignLastName = StringId.None;
        StringId shipName = StringId.None;
        StringId formationDesignation = StringId.None;
        int formationNumber = 0;
        int wingNumber = 0;
        {
            FormattedText name = new();
            FormattedText callSign = new();
            Reputations.GetName(Reputation, name, callSign);
            NpcNames.GetCallSign(callSign, ref callSignFirstName, ref callSignLastName);
            NpcNames.GetLargeShipName(callSign, ref shipName);
            NpcNames.GetFormationDesignation(name, ref formationDesignation);
            NpcNames.GetFormationNumber(name, ref formationNumber);
            NpcNames.GetWingNumber(ref wingNumber);
        }

        if (callSignFirstName != FormattedStringIds.IdsSpace || callSignLastName != FormattedStringIds.IdsSpace)
        {
            Names().ReleaseName(callSignFirstName, callSignLastName, false);
        }
        if (shipName != FormattedStringIds.IdsSpace)
        {
            Names().ReleaseLargeShipName(shipName, false);
        }
        if (formationDesignation != FormattedStringIds.IdsSpace)
        {
            Names().ReleaseFormation(formationDesignation, formationNumber, false);
        }

        if (Reputation != -1)
        {
            Reputations.Free(Reputation);
        }

        base.Destruct();

        FactionNames Names() => FactionNames.Require(GetAffiliation());
    }

    public bool TryGetFormationDesignation(ref StringId designation)
    {
        FormattedText name = new();
        FormattedText callSign = new();
        Reputations.GetName(Reputation, name, callSign);
        return NpcNames.GetFormationDesignation(name, ref designation);
    }

    public bool TryGetFormationNumber(ref int number)
    {
        FormattedText name = new();
        FormattedText callSign = new();
        Reputations.GetName(Reputation, name, callSign);
        return NpcNames.GetFormationNumber(name, ref number);
    }

    public void GetWingNumber(ref int value)
    {
        NpcNames.GetWingNumber(ref value);
    }

    public static void Create(NpcReputationInfo info, ref ReputationInstance? reputation)
    {
        reputation = new NpcReputation(info);
    }

    public static void Create(SpaceNpc npc, ref ReputationInstance? reputation)
    {
        NpcReputationInfo info = new();
        info.CallSign.BeginMadLib(npc.IndividualName);
        info.Affiliation = npc.Affiliation;

        reputation = new NpcReputation(info);
    }
}
