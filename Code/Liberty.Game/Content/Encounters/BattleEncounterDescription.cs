using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content.Encounters;

public class BattleEncounterDescription : EncounterDescription
{
    public ref readonly Vector MainPosition()
    {
        return ref MainSolars.Active ? ref MainSolars.Position : ref MainBattle.Position;
    }

    public EncounterSpawner Spawner = new();
    public PreBattleSpawner PreBattle = new();
    public MainBattleSolarSpawner MainSolars = new();
    public BattleShipSpawner MainBattle = new();
    public NpcReputationInfo Npc = new();

    public BattleEncounterDescription(EncounterKind kind) : base(kind)
    {
    }

    protected override void Destruct()
    {
        ReleaseNames();
        Npc.Delete();
        MainBattle.Delete();
        MainSolars.Delete();
        PreBattle.Delete();
        Spawner.Delete();
        base.Destruct();
    }

    public void ReleaseNames()
    {
        if (Npc.Name.StringId == StringId.None && Npc.CallSign.StringId == StringId.None)
        {
            return;
        }

        bool namedShipFound = false;
        bool keepNames = false;
        foreach (BattleShipSpawner spawner in new BattleShipSpawner[] { PreBattle, MainBattle })
        {
            for (int groupIndex = 0; !namedShipFound && groupIndex < spawner.Groups.Count; groupIndex++)
            {
                EncounterShipGroup group = spawner.Groups[groupIndex];
                foreach (EncounterShipSpawn ship in group.Ships)
                {
                    if (ship.Name != null)
                    {
                        namedShipFound = true;
                        keepNames = group.Spawned;
                        break;
                    }
                }
            }
        }
        if (namedShipFound && keepNames)
        {
            return;
        }

        FactionNames names = FactionNames.Require(Npc.Affiliation);

        StringId letter = StringId.None;
        StringId number = StringId.None;
        NpcNames.GetCallSign(Npc.CallSign, ref letter, ref number);
        if (letter != StringId.None && number != StringId.None)
        {
            names.ReleaseName(letter, number, true);
        }
        else
        {
            StringId shipName = StringId.None;
            NpcNames.GetLargeShipName(Npc.CallSign, ref shipName);
            if (shipName != StringId.None)
            {
                names.ReleaseLargeShipName(shipName, true);
            }
        }

        StringId firstName = StringId.None;
        NpcNames.GetFormationDesignation(Npc.Name, ref firstName);
        int lastName = -1;
        NpcNames.GetFormationNumber(Npc.Name, ref lastName);
        names.ReleaseFormation(firstName, lastName, true);
    }

    public static void CountLoot(EncounterShipGroups groups, ref VignetteCriticalLoot? loot, ref int count)
    {
        foreach (EncounterShipGroup group in groups)
        {
            foreach (EncounterShipSpawn ship in group.Ships)
            {
                foreach (EncounterObjectPart part in ship.Parts)
                {
                    if (part.Kind == EncounterPartKind.CriticalLoot)
                    {
                        loot = part.RequiredCriticalLoot;
                        count += (int)part.Loot.Count;
                        if (count > 1)
                        {
                            break;
                        }
                    }
                }
            }
        }
    }

    public override bool AppendParameter(EncounterTextParameter parameter, FormattedText text)
    {
        if (base.AppendParameter(parameter, text))
        {
            return true;
        }

        switch (parameter)
        {
            case EncounterTextParameter.BigSolar:
                foreach (EncounterSolarGroup group in MainSolars.Groups)
                {
                    if (group.Kind == SolarKind.Big)
                    {
                        text.AppendInstallation(group.Solar.DescriptionIndex);
                        return true;
                    }
                }
                break;

            case EncounterTextParameter.OtherSolar:
            {
                int count = 0;
                KillableSolar? solar = null;
                foreach (EncounterSolarGroup group in MainSolars.Groups)
                {
                    if (group.Kind == SolarKind.Defensive || group.Kind == SolarKind.KillableNeutral)
                    {
                        solar = group.Solar;
                        if (++count > 1)
                        {
                            text.AppendInstallation(solar.DescriptionIndex + 1);
                            return true;
                        }
                    }
                }
                if (solar != null)
                {
                    text.AppendInstallation(solar.DescriptionIndex);
                    return true;
                }
                break;
            }

            case EncounterTextParameter.CriticalLoot:
            {
                VignetteCriticalLoot? loot = null;
                int count = 0;
                CountLoot(PreBattle.Groups, ref loot, ref count);
                if (count <= 1)
                {
                    CountLoot(MainBattle.Groups, ref loot, ref count);
                    if (count <= 1)
                    {
                        foreach (EncounterSolarGroup group in MainSolars.Groups)
                        {
                            foreach (EncounterObjectPart part in group.Parts)
                            {
                                if (part.Kind == EncounterPartKind.CriticalLoot)
                                {
                                    loot = part.RequiredCriticalLoot;
                                    count += (int)part.Loot.Count;
                                    if (count > 1)
                                    {
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                if (loot == null)
                {
                    return false;
                }
                text.AppendLoot(loot.DescriptionIndex);
                return true;
            }

            case EncounterTextParameter.TargetFullName:
            {
                StringId letter = StringId.None;
                StringId number = StringId.None;
                NpcNames.GetCallSign(Npc.CallSign, ref letter, ref number);
                if (letter != StringId.None && number != StringId.None)
                {
                    text.AppendString(letter);
                    text.AppendString(number);
                    return true;
                }

                StringId shipName = StringId.None;
                NpcNames.GetLargeShipName(Npc.CallSign, ref shipName);
                if (shipName == StringId.None)
                {
                    break;
                }
                text.AppendString(FactionNames.Require(Npc.Affiliation).GetLargeShipDesignation());
                text.AppendString(shipName);
                return true;
            }

            case EncounterTextParameter.TargetZone:
            {
                Vector position = PreBattle.Active ? PreBattle.Position
                    : MainBattle.Active ? MainBattle.Position : MainSolars.Position;
                text.AppendZoneId(VignetteTables.GetVignetteZone(RequiredSystem, position));
                return true;
            }
        }

        return false;
    }
}
