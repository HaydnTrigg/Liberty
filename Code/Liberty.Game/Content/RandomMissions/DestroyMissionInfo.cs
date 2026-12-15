using System.Collections.Generic;
using System.IO;
using Liberty.Files.Ini;
using Liberty.Game.Content.Encounters;
using static System.FormattableString;

namespace Liberty.Game.Content.RandomMissions;

public class DestroyMissionInfo : RandomMissionInfo
{
    public DestroyMissionInfo()
    {
        ObjectivePosition = new Vector(0.0f, 0.0f, 0.0f);
        ObjectiveZone = 0;
        RandomSeed = 0;
    }

    public Vector ObjectivePosition;

    public uint ObjectiveZone;

    public int RandomSeed;

    public VignetteTreePath TreePath = new();

    public List<CountedReference<EncounterDescription>> Encounters = new();

    protected override void Destruct()
    {
        if (ObjectiveZone != 0)
        {
            ContentModule.Current._objectiveZones.Remove(ObjectiveZone);
        }
        foreach (CountedReference<EncounterDescription> encounter in Encounters)
        {
            encounter.Release();
        }
        base.Destruct();
    }

    public override void Save(TextWriter file)
    {
        base.Save(file);
        file.WriteLine(Invariant($"enemy_group = {EnemyGroup}"));
        file.WriteLine(Invariant($"dest_sys = {System}"));

        string x = Numbers.FormatG(ObjectivePosition.X);
        string y = Numbers.FormatG(ObjectivePosition.Y);
        string z = Numbers.FormatG(ObjectivePosition.Z);
        file.WriteLine($"objective_pos = {x},{y},{z}");
        file.WriteLine(Invariant($"objective_zone = {ObjectiveZone}"));
        file.WriteLine(Invariant($"random_seed = {RandomSeed}"));
        file.WriteLine();
    }

    public override void ReadValue(IniFileReader ini)
    {
        base.ReadValue(ini);

        if (ini.IsValue("enemy_group"))
        {
            EnemyGroup = new ReputationGroupId((uint)ini.GetValueInt(0));
        }
        else if (ini.IsValue("dest_sys"))
        {
            System = new SystemId((uint)ini.GetValueInt(0));
        }
        else if (ini.IsValue("objective_pos"))
        {
            ObjectivePosition.X = ini.GetValueFloat(0);
            ObjectivePosition.Y = ini.GetValueFloat(1);
            ObjectivePosition.Z = ini.GetValueFloat(2);
        }
        else if (ini.IsValue("objective_zone"))
        {
            ObjectiveZone = (uint)ini.GetValueInt(0);
            ContentModule.Current._objectiveZones.AddUnique(ObjectiveZone);
        }
        else if (ini.IsValue("random_seed"))
        {
            RandomSeed = ini.GetValueInt(0);
        }
    }
}
