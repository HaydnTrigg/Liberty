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
        int callSignFirstName = 0;
        int callSignLastName = 0;
        int shipName = 0;
        int formationDesignation = 0;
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

        FactionNames? names = FactionNames.Find(GetAffiliation());
        if (callSignFirstName != 1 || callSignLastName != 1)
        {
            names.ReleaseName(callSignFirstName, callSignLastName, false);
        }
        if (shipName != 1)
        {
            names.ReleaseLargeShipName((uint)shipName, false);
        }
        if (formationDesignation != 1)
        {
            names.ReleaseFormation(formationDesignation, formationNumber, false);
        }

        if (Reputation != -1)
        {
            Reputations.Free(Reputation);
        }
        base.Destruct();
    }

    public bool TryGetFormationDesignation(ref int designation)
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
        info.CallSign.BeginMadLib((uint)npc.IndividualName);
        info.Affiliation = npc.Affiliation;

        reputation = new NpcReputation(info);
    }
}
