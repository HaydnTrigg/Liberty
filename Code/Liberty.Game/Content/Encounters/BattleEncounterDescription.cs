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

    public BattleEncounterDescription(int kind) : base(kind)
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
        if (Npc.Name.StringId == 0 && Npc.CallSign.StringId == 0)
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

        FactionNames? names = FactionNames.Find(Npc.Affiliation);

        int letter = 0;
        int number = 0;
        NpcNames.GetCallSign(Npc.CallSign, ref letter, ref number);
        if (letter != 0 && number != 0)
        {
            names!.ReleaseName(letter, number, true);
        }
        else
        {
            int shipName = 0;
            NpcNames.GetLargeShipName(Npc.CallSign, ref shipName);
            if (shipName != 0)
            {
                names!.ReleaseLargeShipName((uint)shipName, true);
            }
        }

        int firstName = 0;
        NpcNames.GetFormationDesignation(Npc.Name, ref firstName);
        int lastName = -1;
        NpcNames.GetFormationNumber(Npc.Name, ref lastName);
        names!.ReleaseFormation(firstName, lastName, true);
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
                        loot = part.CriticalLoot;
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

    public override bool AppendParameter(int parameter, FormattedText? text)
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
                    if (group.Kind == 0)
                    {
                        text!.AppendInstallation(group.Solar!.StringId);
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
                    if (group.Kind == 1 || group.Kind == 2)
                    {
                        solar = group.Solar;
                        if (++count > 1)
                        {
                            text!.AppendInstallation(solar!.StringId + 1);
                            return true;
                        }
                    }
                }
                if (count != 0)
                {
                    text!.AppendInstallation(solar!.StringId);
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
                                    loot = part.CriticalLoot;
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
                if (count == 0)
                {
                    return false;
                }
                text!.AppendLoot(loot!.NameStringId);
                return true;
            }

            case EncounterTextParameter.TargetFullName:
            {
                int letter = 0;
                int number = 0;
                NpcNames.GetCallSign(Npc.CallSign, ref letter, ref number);
                if (letter != 0 && number != 0)
                {
                    text!.AppendString((uint)letter);
                    text.AppendString((uint)number);
                    return true;
                }

                int shipName = 0;
                NpcNames.GetLargeShipName(Npc.CallSign, ref shipName);
                if (shipName == 0)
                {
                    break;
                }
                text!.AppendString(FactionNames.Find(Npc.Affiliation)!.GetLargeShipDesignation());
                text.AppendString((uint)shipName);
                return true;
            }

            case EncounterTextParameter.TargetZone:
            {
                Vector position = PreBattle.Active ? PreBattle.Position
                    : MainBattle.Active ? MainBattle.Position : MainSolars.Position;
                text!.AppendZoneId(VignetteTables.GetVignetteZone(System, position));
                return true;
            }
        }

        return false;
    }
}
